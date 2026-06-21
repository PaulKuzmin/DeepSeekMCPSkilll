using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Client;

namespace DeepSeek.Agents;

/// <summary>
/// Подключается к одному или нескольким MCP-серверам и предоставляет их инструменты как экземпляры
/// <see cref="AITool"/>, готовые к помещению в <see cref="ChatOptions.Tools"/>. Каждый инструмент —
/// стабильный прокси поверх самовосстанавливающегося <see cref="McpServerConnection"/>, который
/// повторяет вызов и переподключается при потере связи.
/// </summary>
public sealed class McpToolProvider : IAsyncDisposable
{
    private readonly List<McpServerConnection> _connections;

    private McpToolProvider(List<McpServerConnection> connections, List<AITool> tools)
    {
        _connections = connections;
        Tools = tools;
    }

    /// <summary>Инструменты, агрегированные со всех подключённых серверов.</summary>
    public IReadOnlyList<AITool> Tools { get; }

    /// <summary>Подключается к каждому настроенному серверу и получает список его инструментов.</summary>
    /// <param name="servers">Конфигурации MCP-серверов.</param>
    /// <param name="resilience">Политика повторов/переподключения для вызовов инструментов (по умолчанию без повторов).</param>
    /// <param name="loggerFactory">Необязательная фабрика логгеров (для журнала MCP и переподключений).</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    public static async Task<McpToolProvider> ConnectAsync(
        IEnumerable<McpServerConfig> servers,
        McpResilienceOptions? resilience = null,
        ILoggerFactory? loggerFactory = null,
        CancellationToken cancellationToken = default)
    {
        var policy = resilience ?? McpResilienceOptions.None;
        var connections = new List<McpServerConnection>();
        var tools = new List<AITool>();
        try
        {
            foreach (var config in servers)
            {
                var captured = config;   // фиксируем для замыкания фабрики транспорта
                var logger = loggerFactory?.CreateLogger($"{typeof(McpServerConnection).FullName}.{captured.Name}");
                var connection = new McpServerConnection(
                    ct => McpClientSession.CreateAsync(CreateTransport(captured), loggerFactory, ct),
                    policy, captured.Name, logger);
                connections.Add(connection);

                var templates = await connection.InitializeAsync(cancellationToken).ConfigureAwait(false);
                foreach (var template in templates)
                    tools.Add(new McpProxyTool(connection, template));
            }
        }
        catch
        {
            // При сбое подключения любого сервера закрываем уже открытые.
            foreach (var connection in connections)
                await connection.DisposeAsync().ConfigureAwait(false);
            throw;
        }
        return new McpToolProvider(connections, tools);
    }

    /// <summary>Строит транспорт MCP по конфигурации сервера (stdio или HTTP).</summary>
    internal static IClientTransport CreateTransport(McpServerConfig config) => config.TransportKind switch
    {
        McpTransportKind.Stdio => new StdioClientTransport(new StdioClientTransportOptions
        {
            Name = config.Name,
            Command = config.Command
                ?? throw new InvalidOperationException($"MCP-сервер '{config.Name}': для транспорта stdio требуется Command."),
            Arguments = config.Arguments,
            EnvironmentVariables = config.Environment,
            WorkingDirectory = config.WorkingDirectory,
        }),

        McpTransportKind.Http => new HttpClientTransport(new HttpClientTransportOptions
        {
            Name = config.Name,
            Endpoint = new Uri(config.Url
                ?? throw new InvalidOperationException($"MCP-сервер '{config.Name}': для транспорта http требуется Url.")),
            AdditionalHeaders = config.Headers,
        }),

        _ => throw new ArgumentOutOfRangeException(nameof(config), config.TransportKind, "Неизвестный тип транспорта MCP."),
    };

    /// <summary>Закрывает все подключения к MCP-серверам (останавливает процессы/сессии).</summary>
    public async ValueTask DisposeAsync()
    {
        foreach (var connection in _connections)
            await connection.DisposeAsync().ConfigureAwait(false);
    }
}
