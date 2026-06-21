using ModelContextProtocol.Client;

namespace DeepSeek.Agents.Tests;

public class McpToolProviderTests
{
    [Fact]
    public void CreateTransport_builds_stdio_transport()
    {
        var config = new McpServerConfig
        {
            Name = "everything",
            TransportKind = McpTransportKind.Stdio,
            Command = "npx",
            Arguments = ["-y", "@modelcontextprotocol/server-everything"],
        };

        var transport = McpToolProvider.CreateTransport(config);
        Assert.IsType<StdioClientTransport>(transport);
    }

    [Fact]
    public void CreateTransport_builds_http_transport()
    {
        var config = new McpServerConfig
        {
            Name = "remote",
            TransportKind = McpTransportKind.Http,
            Url = "https://example.com/mcp",
        };

        var transport = McpToolProvider.CreateTransport(config);
        Assert.IsType<HttpClientTransport>(transport);
    }

    [Fact]
    public void CreateTransport_throws_when_stdio_command_missing()
    {
        var config = new McpServerConfig { Name = "bad", TransportKind = McpTransportKind.Stdio };
        Assert.Throws<InvalidOperationException>(() => McpToolProvider.CreateTransport(config));
    }

    [Fact]
    public void CreateTransport_throws_when_http_url_missing()
    {
        var config = new McpServerConfig { Name = "bad", TransportKind = McpTransportKind.Http };
        Assert.Throws<InvalidOperationException>(() => McpToolProvider.CreateTransport(config));
    }
}
