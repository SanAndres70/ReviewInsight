using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace SentimentApi.Infrastructure;

public sealed class GlobalExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (statusCode, title) = exception switch
        {
            ArgumentException => (StatusCodes.Status400BadRequest, "Некорректный запрос"),
            KeyNotFoundException => (StatusCodes.Status404NotFound, "Данные не найдены"),
            FileNotFoundException => (StatusCodes.Status500InternalServerError, "Файл данных не найден"),
            InvalidOperationException => (StatusCodes.Status500InternalServerError, "Ошибка обработки данных"),
            _ => (StatusCodes.Status500InternalServerError, "Внутренняя ошибка сервера")
        };

        httpContext.Response.StatusCode = statusCode;

        var problem = new ProblemDetails
        {
            Title = title,
            Detail = exception.Message,
            Status = statusCode
        };

        await httpContext.Response.WriteAsJsonAsync(problem, cancellationToken);
        return true;
    }
}