using DocumentSummarizer.Application.Configuration;
using DocumentSummarizer.Application.Interfaces;
using DocumentSummarizer.Infrastructure.Caching;
using DocumentSummarizer.Infrastructure.LlmProviders;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace DocumentSummarizer.Infrastructure;

/// <summary>
/// Registers all Infrastructure services.
/// Called from Program.cs (composition root).
/// Provider selection is config-driven ("Summarizer:ProviderName").
/// </summary>
public static class InfrastructureServiceRegistration
{
    public static IServiceCollection AddInfrastructureServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // ── Cache ────────────────────────────────────────────────────────────
        // Singleton – the dictionary must outlive request scope
        services.AddSingleton<ISummaryCache, InMemorySummaryCache>();

        // ── LLM Provider (config-driven) ─────────────────────────────────────
        var providerName = configuration
            .GetSection(SummarizerOptions.SectionName)
            .GetValue<string>("ProviderName") ?? "Mock";

        switch (providerName.ToUpperInvariant())
        {
            case "OPENAI":
                services.Configure<OpenAiOptions>(
                    configuration.GetSection(OpenAiOptions.SectionName));

                // Named HttpClient with resilience policy surface for Polly integration
                services.AddHttpClient<OpenAiLlmProvider>()
                    .ConfigureHttpClient(client =>
                    {
                        client.Timeout = TimeSpan.FromSeconds(
                            configuration
                                .GetSection(SummarizerOptions.SectionName)
                                .GetValue<int>("TimeoutSeconds", 30));
                    });

                services.AddScoped<ILlmProvider, OpenAiLlmProvider>();
                break;

            default: // "Mock" and anything else → safe default
                services.AddScoped<ILlmProvider, MockLlmProvider>();
                break;
        }

        return services;
    }
}
