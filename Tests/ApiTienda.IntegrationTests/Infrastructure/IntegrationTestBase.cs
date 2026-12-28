using ApiTienda.IntegrationTests.Factories;
using Microsoft.Extensions.DependencyInjection;

namespace ApiTienda.IntegrationTests.Infrastructure;

public abstract class IntegrationTestBase : IAsyncLifetime
{
    protected DatabaseFixture Fixture { get; }
    protected IntegrationTestDataFactory DataFactory { get; }

    protected IntegrationTestBase(DatabaseFixture fixture)
    {
        Fixture = fixture;

        var scopeFactory = Fixture.Factory.Services
            .GetRequiredService<IServiceScopeFactory>();

        DataFactory = new IntegrationTestDataFactory(scopeFactory);
    }

    public Task InitializeAsync()
    {
        return Fixture.ResetDatabaseAsync();
    }

    public Task DisposeAsync()
    {
        return Task.CompletedTask;
    }
}
