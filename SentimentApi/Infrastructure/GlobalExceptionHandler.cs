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
        var fileName = exception is FileNotFoundException fileException
            ? Path.GetFileName(fileException.FileName)
            : null;

        var (statusCode, title) = exception switch
        {
            ArgumentException => (StatusCodes.Status400BadRequest, "Некорректный запрос"),
            KeyNotFoundException => (StatusCodes.Status404NotFound, "Данные не найдены"),

            FileNotFoundException when string.Equals(fileName, "model.zip", StringComparison.OrdinalIgnoreCase)
                => (StatusCodes.Status500InternalServerError, "Файл модели не найден"),

            FileNotFoundException when string.Equals(fileName, "sample-url-map.json", StringComparison.OrdinalIgnoreCase)
                => (StatusCodes.Status500InternalServerError, "Файл данных отзывов не найден"),

            FileNotFoundException
                => (StatusCodes.Status500InternalServerError, "Файл данных не найден"),

            InvalidOperationException => (StatusCodes.Status500InternalServerError, "Ошибка обработки данных"),
            _ => (StatusCodes.Status500InternalServerError, "Внутренняя ошибка сервера")
        };

        var problem = new ProblemDetails
        {
            Title = title,
            Detail = exception.Message,
            Status = statusCode
        };

        httpContext.Response.StatusCode = statusCode;

        await httpContext.Response.WriteAsJsonAsync(problem, cancellationToken);
        return true;
    }
}