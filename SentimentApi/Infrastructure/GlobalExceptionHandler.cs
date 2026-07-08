using System.Net.Http;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using Npgsql;
using ReviewInsight.Application.Exceptions;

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
            AuthenticationException => (StatusCodes.Status401Unauthorized, "Ошибка авторизации"),
            UnauthorizedAccessException => (StatusCodes.Status401Unauthorized, "Доступ запрещен"),
            ConflictException => (StatusCodes.Status409Conflict, "Конфликт данных"),
            DbUpdateException dbUpdateException when IsUniqueConstraintViolation(dbUpdateException)
                => (StatusCodes.Status409Conflict, "Конфликт данных"),
            KeyNotFoundException => (StatusCodes.Status404NotFound, "Данные не найдены"),

            HttpRequestException => (
                StatusCodes.Status502BadGateway,
                "Ошибка внешнего источника отзывов"
            ),

            TaskCanceledException => (
                StatusCodes.Status504GatewayTimeout,
                "Внешний источник отзывов не ответил вовремя"
            ),

            FileNotFoundException when string.Equals(fileName, "model.zip", StringComparison.OrdinalIgnoreCase)
                => (StatusCodes.Status500InternalServerError, "Файл модели не найден"),

            FileNotFoundException when string.Equals(fileName, "sample-url-map.json", StringComparison.OrdinalIgnoreCase)
                => (StatusCodes.Status500InternalServerError, "Файл данных отзывов не найден"),

            FileNotFoundException when string.Equals(fileName, "aspect-dictionary.json", StringComparison.OrdinalIgnoreCase)
                => (StatusCodes.Status500InternalServerError, "Файл словаря аспектов не найден"),

            FileNotFoundException when string.Equals(fileName, "model.onnx", StringComparison.OrdinalIgnoreCase)
                => (StatusCodes.Status500InternalServerError, "Файл ONNX модели не найден"),

            FileNotFoundException when string.Equals(fileName, "model-info.json", StringComparison.OrdinalIgnoreCase)
                => (StatusCodes.Status500InternalServerError, "Файл metadata модели не найден"),

            FileNotFoundException => (StatusCodes.Status500InternalServerError, "Файл данных не найден"),

            InvalidOperationException => (StatusCodes.Status500InternalServerError, "Ошибка обработки данных"),
            NotSupportedException => (StatusCodes.Status500InternalServerError, "Функциональность пока не реализована"),
            DbUpdateException => (StatusCodes.Status500InternalServerError, "Ошибка сохранения данных"),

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

    private static bool IsUniqueConstraintViolation(DbUpdateException exception)
    {
        if (exception.InnerException is PostgresException postgresException)
            return postgresException.SqlState == PostgresErrorCodes.UniqueViolation;

        return exception.InnerException?.Message.Contains("unique", StringComparison.OrdinalIgnoreCase) == true;
    }
}
