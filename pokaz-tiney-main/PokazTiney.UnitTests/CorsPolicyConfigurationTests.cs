using PokazTiney.Api.Security;

namespace PokazTiney.UnitTests;

public class CorsPolicyConfigurationTests
{
    [Fact]
    public void CreatePolicy_AllowsOnlyConfiguredExactOrigins()
    {
        var policy = CorsPolicyConfiguration.CreatePolicy(["https://frontend.example.com", "http://localhost:5500"]);

        Assert.False(policy.AllowAnyOrigin);
        Assert.Contains("https://frontend.example.com", policy.Origins);
        Assert.Contains("http://localhost:5500", policy.Origins);
        Assert.DoesNotContain("https://other.example.com", policy.Origins);
    }

    [Fact]
    public void CreatePolicy_AllowsNoOriginsWhenNoFrontendIsConfigured()
    {
        var policy = CorsPolicyConfiguration.CreatePolicy(Array.Empty<string>());

        Assert.Empty(policy.Origins);
        Assert.False(policy.AllowAnyOrigin);
    }

    [Theory]
    [InlineData("*")]
    [InlineData("https://frontend.example.com/app")]
    [InlineData("https://user@frontend.example.com")]
    [InlineData("file://frontend.example.com")]
    public void CreatePolicy_RejectsWildcardOrNonOriginValues(string origin)
    {
        Assert.Throws<InvalidOperationException>(() => CorsPolicyConfiguration.CreatePolicy([origin]));
    }
}
