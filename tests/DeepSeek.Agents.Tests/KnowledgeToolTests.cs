using Microsoft.Extensions.AI;

namespace DeepSeek.Agents.Tests;

public class KnowledgeToolTests
{
    private static readonly KnowledgeDocument PlatinumDoc = new()
    {
        Id = "kb/levels/platinum",
        Title = "Уровень Платинум",
        Content = "Платинум — высший уровень. Условия: оборот от 1 000 000 ₽ в год, " +
                  "бесплатная доставка, персональный менеджер, приоритетная поддержка 24/7.",
        Source = "kb/levels/platinum",
    };

    private static readonly KnowledgeDocument SilverDoc = new()
    {
        Id = "kb/levels/silver",
        Title = "Уровень Серебро",
        Content = "Серебро — базовый уровень: стандартная доставка и поддержка в рабочее время.",
        Source = "kb/levels/silver",
    };

    private static InMemoryKnowledgeSearch Kb() => new([PlatinumDoc, SilverDoc]);

    [Fact]
    public async Task InMemorySearch_finds_the_relevant_document()
    {
        var result = await Kb().SearchAsync(new KnowledgeQuery { Text = "уровень Платинум условия", TopK = 3 });

        Assert.NotEmpty(result);
        Assert.Equal("kb/levels/platinum", result[0].Id); // самый релевантный — первым
    }

    [Fact]
    public async Task Tool_returns_formatted_content_with_source()
    {
        AIFunction tool = KnowledgeTool.Create(Kb());
        Assert.Equal("search_knowledge_base", tool.Name);

        var result = await tool.InvokeAsync(new AIFunctionArguments { ["query"] = "Платинум" });
        var text = result?.ToString() ?? "";

        Assert.Contains("Уровень Платинум", text);
        Assert.Contains("персональный менеджер", text);
        Assert.Contains("источник: kb/levels/platinum", text);
    }

    [Fact]
    public async Task Tool_reports_when_nothing_found()
    {
        AIFunction tool = KnowledgeTool.Create(Kb());
        var result = await tool.InvokeAsync(new AIFunctionArguments { ["query"] = "криптовалюта" });
        Assert.Contains("ничего не найдено", result?.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Agent_loop_calls_knowledge_tool_then_answers()
    {
        var calls = 0;
        IKnowledgeSearch counting = new CountingSearch(Kb(), () => calls++);
        AIFunction tool = KnowledgeTool.Create(counting);

        // Первый ход модели: вызвать поиск по базе знаний. Второй ход: финальный ответ.
        var toolCall = new ChatResponse(new ChatMessage(ChatRole.Assistant,
        [
            new FunctionCallContent("c1", "search_knowledge_base",
                new Dictionary<string, object?> { ["query"] = "уровень Платинум" }),
        ]));
        var finalAnswer = new ChatResponse(new ChatMessage(ChatRole.Assistant, "Платинум — высший уровень…"));

        var inner = new ScriptedChatClient(toolCall, finalAnswer);
        IChatClient client = new ChatClientBuilder(inner).UseFunctionInvocation().Build();

        var response = await client.GetResponseAsync(
            [new ChatMessage(ChatRole.User, "Что такое уровень Платинум?")],
            new ChatOptions { Tools = [tool] });

        Assert.Equal(1, calls);                 // база знаний была опрошена
        Assert.Equal(2, inner.CallCount);       // вызов инструмента -> финальный ответ
        Assert.Contains("Платинум", response.Text);
    }

    private sealed class CountingSearch(IKnowledgeSearch inner, Action onSearch) : IKnowledgeSearch
    {
        public Task<IReadOnlyList<KnowledgeDocument>> SearchAsync(KnowledgeQuery query, CancellationToken cancellationToken = default)
        {
            onSearch();
            return inner.SearchAsync(query, cancellationToken);
        }
    }
}
