using Microsoft.Extensions.AI;

namespace DeepSeek.Agents.Tests;

public class AgentLoopTests
{
    [Fact]
    public async Task FunctionInvocation_runs_tool_then_returns_final_answer()
    {
        var toolInvocations = 0;
        AIFunction echo = AIFunctionFactory.Create(
            (string text) => { toolInvocations++; return $"echoed:{text}"; },
            "echo",
            "Echoes the provided text.");

        // Первый ход модели: попросить вызвать инструмент. Второй ход: выдать финальный ответ.
        var toolCall = new ChatResponse(new ChatMessage(ChatRole.Assistant,
        [
            new FunctionCallContent("call-1", "echo", new Dictionary<string, object?> { ["text"] = "hi" }),
        ]));
        var finalAnswer = new ChatResponse(new ChatMessage(ChatRole.Assistant, "All done."));

        var inner = new ScriptedChatClient(toolCall, finalAnswer);
        IChatClient client = new ChatClientBuilder(inner).UseFunctionInvocation().Build();

        var options = new ChatOptions { Tools = [echo] };
        var response = await client.GetResponseAsync([new ChatMessage(ChatRole.User, "go")], options);

        Assert.Equal(1, toolInvocations);
        Assert.Equal(2, inner.CallCount);
        Assert.Contains("All done.", response.Text);
    }

    [Fact]
    public async Task History_accumulates_user_and_assistant_messages()
    {
        var response = new ChatResponse(new ChatMessage(ChatRole.Assistant, "hello back"));
        var inner = new ScriptedChatClient(response);
        IChatClient client = new ChatClientBuilder(inner).UseFunctionInvocation().Build();

        await using var agent = new DeepSeekAgent(client, new ChatOptions(), systemPrompt: "You are helpful.", mcp: null);
        var answer = await agent.RunAsync("hello");

        Assert.Equal("hello back", answer);
        Assert.Collection(agent.History,
            m => Assert.Equal(ChatRole.System, m.Role),
            m => Assert.Equal(ChatRole.User, m.Role),
            m => Assert.Equal(ChatRole.Assistant, m.Role));
    }

    [Fact]
    public async Task Dispose_releases_chat_client_when_it_owns_resources()
    {
        var inner = new ScriptedChatClient();
        var agent = new DeepSeekAgent(inner, new ChatOptions(), systemPrompt: null, mcp: null, ownsResources: true);
        await agent.DisposeAsync();
        Assert.True(inner.Disposed);
    }

    [Fact]
    public async Task Dispose_leaves_shared_chat_client_alone_when_not_owning()
    {
        var inner = new ScriptedChatClient();
        var agent = new DeepSeekAgent(inner, new ChatOptions(), systemPrompt: null, mcp: null, ownsResources: false);
        await agent.DisposeAsync();
        Assert.False(inner.Disposed);
    }

    [Fact]
    public async Task Reset_keeps_system_prompt_only()
    {
        var inner = new ScriptedChatClient(new ChatResponse(new ChatMessage(ChatRole.Assistant, "ok")));
        IChatClient client = new ChatClientBuilder(inner).UseFunctionInvocation().Build();

        await using var agent = new DeepSeekAgent(client, new ChatOptions(), "system", mcp: null);
        await agent.RunAsync("hi");
        agent.Reset();

        var only = Assert.Single(agent.History);
        Assert.Equal(ChatRole.System, only.Role);
    }
}
