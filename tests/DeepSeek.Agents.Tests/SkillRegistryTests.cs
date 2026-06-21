using System.Text.Json;
using Microsoft.Extensions.AI;

namespace DeepSeek.Agents.Tests;

public class SkillRegistryTests
{
    private static Skill MakeSkill(string name, string description, string instructions) =>
        new() { Name = name, Description = description, Instructions = instructions };

    [Fact]
    public void GetInstructions_returns_body_for_known_skill()
    {
        var registry = new SkillRegistry([MakeSkill("alpha", "first", "Do the alpha thing.")]);
        Assert.Equal("Do the alpha thing.", registry.GetInstructions("alpha"));
    }

    [Fact]
    public void GetInstructions_is_case_insensitive()
    {
        var registry = new SkillRegistry([MakeSkill("Alpha", "first", "Body")]);
        Assert.Equal("Body", registry.GetInstructions("alpha"));
    }

    [Fact]
    public void GetInstructions_reports_unknown_skill()
    {
        var registry = new SkillRegistry([MakeSkill("alpha", "first", "Body")]);
        var result = registry.GetInstructions("missing");
        Assert.Contains("No skill named 'missing'", result);
        Assert.Contains("alpha", result);
    }

    [Fact]
    public void SystemPromptSection_lists_all_skills()
    {
        var registry = new SkillRegistry(
        [
            MakeSkill("alpha", "first skill", "A"),
            MakeSkill("beta", "second skill", "B"),
        ]);

        var section = registry.BuildSystemPromptSection();

        Assert.Contains("use_skill", section);
        Assert.Contains("- alpha: first skill", section);
        Assert.Contains("- beta: second skill", section);
    }

    [Fact]
    public void ActiveInstructions_inject_full_body()
    {
        var registry = new SkillRegistry([MakeSkill("alpha", "a style", "FULL ALPHA BODY")]);

        var text = registry.BuildActiveInstructions();

        Assert.Contains("ACTIVE", text);
        Assert.Contains("## Skill: alpha", text);
        Assert.Contains("FULL ALPHA BODY", text);
    }

    [Fact]
    public void ActiveInstructions_include_every_skill_at_once()
    {
        // Несколько навыков применяются одновременно: в системный промпт попадают все.
        var registry = new SkillRegistry(
        [
            MakeSkill("alpha", "первый", "ИНСТРУКЦИИ ALPHA"),
            MakeSkill("beta", "второй", "ИНСТРУКЦИИ BETA"),
            MakeSkill("gamma", "третий", "ИНСТРУКЦИИ GAMMA"),
        ]);

        var text = registry.BuildActiveInstructions();

        Assert.Contains("## Skill: alpha", text);
        Assert.Contains("ИНСТРУКЦИИ ALPHA", text);
        Assert.Contains("ИНСТРУКЦИИ BETA", text);
        Assert.Contains("ИНСТРУКЦИИ GAMMA", text);
    }

    [Fact]
    public async Task UseSkillTool_invokes_and_returns_instructions()
    {
        var registry = new SkillRegistry([MakeSkill("alpha", "first", "The alpha instructions.")]);
        AIFunction tool = registry.CreateUseSkillTool();

        Assert.Equal("use_skill", tool.Name);

        var args = new AIFunctionArguments { ["skill_name"] = "alpha" };
        var result = await tool.InvokeAsync(args);

        Assert.Contains("The alpha instructions.", result?.ToString());
    }
}
