namespace DeepSeek.Agents;

/// <summary>
/// Простейшая реализация <see cref="IKnowledgeSearch"/> в памяти на совпадении слов — для разработки,
/// демо и тестов. В продакшене замените на адаптер к Manticore (полнотекст/вектор) или Postgres
/// (FTS / pg_trgm / pgvector).
/// </summary>
public sealed class InMemoryKnowledgeSearch : IKnowledgeSearch
{
    private readonly IReadOnlyList<KnowledgeDocument> _documents;

    /// <summary>Создаёт источник из набора документов в памяти.</summary>
    public InMemoryKnowledgeSearch(IEnumerable<KnowledgeDocument> documents)
        => _documents = documents.ToList();

    /// <inheritdoc/>
    public Task<IReadOnlyList<KnowledgeDocument>> SearchAsync(KnowledgeQuery query, CancellationToken cancellationToken = default)
    {
        var terms = Tokenize(query.Text);

        var ranked = _documents
            .Select(doc => (doc, score: Score(doc, terms)))
            .Where(x => x.score > 0)
            .OrderByDescending(x => x.score)
            .Take(Math.Max(1, query.TopK))
            .Select(x => new KnowledgeDocument
            {
                Id = x.doc.Id,
                Title = x.doc.Title,
                Content = x.doc.Content,
                Source = x.doc.Source,
                Score = x.score,
                Metadata = x.doc.Metadata,
            })
            .ToList();

        return Task.FromResult<IReadOnlyList<KnowledgeDocument>>(ranked);
    }

    private static double Score(KnowledgeDocument doc, IReadOnlyCollection<string> terms)
    {
        if (terms.Count == 0)
            return 0;

        var haystack = $"{doc.Title} {doc.Content}".ToLowerInvariant();
        return terms.Count(term => haystack.Contains(term, StringComparison.Ordinal));
    }

    private static string[] Tokenize(string text) =>
        text.ToLowerInvariant()
            .Split([' ', '\t', '\n', '\r', ',', '.', ';', ':', '!', '?', '«', '»', '"', '(', ')'],
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(t => t.Length >= 2)
            .Distinct()
            .ToArray();
}
