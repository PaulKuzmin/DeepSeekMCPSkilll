using Microsoft.Extensions.AI;

namespace DeepSeek.Agents.Tests;

public class McpReconnectionTests
{
    private static McpResilienceOptions Fast(int retries) =>
        new() { MaxRetries = retries, BaseDelay = TimeSpan.FromMilliseconds(1) };

    private sealed class FakeSession(IReadOnlyList<AIFunction> tools, Action onDispose) : IMcpToolSession
    {
        public IReadOnlyList<AIFunction> Tools { get; } = tools;
        public ValueTask DisposeAsync()
        {
            onDispose();
            return ValueTask.CompletedTask;
        }
    }

    [Fact]
    public async Task Reconnects_after_a_dropped_connection_and_succeeds()
    {
        var created = 0;
        var disposed = new List<int>();

        Task<IMcpToolSession> Connect(CancellationToken _)
        {
            var id = ++created;
            var tool = AIFunctionFactory.Create(
                (string x) => id == 1 ? throw new IOException("transport closed") : $"ok:{x}",
                "echo", "desc");
            return Task.FromResult<IMcpToolSession>(new FakeSession([tool], () => disposed.Add(id)));
        }

        await using var connection = new McpServerConnection(Connect, Fast(2));
        await connection.InitializeAsync(CancellationToken.None);

        var result = await connection.InvokeToolAsync("echo", new AIFunctionArguments { ["x"] = "hi" }, CancellationToken.None);

        Assert.Contains("ok:hi", result?.ToString());
        Assert.Equal(2, created);          // первая сессия умерла, переподключились один раз
        Assert.Contains(1, disposed);      // мёртвая сессия была закрыта
    }

    [Fact]
    public async Task Does_not_reconnect_on_tool_errors()
    {
        var created = 0;

        Task<IMcpToolSession> Connect(CancellationToken _)
        {
            created++;
            var tool = AIFunctionFactory.Create(
                (Func<string, string>)(x => throw new InvalidOperationException("invalid params")), "echo", "desc");
            return Task.FromResult<IMcpToolSession>(new FakeSession([tool], () => { }));
        }

        await using var connection = new McpServerConnection(Connect, Fast(3));
        await connection.InitializeAsync(CancellationToken.None);

        await Assert.ThrowsAnyAsync<Exception>(
            async () => await connection.InvokeToolAsync("echo", new AIFunctionArguments { ["x"] = "hi" }, CancellationToken.None));
        Assert.Equal(1, created); // ошибка инструмента — не сбой соединения, переподключения нет
    }

    [Fact]
    public async Task Gives_up_after_max_reconnect_attempts()
    {
        var created = 0;

        Task<IMcpToolSession> Connect(CancellationToken _)
        {
            created++;
            var tool = AIFunctionFactory.Create((Func<string, string>)(x => throw new IOException("down")), "echo", "desc");
            return Task.FromResult<IMcpToolSession>(new FakeSession([tool], () => { }));
        }

        await using var connection = new McpServerConnection(Connect, Fast(2));
        await connection.InitializeAsync(CancellationToken.None);

        await Assert.ThrowsAnyAsync<IOException>(
            async () => await connection.InvokeToolAsync("echo", new AIFunctionArguments { ["x"] = "hi" }, CancellationToken.None));
        Assert.Equal(3, created); // первая сессия + 2 переподключения
    }

    [Fact]
    public async Task Proxy_preserves_metadata_and_routes_to_the_live_tool()
    {
        Task<IMcpToolSession> Connect(CancellationToken _)
        {
            var live = AIFunctionFactory.Create((string x) => $"routed:{x}", "echo", "live desc");
            return Task.FromResult<IMcpToolSession>(new FakeSession([live], () => { }));
        }

        await using var connection = new McpServerConnection(Connect, McpResilienceOptions.None);
        var templates = await connection.InitializeAsync(CancellationToken.None);

        var proxy = new McpProxyTool(connection, templates[0]);
        Assert.Equal("echo", proxy.Name);
        Assert.Equal("live desc", proxy.Description);

        var result = await proxy.InvokeAsync(new AIFunctionArguments { ["x"] = "hi" });
        Assert.Contains("routed:hi", result?.ToString());
    }
}
