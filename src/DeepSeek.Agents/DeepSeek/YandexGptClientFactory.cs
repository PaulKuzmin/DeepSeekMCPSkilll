using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace DeepSeek.Agents;

/// <summary>
/// Создаёт экземпляры <see cref="IChatClient"/> для моделей YandexGPT через AI Studio
/// (OpenAI-совместимый эндпоинт). Адаптер над <see cref="AiClientFactory"/>.
/// </summary>
public sealed class YandexGptClientFactory
{
    private readonly AiClientFactory _inner;

    /// <inheritdoc cref="AiClientFactory(DeepSeek.Agents.AiProviderOptions,System.Net.Http.HttpClient?,bool,Microsoft.Extensions.Logging.ILoggerFactory?)"/>
    public YandexGptClientFactory(
        YandexGptOptions options, HttpClient? httpClient = null, bool externalHttpClient = false,
        ILoggerFactory? loggerFactory = null)
    {
        _inner = new AiClientFactory(options, httpClient, externalHttpClient, loggerFactory);
    }

    /// <summary>Создаёт клиент чата для заданной модели (например, <c>yandexgpt-pro</c>, <c>yandexgpt-lite</c>).</summary>
    public IChatClient CreateChatClient(string model) => _inner.CreateChatClient(model);

    /// <summary>Возвращает список моделей YandexGPT (захардкожен, т.к. AI Studio не предоставляет <c>/models</c>).</summary>
    public Task<IReadOnlyList<AiProviderModel>> ListModelsAsync(CancellationToken cancellationToken = default)
        => _inner.ListModelsAsync(cancellationToken);
}
