using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Client;

namespace DeepSeek.Agents;

/// <summary>Реальная <see cref="IMcpToolSession"/>: <see cref="McpClient"/> вместе со списком его инструментов.</summary>
internal sealed class McpClientSession : IMcpToolSession
{
    private readonly McpClient _client;

    private McpClientSession(McpClient client, IReadOnlyList<AIFunction> tools)
    {
        _client = client;
        Tools = tools;
    }

    /// <inheritdoc/>
    public IReadOnlyList<AIFunction> Tools { get; }

    /// <summary>Создаёт клиента по транспорту и сразу получает список его инструментов.</summary>
    public static async Task<IMcpToolSession> CreateAsync(
        IClientTransport transport, ILoggerFactory? loggerFactory, CancellationToken cancellationToken)
    {
        var client = await McpClient.CreateAsync(transport, loggerFactory: loggerFactory, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        try
        {
            var tools = await client.ListToolsAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
            return new McpClientSession(client, [.. tools.Cast<AIFunction>()]);
        }
        catch
        {
            // Если список не удалось получить — не оставляем висящий процесс/соединение.
            await client.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    public ValueTask DisposeAsync() => _client.DisposeAsync();
}
