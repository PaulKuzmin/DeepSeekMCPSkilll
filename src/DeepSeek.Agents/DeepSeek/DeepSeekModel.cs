using System.Text.Json.Serialization;

namespace DeepSeek.Agents;

/// <summary>Модель, возвращаемая эндпоинтом DeepSeek <c>/models</c>.</summary>
public sealed class DeepSeekModel
{
    /// <summary>Идентификатор модели, например <c>deepseek-chat</c> или <c>deepseek-reasoner</c>.</summary>
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    /// <summary>Владелец модели (поле <c>owned_by</c> из ответа API).</summary>
    [JsonPropertyName("owned_by")]
    public string? OwnedBy { get; set; }

    /// <summary>Возвращает идентификатор модели — удобно для привязки к выпадающему списку.</summary>
    public override string ToString() => Id;
}

/// <summary>Контейнер для разбора ответа <c>/models</c> (<c>{ "data": [ ... ] }</c>).</summary>
internal sealed class ModelListResponse
{
    [JsonPropertyName("data")]
    public List<DeepSeekModel> Data { get; set; } = [];
}
