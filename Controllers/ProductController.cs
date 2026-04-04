using Microsoft.AspNetCore.Mvc;
using SentimentApi.Services.Interfaces;
using SentimentApi.Models.DTO;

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
    public async Task<IActionResult> Analyze(
        [FromBody] AnalyzeProductByUrlRequest request)
    {
        var result = await _service.AnalyzeByUrlAsync(request.Url);
        return Ok(result);
    }
}