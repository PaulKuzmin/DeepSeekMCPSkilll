using System.Net;
using System.Net.Http.Headers;
using Microsoft.Extensions.DependencyInjection;

namespace DeepSeek.Agents.Tests;

public class ProviderTests
{
    [Fact]
    public void DeepSeek_options_use_bearer_and_correct_endpoint()
    {
        var o = new DeepSeekOptions();
        Assert.Equal("Bearer", o.AuthScheme);
        Assert.Equal(new Uri("https://api.deepseek.com/v1"), o.ChatEndpoint);
        Assert.Equal(new Uri("https://api.deepseek.com/models"), o.ModelsEndpoint);
        Assert.Null(o.RequestHeaders);
    }

    [Fact]
    public void Yandex_options_use_apikey_folder_header_and_correct_endpoint()
    {
        var o = new YandexGptOptions { ApiKey = "k", FolderId = "folder1" };

        Assert.Equal("Api-Key", o.AuthScheme);
        Assert.Equal(new Uri("https://llm.api.cloud.yandex.net/v1"), o.ChatEndpoint);
        Assert.Null(o.ModelsEndpoint);                                   // у AI Studio нет /models
        Assert.Equal("folder1", o.RequestHeaders!["x-folder-id"]);
    }

    [Fact]
    public void Yandex_default_models_use_gpt_uri_with_latest()
    {
        var models = new YandexGptOptions { FolderId = "folder1" }.GetDefaultModels();
        Assert.Contains(models, m => m.Id == "gpt://folder1/yandexgpt/latest");
        Assert.Contains(models, m => m.Id == "gpt://folder1/yandexgpt-lite/latest");
    }

    [Fact]
    public async Task AiClientFactory_lists_default_yandex_models_without_http()
    {
        var factory = new AiClientFactory(new YandexGptOptions { ApiKey = "k", FolderId = "folder1" });
        var models = await factory.ListModelsAsync();
        Assert.Contains(models, m => m.Id == "gpt://folder1/yandexgpt/latest");
    }

    [Fact]
    public async Task AuthHandler_forces_scheme_and_extra_headers_over_existing()
    {
        HttpRequestMessage? captured = null;
        var handler = new ProviderAuthHandler(
            "Api-Key", "yc-secret",
            new Dictionary<string, string> { ["x-folder-id"] = "folder1" })
        {
            InnerHandler = new StubHttpMessageHandler(req =>
            {
                captured = req;
                return new HttpResponseMessage(HttpStatusCode.OK);
            }),
        };
        using var client = new HttpClient(handler);

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://example/v1/chat/completions");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "wrong-key"); // как ставит OpenAI SDK
        await client.SendAsync(request);

        Assert.Equal("Api-Key", captured!.Headers.Authorization!.Scheme);
        Assert.Equal("yc-secret", captured.Headers.Authorization.Parameter);
        Assert.Equal("folder1", captured.Headers.GetValues("x-folder-id").Single());
    }

    [Fact]
    public void DI_registers_selected_provider_options()
    {
        var services = new ServiceCollection();
        services.AddDeepSeekAgents(o =>
        {
            o.Provider = AiProviderKind.YandexGpt;
            o.ApiKey = "k";
            o.FolderId = "folder1";
        });

        using var provider = services.BuildServiceProvider();

        Assert.IsType<YandexGptOptions>(provider.GetRequiredService<AiProviderOptions>());
        Assert.NotNull(provider.GetService<IDeepSeekAgentFactory>());
        Assert.NotNull(provider.GetService<AiClientFactory>());
    }
}
