using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace BankLite.Api.Middleware
{
    /// <summary>
    /// ✅ SECURITY: Swagger filter to mask sensitive fields in documentation
    /// Prevents password fields from being visible in the API schema
    /// </summary>
    public class SwaggerPasswordMaskFilter : ISchemaFilter
    {
        public void Apply(OpenApiSchema schema, SchemaFilterContext context)
        {
            if (schema?.Properties == null)
                return;

            // List of sensitive property names to mask
            var sensitiveProperties = new[] { "password", "oldPassword", "newPassword" };

            foreach (var property in schema.Properties)
            {
                if (sensitiveProperties.Contains(property.Key, StringComparer.OrdinalIgnoreCase))
                {
                    // Mark password fields as password type in Swagger UI
                    property.Value.Type = "string";
                    property.Value.Format = "password";
                    property.Value.Description = "[SENSITIVE - Password field]";
                }
            }
        }
    }
}
