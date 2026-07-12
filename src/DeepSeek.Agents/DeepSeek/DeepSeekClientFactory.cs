using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace DeepSeek.Agents;

/// <summary>
/// Создаёт экземпляры <see cref="IChatClient"/> для моделей DeepSeek и возвращает список доступных
/// моделей. Адаптер над <see cref="AiClientFactory"/> — для обратной совместимости используйте
/// <see cref="AiClientFactory"/> напрямую с <see cref="AiProviderOptions"/>.
/// </summary>
public sealed class DeepSeekClientFactory
{
    private readonly AiClientFactory _inner;

    /// <inheritdoc cref="AiClientFactory(DeepSeek.Agents.AiProviderOptions,System.Net.Http.HttpClient?,bool,Microsoft.Extensions.Logging.ILoggerFactory?)"/>
    public DeepSeekClientFactory(
        DeepSeekOptions options, HttpClient? httpClient = null, bool externalHttpClient = false,
        ILoggerFactory? loggerFactory = null)
    {
        _inner = new AiClientFactory(options, httpClient, externalHttpClient, loggerFactory);
    }

    /// <summary>Создаёт клиент чата для заданной модели (например, <c>deepseek-chat</c>).</summary>
    public IChatClient CreateChatClient(string model) => _inner.CreateChatClient(model);

    /// <summary>Возвращает доступные модели через <c>GET /models</c>.</summary>
    public async Task<IReadOnlyList<DeepSeekModel>> ListModelsAsync(CancellationToken cancellationToken = default)
    {
        var models = await _inner.ListModelsAsync(cancellationToken).ConfigureAwait(false);
        return models.Select(m => new DeepSeekModel { Id = m.Id, OwnedBy = m.OwnedBy }).ToList();
    }
}
