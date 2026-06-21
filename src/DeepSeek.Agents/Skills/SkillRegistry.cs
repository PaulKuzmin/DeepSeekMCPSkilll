using System.Text;
using Microsoft.Extensions.AI;

namespace DeepSeek.Agents;

/// <summary>
/// Хранит загруженные навыки и предоставляет их модели с прогрессивным раскрытием: компактный
/// список (имя + описание) кладётся в системный промпт, а полные инструкции раскрываются только
/// когда модель вызывает инструмент <c>use_skill</c>.
/// </summary>
public sealed class SkillRegistry
{
    private readonly Dictionary<string, Skill> _byName;

    /// <summary>Создаёт реестр из набора навыков (поиск по имени без учёта регистра).</summary>
    public SkillRegistry(IEnumerable<Skill> skills)
    {
        Skills = skills.ToList();
        _byName = Skills.ToDictionary(s => s.Name, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Все загруженные навыки.</summary>
    public IReadOnlyList<Skill> Skills { get; }

    /// <summary>Возвращает полные инструкции навыка либо понятное сообщение, если навык не найден.</summary>
    public string GetInstructions(string skillName)
    {
        if (!string.IsNullOrWhiteSpace(skillName) && _byName.TryGetValue(skillName.Trim(), out var skill))
            return skill.Instructions;

        var available = _byName.Count == 0 ? "(none)" : string.Join(", ", _byName.Keys);
        return $"No skill named '{skillName}'. Available skills: {available}.";
    }

    /// <summary>Формирует фрагмент системного промпта, рекламирующий доступные навыки (режим раскрытия по требованию).</summary>
    public string BuildSystemPromptSection()
    {
        if (Skills.Count == 0)
            return "";

        // Текст ниже адресован модели, поэтому оставлен на английском.
        var sb = new StringBuilder();
        sb.AppendLine(
            "You have access to the following skills. When the user's request matches a skill, " +
            "FIRST call the `use_skill` tool with the skill's name to load its full instructions, " +
            "then follow them.");
        sb.AppendLine();
        sb.AppendLine("Available skills:");
        foreach (var skill in Skills)
            sb.AppendLine($"- {skill.Name}: {skill.Description}");

        return sb.ToString().TrimEnd();
    }

    /// <summary>
    /// Формирует фрагмент системного промпта с ПОЛНЫМИ инструкциями всех навыков для применения к
    /// каждому ответу. Используется для «активных» навыков (например, стиль, закреплённый пользователем),
    /// в отличие от раскрываемого по требованию режима <see cref="BuildSystemPromptSection"/> + <c>use_skill</c>.
    /// </summary>
    public string BuildActiveInstructions()
    {
        if (Skills.Count == 0)
            return "";

        // Текст ниже адресован модели, поэтому оставлен на английском.
        var sb = new StringBuilder();
        sb.AppendLine("The following skills are ACTIVE. Apply their instructions to every response in this conversation:");
        foreach (var skill in Skills)
        {
            sb.AppendLine();
            sb.AppendLine($"## Skill: {skill.Name}");
            if (!string.IsNullOrWhiteSpace(skill.Description))
                sb.AppendLine(skill.Description);
            sb.AppendLine();
            sb.AppendLine(skill.Instructions);
        }
        return sb.ToString().TrimEnd();
    }

    /// <summary>Создаёт инструмент <c>use_skill</c>, раскрывающий полные инструкции навыка.</summary>
    public AIFunction CreateUseSkillTool() =>
        AIFunctionFactory.Create(
            (string skill_name) => GetInstructions(skill_name),
            "use_skill",
            "Load the full instructions for a named skill before performing its task. " +
            "Pass the skill's name exactly as listed in the available skills.");
}
