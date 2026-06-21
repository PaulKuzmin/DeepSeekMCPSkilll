using System.Text;
using Microsoft.Extensions.AI;

namespace DeepSeek.Agents;

/// <summary>
/// Превращает <see cref="IKnowledgeSearch"/> в инструмент <see cref="AIFunction"/>
/// (<c>search_knowledge_base</c>), который встаёт в обычный агентский цикл рядом со скиллами и MCP.
/// </summary>
public static class KnowledgeTool
{
    /// <summary>Создаёт инструмент поиска по базе знаний.</summary>
    public static AIFunction Create(IKnowledgeSearch search, KnowledgeToolOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(search);
        var opts = options ?? new KnowledgeToolOptions();

        return AIFunctionFactory.Create(
            async (string query, int? top_k = null, CancellationToken cancellationToken = default) =>
            {
                var knowledgeQuery = new KnowledgeQuery
                {
                    Text = query,
                    TopK = top_k is > 0 ? top_k.Value : opts.DefaultTopK,
                };
                var documents = await search.SearchAsync(knowledgeQuery, cancellationToken).ConfigureAwait(false);
                return Format(documents, opts);
            },
            opts.ToolName,
            opts.ToolDescription);
    }

    /// <summary>Форматирует найденные документы в текст, который возвращается модели.</summary>
    internal static string Format(IReadOnlyList<KnowledgeDocument> documents, KnowledgeToolOptions opts)
    {
        if (documents.Count == 0)
            return "В базе знаний ничего не найдено по этому запросу.";

        var sb = new StringBuilder();
        for (var i = 0; i < documents.Count; i++)
        {
            var doc = documents[i];
            var content = doc.Content;
            if (opts.MaxDocumentChars > 0 && content.Length > opts.MaxDocumentChars)
                content = content[..opts.MaxDocumentChars] + "…";

            var header = doc.Title ?? doc.Id;
            var source = doc.Source is null ? "" : $" (источник: {doc.Source})";
            sb.AppendLine($"[{i + 1}] {header}{source}");
            sb.AppendLine(content);
            if (i < documents.Count - 1)
                sb.AppendLine();
        }
        return sb.ToString().TrimEnd();
    }
}
