using DocumentSummarizer.Api.Models;
using DocumentSummarizer.Application.DTOs;
using DocumentSummarizer.Application.UseCases;
using DocumentSummarizer.Domain.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace DocumentSummarizer.Api.Controllers;

/// <summary>
/// Exposes document summarization over HTTP.
/// Responsible solely for HTTP concerns: model binding, validation, mapping,
/// and translating application exceptions to appropriate status codes.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public sealed class SummarizerController : ControllerBase
{
    private readonly IDocumentSummarizerService _service;
    private readonly ILogger<SummarizerController> _logger;

    public SummarizerController(
        IDocumentSummarizerService service,
        ILogger<SummarizerController> logger)
    {
        _service = service;
        _logger = logger;
    }

    /// <summary>
    /// Summarizes the provided text or file content using the configured LLM provider.
    /// </summary>
    /// <param name="request">Summarization request containing text or file content.</param>
    /// <param name="cancellationToken">Injected by ASP.NET Core from the HTTP request.</param>
    /// <returns>200 OK with summary, or 400/500 on validation/unexpected error.</returns>
    /// <response code="200">Summary generated (or graceful fallback returned).</response>
    /// <response code="400">Request validation failed.</response>
    /// <response code="500">Unhandled server error.</response>
    [HttpPost("summarize")]
    [ProducesResponseType(typeof(SummarizeResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> Summarize(
        [FromBody] SummarizeRequest request,
        CancellationToken cancellationToken)
    {
        // Guard: at least one input source must be present
        if (string.IsNullOrWhiteSpace(request.RawText) &&
            string.IsNullOrWhiteSpace(request.FileContent))
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Validation Error",
                Detail = "Either 'rawText' or 'fileContent' must be provided.",
                Status = StatusCodes.Status400BadRequest
            });
        }

        using var logScope = _logger.BeginScope(
            "Request={RequestId}", HttpContext.TraceIdentifier);

        try
        {
            var appRequest = new SummarizeDocumentRequest
            {
                RawText = request.RawText,
                FileContent = request.FileContent,
                MaxSummaryLength = request.MaxSummaryLength
            };

            var result = await _service.SummarizeAsync(appRequest, cancellationToken);

            var response = new SummarizeResponse(
                result.DocumentId,
                result.SummaryId,
                result.Summary,
                result.IsGracefulFallback,
                result.GeneratedAtUtc);

            return Ok(response);
        }
        catch (DomainException ex)
        {
            _logger.LogWarning(ex, "Domain validation failure in controller.");
            return BadRequest(new ProblemDetails
            {
                Title = "Input Validation Error",
                Detail = ex.Message,
                Status = StatusCodes.Status400BadRequest
            });
        }
        catch (OperationCanceledException)
        {
            // Client disconnected – log at Debug to avoid noise
            _logger.LogDebug("Request cancelled by client {TraceId}.", HttpContext.TraceIdentifier);
            return StatusCode(StatusCodes.Status499ClientClosedRequest);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception in SummarizerController.");
            return StatusCode(StatusCodes.Status500InternalServerError,
                new ProblemDetails
                {
                    Title = "Internal Server Error",
                    Detail = "An unexpected error occurred. Please try again later.",
                    Status = StatusCodes.Status500InternalServerError
                });
        }
    }

    /// <summary>
    /// Accepts a plain-text file upload and summarizes its content.
    /// </summary>
    [HttpPost("summarize/file")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(SummarizeResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SummarizeFile(
        IFormFile file,
        [FromQuery] int? maxSummaryLength,
        CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new ProblemDetails
            {
                Title = "Validation Error",
                Detail = "A non-empty file must be uploaded.",
                Status = StatusCodes.Status400BadRequest
            });

        // Limit raw upload to 10 MB before reading (prevent memory exhaustion)
        const long maxFileBytes = 10 * 1024 * 1024;
        if (file.Length > maxFileBytes)
            return BadRequest(new ProblemDetails
            {
                Title = "File Too Large",
                Detail = $"Maximum file size is {maxFileBytes / 1024 / 1024} MB.",
                Status = StatusCodes.Status400BadRequest
            });

        string fileContent;
        using (var reader = new StreamReader(file.OpenReadStream(), leaveOpen: false))
        {
            fileContent = await reader.ReadToEndAsync(cancellationToken);
        }

        var appRequest = new SummarizeDocumentRequest
        {
            FileContent = fileContent,
            MaxSummaryLength = maxSummaryLength
        };

        try
        {
            var result = await _service.SummarizeAsync(appRequest, cancellationToken);
            return Ok(new SummarizeResponse(
                result.DocumentId,
                result.SummaryId,
                result.Summary,
                result.IsGracefulFallback,
                result.GeneratedAtUtc));
        }
        catch (DomainException ex)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Input Validation Error",
                Detail = ex.Message,
                Status = StatusCodes.Status400BadRequest
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception while summarizing uploaded file.");
            return StatusCode(StatusCodes.Status500InternalServerError,
                new ProblemDetails
                {
                    Title = "Internal Server Error",
                    Detail = "An unexpected error occurred. Please try again later.",
                    Status = StatusCodes.Status500InternalServerError
                });
        }
    }
}
