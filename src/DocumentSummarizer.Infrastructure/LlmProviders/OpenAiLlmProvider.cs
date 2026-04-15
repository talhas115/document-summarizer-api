using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using DocumentSummarizer.Application.Exceptions;
using DocumentSummarizer.Application.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DocumentSummarizer.Infrastructure.LlmProviders;

/// <summary>
/// Production-ready stub for an OpenAI-compatible LLM REST provider.
/// Not wired by default (ProviderName must be set to "OpenAI" in config).
/// When an API key is available, set "Summarizer:OpenAI:ApiKey" in secrets.
/// </summary>
internal sealed class OpenAiLlmProvider : ILlmProvider
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<OpenAiLlmProvider> _logger;
    private readonly OpenAiOptions _options;

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    public OpenAiLlmProvider(
        HttpClient httpClient,
        ILogger<OpenAiLlmProvider> logger,
        IOptions<OpenAiOptions> options)
    {
        _httpClient = httpClient;
        _logger = logger;
        _options = options.Value;

        _httpClient.BaseAddress = new Uri(_options.BaseUrl);
        _httpClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", _options.ApiKey);
    }

    /// <inheritdoc />
    public async Task<LlmResponse> SummarizeAsync(
        string text,
        int maxSummaryLength,
        CancellationToken cancellationToken = default)
    {
        var requestBody = new
        {
            model = _options.Model,
            messages = new[]
            {
                new
                {
                    role = "system",
                    content = "Summarize concisely."
                },
                new { role = "user", content = text }
            },
            max_tokens = EstimateTokens(maxSummaryLength),
            temperature = 0.3
        };

        HttpResponseMessage response;
        try
        {
            response = await _httpClient.PostAsJsonAsync(
                "/v1/chat/completions", requestBody, JsonOpts, cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "HTTP error communicating with OpenAI.");
            throw new LlmProviderException("OpenAI HTTP request failed.", ex);
        }

        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            _logger.LogError(
                "OpenAI returned {StatusCode}: {Body}", (int)response.StatusCode, body);
            throw new LlmProviderException(
                $"OpenAI returned non-success status {(int)response.StatusCode}.");
        }

        OpenAiCompletionResponse? result;
        try
        {
            result = await response.Content
                .ReadFromJsonAsync<OpenAiCompletionResponse>(JsonOpts, cancellationToken);
        }
        catch (JsonException ex)
        {
            _logger.LogError(ex, "Failed to deserialize OpenAI response.");
            throw new LlmProviderException("OpenAI response could not be parsed.", ex);
        }

        var content = result?.Choices?.FirstOrDefault()?.Message?.Content;
        if (string.IsNullOrWhiteSpace(content))
            throw new LlmProviderException("OpenAI returned an empty content field.");

        var completionTokens = result?.Usage?.CompletionTokens ?? EstimateTokens(content.Length);

        // Simulated confidence based on usage context or API metrics (1.0 for success)
        double confidence = 1.0; 

        return new LlmResponse(content.Trim(), confidence, completionTokens);
    }

    // Rough approximation: 1 token ≈ 4 chars for English text
    private static int EstimateTokens(int charCount) => Math.Max(64, charCount / 4);

    // ── Response DTOs (scoped to this file – no need to expose publicly) ────

    private sealed class OpenAiCompletionResponse
    {
        public List<Choice>? Choices { get; init; }
        public UsageInfo? Usage { get; init; }
    }
    private sealed class Choice
    {
        public Message? Message { get; init; }
    }
    private sealed class Message
    {
        public string? Content { get; init; }
    }
    private sealed class UsageInfo
    {
        public int CompletionTokens { get; init; }
    }
}

/// <summary>Strongly-typed options for the OpenAI provider.</summary>
public sealed class OpenAiOptions
{
    public const string SectionName = "Summarizer:OpenAI";
    public string ApiKey { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = "https://api.openai.com";
    public string Model { get; set; } = "gpt-4o-mini";
}
