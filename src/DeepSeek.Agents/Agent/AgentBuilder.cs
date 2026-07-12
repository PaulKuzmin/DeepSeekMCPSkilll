using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace DeepSeek.Agents;

/// <summary>Способ применения загруженных навыков моделью.</summary>
public enum SkillMode
{
    /// <summary>Раскрытие по требованию: рекламируются только имя + описание; модель загружает полные
    /// инструкции через инструмент <c>use_skill</c>. Подходит для большого каталога навыков.</summary>
    Discoverable,

    /// <summary>Полные инструкции всех загруженных навыков кладутся в системный промпт и применяются
    /// к каждому ответу. Подходит, когда пользователь явно закрепил несколько навыков (например, стиль).</summary>
    Active,
}

/// <summary>
/// Текучий (fluent) построитель агента. Связывает клиент ИИ-провайдера (DeepSeek, YandexGPT и др.)
/// с навыками и MCP-серверами в готовый к работе <see cref="DeepSeekAgent"/>.
/// </summary>
public sealed class AgentBuilder
{
    private AiProviderOptions _providerOptions = new DeepSeekOptions();
    private readonly List<string> _skillDirectories = [];
    private readonly List<McpServerConfig> _mcpServers = [];
    private string _model = "deepseek-chat";
    private string? _systemPrompt;
    private float? _temperature;
    private SkillMode _skillMode = SkillMode.Discoverable;
    private McpResilienceOptions? _mcpResilience;
    private ILoggerFactory? _loggerFactory;
    private IKnowledgeSearch? _knowledgeSearch;
    private KnowledgeToolOptions? _knowledgeToolOptions;

    // ── Провайдер ──────────────────────────────────────────────

    /// <summary>Задаёт произвольный набор параметров ИИ-провайдера (DeepSeek, YandexGPT, ...).</summary>
    public AgentBuilder WithProvider(AiProviderOptions options)
    {
        _providerOptions = options ?? throw new ArgumentNullException(nameof(options));
        return this;
    }

    /// <summary>Использовать DeepSeek (настройки по умолчанию, модель <c>deepseek-chat</c>).</summary>
    public AgentBuilder UseDeepSeek(string? apiKey = null)
    {
        _providerOptions = new DeepSeekOptions();
        if (apiKey is not null) _providerOptions.ApiKey = apiKey;
        _model = "deepseek-chat";
        return this;
    }

    /// <summary>
    /// Использовать YandexGPT через AI Studio. Если задан <paramref name="folderId"/>, модель по умолчанию —
    /// <c>gpt://&lt;folderId&gt;/yandexgpt/latest</c>; иначе задайте модель через <see cref="WithModel"/>.
    /// </summary>
    public AgentBuilder UseYandexGpt(string? apiKey = null, string? folderId = null)
    {
        var options = new YandexGptOptions();
        if (apiKey is not null) options.ApiKey = apiKey;
        if (folderId is not null) options.FolderId = folderId;
        _providerOptions = options;

        var fid = options.ResolveFolderId();
        if (!string.IsNullOrWhiteSpace(fid))
            _model = $"gpt://{fid}/yandexgpt/latest";
        return this;
    }

    // ── Общие параметры ────────────────────────────────────────

    /// <summary>Задаёт API-ключ (переопределяет значение в <see cref="AiProviderOptions.ApiKey"/>).</summary>
    public AgentBuilder WithApiKey(string apiKey)
    {
        _providerOptions.ApiKey = apiKey;
        return this;
    }

    /// <summary>Задаёт базовый URL API провайдера.</summary>
    public AgentBuilder WithBaseUrl(string baseUrl)
    {
        _providerOptions.BaseUrl = baseUrl;
        return this;
    }

    /// <summary>Задаёт модель (например, <c>deepseek-chat</c>, <c>yandexgpt-pro</c>).</summary>
    public AgentBuilder WithModel(string model)
    {
        _model = model;
        return this;
    }

