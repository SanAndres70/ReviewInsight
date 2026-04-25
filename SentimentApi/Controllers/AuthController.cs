using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReviewInsight.Application.Services.Interfaces;
using SentimentApi.Mappers;
using SentimentApi.Models.DTO.Auth;

namespace SentimentApi.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly IAuthService _authService;

    public AuthController(IAuthService authService)
    {
        _authService = authService;
    }

    [HttpPost("register")]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AuthResponse>> Register([FromBody] RegisterRequest request)
    {
        if (request is null)
            return BadRequest(BuildBadRequest("Тело запроса обязательно."));

        var result = await _authService.RegisterAsync(AuthMapper.ToCommand(request));
        return Ok(AuthMapper.ToDto(result));
    }

    [HttpPost("login")]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthResponse>> Login([FromBody] LoginRequest request)
    {
        if (request is null)
            return BadRequest(BuildBadRequest("Тело запроса обязательно."));

        var result = await _authService.LoginAsync(AuthMapper.ToCommand(request));
        return Ok(AuthMapper.ToDto(result));
    }

    [Authorize]
    [HttpGet("me")]
    [ProducesResponseType(typeof(UserProfileResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserProfileResponse>> Me()
    {
        var rawUserId = User.FindFirstValue(ClaimTypes.NameIdentifier)
                        ?? User.FindFirstValue(ClaimTypes.Name)
                        ?? User.FindFirstValue("sub");

        if (!Guid.TryParse(rawUserId, out var userId))
            throw new UnauthorizedAccessException("Токен не содержит корректный идентификатор пользователя.");

        var user = await _authService.GetRequiredUserByIdAsync(userId);
        return Ok(AuthMapper.ToDto(user));
    }

    private static ProblemDetails BuildBadRequest(string detail)
    {
        return new ProblemDetails
        {
            Title = "Некорректный запрос",
            Detail = detail,
            Status = StatusCodes.Status400BadRequest
        };
    }
}
