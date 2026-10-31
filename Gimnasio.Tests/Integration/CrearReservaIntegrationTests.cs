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
    public async Task Gasta_la_membresia_primero_y_al_agotarla_activa_el_bono_en_espera()
    {
        await using var ctx = _fixture.CreateContext();
        var usuario = NuevoUsuario("cola");
        var clase1 = new Clase { FechaHora = DateTime.Now.AddHours(48), AforoMaximo = 5 };
        var clase2 = new Clase { FechaHora = DateTime.Now.AddHours(72), AforoMaximo = 5 };
        ctx.AddRange(usuario, clase1, clase2);
        await ctx.SaveChangesAsync();
        var alta = DateTime.Now.AddDays(-5);
        ctx.Membresias.Add(new Membresia
        {
            UsuarioId = usuario.Id,
            NombreMembresia = NombreMembresia.MemFit,
            CreditosDisponibles = 1,
            FechaInicioPeriodo = DateTime.Now.AddDays(-10),
            FechaFinPeriodo = DateTime.Now.AddDays(20)
        });
        ctx.Bonos.Add(new Bono { UsuarioId = usuario.Id, SesionesDisponibles = 3, FechaAlta = alta, FechaCaducidad = alta.AddDays(30), EnEspera = true });
        await ctx.SaveChangesAsync();

        var sut = new ReservaService(ctx);
        var (primera, _) = await sut.CrearReservaAsync(usuario.Id, clase1.Id);
        var (segunda, _) = await sut.CrearReservaAsync(usuario.Id, clase2.Id);

        Assert.True(primera);
        Assert.True(segunda);
        var reservas = await ctx.Reservas.Where(r => r.UsuarioId == usuario.Id).OrderBy(r => r.ClaseId).ToListAsync();
        Assert.Equal(TipoCreditoUsado.Membresia, reservas[0].TipoCreditoUsado);
        Assert.Equal(TipoCreditoUsado.Bono, reservas[1].TipoCreditoUsado);
        var bono = await ctx.Bonos.SingleAsync(b => b.UsuarioId == usuario.Id);
        Assert.False(bono.EnEspera);
        Assert.Equal(2, bono.SesionesDisponibles);
        Assert.True(bono.FechaCaducidad > DateTime.Now.AddDays(29));
    }

    [Fact]
    public async Task Al_reservar_tras_acabar_el_periodo_se_gasta_la_renovacion_y_se_borra_la_vieja()
    {
        await using var ctx = _fixture.CreateContext();
        var usuario = NuevoUsuario("renovada");
        var clase = new Clase { FechaHora = DateTime.Now.AddHours(48), AforoMaximo = 5 };
        ctx.AddRange(usuario, clase);
        await ctx.SaveChangesAsync();
        var hoy = DateTime.Today;
        ctx.Membresias.AddRange(
            new Membresia
            {
                UsuarioId = usuario.Id, NombreMembresia = NombreMembresia.MemFit, CreditosDisponibles = 5,
                FechaInicioPeriodo = hoy.AddDays(-31), FechaFinPeriodo = hoy.AddDays(-1)
            },
            new Membresia
            {
                UsuarioId = usuario.Id, NombreMembresia = NombreMembresia.MemPro, CreditosDisponibles = 12,
                FechaInicioPeriodo = hoy.AddDays(-1), FechaFinPeriodo = hoy.AddDays(29)
            });
        await ctx.SaveChangesAsync();

        var (success, message) = await new ReservaService(ctx).CrearReservaAsync(usuario.Id, clase.Id);

        Assert.True(success, message);
        var restante = await ctx.Membresias.SingleAsync(m => m.UsuarioId == usuario.Id);
        Assert.Equal(NombreMembresia.MemPro, restante.NombreMembresia);
        Assert.Equal(11, restante.CreditosDisponibles);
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