    /// <summary>Задаёт системный промпт.</summary>
    public AgentBuilder WithSystemPrompt(string systemPrompt)
    {
        _systemPrompt = systemPrompt;
        return this;
    }

    /// <summary>Задаёт температуру генерации.</summary>
    public AgentBuilder WithTemperature(float temperature)
    {
        _temperature = temperature;
        return this;
    }

    /// <summary>Добавляет каталог с навыками (рекурсивный поиск файлов <c>SKILL.md</c>).</summary>
    public AgentBuilder AddSkillDirectory(string directory)
    {
        _skillDirectories.Add(directory);
        return this;
    }

    /// <summary>Выбирает способ применения навыков (раскрытие через <c>use_skill</c> или всегда активные).</summary>
    public AgentBuilder WithSkillMode(SkillMode mode)
    {
        _skillMode = mode;
        return this;
    }

    /// <summary>Добавляет MCP-сервер.</summary>
    public AgentBuilder AddMcpServer(McpServerConfig server)
    {
        _mcpServers.Add(server);
        return this;
    }

    /// <summary>Задаёт политику повторов/переподключения для вызовов MCP-инструментов.</summary>
    public AgentBuilder WithMcpResilience(McpResilienceOptions resilience)
    {
        _mcpResilience = resilience;
        return this;
    }

    /// <summary>Задаёт фабрику логгеров.</summary>
    public AgentBuilder WithLoggerFactory(ILoggerFactory loggerFactory)
    {
        _loggerFactory = loggerFactory;
        return this;
    }

    /// <summary>Подключает базу знаний как инструмент <c>search_knowledge_base</c> (RAG в виде инструмента).</summary>
    public AgentBuilder WithKnowledgeBase(IKnowledgeSearch search, KnowledgeToolOptions? options = null)
    {
        _knowledgeSearch = search;
        _knowledgeToolOptions = options;
        return this;
    }

    /// <summary>Собирает агента: создаёт клиент чата, загружает навыки и подключает MCP-серверы.</summary>
    public async Task<DeepSeekAgent> BuildAsync(CancellationToken cancellationToken = default)
    {
        var factory = new AiClientFactory(_providerOptions, loggerFactory: _loggerFactory);

        IChatClient chatClient = new ChatClientBuilder(factory.CreateChatClient(_model))
            .UseFunctionInvocation()
            .Build();

        var tools = new List<AITool>();
        var systemPrompt = _systemPrompt;

        var skills = SkillLoader.LoadFrom(_skillDirectories);
        if (skills.Count > 0)
        {
            var registry = new SkillRegistry(skills);

            string section;
            if (_skillMode == SkillMode.Active)
            {
                section = registry.BuildActiveInstructions();
            }
            else
            {
                tools.Add(registry.CreateUseSkillTool());
                section = registry.BuildSystemPromptSection();
            }

            systemPrompt = string.IsNullOrWhiteSpace(systemPrompt) ? section : $"{systemPrompt}\n\n{section}";
        }

        if (_knowledgeSearch is not null)
        {
            tools.Add(KnowledgeTool.Create(_knowledgeSearch, _knowledgeToolOptions));
            var hint = (_knowledgeToolOptions ?? new KnowledgeToolOptions()).SystemPromptHint;
            if (!string.IsNullOrWhiteSpace(hint))
                systemPrompt = string.IsNullOrWhiteSpace(systemPrompt) ? hint : $"{systemPrompt}\n\n{hint}";
        }

        McpToolProvider? mcp = null;
        if (_mcpServers.Count > 0)
        {
            mcp = await McpToolProvider.ConnectAsync(_mcpServers, _mcpResilience, _loggerFactory, cancellationToken)
                .ConfigureAwait(false);
            tools.AddRange(mcp.Tools);
        }

        var options = new ChatOptions
        {
            ModelId = _model,
            Temperature = _temperature,
            Tools = tools.Count > 0 ? tools : null,
        };

        return new DeepSeekAgent(chatClient, options, systemPrompt, mcp);
    }
}
