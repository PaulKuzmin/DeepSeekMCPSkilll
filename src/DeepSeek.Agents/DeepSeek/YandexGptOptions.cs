namespace DeepSeek.Agents;

/// <summary>
/// Параметры подключения к Yandex AI Studio (OpenAI-совместимый API Yandex Cloud Foundation Models).
/// Авторизация — <c>Api-Key</c>, каталог передаётся заголовком <c>x-folder-id</c>, модель задаётся
/// как <c>gpt://&lt;folder&gt;/&lt;model&gt;/latest</c>.
/// </summary>
public sealed class YandexGptOptions : AiProviderOptions
{
    /// <summary>Базовый URL Yandex AI Studio (OpenAI-совместимый эндпоинт).</summary>
    public const string DefaultBaseUrl = "https://llm.api.cloud.yandex.net";

    /// <summary>Переменные окружения для API-ключа.</summary>
    public static readonly string[] ApiKeyEnvironmentVariables = ["YANDEX_API_KEY", "YANDEXGPT_API_KEY"];

    /// <summary>Имя основной переменной окружения.</summary>
    public const string ApiKeyEnvironmentVariable = "YANDEX_API_KEY";

    /// <summary>Переменная окружения для идентификатора каталога.</summary>
    public const string FolderIdEnvironmentVariable = "YANDEX_FOLDER_ID";

    /// <summary>Идентификатор каталога Yandex Cloud (обязателен: попадает в URI модели и заголовок <c>x-folder-id</c>).</summary>
    public string? FolderId { get; set; }

    /// <inheritdoc/>
    protected override string[] ApiKeyEnvNames => ApiKeyEnvironmentVariables;

    /// <inheritdoc/>
    internal override string AuthScheme => "Api-Key";

    /// <inheritdoc/>
    internal override IReadOnlyDictionary<string, string>? RequestHeaders =>
        ResolveFolderId() is { Length: > 0 } fid ? new Dictionary<string, string> { ["x-folder-id"] = fid } : null;

    /// <summary>У AI Studio нет стабильного <c>/models</c> — список берётся из <see cref="GetDefaultModels"/>.</summary>
    internal override Uri? ModelsEndpoint => null;

    /// <summary>Возвращает основные модели YandexGPT для текущего каталога (нужен <see cref="FolderId"/>).</summary>
    public override IReadOnlyList<AiProviderModel> GetDefaultModels()
    {
        var fid = ResolveFolderId();
        if (string.IsNullOrWhiteSpace(fid))
            return [];

        return
        [
            new AiProviderModel { Id = $"gpt://{fid}/yandexgpt/latest", OwnedBy = "yandex" },
            new AiProviderModel { Id = $"gpt://{fid}/yandexgpt-lite/latest", OwnedBy = "yandex" },
        ];
    }

    /// <summary>Определяет идентификатор каталога из <see cref="FolderId"/> или переменной окружения.</summary>
    public string? ResolveFolderId() =>
        FolderId ?? Environment.GetEnvironmentVariable(FolderIdEnvironmentVariable);

    /// <summary>Читает API-ключ из переменных окружения YandexGPT (статическая версия для удобства).</summary>
    public static new string? ResolveApiKeyFromEnvironment()
    {
        foreach (var name in ApiKeyEnvironmentVariables)
        {
            var value = Environment.GetEnvironmentVariable(name);
            if (!string.IsNullOrWhiteSpace(value))
                return value;
        }
        return null;
    }

    /// <summary>Создаёт параметры YandexGPT с базовым URL по умолчанию.</summary>
    public YandexGptOptions()
    {
        BaseUrl = DefaultBaseUrl;
    }
}
