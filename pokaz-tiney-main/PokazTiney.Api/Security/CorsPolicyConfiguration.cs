using Microsoft.AspNetCore.Cors.Infrastructure;

namespace PokazTiney.Api.Security;

public static class CorsPolicyConfiguration
{
    public static IServiceCollection AddConfiguredCors(this IServiceCollection services, IConfiguration configuration)
    {
        var origins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
        services.AddCors(options => options.AddDefaultPolicy(CreatePolicy(origins)));
        return services;
    }

    public static CorsPolicy CreatePolicy(IEnumerable<string> configuredOrigins)
    {
        var origins = configuredOrigins.ToArray();
        if (origins.Any(origin => string.IsNullOrWhiteSpace(origin)
            || !Uri.TryCreate(origin, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            || uri.AbsolutePath != "/"
            || !string.IsNullOrEmpty(uri.Query)
            || !string.IsNullOrEmpty(uri.Fragment)
            || !string.IsNullOrEmpty(uri.UserInfo)))
            throw new InvalidOperationException("Cors:AllowedOrigins must contain only explicit HTTP or HTTPS origins, without paths or wildcards.");

        return new CorsPolicyBuilder()
            .WithOrigins(origins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .Build();
    }
}
