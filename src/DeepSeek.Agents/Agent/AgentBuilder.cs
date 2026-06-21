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
/// Текучий (fluent) построитель, который связывает клиент чата DeepSeek с навыками и MCP-серверами
/// в готовый к работе <see cref="DeepSeekAgent"/>.
/// </summary>
public sealed class AgentBuilder
{
    private readonly DeepSeekOptions _deepSeek = new();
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

    /// <summary>Задаёт API-ключ (иначе берётся из переменных окружения).</summary>
    public AgentBuilder WithApiKey(string apiKey)
    {
        _deepSeek.ApiKey = apiKey;
        return this;
    }

    /// <summary>Задаёт базовый URL API DeepSeek.</summary>
    public AgentBuilder WithBaseUrl(string baseUrl)
    {
        _deepSeek.BaseUrl = baseUrl;
        return this;
    }

    /// <summary>Задаёт модель (например, <c>deepseek-chat</c> или <c>deepseek-reasoner</c>).</summary>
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

    /// <summary>Задаёт политику повторов/переподключения для вызовов MCP-инструментов (по умолчанию без повторов).</summary>
    public AgentBuilder WithMcpResilience(McpResilienceOptions resilience)
    {
        _mcpResilience = resilience;
        return this;
    }

    /// <summary>Задаёт фабрику логгеров (для журнала повторов HTTP и переподключений MCP).</summary>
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
        var factory = new DeepSeekClientFactory(_deepSeek, loggerFactory: _loggerFactory);

        // Оборачиваем «сырой» клиент DeepSeek, чтобы цикл вызова инструментов работал автоматически.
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
                // Полные инструкции идут прямо в системный промпт — применяются всегда.
                section = registry.BuildActiveInstructions();
            }
            else
            {
                // Только рекламируем каталог; модель сама подтягивает инструкции через use_skill.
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
