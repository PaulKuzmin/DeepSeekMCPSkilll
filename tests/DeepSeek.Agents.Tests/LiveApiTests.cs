using Microsoft.Extensions.AI;

namespace DeepSeek.Agents.Tests;

/// <summary>
/// Сквозные (end-to-end) тесты против реального API DeepSeek и реального MCP-сервера.
/// Без API-ключа (DEEPSEEK_API_KEY / DEEPSEEK_KEY) или без <c>npx</c> они ничего не делают,
/// поэтому набор остаётся «зелёным» офлайн. Задайте ключ, чтобы прогнать их по-настоящему.
/// </summary>
[Trait("Category", "Live")]
public class LiveApiTests
{
    private static bool TryGetKey(out string key)
    {
        key = DeepSeekOptions.ResolveApiKeyFromEnvironment() ?? "";
        return key.Length > 0;
    }

    [Fact]
    public async Task ListModels_returns_deepseek_models()
    {
        if (!TryGetKey(out var key))
            return;

        var factory = new DeepSeekClientFactory(new DeepSeekOptions { ApiKey = key });
        var models = await factory.ListModelsAsync();

        Assert.NotEmpty(models);
        Assert.Contains(models, m => m.Id == "deepseek-chat");
    }

    [Fact]
    public async Task Chat_responds_to_a_prompt()
    {
        if (!TryGetKey(out var key))
            return;

        await using var agent = await new AgentBuilder()
            .WithApiKey(key)
            .WithModel("deepseek-chat")
            .WithSystemPrompt("You are a test fixture. Reply with exactly one word.")
            .BuildAsync();
        agent.ToolsEnabled = false;

        var reply = await agent.RunAsync("Reply with exactly this single word: PONG");

        Assert.False(string.IsNullOrWhiteSpace(reply));
        Assert.Contains("PONG", reply, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Agent_invokes_use_skill_tool()
    {
        if (!TryGetKey(out var key))
            return;

        var skillRoot = Path.Combine(Path.GetTempPath(), "ds-live-skill-" + Guid.NewGuid().ToString("N"));
        var skillDir = Path.Combine(skillRoot, "pirate-speak");
        Directory.CreateDirectory(skillDir);
        File.WriteAllText(Path.Combine(skillDir, SkillLoader.SkillFileName),
            "---\nname: pirate-speak\ndescription: Rewrite the reply in pirate dialect.\n---\n" +
            "Rewrite your final answer in pirate dialect. Start with \"Ahoy\" and end with \"⚓\".");

        try
        {
            await using var agent = await new AgentBuilder()
                .WithApiKey(key)
                .WithModel("deepseek-chat")
                .WithSystemPrompt("You must call the matching skill via use_skill before answering.")
                .AddSkillDirectory(skillRoot)
                .BuildAsync();

            var reply = await agent.RunAsync("Use the pirate-speak skill and greet me.");

            var usedSkill = agent.History
                .SelectMany(m => m.Contents)
                .OfType<FunctionCallContent>()
                .Any(c => c.Name == "use_skill");

            Assert.False(string.IsNullOrWhiteSpace(reply));
            Assert.True(usedSkill, "Expected the model to call the use_skill tool.");
        }
        finally
        {
            if (Directory.Exists(skillRoot))
                Directory.Delete(skillRoot, recursive: true);
        }
    }

    [Fact]
    public async Task Active_skill_is_applied_to_every_reply()
    {
        if (!TryGetKey(out var key))
            return;

        var skillRoot = Path.Combine(Path.GetTempPath(), "ds-active-skill-" + Guid.NewGuid().ToString("N"));
        var skillDir = Path.Combine(skillRoot, "pirate-speak");
        Directory.CreateDirectory(skillDir);
        File.WriteAllText(Path.Combine(skillDir, SkillLoader.SkillFileName),
            "---\nname: pirate-speak\ndescription: Always rewrite replies in pirate dialect.\n---\n" +
            "Rewrite EVERY answer in pirate dialect. Begin the reply with the word \"Ahoy\" and end it with \"⚓\".");

        try
        {
            await using var agent = await new AgentBuilder()
                .WithApiKey(key)
                .WithModel("deepseek-chat")
                .AddSkillDirectory(skillRoot)
                .WithSkillMode(SkillMode.Active)
                .BuildAsync();

            // Обычный фактический вопрос БЕЗ упоминания пиратов: стиль всё равно должен примениться.
            var reply = await agent.RunAsync("In one short sentence, what is a CPU?");

            Assert.False(string.IsNullOrWhiteSpace(reply));
            Assert.True(
                reply.Contains("Ahoy", StringComparison.OrdinalIgnoreCase) || reply.Contains('⚓'),
                $"Expected pirate styling in the reply, got: {reply}");
        }
        finally
        {
            if (Directory.Exists(skillRoot))
                Directory.Delete(skillRoot, recursive: true);
        }
    }

    [Fact]
    public async Task Mcp_stdio_server_exposes_tools()
    {
        // API-ключ не нужен, но требуется npx (Node.js) для запуска MCP-сервера.
        var config = new McpServerConfig
        {
            Name = "everything",
            TransportKind = McpTransportKind.Stdio,
            Command = "npx",
            Arguments = ["-y", "@modelcontextprotocol/server-everything"],
        };

        McpToolProvider provider;
        try
        {
            provider = await McpToolProvider.ConnectAsync([config]);
        }
        catch
        {
            // npx не установлен / сервер недоступен — считаем тест неприменимым.
            return;
        }

        await using (provider)
        {
            Assert.NotEmpty(provider.Tools);
            Assert.Contains(provider.Tools.OfType<AIFunction>(), t => t.Name == "echo");
        }
    }
}
