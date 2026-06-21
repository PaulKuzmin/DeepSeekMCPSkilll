using System.Collections.Concurrent;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace DeepSeek.Agents;

/// <summary>
/// Реализация <see cref="IDeepSeekAgentFactory"/> по умолчанию. Регистрируется как singleton:
/// кэширует по одному function-invoking клиенту чата на модель и подключает настроенные MCP-серверы
/// один раз (лениво), после чего передаёт эти общие ресурсы лёгким агентам «на разговор».
/// </summary>
internal sealed class DeepSeekAgentFactory : IDeepSeekAgentFactory, IAsyncDisposable, IDisposable
{
    private bool _disposed;

    private readonly DeepSeekAgentsOptions _options;
    private readonly DeepSeekClientFactory _clientFactory;
    private readonly SkillRegistry _skills;
    private readonly ILoggerFactory? _loggerFactory;

    // Инструмент базы знаний строится один раз (если IKnowledgeSearch зарегистрирован в DI).
    private readonly AIFunction? _knowledgeTool;
    private readonly string? _knowledgeHint;

    // Клиент чата на модель: создаётся один раз и переиспользуется (потокобезопасно).
    private readonly ConcurrentDictionary<string, IChatClient> _chatClients = new(StringComparer.Ordinal);

    // Защита ленивого подключения MCP: соединяемся ровно один раз.
    private readonly SemaphoreSlim _mcpGate = new(1, 1);
    private McpToolProvider? _mcp;
    private volatile bool _mcpConnected;

    public DeepSeekAgentFactory(
        DeepSeekAgentsOptions options, DeepSeekClientFactory clientFactory, SkillRegistry skills,
        ILoggerFactory? loggerFactory = null,
        IKnowledgeSearch? knowledgeSearch = null, KnowledgeToolOptions? knowledgeToolOptions = null)
    {
        _options = options;
        _clientFactory = clientFactory;
        _skills = skills;
        _loggerFactory = loggerFactory;

        if (knowledgeSearch is not null)
        {
            var ktOptions = knowledgeToolOptions ?? new KnowledgeToolOptions();
            _knowledgeTool = KnowledgeTool.Create(knowledgeSearch, ktOptions);
            _knowledgeHint = ktOptions.SystemPromptHint;
        }
    }

    /// <inheritdoc/>
    public async Task<DeepSeekAgent> CreateAgentAsync(
        string? systemPrompt = null, string? model = null, CancellationToken cancellationToken = default)
    {
        model ??= _options.DefaultModel;
        var chatClient = GetChatClient(model);

        var tools = new List<AITool>();
        var prompt = systemPrompt ?? _options.SystemPrompt;

        if (_skills.Skills.Count > 0)
        {
            if (_options.SkillMode == SkillMode.Active)
            {
                prompt = Combine(prompt, _skills.BuildActiveInstructions());
            }
            else
            {
                tools.Add(_skills.CreateUseSkillTool());
                prompt = Combine(prompt, _skills.BuildSystemPromptSection());
            }
        }

        if (_knowledgeTool is not null)
        {
            tools.Add(_knowledgeTool);
            if (!string.IsNullOrWhiteSpace(_knowledgeHint))
                prompt = Combine(prompt, _knowledgeHint);
        }

        tools.AddRange(await GetMcpToolsAsync(cancellationToken).ConfigureAwait(false));

        var options = new ChatOptions
        {
            ModelId = model,
            Temperature = _options.Temperature,
            Tools = tools.Count > 0 ? tools : null,
        };

        // ownsResources: false — общие клиент/MCP принадлежат фабрике (контейнеру), агент их не закрывает.
        return new DeepSeekAgent(chatClient, options, prompt, mcp: null, ownsResources: false);
    }

    /// <summary>Возвращает (создавая при необходимости) function-invoking клиент чата для модели.</summary>
    private IChatClient GetChatClient(string model) =>
        _chatClients.GetOrAdd(model, m =>
            new ChatClientBuilder(_clientFactory.CreateChatClient(m)).UseFunctionInvocation().Build());

    /// <summary>Лениво (один раз) подключает MCP-серверы и возвращает их инструменты.</summary>
    private async Task<IReadOnlyList<AITool>> GetMcpToolsAsync(CancellationToken cancellationToken)
    {
        if (_options.McpServers.Count == 0)
            return [];
        if (_mcpConnected)
            return _mcp!.Tools;

        await _mcpGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!_mcpConnected)
            {
                var resilience = new McpResilienceOptions
                {
                    MaxRetries = _options.McpMaxRetries,
                    BaseDelay = _options.McpRetryBaseDelay,
                };
                _mcp = await McpToolProvider.ConnectAsync(_options.McpServers, resilience, _loggerFactory, cancellationToken)
                    .ConfigureAwait(false);
                _mcpConnected = true;
            }
        }
        finally
        {
            _mcpGate.Release();
        }
        return _mcp!.Tools;
    }

    /// <summary>Склеивает системный промпт с фрагментом навыков (через пустую строку).</summary>
    private static string? Combine(string? prompt, string section) =>
        string.IsNullOrWhiteSpace(prompt) ? section : $"{prompt}\n\n{section}";

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
            return;
        _disposed = true;

        if (_mcp is not null)
            await _mcp.DisposeAsync().ConfigureAwait(false);

        DisposeChatClients();
        _mcpGate.Dispose();
    }

    // Позволяет контейнеру закрыть этот singleton и синхронно (например, при не-асинхронной остановке хоста).
    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;

        if (_mcp is not null)
            _mcp.DisposeAsync().AsTask().GetAwaiter().GetResult();

        DisposeChatClients();
        _mcpGate.Dispose();
    }

    private void DisposeChatClients()
    {
        foreach (var client in _chatClients.Values)
            client.Dispose();
        _chatClients.Clear();
    }
}
