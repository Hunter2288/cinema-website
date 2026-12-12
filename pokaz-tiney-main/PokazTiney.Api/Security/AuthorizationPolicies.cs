using Microsoft.AspNetCore.Authorization;

namespace PokazTiney.Api.Security;

public static class AuthorizationPolicies
{
    public static IServiceCollection AddPokazTineyAuthorization(this IServiceCollection services)
    {
        services.AddAuthorization(options =>
        {
            options.AddPolicy("AuthenticatedUsers", policy => policy.RequireAuthenticatedUser());
            options.AddPolicy("Administrators", policy => policy.RequireRole("Admin"));
            options.AddPolicy("RequestManagers", policy => policy.RequireRole("Admin", "Manager"));
        });

        return services;
    }
}
