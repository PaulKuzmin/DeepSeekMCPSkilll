namespace DeepSeek.Agents;

/// <summary>
/// Параметры подключения к API DeepSeek (совместимому с OpenAI).
/// </summary>
public sealed class DeepSeekOptions : AiProviderOptions
{
    /// <summary>Базовый URL DeepSeek по умолчанию.</summary>
    public const string DefaultBaseUrl = "https://api.deepseek.com";

    /// <summary>Переменные окружения, проверяемые по порядку как запасной источник <see cref="AiProviderOptions.ApiKey"/>.</summary>
    public static readonly string[] ApiKeyEnvironmentVariables = ["DEEPSEEK_API_KEY", "DEEPSEEK_KEY"];

    /// <summary>Имя основной переменной окружения.</summary>
    public const string ApiKeyEnvironmentVariable = "DEEPSEEK_API_KEY";

    /// <inheritdoc/>
    protected override string[] ApiKeyEnvNames => ApiKeyEnvironmentVariables;

    /// <inheritdoc/>
    internal override string AuthScheme => "Bearer";

    /// <summary>Читает API-ключ из переменных окружения DeepSeek (статическая версия для обратной совместимости).</summary>
    public static new string? ResolveApiKeyFromEnvironment()
    {
        var opts = new DeepSeekOptions();
        foreach (var name in ApiKeyEnvironmentVariables)
        {
            var value = Environment.GetEnvironmentVariable(name);
            if (!string.IsNullOrWhiteSpace(value))
                return value;
        }
        return null;
    }

    /// <summary>Создаёт параметры DeepSeek с базовым URL по умолчанию.</summary>
    public DeepSeekOptions()
    {
        BaseUrl = DefaultBaseUrl;
    }
}
