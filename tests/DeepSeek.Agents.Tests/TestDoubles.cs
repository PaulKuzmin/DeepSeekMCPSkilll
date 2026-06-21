using Microsoft.Extensions.AI;

namespace DeepSeek.Agents.Tests;

/// <summary><see cref="IChatClient"/>, отдающий заранее заготовленную очередь ответов (для тестов).</summary>
internal sealed class ScriptedChatClient : IChatClient
{
    private readonly Queue<ChatResponse> _responses;

    public ScriptedChatClient(params ChatResponse[] responses) => _responses = new Queue<ChatResponse>(responses);

    public int CallCount { get; private set; }
    public List<ChatMessage>? LastMessages { get; private set; }

    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        CallCount++;
        LastMessages = messages.ToList();
        return Task.FromResult(_responses.Dequeue());
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public bool Disposed { get; private set; }

    public void Dispose() => Disposed = true;
}

/// <summary><see cref="HttpMessageHandler"/>, делегирующий обработку функции (для тестов HTTP-вызовов).</summary>
internal sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        => Task.FromResult(responder(request));
}
