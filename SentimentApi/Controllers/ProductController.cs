using Microsoft.AspNetCore.Mvc;
using SentimentApi.Mappers;
using SentimentApi.Models.DTO;
using ReviewInsight.Application.Services.Interfaces;

using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;

namespace SentimentApi.Controllers;

[ApiController]
[Route("api/product")]
public class ProductController : ControllerBase
{
    private readonly IProductAnalysisService _service;

    public ProductController(IProductAnalysisService service)
    {
        _service = service;
    }

    [HttpPost("analyze-by-url")]
    [Authorize]
    [ProducesResponseType(typeof(ProductAnalysisResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status504GatewayTimeout)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<ProductAnalysisResult>> Analyze(
        [FromBody] AnalyzeProductByUrlRequest request)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.Url))
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Некорректный запрос",
                Detail = "Поле Url обязательно.",
                Status = StatusCodes.Status400BadRequest
            });
        }

        if (!Uri.TryCreate(request.Url, UriKind.Absolute, out _))
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Некорректный запрос",
                Detail = "Поле Url должно содержать корректную абсолютную ссылку.",
                Status = StatusCodes.Status400BadRequest
            });
        }

        var domainRequest = ProductAnalysisMapper.ToDomain(request);
        domainRequest.UserId = GetRequiredUserId();
        var domainResult = await _service.AnalyzeByUrlAsync(domainRequest);
        var response = ProductAnalysisMapper.ToDto(domainResult);

        return Ok(response);
    }

    [HttpGet("history")]
    [Authorize]
    [ProducesResponseType(typeof(ProductAnalysisHistoryPageDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ProductAnalysisHistoryPageDto>> GetHistory(
        [FromQuery] ProductAnalysisHistoryQueryRequest request)
    {
        var userId = GetRequiredUserId();
        var history = await _service.GetHistoryAsync(
            userId,
            request.ProductName,
            request.SortBy,
            request.Descending,
            request.Skip,
            request.Take);

        return Ok(ProductAnalysisHistoryPageMapper.ToDto(history));
    }

    [HttpGet("history/{historyEntryId:guid}")]
    [Authorize]
    [ProducesResponseType(typeof(ProductAnalysisResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductAnalysisResult>> GetHistoryReport(Guid historyEntryId)
    {
        var userId = GetRequiredUserId();
        var report = await _service.GetHistoryReportAsync(userId, historyEntryId);

        return Ok(ProductAnalysisMapper.ToDto(report));
    }

    [HttpDelete("history/{historyEntryId:guid}")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteHistoryEntry(Guid historyEntryId)
    {
        var userId = GetRequiredUserId();
        await _service.DeleteHistoryEntryAsync(userId, historyEntryId);
        return NoContent();
    }

    [HttpDelete("history")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ClearHistory([FromQuery] ProductAnalysisHistoryQueryRequest request)
    {
        var userId = GetRequiredUserId();
        await _service.ClearHistoryAsync(userId, request.ProductName);
        return NoContent();
    }

    [HttpPost("history/{historyEntryId:guid}/reanalyze")]
    [Authorize]
    [ProducesResponseType(typeof(ProductAnalysisResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status504GatewayTimeout)]
    public async Task<ActionResult<ProductAnalysisResult>> ReanalyzeHistoryEntry(Guid historyEntryId)
    {
        var userId = GetRequiredUserId();
        var report = await _service.ReanalyzeFromHistoryAsync(userId, historyEntryId);

        return Ok(ProductAnalysisMapper.ToDto(report));
    }

    private Guid GetRequiredUserId()
    {
        var rawUserId = User.FindFirstValue(ClaimTypes.NameIdentifier)
                        ?? User.FindFirstValue(ClaimTypes.Name)
                        ?? User.FindFirstValue("sub");

        if (!Guid.TryParse(rawUserId, out var userId))
            throw new UnauthorizedAccessException("Токен не содержит корректный идентификатор пользователя.");

        return userId;
    }
}
