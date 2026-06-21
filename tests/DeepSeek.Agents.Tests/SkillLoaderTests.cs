namespace DeepSeek.Agents.Tests;

public class SkillLoaderTests
{
    private const string SampleSkill =
        "---\n" +
        "name: pirate-speak\n" +
        "description: Rewrite text in pirate dialect\n" +
        "version: \"1.2\"\n" +
        "---\n" +
        "# Pirate Speak\n\n" +
        "Replace greetings with \"Ahoy\".\n";

    [Fact]
    public void Parse_reads_frontmatter_and_body()
    {
        var skill = SkillLoader.Parse(SampleSkill);

        Assert.NotNull(skill);
        Assert.Equal("pirate-speak", skill!.Name);
        Assert.Equal("Rewrite text in pirate dialect", skill.Description);
        Assert.Equal("1.2", skill.Version);
        Assert.StartsWith("# Pirate Speak", skill.Instructions);
        Assert.Contains("Ahoy", skill.Instructions);
    }

    [Fact]
    public void Parse_returns_null_without_frontmatter()
    {
        Assert.Null(SkillLoader.Parse("# Just markdown, no frontmatter"));
    }

    [Fact]
    public void Parse_returns_null_when_name_missing()
    {
        var content = "---\ndescription: no name here\n---\nbody";
        Assert.Null(SkillLoader.Parse(content));
    }

    [Fact]
    public void LoadFrom_discovers_skill_files_recursively()
    {
        var root = Path.Combine(Path.GetTempPath(), "ds-skills-" + Guid.NewGuid().ToString("N"));
        try
        {
            var skillDir = Path.Combine(root, "pirate");
            Directory.CreateDirectory(skillDir);
            File.WriteAllText(Path.Combine(skillDir, SkillLoader.SkillFileName), SampleSkill);

            var skills = SkillLoader.LoadFrom([root]);

            var skill = Assert.Single(skills);
            Assert.Equal("pirate-speak", skill.Name);
            Assert.Equal(skillDir, skill.Directory);
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void LoadFrom_ignores_missing_directories()
    {
        var skills = SkillLoader.LoadFrom([Path.Combine(Path.GetTempPath(), "does-not-exist-" + Guid.NewGuid())]);
        Assert.Empty(skills);
    }
}
