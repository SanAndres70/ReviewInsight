using Microsoft.AspNetCore.Mvc;
using SentimentApi.Mappers;
using SentimentApi.Models.DTO;
using SentimentApi.Services.Interfaces;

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
    [ProducesResponseType(typeof(ProductAnalysisResult), StatusCodes.Status200OK)]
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
        var domainResult = await _service.AnalyzeByUrlAsync(domainRequest);
        var response = ProductAnalysisMapper.ToDto(domainResult);

        return Ok(response);
    }
}
