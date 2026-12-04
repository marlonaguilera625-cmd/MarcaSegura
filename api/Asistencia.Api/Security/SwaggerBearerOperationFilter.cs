using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Asistencia.Api.Security;

internal sealed class SwaggerBearerOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var metadata = context.ApiDescription.ActionDescriptor.EndpointMetadata;
        if (metadata.OfType<IAllowAnonymous>().Any())
            return;

        operation.Security.Add(new OpenApiSecurityRequirement
        {
            [new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            }] = []
        });

        var roles = metadata.OfType<IAuthorizeData>().Select(data => data.Roles)
            .Where(role => !string.IsNullOrWhiteSpace(role)).Distinct();
        var rolesTexto = string.Join(", ", roles);
        if (rolesTexto.Length > 0)
            operation.Description = $"Rol requerido: {rolesTexto}.";
    }
}
