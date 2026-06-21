namespace DeepSeek.Agents;

/// <summary>
/// Параметры подключения к API DeepSeek (совместимому с OpenAI).
/// </summary>
public sealed class DeepSeekOptions
{
    /// <summary>Базовый URL DeepSeek по умолчанию.</summary>
    public const string DefaultBaseUrl = "https://api.deepseek.com";

    /// <summary>Переменные окружения, проверяемые по порядку как запасной источник <see cref="ApiKey"/>.</summary>
    public static readonly string[] ApiKeyEnvironmentVariables = ["DEEPSEEK_API_KEY", "DEEPSEEK_KEY"];

    /// <summary>Имя основной переменной окружения (для удобства и обратной совместимости).</summary>
    public const string ApiKeyEnvironmentVariable = "DEEPSEEK_API_KEY";

    /// <summary>API-ключ. Если null — берётся из переменных окружения <c>DEEPSEEK_API_KEY</c> / <c>DEEPSEEK_KEY</c>.</summary>
    public string? ApiKey { get; set; }

    /// <summary>Базовый URL API DeepSeek. К адресу чата автоматически добавляется <c>/v1</c>.</summary>
    public string BaseUrl { get; set; } = DefaultBaseUrl;

    /// <summary>
    /// Число автоматических повторов при временных сбоях (сетевые ошибки, 408/429/5xx) для вызовов
    /// чата и списка моделей, с экспоненциальной задержкой. 0 отключает повторы. Игнорируется, если
    /// передан «устойчивый» <see cref="HttpClient"/> (тогда повторами заведует его конвейер).
    /// </summary>
    public int MaxRetries { get; set; } = 3;

    /// <summary>Таймаут одной попытки. Null использует значение SDK по умолчанию (100 с).</summary>
    public TimeSpan? NetworkTimeout { get; set; }

    /// <summary>Читает API-ключ из известных переменных окружения; null, если ни одна не задана.</summary>
    public static string? ResolveApiKeyFromEnvironment()
    {
        foreach (var name in ApiKeyEnvironmentVariables)
        {
            var value = Environment.GetEnvironmentVariable(name);
            if (!string.IsNullOrWhiteSpace(value))
                return value;
        }
        return null;
    }

    /// <summary>Определяет API-ключ из <see cref="ApiKey"/> либо из переменных окружения.</summary>
    public string ResolveApiKey() =>
        ApiKey
        ?? ResolveApiKeyFromEnvironment()
        ?? throw new InvalidOperationException(
            "API-ключ DeepSeek не задан. Укажите DeepSeekOptions.ApiKey или задайте одну из " +
            $"переменных окружения: {string.Join(", ", ApiKeyEnvironmentVariables)}.");

    /// <summary>Базовый URL без завершающего слэша.</summary>
    internal string NormalizedBaseUrl => BaseUrl.TrimEnd('/');

    /// <summary>Адрес чата, совместимого с OpenAI (<c>{BaseUrl}/v1</c>).</summary>
    internal Uri ChatEndpoint => new($"{NormalizedBaseUrl}/v1");

    /// <summary>Адрес получения списка моделей (<c>{BaseUrl}/models</c>).</summary>
    internal Uri ModelsEndpoint => new($"{NormalizedBaseUrl}/models");
}
