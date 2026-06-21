using System.Net;

namespace DeepSeek.Agents.Tests;

public class DeepSeekClientFactoryTests
{
    [Fact]
    public async Task ListModelsAsync_sends_bearer_token_and_parses_models()
    {
        const string json = """
        {
          "object": "list",
          "data": [
            { "id": "deepseek-chat", "object": "model", "owned_by": "deepseek" },
            { "id": "deepseek-reasoner", "object": "model", "owned_by": "deepseek" }
          ]
        }
        """;

        HttpRequestMessage? captured = null;
        var handler = new StubHttpMessageHandler(request =>
        {
            captured = request;
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json) };
        });

        var factory = new DeepSeekClientFactory(
            new DeepSeekOptions { ApiKey = "test-key" },
            new HttpClient(handler));

        var models = await factory.ListModelsAsync();

        Assert.NotNull(captured);
        Assert.Equal("Bearer", captured!.Headers.Authorization!.Scheme);
        Assert.Equal("test-key", captured.Headers.Authorization.Parameter);
        Assert.EndsWith("/models", captured.RequestUri!.AbsoluteUri);

        Assert.Equal(2, models.Count);
        Assert.Contains(models, m => m.Id == "deepseek-chat");
        Assert.Contains(models, m => m.Id == "deepseek-reasoner" && m.OwnedBy == "deepseek");
    }

    [Fact]
    public async Task ListModelsAsync_retries_transient_failure_then_succeeds()
    {
        var calls = 0;
        var handler = new StubHttpMessageHandler(_ =>
        {
            calls++;
            return calls == 1
                ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
                : new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("""{"data":[{"id":"deepseek-chat"}]}"""),
                };
        });

        var factory = new DeepSeekClientFactory(
            new DeepSeekOptions { ApiKey = "k", MaxRetries = 3 }, new HttpClient(handler));

        var models = await factory.ListModelsAsync();

        Assert.Equal(2, calls);
        Assert.Single(models);
    }

    [Fact]
    public async Task ListModelsAsync_gives_up_after_max_retries()
    {
        var calls = 0;
        var handler = new StubHttpMessageHandler(_ =>
        {
            calls++;
            return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
        });

        var factory = new DeepSeekClientFactory(
            new DeepSeekOptions { ApiKey = "k", MaxRetries = 2 }, new HttpClient(handler));

        await Assert.ThrowsAsync<HttpRequestException>(() => factory.ListModelsAsync());
        Assert.Equal(3, calls); // 1 первая попытка + 2 повтора
    }

    [Fact]
    public async Task ListModelsAsync_does_not_retry_when_httpclient_is_external()
    {
        var calls = 0;
        var handler = new StubHttpMessageHandler(_ =>
        {
            calls++;
            return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
        });

        // externalHttpClient: true => повторами заведует переданный конвейер (например, Polly); фабрика делает одну попытку.
        var factory = new DeepSeekClientFactory(
            new DeepSeekOptions { ApiKey = "k", MaxRetries = 5 }, new HttpClient(handler), externalHttpClient: true);

        await Assert.ThrowsAsync<HttpRequestException>(() => factory.ListModelsAsync());
        Assert.Equal(1, calls);
    }

    [Fact]
    public void ResolveApiKey_throws_when_missing()
    {
        var saved = new Dictionary<string, string?>();
        foreach (var name in DeepSeekOptions.ApiKeyEnvironmentVariables)
        {
            saved[name] = Environment.GetEnvironmentVariable(name);
            Environment.SetEnvironmentVariable(name, null);
        }
        try
        {
            var options = new DeepSeekOptions { ApiKey = null };
            Assert.Throws<InvalidOperationException>(() => options.ResolveApiKey());
        }
        finally
        {
            foreach (var (name, value) in saved)
                Environment.SetEnvironmentVariable(name, value);
        }
    }

    [Fact]
    public void CreateChatClient_requires_model()
    {
        var factory = new DeepSeekClientFactory(new DeepSeekOptions { ApiKey = "k" });
        Assert.ThrowsAny<ArgumentException>(() => factory.CreateChatClient(""));
    }
}
