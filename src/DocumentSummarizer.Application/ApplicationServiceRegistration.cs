using DocumentSummarizer.Application.Configuration;
using DocumentSummarizer.Application.UseCases;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;

namespace DocumentSummarizer.Application;

/// <summary>
/// Extension method that registers all Application-layer services.
/// Called from the Presentation (API) composition root.
/// </summary>
public static class ApplicationServiceRegistration
{
    public static IServiceCollection AddApplicationServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<SummarizerOptions>(
            configuration.GetSection(SummarizerOptions.SectionName));

        // Register as scoped so ILogger scope is preserved per-request
        services.AddScoped<IDocumentSummarizerService, DocumentSummarizerService>();

        return services;
    }
}
