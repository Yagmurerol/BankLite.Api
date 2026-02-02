using System.Text.Json.Serialization;

namespace BankLite.Api.Dtos
{
    /// <summary>
    /// ✅ SECURITY: Standard error response contract
    /// Never expose internal details, stack traces, or database information.
    /// Always include traceId for support troubleshooting.
    /// </summary>
    public record ErrorResponse(
        [property: JsonPropertyName("error")]
        string Message,

        [property: JsonPropertyName("statusCode")]
        int StatusCode,

        [property: JsonPropertyName("traceId")]
        string TraceId
    );

    public record ValidationErrorResponse(
        [property: JsonPropertyName("error")]
        string Message,

        [property: JsonPropertyName("statusCode")]
        int StatusCode = 400,

        [property: JsonPropertyName("traceId")]
        string? TraceId = null,

        [property: JsonPropertyName("details")]
        Dictionary<string, string[]>? Details = null
    );
}
