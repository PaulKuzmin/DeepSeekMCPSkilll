namespace DeepSeek.Agents;

/// <summary>Настройки инструмента поиска по базе знаний (<see cref="KnowledgeTool"/>).</summary>
public sealed class KnowledgeToolOptions
{
    /// <summary>Имя инструмента, видимое модели.</summary>
    public string ToolName { get; set; } = "search_knowledge_base";

    /// <summary>Описание инструмента для модели (на английском — так надёжнее срабатывает tool-calling).</summary>
    public string ToolDescription { get; set; } =
        "Search the internal knowledge base for facts, policies, product/tariff conditions and articles. " +
        "Call this BEFORE answering questions about products, tariff levels, conditions or procedures. " +
        "Pass a focused query; returns the most relevant documents to ground your answer.";

    /// <summary>Сколько документов возвращать по умолчанию, если модель не указала.</summary>
    public int DefaultTopK { get; set; } = 5;

    /// <summary>Максимум символов содержимого на документ в выдаче (0 — без ограничения).</summary>
    public int MaxDocumentChars { get; set; } = 2000;

    /// <summary>
    /// Необязательная подсказка, добавляемая в системный промпт при подключении базы знаний.
    /// Null — не добавлять.
    /// </summary>
    public string? SystemPromptHint { get; set; } =
        "Если вопрос касается продуктов, тарифов/уровней, условий или процедур — сначала вызови инструмент " +
        "поиска по базе знаний и формируй ответ строго на основе найденного, указывая источник.";
}
