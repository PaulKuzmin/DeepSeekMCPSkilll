using System.Net.Http;
using System.Net.Sockets;
using ModelContextProtocol.Client;

namespace DeepSeek.Agents;

/// <summary>
/// Решает, является ли сбой вызова MCP-инструмента проблемой уровня соединения, при которой стоит
/// сбросить сессию и переподключиться. Ошибки инструмента/протокола и таймауты намеренно исключены,
/// чтобы неидемпотентные инструменты не выполнялись повторно после возможного успешного запуска.
/// </summary>
internal static class McpTransientErrors
{
    /// <summary>Нужно ли переподключаться из-за данного исключения (обходит и вложенные исключения).</summary>
    public static bool ShouldReconnect(Exception exception)
    {
        for (Exception? e = exception; e is not null; e = e.InnerException)
        {
            if (e is ClientTransportClosedException or IOException or SocketException or HttpRequestException)
                return true;
        }
        return false;
    }
}
