using System.Text.Json;
using Microsoft.Extensions.AI;

namespace DeepSeek.Agents;

/// <summary>
/// Стабильный <see cref="AIFunction"/>, отдаваемый модели для одного MCP-инструмента. Делает снимок
/// имени/описания/схемы инструмента и направляет каждый вызов через <see cref="McpServerConnection"/>,
/// поэтому один и тот же экземпляр продолжает работать после переподключений (живой инструмент после
/// reconnect — это уже новый объект).
/// </summary>
internal sealed class McpProxyTool : AIFunction
{
    private readonly McpServerConnection _connection;
    private readonly JsonElement _schema;

    /// <param name="connection">Самовосстанавливающееся соединение, через которое идёт вызов.</param>
    /// <param name="template">Инструмент-образец из первой сессии — источник имени/описания/схемы.</param>
    public McpProxyTool(McpServerConnection connection, AIFunction template)
    {
        _connection = connection;
        Name = template.Name;
        Description = template.Description;
        _schema = template.JsonSchema;
    }

    /// <inheritdoc/>
    public override string Name { get; }

    /// <inheritdoc/>
    public override string Description { get; }

    /// <inheritdoc/>
    public override JsonElement JsonSchema => _schema;

    /// <inheritdoc/>
    protected override ValueTask<object?> InvokeCoreAsync(
        AIFunctionArguments arguments, CancellationToken cancellationToken)
        => _connection.InvokeToolAsync(Name, arguments, cancellationToken);
}
