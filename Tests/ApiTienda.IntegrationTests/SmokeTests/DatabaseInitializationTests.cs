using ApiTienda.IntegrationTests.Infrastructure;
using Core.Entities;
using Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ApiTienda.IntegrationTests.SmokeTests;

[Collection("Integration Tests")]
public class DatabaseInitializationTests : IntegrationTestBase
{
    public DatabaseInitializationTests(DatabaseFixture fixture) : base(fixture) 
    { 
    }

    [Fact]
    public async Task Database_WhenInitialized_CanConnect()
    {
        // Arrange
        await using var scope = Fixture.Factory.Services.CreateAsyncScope();

        var context = scope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        // Act
        var canConnect = await context.Database.CanConnectAsync();

        // Assert
        Assert.True(canConnect);
    }

    [Fact]
    public async Task ResetDatabaseAsync_WhenRecordsExist_DeletesRecords()
    {
        // Arrange
        await using var scope = Fixture.Factory.Services.CreateAsyncScope();

        var context = scope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        var brand = new Brand
        {
            Name = "Razer"
        };

        context.Add(brand);
        await context.SaveChangesAsync();

        // Act
        var brandExists = await context.Brands
            .AnyAsync(b => b.Name == brand.Name);

        await Fixture.ResetDatabaseAsync();

        var deletedBrand = await context.Brands
            .AnyAsync(b => b.Name == brand.Name);

        // Assert
        Assert.True(brandExists);
        Assert.False(deletedBrand);
    }
}
