using Gimnasio.Enums;
using Gimnasio.Models;
using Gimnasio.Services;
using GymApi.Data;
using Microsoft.EntityFrameworkCore;

namespace Gimnasio.Tests.Integration;

/// <summary>
/// Cubre ReservaService.CrearReservaAsync contra un Postgres real. A diferencia de
/// ReservaServiceCancelacionTests (EF InMemory), aquí sí se ejercita el
/// "SELECT ... FOR UPDATE" + transacción que serializa el aforo (bug 6 del backlog).
/// </summary>
public class CrearReservaIntegrationTests : IClassFixture<PostgresFixture>
{
    private readonly PostgresFixture _fixture;

    public CrearReservaIntegrationTests(PostgresFixture fixture)
    {
        _fixture = fixture;
    }

    private static Usuario NuevoUsuario(string prefijo)
    {
        var sufijo = Guid.NewGuid().ToString("N")[..10];
        return new Usuario { Matricula = $"{prefijo}-{sufijo}", Nombre = "Test", Email = $"{prefijo}-{sufijo}@test.com", PasswordHash = "x" };
    }

    [Fact]
    public async Task Crea_la_reserva_y_descuenta_una_sesion_del_bono()
    {
        await using var ctx = _fixture.CreateContext();
        var usuario = NuevoUsuario("bono");
        var clase = new Clase { FechaHora = DateTime.Now.AddHours(48), AforoMaximo = 5 };
        ctx.AddRange(usuario, clase);
        await ctx.SaveChangesAsync();
        ctx.Bonos.Add(new Bono { UsuarioId = usuario.Id, SesionesDisponibles = 3, FechaCaducidad = DateTime.Now.AddMonths(1) });
        await ctx.SaveChangesAsync();

        var sut = new ReservaService(ctx);
        var (success, _) = await sut.CrearReservaAsync(usuario.Id, clase.Id);

        Assert.True(success);
        var bono = await ctx.Bonos.SingleAsync(b => b.UsuarioId == usuario.Id);
        Assert.Equal(2, bono.SesionesDisponibles);
    }

    [Fact]
    public async Task Rechaza_una_clase_que_ya_ha_comenzado()
    {
        await using var ctx = _fixture.CreateContext();
        var usuario = NuevoUsuario("pasada");
        var clase = new Clase { FechaHora = DateTime.Now.AddHours(-1), AforoMaximo = 5 };
        ctx.AddRange(usuario, clase);
        await ctx.SaveChangesAsync();
        ctx.Bonos.Add(new Bono { UsuarioId = usuario.Id, SesionesDisponibles = 3, FechaCaducidad = DateTime.Now.AddMonths(1) });
        await ctx.SaveChangesAsync();

        var sut = new ReservaService(ctx);
        var (success, message) = await sut.CrearReservaAsync(usuario.Id, clase.Id);

        Assert.False(success);
        Assert.Contains("comenzado", message);
    }

    [Fact]
    public async Task Rechaza_una_reserva_duplicada_para_la_misma_clase()
    {
        await using var ctx = _fixture.CreateContext();
        var usuario = NuevoUsuario("dup");
        var clase = new Clase { FechaHora = DateTime.Now.AddHours(48), AforoMaximo = 5 };
        ctx.AddRange(usuario, clase);
        await ctx.SaveChangesAsync();
        ctx.Bonos.Add(new Bono { UsuarioId = usuario.Id, SesionesDisponibles = 5, FechaCaducidad = DateTime.Now.AddMonths(1) });
        await ctx.SaveChangesAsync();

        var sut = new ReservaService(ctx);
        await sut.CrearReservaAsync(usuario.Id, clase.Id);
        var (success, message) = await sut.CrearReservaAsync(usuario.Id, clase.Id);

        Assert.False(success);
        Assert.Contains("ya tiene una reserva activa", message);
    }

    [Fact]
    public async Task Rechaza_cuando_no_hay_credito_disponible()
    {
        await using var ctx = _fixture.CreateContext();
        var usuario = NuevoUsuario("sincredito");
        var clase = new Clase { FechaHora = DateTime.Now.AddHours(48), AforoMaximo = 5 };
        ctx.AddRange(usuario, clase);
        await ctx.SaveChangesAsync();

        var sut = new ReservaService(ctx);
        var (success, message) = await sut.CrearReservaAsync(usuario.Id, clase.Id);

        Assert.False(success);
        Assert.Contains("No tienes créditos", message);
    }

    [Fact]
    public async Task Con_aforo_uno_dos_reservas_concurrentes_solo_una_gana()
    {
        // Verificación de extremo a extremo del bug 6: dos "peticiones" (cada una con su
        // propia conexión/DbContext, como dos requests HTTP reales) compiten por la última
        // plaza. El SELECT ... FOR UPDATE debe serializarlas: una gana, la otra ve "Clase llena".
        await using var ctxSetup = _fixture.CreateContext();
        var clase = new Clase { FechaHora = DateTime.Now.AddHours(48), AforoMaximo = 1 };
        var usuarioA = NuevoUsuario("concA");
        var usuarioB = NuevoUsuario("concB");
        ctxSetup.AddRange(clase, usuarioA, usuarioB);
        await ctxSetup.SaveChangesAsync();
        ctxSetup.AddRange(
            new Bono { UsuarioId = usuarioA.Id, SesionesDisponibles = 1, FechaCaducidad = DateTime.Now.AddMonths(1) },
            new Bono { UsuarioId = usuarioB.Id, SesionesDisponibles = 1, FechaCaducidad = DateTime.Now.AddMonths(1) });
        await ctxSetup.SaveChangesAsync();

        await using var ctxA = _fixture.CreateContext();
        await using var ctxB = _fixture.CreateContext();
        var sutA = new ReservaService(ctxA);
        var sutB = new ReservaService(ctxB);

        var resultados = await Task.WhenAll(
            sutA.CrearReservaAsync(usuarioA.Id, clase.Id),
            sutB.CrearReservaAsync(usuarioB.Id, clase.Id));

        Assert.Equal(1, resultados.Count(r => r.Success));
        Assert.Contains(resultados, r => !r.Success && r.Message == "Clase llena");

        await using var verificacion = _fixture.CreateContext();
        var reservasActivas = await verificacion.Reservas
            .CountAsync(r => r.ClaseId == clase.Id && r.EstadoReserva == EstadoReserva.Activa);
        Assert.Equal(1, reservasActivas);
    }
}
