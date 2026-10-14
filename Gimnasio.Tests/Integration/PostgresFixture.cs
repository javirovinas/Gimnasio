using GymApi.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Testcontainers.PostgreSql;

namespace Gimnasio.Tests.Integration;

/// <summary>
/// Levanta un Postgres real en Docker (vía Testcontainers) para los tests que necesitan
/// comportamiento específico del motor (aquí, el SELECT ... FOR UPDATE de CrearReservaAsync),
/// que EF Core InMemory no reproduce. Requiere Docker en la máquina donde se ejecutan los tests.
/// </summary>
public class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:16-alpine")
        .WithDatabase("gimnasio_test")
        .WithUsername("test")
        .WithPassword("test")
        .Build();

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        await using var context = CreateContext();
        await context.Database.MigrateAsync();
    }

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    public GimnasioDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<GimnasioDbContext>()
            .UseNpgsql(_container.GetConnectionString())
            // Mismo falso positivo que en Program.cs (ver comentario allí): HasConversion<string>()
            // sobre enums dispara un PendingModelChangesWarning sin diff real.
            .ConfigureWarnings(w => w.Ignore(RelationalEventId.PendingModelChangesWarning))
            .Options;

        return new GimnasioDbContext(options);
    }
}
