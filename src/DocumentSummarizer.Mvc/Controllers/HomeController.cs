using System.Text.Json;
using System.Text.Json.Serialization;
using DocumentSummarizer.Mvc.Models;
using Microsoft.AspNetCore.Mvc;

namespace DocumentSummarizer.Mvc.Controllers;

public class HomeController : Controller
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<HomeController> _logger;

    public HomeController(IHttpClientFactory httpClientFactory, ILogger<HomeController> logger)
    {
        _httpClient = httpClientFactory.CreateClient("SummarizerApi");
        _logger = logger;
    }

    [HttpGet]
    public IActionResult Index()
    {
        return View(new SummaryViewModel());
    }

    [HttpPost]
    public async Task<IActionResult> Summarize(SummaryViewModel model, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(model.RawText) && (model.File == null || model.File.Length == 0))
        {
            model.ErrorMessage = "Please provide either text or a file.";
            return View("Index", model);
        }

        try
        {
            HttpResponseMessage response;
            if (model.File != null && model.File.Length > 0)
            {
                using var content = new MultipartFormDataContent();
                var fileContent = new StreamContent(model.File.OpenReadStream());
                content.Add(fileContent, "file", model.File.FileName);
                content.Add(new StringContent(model.MaxSummaryLength.ToString()), "maxSummaryLength");

                response = await _httpClient.PostAsync("/api/summarizer/SummarizeFile", content, cancellationToken);
            }
            else
            {
                var payload = new { rawText = model.RawText, maxSummaryLength = model.MaxSummaryLength };
                response = await _httpClient.PostAsJsonAsync("/api/summarizer/Summarize", payload, cancellationToken);
            }

            if (response.IsSuccessStatusCode)
            {
                var jsonOpts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                var result = await response.Content.ReadFromJsonAsync<ApiResponse>(jsonOpts, cancellationToken);
                
                if (result != null)
                {
                    model.Summary = result.Summary;
                    model.ConfidenceScore = result.ConfidenceScore;
                    model.IsGracefulFallback = result.IsGracefulFallback;
                }
            }
            else
            {
                var errorContent = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogWarning("API returned an error: {StatusCode} - {Body}", response.StatusCode, errorContent);
                model.ErrorMessage = $"Failed to summarize document (Status: {response.StatusCode}). Please try again.";
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Exception calling Summarizer API.");
            model.ErrorMessage = "A network error occurred connecting to the API.";
        }

        return View("Index", model);
    }
}

public class ApiResponse
{
    public string Summary { get; set; } = string.Empty;
    public bool IsGracefulFallback { get; set; }
    public double ConfidenceScore { get; set; }
}
