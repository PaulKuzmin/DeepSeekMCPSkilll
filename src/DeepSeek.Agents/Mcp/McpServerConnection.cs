using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace DeepSeek.Agents;

/// <summary>
/// Самовосстанавливающееся подключение к одному MCP-серверу. Создаёт сессию лениво, направляет
/// вызовы инструментов в текущую сессию и — при сбое уровня соединения — сбрасывает мёртвую сессию
/// и прозрачно переподключается (пересоздавая stdio-процесс или HTTP-сессию) перед повтором вызова.
/// </summary>
internal sealed class McpServerConnection : IAsyncDisposable
{
    private readonly Func<CancellationToken, Task<IMcpToolSession>> _connect;
    private readonly McpResilienceOptions _resilience;
    private readonly string _serverName;
    private readonly ILogger _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private IMcpToolSession? _session;
    private bool _disposed;

    /// <param name="connect">Фабрика новой сессии (для stdio запускает новый процесс при каждом вызове).</param>
    /// <param name="resilience">Политика повторов/переподключения.</param>
    /// <param name="serverName">Имя сервера — для сообщений журнала.</param>
    /// <param name="logger">Логгер (по умолчанию отключён).</param>
    public McpServerConnection(
        Func<CancellationToken, Task<IMcpToolSession>> connect, McpResilienceOptions resilience,
        string serverName = "mcp", ILogger? logger = null)
    {
        _connect = connect;
        _resilience = resilience;
        _serverName = serverName;
        _logger = logger ?? NullLogger.Instance;
    }

    /// <summary>Устанавливает первую сессию и возвращает её инструменты (для построения стабильных прокси).</summary>
    public async Task<IReadOnlyList<AIFunction>> InitializeAsync(CancellationToken cancellationToken)
    {
        var session = await EnsureSessionAsync(cancellationToken).ConfigureAwait(false);
        return session.Tools;
    }

    /// <summary>Вызывает инструмент по имени в текущей сессии, переподключаясь при сбоях соединения.</summary>
    public async ValueTask<object?> InvokeToolAsync(
        string toolName, AIFunctionArguments arguments, CancellationToken cancellationToken)
    {
        var maxAttempts = Math.Max(0, _resilience.MaxRetries) + 1;

        for (var attempt = 1; ; attempt++)
        {
            var session = await EnsureSessionAsync(cancellationToken).ConfigureAwait(false);
            var tool = session.Tools.FirstOrDefault(t => string.Equals(t.Name, toolName, StringComparison.Ordinal))
                ?? throw new InvalidOperationException($"MCP-инструмент '{toolName}' больше недоступен.");

            try
            {
                return await tool.InvokeAsync(arguments, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
                when (attempt < maxAttempts && !cancellationToken.IsCancellationRequested
                      && McpTransientErrors.ShouldReconnect(ex))
            {
                _logger.LogWarning(ex,
                    "MCP '{Server}': потеряно соединение при вызове '{Tool}', переподключение {Attempt}/{Max}.",
                    _serverName, toolName, attempt, maxAttempts - 1);
                await InvalidateAsync().ConfigureAwait(false);              // сбрасываем мёртвую сессию
                await Task.Delay(BackoffDelay(attempt), cancellationToken).ConfigureAwait(false);
            }
        }
    }

    /// <summary>Возвращает текущую сессию, создавая её под защитой семафора при необходимости.</summary>
    private async Task<IMcpToolSession> EnsureSessionAsync(CancellationToken cancellationToken)
    {
        if (_session is not null)
            return _session;

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _session ??= await _connect(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Закрывает текущую сессию, чтобы следующий вызов создал новую (переподключение).</summary>
    private async Task InvalidateAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            var dead = _session;
            _session = null;
            if (dead is not null)
                await dead.DisposeAsync().ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Экспоненциальная задержка перед переподключением с джиттером.</summary>
    private TimeSpan BackoffDelay(int attempt)
    {
        var ms = Math.Min(8000, _resilience.BaseDelay.TotalMilliseconds * Math.Pow(2, attempt - 1));
        return TimeSpan.FromMilliseconds(ms) + TimeSpan.FromMilliseconds(Random.Shared.Next(0, 250));
    }

    public async ValueTask DisposeAsync()
    {
        _disposed = true;
        if (_session is not null)
        {
            await _session.DisposeAsync().ConfigureAwait(false);
            _session = null;
        }
        _gate.Dispose();
    }
}
