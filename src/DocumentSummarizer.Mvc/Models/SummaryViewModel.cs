namespace DocumentSummarizer.Mvc.Models;

public class SummaryViewModel
{
    public string? RawText { get; set; }
    public IFormFile? File { get; set; }
    public int MaxSummaryLength { get; set; } = 500;

    // Output
    public string? Summary { get; set; }
    public double? ConfidenceScore { get; set; }
    public bool? IsGracefulFallback { get; set; }
    public string? ErrorMessage { get; set; }
}
