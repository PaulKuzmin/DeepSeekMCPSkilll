namespace DeepSeek.Agents;

/// <summary>Запрос к базе знаний.</summary>
public sealed class KnowledgeQuery
{
    /// <summary>Текст запроса (поисковая фраза от модели).</summary>
    public required string Text { get; init; }

    /// <summary>Сколько документов вернуть.</summary>
    public int TopK { get; init; } = 5;

    /// <summary>
    /// Необязательные фильтры (например, <c>product</c>, <c>lang</c>, <c>department</c>) —
    /// для сужения выдачи и разграничения доступа.
    /// </summary>
    public IReadOnlyDictionary<string, string>? Filters { get; init; }
}

/// <summary>Документ (статья/чанк), возвращаемый из базы знаний.</summary>
public sealed class KnowledgeDocument
{
    /// <summary>Идентификатор документа.</summary>
    public required string Id { get; init; }

    /// <summary>Заголовок (если есть).</summary>
    public string? Title { get; init; }

    /// <summary>Текст документа/чанка — именно его модель использует для ответа.</summary>
    public required string Content { get; init; }

    /// <summary>Источник для цитирования (URL или идентификатор статьи).</summary>
    public string? Source { get; init; }

    /// <summary>Релевантность (чем больше, тем лучше); зависит от бэкенда (BM25, косинус и т.п.).</summary>
    public double Score { get; init; }

    /// <summary>Произвольные метаданные документа.</summary>
    public IReadOnlyDictionary<string, string>? Metadata { get; init; }
}

/// <summary>
/// Источник базы знаний. Реализуйте под свой бэкенд (Manticore, Postgres FTS/pgvector, Azure AI
/// Search и т.п.) — реализация автоматически становится инструментом <c>search_knowledge_base</c>
/// в агентском цикле (см. <see cref="KnowledgeTool"/>).
/// </summary>
public interface IKnowledgeSearch
{
    /// <summary>Ищет наиболее релевантные документы по запросу.</summary>
    Task<IReadOnlyList<KnowledgeDocument>> SearchAsync(KnowledgeQuery query, CancellationToken cancellationToken = default);
}
