namespace DeepSeek.Agents;

/// <summary>
/// Политика повторов для вызовов MCP-инструментов. Чтобы оставаться безопасной для неидемпотентных
/// инструментов, повтор срабатывает только на сбоях уровня соединения (запрос не дошёл до сервера),
/// но никогда — на ошибках инструмента или таймаутах вызова (где инструмент мог уже выполниться).
/// </summary>
public sealed class McpResilienceOptions
{
    /// <summary>Число повторов после первой попытки. 0 отключает повторы.</summary>
    public int MaxRetries { get; set; } = 2;

    /// <summary>Базовая задержка для экспоненциального бэкоффа между повторами.</summary>
    public TimeSpan BaseDelay { get; set; } = TimeSpan.FromMilliseconds(250);

    /// <summary>Политика без повторов.</summary>
    public static McpResilienceOptions None => new() { MaxRetries = 0 };
}
