using Infrastructure.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Respawn;
using Respawn.Graph;

namespace ApiTienda.IntegrationTests.Infrastructure;

public class DatabaseFixture : IAsyncLifetime
{
    private SqlConnection _connection = null!;
    private Respawner _respawner = null!;

    public CustomWebApplicationFactory Factory { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        Factory = new CustomWebApplicationFactory(
            TestDatabaseConfiguration.ConnectionString
        );

        await using var scope = Factory.Services.CreateAsyncScope();

        var context = scope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        await context.Database.MigrateAsync();

        _connection = new SqlConnection(
            TestDatabaseConfiguration.ConnectionString
        );

        await _connection.OpenAsync();

        _respawner = await Respawner.CreateAsync(
            _connection,
            new RespawnerOptions
            {
                DbAdapter = DbAdapter.SqlServer,
                SchemasToInclude = ["dbo"],
                TablesToIgnore =
                [
                    new Table("__EFMigrationsHistory")
                ]
            }
        );
    }

    public async Task ResetDatabaseAsync()
    {
        await _respawner.ResetAsync(_connection);
    }

    public async Task DisposeAsync()
    {
        await _connection.DisposeAsync();
        Factory.Dispose();
    }
}
