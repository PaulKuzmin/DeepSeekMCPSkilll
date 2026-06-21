using System.ClientModel;
using System.ClientModel.Primitives;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using OpenAI;

namespace DeepSeek.Agents;

/// <summary>
/// Создаёт экземпляры <see cref="IChatClient"/> для моделей DeepSeek и возвращает список доступных
/// моделей. DeepSeek совместим с OpenAI, поэтому официальный клиент OpenAI направляется на эндпоинт
/// DeepSeek. Временные сбои повторяются автоматически (см. <see cref="DeepSeekOptions.MaxRetries"/>),
/// если только не передан «устойчивый» <see cref="HttpClient"/> — тогда повторами заведует он.
/// </summary>
public sealed class DeepSeekClientFactory
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly DeepSeekOptions _options;
    private readonly string _apiKey;
    private readonly HttpClient _httpClient;
    private readonly bool _externalHttpClient;
    private readonly ILogger _logger;

    /// <param name="options">Параметры подключения (ключ, базовый URL, политика повторов).</param>
    /// <param name="httpClient">
    /// Необязательный общий клиент для получения списка моделей и (если <paramref name="externalHttpClient"/>
    /// равно true) в качестве транспорта чата. Передайте клиент с обработчиком устойчивости
    /// (например, Polly через <c>AddStandardResilienceHandler</c>), чтобы управлять повторами самостоятельно.
    /// </param>
    /// <param name="externalHttpClient">
    /// True, если <paramref name="httpClient"/> уже обеспечивает устойчивость; тогда фабрика направляет
    /// клиент OpenAI через него и отключает собственные повторы, чтобы не повторять дважды.
    /// </param>
    /// <param name="loggerFactory">Необязательная фабрика логгеров (по умолчанию логирование отключено).</param>
    public DeepSeekClientFactory(
        DeepSeekOptions options, HttpClient? httpClient = null, bool externalHttpClient = false,
        ILoggerFactory? loggerFactory = null)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _apiKey = options.ResolveApiKey();
        _httpClient = httpClient ?? new HttpClient();
        _externalHttpClient = externalHttpClient && httpClient is not null;
        _logger = loggerFactory?.CreateLogger(typeof(DeepSeekClientFactory).FullName!) ?? NullLogger.Instance;
    }

    /// <summary>Создаёт клиент чата для заданной модели (например, <c>deepseek-chat</c>, <c>deepseek-reasoner</c>).</summary>
    public IChatClient CreateChatClient(string model)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(model);

        var clientOptions = new OpenAIClientOptions { Endpoint = _options.ChatEndpoint };
        if (_options.NetworkTimeout is { } timeout)
            clientOptions.NetworkTimeout = timeout;

        if (_externalHttpClient)
        {
            // Устойчивость (повторы/предохранитель/таймауты) обеспечивает переданный конвейер HttpClient.
            clientOptions.Transport = new HttpClientPipelineTransport(_httpClient);
            clientOptions.RetryPolicy = new ClientRetryPolicy(maxRetries: 0);
        }
        else
        {
            clientOptions.RetryPolicy = new ClientRetryPolicy(maxRetries: Math.Max(0, _options.MaxRetries));
        }

        var openAi = new OpenAIClient(new ApiKeyCredential(_apiKey), clientOptions);
        return openAi.GetChatClient(model).AsIChatClient();
    }

    /// <summary>Возвращает доступные ключу модели через <c>GET {BaseUrl}/models</c>.</summary>
    public async Task<IReadOnlyList<DeepSeekModel>> ListModelsAsync(CancellationToken cancellationToken = default)
    {
        using var response = await SendModelsRequestWithRetryAsync(cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        var parsed = await JsonSerializer.DeserializeAsync<ModelListResponse>(stream, JsonOptions, cancellationToken)
            .ConfigureAwait(false);

        return parsed?.Data ?? [];
    }

    /// <summary>Отправляет запрос списка моделей с повторами на временных сбоях (если не используется внешний клиент).</summary>
    private async Task<HttpResponseMessage> SendModelsRequestWithRetryAsync(CancellationToken cancellationToken)
    {
        // Если HttpClient уже обеспечивает устойчивость — делаем одну попытку и отдаём повторы ему.
        var maxAttempts = _externalHttpClient ? 1 : Math.Max(0, _options.MaxRetries) + 1;

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, _options.ModelsEndpoint);
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);

                var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
                if (attempt >= maxAttempts || !IsTransient(response.StatusCode))
                    return response;

                _logger.LogWarning(
                    "Список моделей: статус {Status}, повтор {Attempt}/{Max}.", (int)response.StatusCode, attempt, maxAttempts - 1);
                response.Dispose();
            }
            catch (HttpRequestException ex) when (attempt < maxAttempts)
            {
                _logger.LogWarning(ex, "Список моделей: сетевой сбой, повтор {Attempt}/{Max}.", attempt, maxAttempts - 1);
            }
            catch (TaskCanceledException ex) when (attempt < maxAttempts && !cancellationToken.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "Список моделей: таймаут попытки, повтор {Attempt}/{Max}.", attempt, maxAttempts - 1);
            }

            await Task.Delay(BackoffDelay(attempt), cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Является ли статус временным (повторяемым).</summary>
    private static bool IsTransient(HttpStatusCode status) =>
        status == HttpStatusCode.RequestTimeout ||      // 408
        status == HttpStatusCode.TooManyRequests ||     // 429
        (int)status >= 500;                             // 5xx

    /// <summary>Экспоненциальная задержка перед повтором с добавлением джиттера.</summary>
    private static TimeSpan BackoffDelay(int attempt) =>
        TimeSpan.FromMilliseconds(Math.Min(8000, 250 * Math.Pow(2, attempt - 1)))
        + TimeSpan.FromMilliseconds(Random.Shared.Next(0, 250)); // джиттер
}
