using Microsoft.Extensions.AI;

namespace DeepSeek.Agents;

/// <summary>
/// Живое подключение к одному MCP-серверу и набор инструментов, которые он сейчас предоставляет.
/// Абстракция нужна, чтобы логику переподключения в <see cref="McpServerConnection"/> можно было
/// тестировать без реального процесса.
/// </summary>
internal interface IMcpToolSession : IAsyncDisposable
{
    /// <summary>Инструменты текущей сессии.</summary>
    IReadOnlyList<AIFunction> Tools { get; }
}
