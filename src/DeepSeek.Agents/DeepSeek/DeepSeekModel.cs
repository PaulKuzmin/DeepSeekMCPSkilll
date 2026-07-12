using System.Text.Json.Serialization;

namespace DeepSeek.Agents;

/// <summary>
/// Модель, возвращаемая эндпоинтом DeepSeek <c>/models</c>.
/// Устарело — используйте <see cref="AiProviderModel"/>.
/// </summary>
public sealed class DeepSeekModel
{
    /// <summary>Идентификатор модели.</summary>
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    /// <summary>Владелец модели.</summary>
    [JsonPropertyName("owned_by")]
    public string? OwnedBy { get; set; }

    /// <summary>Возвращает идентификатор модели.</summary>
    public override string ToString() => Id;
}
