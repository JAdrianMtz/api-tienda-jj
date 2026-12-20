using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace ApiTienda.IntegrationTests.Infrastructure;

public class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string _connectionString;

    public CustomWebApplicationFactory(string connectionString)
    {
        _connectionString = connectionString;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureAppConfiguration((context, config) =>
        {
            var configuration = new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = _connectionString,

                // JWT
                ["JwtSettings:Issuer"] = "ApiTienda.IntegrationTests",
                ["JwtSettings:Audience"] = "ApiTienda.IntegrationTests",
                ["JwtSettings:AccessTokenExpirationMinutes"] = "15",
                ["JwtSettings:RefreshTokenExpirationDays"] = "7",
                ["JwtSettings:SecretKey"] = "IntegrationTests-SecretKey-At-Least-32-Characters",

                // Scalar
                ["ScalarSettings:Title"] = "API Tienda",
                ["ScalarSettings:Version"] = "1.0",
                ["ScalarSettings:Description"] = "API Tienda Integration Tests",
                ["ScalarSettings:Enabled"] = "false",
                ["ScalarSettings:RedirectPath"] = "/scalar"
            };

            config.AddInMemoryCollection(configuration);
        });
    }
}
