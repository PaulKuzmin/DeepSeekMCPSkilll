using System.Net.Http.Headers;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace DeepSeek.Agents;

/// <summary>Регистрация агентов DeepSeek в DI.</summary>
public static class DeepSeekAgentsServiceCollectionExtensions
{
    private const string HttpClientName = "DeepSeek";

    /// <summary>Регистрирует агентов DeepSeek через делегат настройки.</summary>
    public static IServiceCollection AddDeepSeekAgents(
        this IServiceCollection services, Action<DeepSeekAgentsOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var options = new DeepSeekAgentsOptions();
        configure(options);
        return AddCore(services, options);
    }

    /// <summary>Регистрирует агентов DeepSeek, привязывая секцию <see cref="IConfiguration"/>.</summary>
    public static IServiceCollection AddDeepSeekAgents(
        this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var options = new DeepSeekAgentsOptions();
        configuration.Bind(options);
        return AddCore(services, options);
    }

    /// <summary>Общая часть регистрации сервисов.</summary>
    private static IServiceCollection AddCore(IServiceCollection services, DeepSeekAgentsOptions options)
    {
        services.TryAddSingleton(options);

        if (options.UseStandardResilience)
        {
            // Стандартный конвейер Polly (повторы + предохранитель + таймауты) для всех HTTP-вызовов DeepSeek.
            services.AddHttpClient(HttpClientName, http =>
            {
                http.BaseAddress = new Uri(options.BaseUrl.TrimEnd('/') + "/");
                var key = options.ApiKey ?? DeepSeekOptions.ResolveApiKeyFromEnvironment();
                if (!string.IsNullOrWhiteSpace(key))
                    http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", key);
            }).AddStandardResilienceHandler();

            services.TryAddSingleton(sp =>
            {
                var http = sp.GetRequiredService<IHttpClientFactory>().CreateClient(HttpClientName);
                // externalHttpClient: true — повторами заведует конвейер Polly, фабрика свои отключает.
                return new DeepSeekClientFactory(
                    BuildClientOptions(options), http, externalHttpClient: true,
                    loggerFactory: sp.GetService<ILoggerFactory>());
            });
        }
        else
        {
            services.TryAddSingleton(sp =>
                new DeepSeekClientFactory(BuildClientOptions(options), loggerFactory: sp.GetService<ILoggerFactory>()));
        }

        // Навыки загружаются один раз при регистрации (singleton-реестр).
        services.TryAddSingleton(_ => new SkillRegistry(SkillLoader.LoadFrom(options.SkillDirectories)));

        services.TryAddSingleton<IDeepSeekAgentFactory>(sp => new DeepSeekAgentFactory(
            sp.GetRequiredService<DeepSeekAgentsOptions>(),
            sp.GetRequiredService<DeepSeekClientFactory>(),
            sp.GetRequiredService<SkillRegistry>(),
            sp.GetService<ILoggerFactory>(),
            sp.GetService<IKnowledgeSearch>(),          // опционально: зарегистрируйте свой адаптер БЗ
            sp.GetService<KnowledgeToolOptions>()));

        // Для удобства: готовый function-invoking клиент чата для модели по умолчанию (простой одношаговый чат).
        services.TryAddSingleton<IChatClient>(sp =>
            new ChatClientBuilder(sp.GetRequiredService<DeepSeekClientFactory>().CreateChatClient(options.DefaultModel))
                .UseFunctionInvocation()
                .Build());

        return services;
    }

    /// <summary>Переносит общие параметры в <see cref="DeepSeekOptions"/> для фабрики клиента.</summary>
    private static DeepSeekOptions BuildClientOptions(DeepSeekAgentsOptions options) => new()
    {
        ApiKey = options.ApiKey,
        BaseUrl = options.BaseUrl,
        MaxRetries = options.MaxRetries,
        NetworkTimeout = options.NetworkTimeout,
    };
}
