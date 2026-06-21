namespace DeepSeek.Agents;

/// <summary>
/// Загружает определения <see cref="Skill"/> из файлов <c>SKILL.md</c> и разбирает их
/// YAML-фронтматтер. Поддерживается лишь минимальное подмножество YAML вида <c>ключ: значение</c> —
/// этого достаточно для метаданных навыков в стиле Claude.
/// </summary>
public static class SkillLoader
{
    /// <summary>Имя файла навыка.</summary>
    public const string SkillFileName = "SKILL.md";

    /// <summary>Рекурсивно загружает все <c>SKILL.md</c>, найденные в указанных каталогах.</summary>
    public static IReadOnlyList<Skill> LoadFrom(IEnumerable<string> directories)
    {
        var skills = new List<Skill>();
        foreach (var dir in directories)
        {
            if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
                continue;

            foreach (var file in Directory.EnumerateFiles(dir, SkillFileName, SearchOption.AllDirectories))
            {
                var skill = ParseFile(file);
                if (skill is not null)
                    skills.Add(skill);
            }
        }
        return skills;
    }

    /// <summary>Разбирает один файл <c>SKILL.md</c>. Возвращает null, если нет корректного фронтматтера с именем.</summary>
    public static Skill? ParseFile(string path)
    {
        var content = File.ReadAllText(path);
        return Parse(content, Path.GetDirectoryName(Path.GetFullPath(path)) ?? "");
    }

    /// <summary>Разбирает содержимое навыка (фронтматтер + тело). Возвращает null при некорректных данных.</summary>
    public static Skill? Parse(string content, string directory = "")
    {
        var frontMatter = TryParseFrontMatter(content, out var body);
        if (frontMatter is null)
            return null;

        // Имя обязательно — без него навык бесполезен.
        if (!frontMatter.TryGetValue("name", out var name) || string.IsNullOrWhiteSpace(name))
            return null;

        frontMatter.TryGetValue("description", out var description);
        frontMatter.TryGetValue("version", out var version);

        return new Skill
        {
            Name = name.Trim(),
            Description = (description ?? "").Trim(),
            Instructions = body.Trim(),
            Version = string.IsNullOrWhiteSpace(version) ? null : version.Trim(),
            Directory = directory,
        };
    }

    /// <summary>Разбирает блок фронтматтера между строками <c>---</c>; в <paramref name="body"/> кладёт тело после него.</summary>
    private static Dictionary<string, string>? TryParseFrontMatter(string content, out string body)
    {
        body = content;
        var text = content.Replace("\r\n", "\n").Replace('\r', '\n');

        if (!text.StartsWith("---\n", StringComparison.Ordinal))
            return null;

        var closing = text.IndexOf("\n---", startIndex: 3, StringComparison.Ordinal);
        if (closing < 0)
            return null;

        var frontMatterText = text.Substring(4, closing - 4);

        // Тело начинается после строки, закрывающей блок фронтматтера.
        var afterClosing = closing + "\n---".Length;
        var newline = text.IndexOf('\n', afterClosing);
        body = newline >= 0 ? text[(newline + 1)..] : "";

        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var rawLine in frontMatterText.Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#'))   // пустые строки и комментарии пропускаем
                continue;

            var colon = line.IndexOf(':');
            if (colon <= 0)
                continue;

            var key = line[..colon].Trim();
            var value = line[(colon + 1)..].Trim();
            value = Unquote(value);
            if (key.Length > 0)
                map[key] = value;
        }
        return map;
    }

    /// <summary>Снимает обрамляющие кавычки (двойные или одинарные) со значения, если они есть.</summary>
    private static string Unquote(string value)
    {
        if (value.Length >= 2 &&
            ((value[0] == '"' && value[^1] == '"') || (value[0] == '\'' && value[^1] == '\'')))
        {
            return value[1..^1];
        }
        return value;
    }
}
