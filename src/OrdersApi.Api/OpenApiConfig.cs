using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace OrdersApi.Api;

// Enriquece o /openapi/v1.json: título/descrição e o esquema Bearer, para o botão
// "Authorize" do Swagger UI funcionar nos endpoints protegidos.
public static class OpenApiConfig
{
    private const string Bearer = "Bearer";

    public static void Configure(OpenApiOptions options)
    {
        options.AddDocumentTransformer((doc, _, _) =>
        {
            doc.Info = new OpenApiInfo
            {
                Title = "Orders API",
                Version = "v1",
                Description = "Orders & payments API. Register, log in, paste the token in **Authorize**, then call /orders.",
            };
            doc.Components ??= new OpenApiComponents();
            doc.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
            doc.Components.SecuritySchemes[Bearer] = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description = "Access token from POST /auth/login",
            };
            return Task.CompletedTask;
        });

        // Só os endpoints com RequireAuthorization ganham o cadeado.
        options.AddOperationTransformer((operation, context, _) =>
        {
            if (context.Description.ActionDescriptor.EndpointMetadata.OfType<IAuthorizeData>().Any())
            {
                operation.Security ??= [];
                operation.Security.Add(new OpenApiSecurityRequirement
                {
                    [new OpenApiSecuritySchemeReference(Bearer, context.Document)] = [],
                });
            }
            return Task.CompletedTask;
        });
    }
}
