using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using DeepSeek.Agents;

namespace DeepSeek.Agents.WinFormsDemo;

/// <summary>Конфигурация демо, загружаемая из <c>appsettings.json</c> рядом с исполняемым файлом.</summary>
public sealed class DemoConfig
{
    /// <summary>Каталоги с навыками (файлы <c>SKILL.md</c>).</summary>
    public List<string> SkillDirectories { get; set; } = [];

    /// <summary>Описания MCP-серверов.</summary>
    public List<McpServerEntry> McpServers { get; set; } = [];

    /// <summary>Документы базы знаний (для демонстрации инструмента search_knowledge_base).</summary>
    public List<KnowledgeEntry> Knowledge { get; set; } = [];

    /// <summary>Загружает конфигурацию; при отсутствии файла возвращает пустую.</summary>
    public static DemoConfig Load()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        if (!File.Exists(path))
            return new DemoConfig();

        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            Converters = { new JsonStringEnumConverter() },   // чтобы "Stdio"/"Http" читались как enum
        };
        return JsonSerializer.Deserialize<DemoConfig>(File.ReadAllText(path), options) ?? new DemoConfig();
    }

    /// <summary>Разрешает (возможно относительный) путь каталога навыков относительно папки приложения.</summary>
    public static string ResolveSkillDirectory(string directory) =>
        Path.IsPathRooted(directory) ? directory : Path.Combine(AppContext.BaseDirectory, directory);
}

/// <summary>Запись MCP-сервера в <c>appsettings.json</c> демо; преобразуется в <see cref="McpServerConfig"/>.</summary>
public sealed class McpServerEntry
{
    /// <summary>Имя сервера.</summary>
    public string Name { get; set; } = "";

    /// <summary>Транспорт (Stdio или Http).</summary>
    public McpTransportKind Transport { get; set; } = McpTransportKind.Stdio;

    /// <summary>Команда запуска (для stdio).</summary>
    public string? Command { get; set; }

    /// <summary>Аргументы команды (для stdio).</summary>
    public List<string>? Arguments { get; set; }

    /// <summary>URL (для http).</summary>
    public string? Url { get; set; }

    /// <summary>Преобразует запись в конфигурацию библиотеки.</summary>
    public McpServerConfig ToConfig() => new()
    {
        Name = Name,
        TransportKind = Transport,
        Command = Command,
        Arguments = Arguments,
        Url = Url,
    };

    /// <summary>Человекочитаемое представление для списка в UI.</summary>
    public override string ToString() =>
        Transport == McpTransportKind.Stdio ? $"{Name} (stdio: {Command})" : $"{Name} (http: {Url})";
}

/// <summary>Запись документа базы знаний в <c>appsettings.json</c> демо.</summary>
public sealed class KnowledgeEntry
{
    /// <summary>Идентификатор документа.</summary>
    public string Id { get; set; } = "";

    /// <summary>Заголовок.</summary>
    public string? Title { get; set; }

    /// <summary>Текст документа.</summary>
    public string Content { get; set; } = "";

    /// <summary>Источник для цитирования.</summary>
    public string? Source { get; set; }

    /// <summary>Преобразует запись в документ библиотеки.</summary>
    public KnowledgeDocument ToDocument() => new()
    {
        Id = Id,
        Title = Title,
        Content = Content,
        Source = Source,
    };
}
