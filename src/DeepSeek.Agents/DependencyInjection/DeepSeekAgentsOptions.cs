namespace DeepSeek.Agents;

/// <summary>
/// Тип ИИ-провайдера.
/// </summary>
public enum AiProviderKind
{
    /// <summary>DeepSeek (https://api.deepseek.com)</summary>
    DeepSeek = 0,

    /// <summary>YandexGPT через AI Studio (https://api.ai.studio.yandex.net)</summary>
    YandexGpt = 1,
}

/// <summary>
/// Параметры регистрации агентов в DI-контейнере. Привязываются из конфигурации
/// (например, секция <c>"DeepSeek"</c> или <c>"AiAgent"</c> в <c>appsettings.json</c>).
/// </summary>
public sealed class DeepSeekAgentsOptions
{
    /// <summary>Выбор ИИ-провайдера. По умолчанию — DeepSeek (обратная совместимость).</summary>
    public AiProviderKind Provider { get; set; } = AiProviderKind.DeepSeek;

    /// <summary>API-ключ. Если null — берётся из переменных окружения выбранного провайдера.</summary>
    public string? ApiKey { get; set; }

    /// <summary>Идентификатор каталога Yandex Cloud (только для YandexGPT).</summary>
    public string? FolderId { get; set; }

    /// <summary>Базовый URL API. Если null — используется значение по умолчанию для выбранного провайдера.</summary>
    public string? BaseUrl { get; set; }

    /// <summary>
    /// Если true (по умолчанию), HTTP-вызовы идут через стандартный конвейер устойчивости Polly.
    /// Если false — используется встроенный повтор (<see cref="MaxRetries"/>).
    /// </summary>
    public bool UseStandardResilience { get; set; } = true;

    /// <summary>Число встроенных повторов; применяется только когда <see cref="UseStandardResilience"/> равно false.</summary>
    public int MaxRetries { get; set; } = 3;

    /// <summary>Таймаут одной попытки. Null использует значение SDK по умолчанию.</summary>
    public TimeSpan? NetworkTimeout { get; set; }

    /// <summary>Модель, используемая при создании агента без явного указания модели.</summary>
    public string? DefaultModel { get; set; }

    /// <summary>Системный промпт по умолчанию для создаваемых агентов.</summary>
    public string? SystemPrompt { get; set; }

    /// <summary>Температура генерации по умолчанию.</summary>
    public float? Temperature { get; set; }

    /// <summary>Каталоги с навыками (файлы <c>SKILL.md</c>).</summary>
    public List<string> SkillDirectories { get; set; } = [];

    /// <summary>Режим применения навыков.</summary>
    public SkillMode SkillMode { get; set; } = SkillMode.Discoverable;

    /// <summary>Список MCP-серверов.</summary>
    public List<McpServerConfig> McpServers { get; set; } = [];

    /// <summary>Повторы вызовов MCP-инструментов при сбоях соединения.</summary>
    public int McpMaxRetries { get; set; } = 2;

    /// <summary>Базовая задержка бэкоффа между повторами MCP.</summary>
    public TimeSpan McpRetryBaseDelay { get; set; } = TimeSpan.FromMilliseconds(250);

    /// <summary>Возвращает модель по умолчанию для выбранного провайдера, если не задана явно.</summary>
    internal string GetDefaultModel()
    {
        if (DefaultModel is not null) return DefaultModel;
        if (Provider == AiProviderKind.YandexGpt)
            return $"gpt://{FolderId}/yandexgpt/latest";
        return "deepseek-chat";
    }

    /// <summary>Создаёт <see cref="AiProviderOptions"/> в соответствии с настройками.</summary>
    internal AiProviderOptions BuildProviderOptions()
    {
        AiProviderOptions options = Provider switch
        {
            AiProviderKind.YandexGpt => new YandexGptOptions { FolderId = FolderId },
            _ => new DeepSeekOptions(),
        };
        if (ApiKey is not null) options.ApiKey = ApiKey;
        if (BaseUrl is not null) options.BaseUrl = BaseUrl;
        options.MaxRetries = MaxRetries;
        options.NetworkTimeout = NetworkTimeout;
        return options;
    }
}
