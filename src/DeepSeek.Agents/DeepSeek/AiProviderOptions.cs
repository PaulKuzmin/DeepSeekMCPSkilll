namespace DeepSeek.Agents;

/// <summary>
/// Базовые параметры подключения к OpenAI-совместимому API (DeepSeek, YandexGPT и др.).
/// </summary>
public abstract class AiProviderOptions
{
    /// <summary>API-ключ. Если null — берётся из переменных окружения провайдера.</summary>
    public string? ApiKey { get; set; }

    /// <summary>Базовый URL API. К адресу чата автоматически добавляется <c>/v1</c>.</summary>
    public string BaseUrl { get; set; } = "https://api.deepseek.com";

    /// <summary>
    /// Число автоматических повторов при временных сбоях. 0 отключает.
    /// Игнорируется, если передан «устойчивый» <see cref="HttpClient"/>.
    /// </summary>
    public int MaxRetries { get; set; } = 3;

    /// <summary>Таймаут одной попытки. Null — значение SDK по умолчанию.</summary>
    public TimeSpan? NetworkTimeout { get; set; }

    /// <summary>Имена переменных окружения для поиска API-ключа.</summary>
    protected abstract string[] ApiKeyEnvNames { get; }

    /// <summary>Схема авторизации HTTP: <c>Bearer</c> (DeepSeek) или <c>Api-Key</c> (YandexGPT).</summary>
    internal abstract string AuthScheme { get; }

    /// <summary>Дополнительные заголовки, обязательные для каждого запроса (например, <c>x-folder-id</c> у YandexGPT).</summary>
    internal virtual IReadOnlyDictionary<string, string>? RequestHeaders => null;

    /// <summary>Базовый URL без завершающего слэша.</summary>
    internal string NormalizedBaseUrl => BaseUrl.TrimEnd('/');

    /// <summary>Адрес чата (<c>{BaseUrl}/v1</c>).</summary>
    internal Uri ChatEndpoint => new($"{NormalizedBaseUrl}/v1");

    /// <summary>Адрес получения списка моделей (<c>{BaseUrl}/models</c>).</summary>
    internal virtual Uri? ModelsEndpoint => new($"{NormalizedBaseUrl}/models");

    /// <summary>Читает API-ключ из переменных окружения провайдера.</summary>
    public string? ResolveApiKeyFromEnvironment()
    {
        foreach (var name in ApiKeyEnvNames)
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
            $"API-ключ не задан. Укажите {GetType().Name}.ApiKey или задайте одну из " +
            $"переменных окружения: {string.Join(", ", ApiKeyEnvNames)}.");

    /// <summary>
    /// Возвращает список моделей по умолчанию для провайдеров, у которых нет эндпоинта <c>/models</c>.
    /// Переопределите в наследнике.
    /// </summary>
    public virtual IReadOnlyList<AiProviderModel> GetDefaultModels() => [];
}

