namespace DeepSeek.Agents;

/// <summary>
/// Навык в стиле Claude, загруженный из файла <c>SKILL.md</c>: метаданные YAML-фронтматтера плюс
/// инструкции в формате markdown.
/// </summary>
public sealed class Skill
{
    /// <summary>Имя навыка (поле <c>name</c> фронтматтера); используется при вызове <c>use_skill</c>.</summary>
    public required string Name { get; init; }

    /// <summary>Краткое описание (поле <c>description</c>) — показывается модели в списке навыков.</summary>
    public required string Description { get; init; }

    /// <summary>Полное тело markdown, идущее после фронтматтера.</summary>
    public required string Instructions { get; init; }

    /// <summary>Необязательная версия навыка (поле <c>version</c>).</summary>
    public string? Version { get; init; }

    /// <summary>Каталог, из которого загружен навык (там могут лежать сопутствующие файлы).</summary>
    public string Directory { get; init; } = "";
}
