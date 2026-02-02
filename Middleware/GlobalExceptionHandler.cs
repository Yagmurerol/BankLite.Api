using BankLite.Api.Dtos;
using Microsoft.AspNetCore.Diagnostics;
using System.Net;
using System.Text.Json;

namespace BankLite.Api.Middleware;

/// <summary>
/// Global exception handler that prevents sensitive information disclosure
/// ✅ SECURITY: All exceptions return generic messages with trace ID only for logging
/// </summary>
public class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        // Log the full exception details securely (server-side only)
        _logger.LogError(exception, 
            "Unhandled exception: {Path} {Method} | TraceId: {TraceId}", 
            httpContext.Request.Path, 
            httpContext.Request.Method,
            httpContext.TraceIdentifier);

        var response = httpContext.Response;
        response.ContentType = "application/json";
        response.StatusCode = (int)HttpStatusCode.InternalServerError;

        // ✅ SECURITY: Generic error message + trace ID (never expose details/stack/table names)
        var errorResponse = new ErrorResponse(
            "An error occurred while processing your request.",
            response.StatusCode,
            httpContext.TraceIdentifier
        );

        await response.WriteAsync(
            JsonSerializer.Serialize(errorResponse),
            cancellationToken);

        return true;
    }
}
