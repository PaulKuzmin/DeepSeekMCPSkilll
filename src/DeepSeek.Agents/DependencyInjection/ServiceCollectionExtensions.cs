using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace DeepSeek.Agents;

/// <summary>Регистрация агентов в DI.</summary>
public static class DeepSeekAgentsServiceCollectionExtensions
{
    private const string HttpClientName = "AiAgent";

    /// <summary>Регистрирует агентов через делегат настройки.</summary>
    public static IServiceCollection AddDeepSeekAgents(
        this IServiceCollection services, Action<DeepSeekAgentsOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var options = new DeepSeekAgentsOptions();
        configure(options);
        return AddCore(services, options);
    }

    /// <summary>Регистрирует агентов, привязывая секцию <see cref="IConfiguration"/>.</summary>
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

        var providerOptions = options.BuildProviderOptions();
        services.TryAddSingleton(providerOptions);

        if (options.UseStandardResilience)
        {
            // Polly (повторы + предохранитель + таймауты) + авторизация провайдера (Bearer/Api-Key + x-folder-id).
            services.AddHttpClient(HttpClientName)
                .AddHttpMessageHandler(() => new ProviderAuthHandler(
                    providerOptions.AuthScheme, providerOptions.ResolveApiKey(), providerOptions.RequestHeaders))
                .AddStandardResilienceHandler();

            services.TryAddSingleton(sp =>
            {
                var http = sp.GetRequiredService<IHttpClientFactory>().CreateClient(HttpClientName);
                return new AiClientFactory(
                    sp.GetRequiredService<AiProviderOptions>(), http, externalHttpClient: true,
                    loggerFactory: sp.GetService<ILoggerFactory>());
            });
        }
        else
        {
            services.TryAddSingleton(sp =>
                new AiClientFactory(sp.GetRequiredService<AiProviderOptions>(),
                    loggerFactory: sp.GetService<ILoggerFactory>()));
        }

        // Обратная совместимость.
        services.TryAddSingleton<DeepSeekClientFactory>(sp =>
        {
            var opts = sp.GetRequiredService<AiProviderOptions>() is DeepSeekOptions ds
                ? ds : new DeepSeekOptions();
            return new DeepSeekClientFactory(opts, loggerFactory: sp.GetService<ILoggerFactory>());
        });

        // Навыки загружаются один раз при регистрации.
        services.TryAddSingleton(_ => new SkillRegistry(SkillLoader.LoadFrom(options.SkillDirectories)));

        services.TryAddSingleton<IDeepSeekAgentFactory>(sp => new DeepSeekAgentFactory(
            sp.GetRequiredService<DeepSeekAgentsOptions>(),
            sp.GetRequiredService<AiClientFactory>(),
            sp.GetRequiredService<SkillRegistry>(),
            sp.GetService<ILoggerFactory>(),
            sp.GetService<IKnowledgeSearch>(),
            sp.GetService<KnowledgeToolOptions>()));

        // Готовый function-invoking клиент чата для модели по умолчанию.
        var defaultModel = options.GetDefaultModel();
        services.TryAddSingleton<IChatClient>(sp =>
            new ChatClientBuilder(sp.GetRequiredService<AiClientFactory>().CreateChatClient(defaultModel))
                .UseFunctionInvocation()
                .Build());

        return services;
    }
}
