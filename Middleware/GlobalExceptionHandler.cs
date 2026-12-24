using BankLite.Api.Services;
using Microsoft.AspNetCore.Diagnostics;

namespace BankLite.Api.Middleware;

/// <summary>Beklenen hataları kısa mesajla, beklenmeyenleri yalnızca izleme numarasıyla döndürür.</summary>
public class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) => _logger = logger;

    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        var (status, message, code) = exception switch
        {
            BusinessException e => (StatusCodes.Status400BadRequest, e.Message, e.Code),
            NotFoundException e => (StatusCodes.Status404NotFound, e.Message, (string?)null),
            BadHttpRequestException e => (e.StatusCode, "Geçersiz istek.", null),
            _ => (StatusCodes.Status500InternalServerError, "Beklenmeyen bir hata oluştu.", null)
        };

        if (status >= 500)
            _logger.LogError(exception, "İşlenmeyen hata {Method} {Path} {TraceId}", context.Request.Method, context.Request.Path, context.TraceIdentifier);

        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(new { error = message, code, traceId = context.TraceIdentifier }, cancellationToken);
        return true;
    }
}
