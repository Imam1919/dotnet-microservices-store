using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;

namespace Store.Web;

public static class ApiDocs
{
    // The API description shown in the gateway's Swagger page, with an "Authorize" button.
    public static IServiceCollection AddStoreOpenApi(this IServiceCollection services) =>
        services.AddOpenApi(options => options.AddDocumentTransformer((document, _, _) =>
        {
            document.Servers = []; // call the gateway the page came from, not this service directly

            document.Components ??= new OpenApiComponents();
            document.Components.SecuritySchemes = new Dictionary<string, IOpenApiSecurityScheme>
            {
                ["Bearer"] = new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    BearerFormat = "JWT",
                    Description = "Paste the accessToken from POST /api/auth/login"
                }
            };
            document.Security =
            [
                new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference("Bearer", document)] = [] }
            ];
            return Task.CompletedTask;
        }));
}
