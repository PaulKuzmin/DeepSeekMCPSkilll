using System.Net.Http.Headers;

namespace DeepSeek.Agents;

/// <summary>
/// Делегирующий обработчик, который на каждый исходящий запрос выставляет правильную авторизацию
/// (<c>Bearer</c> для DeepSeek, <c>Api-Key</c> для YandexGPT) и обязательные заголовки провайдера
/// (например, <c>x-folder-id</c>). Нужен потому, что OpenAI SDK сам ставит <c>Authorization: Bearer</c>,
/// а этот обработчик перекрывает его уже после — так работает и чат к YandexGPT.
/// </summary>
internal sealed class ProviderAuthHandler : DelegatingHandler
{
    private readonly string _scheme;
    private readonly string _apiKey;
    private readonly IReadOnlyDictionary<string, string>? _extraHeaders;

    public ProviderAuthHandler(string scheme, string apiKey, IReadOnlyDictionary<string, string>? extraHeaders)
    {
        _scheme = scheme;
        _apiKey = apiKey;
        _extraHeaders = extraHeaders;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        // Перекрываем заголовок, который мог поставить OpenAI SDK.
        request.Headers.Authorization = new AuthenticationHeaderValue(_scheme, _apiKey);

        if (_extraHeaders is not null)
        {
            foreach (var (name, value) in _extraHeaders)
            {
                request.Headers.Remove(name);
                request.Headers.TryAddWithoutValidation(name, value);
            }
        }

        return base.SendAsync(request, cancellationToken);
    }
}
