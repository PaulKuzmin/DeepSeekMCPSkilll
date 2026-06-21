namespace DeepSeek.Agents;

/// <summary>
/// Создаёт экземпляры <see cref="DeepSeekAgent"/> на каждый разговор, разделяющие singleton-клиент
/// чата, навыки и MCP-подключения, зарегистрированные в DI. Регистрируется через
/// <c>services.AddDeepSeekAgents(...)</c>; внедряйте туда, где нужен новый разговор.
/// </summary>
public interface IDeepSeekAgentFactory
{
    /// <summary>
    /// Создаёт нового агента (с чистой историей разговора). Возвращённый агент НЕ владеет общим
    /// клиентом чата и MCP-подключениями, поэтому его освобождение закрывает лишь сам разговор.
    /// </summary>
    /// <param name="systemPrompt">Переопределяет системный промпт по умолчанию, если задан.</param>
    /// <param name="model">Переопределяет модель по умолчанию, если задана.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    Task<DeepSeekAgent> CreateAgentAsync(
        string? systemPrompt = null, string? model = null, CancellationToken cancellationToken = default);
}
