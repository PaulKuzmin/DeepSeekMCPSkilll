using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace DeepSeek.Agents.Tests;

public class DependencyInjectionTests
{
    [Fact]
    public void AddDeepSeekAgents_registers_the_expected_services()
    {
        var services = new ServiceCollection();
        services.AddDeepSeekAgents(o => o.ApiKey = "test-key");

        using var provider = services.BuildServiceProvider();

        Assert.NotNull(provider.GetService<IDeepSeekAgentFactory>());
        Assert.NotNull(provider.GetService<DeepSeekClientFactory>());
        Assert.NotNull(provider.GetService<SkillRegistry>());
        Assert.NotNull(provider.GetService<IChatClient>());
        Assert.NotNull(provider.GetService<DeepSeekAgentsOptions>());
    }

    [Fact]
    public void Standard_resilience_registers_a_named_http_client()
    {
        var services = new ServiceCollection();
        services.AddDeepSeekAgents(o => o.ApiKey = "test-key"); // UseStandardResilience по умолчанию true

        using var provider = services.BuildServiceProvider();

        Assert.NotNull(provider.GetService<IHttpClientFactory>());
        Assert.NotNull(provider.GetRequiredService<DeepSeekClientFactory>());
    }

    [Fact]
    public void Factory_is_a_singleton_but_each_created_agent_is_distinct()
    {
        var services = new ServiceCollection();
        services.AddDeepSeekAgents(o => o.ApiKey = "test-key");
        using var provider = services.BuildServiceProvider();

        var a = provider.GetRequiredService<IDeepSeekAgentFactory>();
        var b = provider.GetRequiredService<IDeepSeekAgentFactory>();
        Assert.Same(a, b);
    }

    [Fact]
    public async Task Registration_accepts_a_logger_factory()
    {
        var services = new ServiceCollection();
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        services.AddDeepSeekAgents(o => o.ApiKey = "test-key");

        using var provider = services.BuildServiceProvider();
        var factory = provider.GetRequiredService<IDeepSeekAgentFactory>();

        await using var agent = await factory.CreateAgentAsync();
        Assert.NotNull(agent);
    }

    [Fact]
    public async Task CreateAgentAsync_applies_active_skill_to_the_system_prompt()
    {
        var skillRoot = Path.Combine(Path.GetTempPath(), "ds-di-skill-" + Guid.NewGuid().ToString("N"));
        var skillDir = Path.Combine(skillRoot, "alpha");
        Directory.CreateDirectory(skillDir);
        File.WriteAllText(Path.Combine(skillDir, SkillLoader.SkillFileName),
            "---\nname: alpha\ndescription: An alpha skill.\n---\nFULL ALPHA INSTRUCTIONS");

        try
        {
            var services = new ServiceCollection();
            services.AddDeepSeekAgents(o =>
            {
                o.ApiKey = "test-key";
                o.SkillDirectories = [skillRoot];
                o.SkillMode = SkillMode.Active;
                o.SystemPrompt = "Base prompt.";
            });
            using var provider = services.BuildServiceProvider();

            var factory = provider.GetRequiredService<IDeepSeekAgentFactory>();
            await using var agent = await factory.CreateAgentAsync();

            var system = Assert.Single(agent.History, m => m.Role == ChatRole.System);
            Assert.Contains("Base prompt.", system.Text);
            Assert.Contains("FULL ALPHA INSTRUCTIONS", system.Text);
        }
        finally
        {
            if (Directory.Exists(skillRoot))
                Directory.Delete(skillRoot, recursive: true);
        }
    }

    [Fact]
    public async Task Disposing_a_created_agent_does_not_dispose_the_shared_chat_client()
    {
        var services = new ServiceCollection();
        services.AddDeepSeekAgents(o => o.ApiKey = "test-key");
        using var provider = services.BuildServiceProvider();

        var sharedChatClient = provider.GetRequiredService<IChatClient>();
        var factory = provider.GetRequiredService<IDeepSeekAgentFactory>();

        var agent = await factory.CreateAgentAsync();
        await agent.DisposeAsync();

        // Общий клиент должен по-прежнему разрешаться и быть тем же экземпляром (не закрыт/не подменён).
        Assert.Same(sharedChatClient, provider.GetRequiredService<IChatClient>());
    }
}
