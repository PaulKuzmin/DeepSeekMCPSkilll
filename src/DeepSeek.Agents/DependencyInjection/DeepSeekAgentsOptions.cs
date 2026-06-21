namespace DeepSeek.Agents;

/// <summary>
/// Параметры регистрации агентов DeepSeek в DI-контейнере. Привязываются из конфигурации
/// (например, секция <c>"DeepSeek"</c> в <c>appsettings.json</c>).
/// </summary>
public sealed class DeepSeekAgentsOptions
{
    /// <summary>API-ключ. Если null — берётся из переменных окружения <c>DEEPSEEK_API_KEY</c> / <c>DEEPSEEK_KEY</c>.</summary>
    public string? ApiKey { get; set; }

    /// <summary>Базовый URL API DeepSeek.</summary>
    public string BaseUrl { get; set; } = DeepSeekOptions.DefaultBaseUrl;

    /// <summary>
    /// Если true (по умолчанию), HTTP-вызовы идут через стандартный конвейер устойчивости Polly
    /// (повторы + предохранитель + таймауты). Если false — используется встроенный повтор
    /// (<see cref="DeepSeekOptions.MaxRetries"/>).
    /// </summary>
    public bool UseStandardResilience { get; set; } = true;

    /// <summary>Число встроенных повторов; применяется только когда <see cref="UseStandardResilience"/> равно false.</summary>
    public int MaxRetries { get; set; } = 3;

    /// <summary>Таймаут одной попытки. Null использует значение SDK по умолчанию.</summary>
    public TimeSpan? NetworkTimeout { get; set; }

    /// <summary>Модель, используемая при создании агента без явного указания модели.</summary>
    public string DefaultModel { get; set; } = "deepseek-chat";

    /// <summary>Системный промпт по умолчанию для создаваемых агентов (можно переопределить на агента).</summary>
    public string? SystemPrompt { get; set; }

    /// <summary>Температура генерации по умолчанию.</summary>
    public float? Temperature { get; set; }

    /// <summary>Каталоги с навыками (файлы <c>SKILL.md</c>).</summary>
    public List<string> SkillDirectories { get; set; } = [];

    /// <summary>Режим применения навыков (раскрытие по требованию или всегда активные).</summary>
    public SkillMode SkillMode { get; set; } = SkillMode.Discoverable;

    /// <summary>Список MCP-серверов.</summary>
    public List<McpServerConfig> McpServers { get; set; } = [];

    /// <summary>Повторы вызовов MCP-инструментов при сбоях соединения (0 отключает). См. <see cref="McpResilienceOptions"/>.</summary>
    public int McpMaxRetries { get; set; } = 2;

    /// <summary>Базовая задержка бэкоффа между повторами вызова MCP-инструмента.</summary>
    public TimeSpan McpRetryBaseDelay { get; set; } = TimeSpan.FromMilliseconds(250);
}
