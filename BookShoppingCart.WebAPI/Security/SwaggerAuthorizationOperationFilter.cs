using System.Reflection;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace BookShoppingCart.WebAPI.Security;

/// <summary>
/// Adds the correct Basic or Bearer requirement to each controller action in Swagger.
/// </summary>
public sealed class SwaggerAuthorizationOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var metadata = context.MethodInfo
            .GetCustomAttributes(inherit: true)
            .Concat(context.MethodInfo.DeclaringType?.GetCustomAttributes(inherit: true) ?? [])
            .ToArray();

        // An explicit AllowAnonymous action must not inherit a controller-level authorization requirement.
        if (metadata.OfType<AllowAnonymousAttribute>().Any())
        {
            return;
        }

        var authorizations = metadata.OfType<AuthorizeAttribute>().ToArray();

        if (authorizations.Length == 0)
        {
            return;
        }

        operation.Security ??= [];

        foreach (var scheme in authorizations
                     .SelectMany(GetSchemes)
                     .Distinct(StringComparer.Ordinal))
        {
            operation.Security.Add(new OpenApiSecurityRequirement
            {
                [new OpenApiSecurityScheme
                {
                    Reference = new OpenApiReference
                    {
                        Type = ReferenceType.SecurityScheme,
                        Id = scheme
                    }
                }] = []
            });
        }
    }

    private static IEnumerable<string> GetSchemes(AuthorizeAttribute authorization)
    {
        if (string.IsNullOrWhiteSpace(authorization.AuthenticationSchemes))
        {
            return [JwtBearerDefaults.AuthenticationScheme];
        }

        return authorization.AuthenticationSchemes
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }
}
