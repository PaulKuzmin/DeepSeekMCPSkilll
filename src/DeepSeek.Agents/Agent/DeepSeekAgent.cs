using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;

namespace DeepSeek.Agents;

/// <summary>
/// Диалоговый агент поверх <see cref="IChatClient"/> DeepSeek. Цикл вызова инструментов выполняется
/// автоматически базовым <c>FunctionInvokingChatClient</c>; этот тип хранит историю разговора и
/// позволяет включать/выключать инструменты для конкретной сессии.
/// </summary>
public sealed class DeepSeekAgent : IAsyncDisposable
{
    private readonly IChatClient _chatClient;
    private readonly ChatOptions _optionsWithTools;
    private readonly ChatOptions _optionsWithoutTools;
    private readonly McpToolProvider? _mcp;
    private readonly bool _ownsResources;
    private readonly List<ChatMessage> _messages = [];

    /// <param name="chatClient">Клиент чата с уже подключённым циклом вызова инструментов.</param>
    /// <param name="options">Параметры запроса, включая список инструментов.</param>
    /// <param name="systemPrompt">Системный промпт (если задан, добавляется первым сообщением).</param>
    /// <param name="mcp">Провайдер MCP-инструментов (может быть null).</param>
    /// <param name="ownsResources">
    /// При true (автономное использование через <see cref="AgentBuilder"/>) агент сам освобождает
    /// клиент чата и провайдер MCP. При false (использование через DI и <c>IDeepSeekAgentFactory</c>)
    /// это общие singleton'ы, которыми владеет контейнер, — агент их не трогает.
    /// </param>
    internal DeepSeekAgent(
        IChatClient chatClient, ChatOptions options, string? systemPrompt, McpToolProvider? mcp, bool ownsResources = true)
    {
        _chatClient = chatClient;
        _optionsWithTools = options;
        // Вариант без инструментов — для «чистого» чата (та же модель/температура, но без Tools).
        _optionsWithoutTools = new ChatOptions { ModelId = options.ModelId, Temperature = options.Temperature };
        _mcp = mcp;
        _ownsResources = ownsResources;

        if (!string.IsNullOrWhiteSpace(systemPrompt))
            _messages.Add(new ChatMessage(ChatRole.System, systemPrompt));
    }

    /// <summary>Если false — запросы идут без инструментов (чистый чат, например для <c>deepseek-reasoner</c>).</summary>
    public bool ToolsEnabled { get; set; } = true;

    /// <summary>Текущая история разговора.</summary>
    public IReadOnlyList<ChatMessage> History => _messages;

    /// <summary>Параметры запроса в зависимости от того, включены ли инструменты.</summary>
    private ChatOptions CurrentOptions => ToolsEnabled ? _optionsWithTools : _optionsWithoutTools;

    /// <summary>Отправляет сообщение пользователя и возвращает финальный текст ассистента (инструменты вызываются автоматически).</summary>
    public async Task<string> RunAsync(string userMessage, CancellationToken cancellationToken = default)
    {
        _messages.Add(new ChatMessage(ChatRole.User, userMessage));
        var response = await _chatClient.GetResponseAsync(_messages, CurrentOptions, cancellationToken)
            .ConfigureAwait(false);
        _messages.AddMessages(response);
        return response.Text;
    }

    /// <summary>Стримит ответ ассистента (дельты текста и активность инструментов) на заданное сообщение.</summary>
    public async IAsyncEnumerable<ChatResponseUpdate> RunStreamingAsync(
        string userMessage,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        _messages.Add(new ChatMessage(ChatRole.User, userMessage));

        var updates = new List<ChatResponseUpdate>();
        await foreach (var update in _chatClient.GetStreamingResponseAsync(_messages, CurrentOptions, cancellationToken)
            .ConfigureAwait(false))
        {
            updates.Add(update);
            yield return update;
        }
        // Собираем стрим обратно в сообщения истории, чтобы продолжить разговор.
        _messages.AddMessages(updates);
    }

    /// <summary>Очищает разговор, сохраняя системный промпт.</summary>
    public void Reset()
    {
        var system = _messages.FirstOrDefault(m => m.Role == ChatRole.System);
        _messages.Clear();
        if (system is not null)
            _messages.Add(system);
    }

    /// <summary>Освобождает ресурсы агента (только если он ими владеет — см. конструктор).</summary>
    public async ValueTask DisposeAsync()
    {
        if (!_ownsResources)
            return; // Клиент чата и MCP — общие singleton'ы, которыми владеет DI-контейнер.

        if (_mcp is not null)
            await _mcp.DisposeAsync().ConfigureAwait(false);
        _chatClient.Dispose();
    }
}
