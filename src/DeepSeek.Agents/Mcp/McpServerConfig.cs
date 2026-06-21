namespace DeepSeek.Agents;

/// <summary>Транспорт для подключения к MCP-серверу.</summary>
public enum McpTransportKind
{
    /// <summary>Локальный сервер, запускаемый как дочерний процесс, общение через stdio.</summary>
    Stdio,

    /// <summary>Удалённый сервер по Streamable HTTP / SSE.</summary>
    Http,
}

/// <summary>Конфигурация подключения к одному MCP-серверу.</summary>
public sealed class McpServerConfig
{
    /// <summary>Отображаемое имя; также используется как префикс для различения инструментов разных серверов.</summary>
    public required string Name { get; set; }

    /// <summary>Тип транспорта (stdio по умолчанию).</summary>
    public McpTransportKind TransportKind { get; set; } = McpTransportKind.Stdio;

    // --- stdio ---

    /// <summary>Исполняемый файл для запуска (транспорт stdio), например <c>npx</c> или <c>dotnet</c>.</summary>
    public string? Command { get; set; }

    /// <summary>Аргументы командной строки запускаемого процесса.</summary>
    public IList<string>? Arguments { get; set; }

    /// <summary>Переменные окружения дочернего процесса.</summary>
    public Dictionary<string, string?>? Environment { get; set; }

    /// <summary>Рабочий каталог дочернего процесса.</summary>
    public string? WorkingDirectory { get; set; }

    // --- http ---

    /// <summary>URL эндпоинта (транспорт HTTP).</summary>
    public string? Url { get; set; }

    /// <summary>Дополнительные HTTP-заголовки (например, авторизация).</summary>
    public Dictionary<string, string>? Headers { get; set; }
}
