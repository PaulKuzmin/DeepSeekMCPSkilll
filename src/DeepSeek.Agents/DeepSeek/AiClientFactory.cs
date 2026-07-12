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
/// Создаёт экземпляры <see cref="IChatClient"/> для OpenAI-совместимых провайдеров (DeepSeek, YandexGPT)
/// и возвращает список доступных моделей. Авторизация провайдера (<c>Bearer</c>/<c>Api-Key</c>) и
/// обязательные заголовки (<c>x-folder-id</c>) применяются к чату через <see cref="ProviderAuthHandler"/>.
/// Временные сбои повторяются автоматически.
/// </summary>
public sealed class AiClientFactory
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly AiProviderOptions _options;
    private readonly string _apiKey;
    private readonly bool _externalHttpClient;
    private readonly ILogger _logger;

    // Клиент для GET /models (тесты могут подменить его своим HttpClient).
    private readonly HttpClient _modelsClient;

    // Транспорт для чата: несёт ProviderAuthHandler, который выставляет правильную авторизацию поверх OpenAI SDK.
    private readonly HttpClient _chatTransport;

    /// <param name="options">Параметры подключения конкретного провайдера.</param>
    /// <param name="httpClient">Необязательный общий клиент. Если <paramref name="externalHttpClient"/> — его конвейер обеспечивает устойчивость и авторизацию.</param>
    /// <param name="externalHttpClient">True, если <paramref name="httpClient"/> уже содержит повторы/предохранитель и обработчик авторизации провайдера.</param>
    /// <param name="loggerFactory">Необязательная фабрика логгеров.</param>
    public AiClientFactory(
        AiProviderOptions options, HttpClient? httpClient = null, bool externalHttpClient = false,
        ILoggerFactory? loggerFactory = null)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _apiKey = options.ResolveApiKey();
        _externalHttpClient = externalHttpClient && httpClient is not null;
        _logger = loggerFactory?.CreateLogger(typeof(AiClientFactory).FullName!) ?? NullLogger.Instance;

        _modelsClient = httpClient ?? new HttpClient();

        // Для внешнего клиента (DI) авторизацию/устойчивость обеспечивает его конвейер.
        // Иначе оборачиваем собственный HttpClient обработчиком авторизации провайдера.
        _chatTransport = _externalHttpClient
            ? httpClient!
            : new HttpClient(new ProviderAuthHandler(_options.AuthScheme, _apiKey, _options.RequestHeaders)
            {
                InnerHandler = new HttpClientHandler(),
            });
    }

    /// <summary>Создаёт клиент чата для заданной модели (например, <c>deepseek-chat</c> или <c>gpt://folder/yandexgpt/latest</c>).</summary>
    public IChatClient CreateChatClient(string model)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(model);

        var clientOptions = new OpenAIClientOptions
        {
            Endpoint = _options.ChatEndpoint,
            Transport = new HttpClientPipelineTransport(_chatTransport),
            // Внешний клиент сам повторяет запросы (Polly); иначе повторяет клиент OpenAI.
            RetryPolicy = new ClientRetryPolicy(maxRetries: _externalHttpClient ? 0 : Math.Max(0, _options.MaxRetries)),
        };
        if (_options.NetworkTimeout is { } timeout)
            clientOptions.NetworkTimeout = timeout;

        // Ключ здесь формален: реальную авторизацию выставит ProviderAuthHandler (важно для Api-Key у YandexGPT).
        var openAi = new OpenAIClient(new ApiKeyCredential(_apiKey), clientOptions);
        return openAi.GetChatClient(model).AsIChatClient();
    }

    /// <summary>Возвращает доступные модели. Для провайдеров без <c>/models</c> возвращает стандартный список.</summary>
    public async Task<IReadOnlyList<AiProviderModel>> ListModelsAsync(CancellationToken cancellationToken = default)
    {
        var endpoint = _options.ModelsEndpoint;
        if (endpoint is null)
            return _options.GetDefaultModels();

        using var response = await SendModelsRequestWithRetryAsync(endpoint, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        var parsed = await JsonSerializer.DeserializeAsync<ModelListResponse>(stream, JsonOptions, cancellationToken)
            .ConfigureAwait(false);

        return parsed?.Data ?? [];
    }

    /// <summary>Отправляет запрос списка моделей с повторами на временных сбоях (если не используется внешний клиент).</summary>
    private async Task<HttpResponseMessage> SendModelsRequestWithRetryAsync(Uri endpoint, CancellationToken cancellationToken)
    {
        var maxAttempts = _externalHttpClient ? 1 : Math.Max(0, _options.MaxRetries) + 1;

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, endpoint);
                request.Headers.Authorization = new AuthenticationHeaderValue(_options.AuthScheme, _apiKey);
                if (_options.RequestHeaders is { } extra)
                    foreach (var (name, value) in extra)
                        request.Headers.TryAddWithoutValidation(name, value);

                var response = await _modelsClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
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

    private static bool IsTransient(HttpStatusCode status) =>
        status == HttpStatusCode.RequestTimeout ||
        status == HttpStatusCode.TooManyRequests ||
        (int)status >= 500;

    private static TimeSpan BackoffDelay(int attempt) =>
        TimeSpan.FromMilliseconds(Math.Min(8000, 250 * Math.Pow(2, attempt - 1)))
        + TimeSpan.FromMilliseconds(Random.Shared.Next(0, 250));
}
