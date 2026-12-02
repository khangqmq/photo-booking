using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;

public class TurnstileVerifierTests
{
    [Theory]
    [InlineData("Development", null, true)]
    [InlineData("Development", "false", false)]
    [InlineData("Production", "false", true)]
    public void OnlyExplicitDevelopmentConfigurationMakesVerificationOptional(
        string environmentName, string? configured, bool required)
    {
        var environment = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = environmentName,
        }).Environment;
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Turnstile:Required"] = configured })
            .Build();
        using var http = new HttpClient();

        Assert.Equal(required, new TurnstileVerifier(http, configuration, environment).Required);
    }
}
