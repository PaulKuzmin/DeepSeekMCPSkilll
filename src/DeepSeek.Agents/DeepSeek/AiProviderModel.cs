using System.Text.Json.Serialization;

namespace DeepSeek.Agents;

/// <summary>
/// Модель ИИ-провайдера (DeepSeek, YandexGPT и др.).
/// </summary>
public record AiProviderModel
{
    /// <summary>Идентификатор модели (например, <c>deepseek-chat</c> или <c>gpt://folder/yandexgpt/latest</c>).</summary>
    public required string Id { get; init; }

    /// <summary>Владелец модели (поле <c>owned_by</c> из ответа API).</summary>
    [JsonPropertyName("owned_by")]
    public string? OwnedBy { get; init; }
}

/// <summary>DTO для десериализации ответа <c>GET /models</c>.</summary>
internal sealed class ModelListResponse
{
    [JsonPropertyName("data")]
    public List<AiProviderModel> Data { get; init; } = [];
}
