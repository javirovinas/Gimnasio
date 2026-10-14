using Gimnasio.Enums;
using Gimnasio.Models;
using Gimnasio.Services;
using GymApi.Data;
using Microsoft.EntityFrameworkCore;

namespace Gimnasio.Tests;

public class ReservaServiceCancelacionTests
{
    private static GimnasioDbContext NuevoContexto() =>
        new(new DbContextOptionsBuilder<GimnasioDbContext>()
            .UseInMemoryDatabase($"gym-{Guid.NewGuid()}")
            .Options);

    private static async Task<(GimnasioDbContext ctx, Reserva reserva, Membresia membresia)> SembrarAsync(
        double horasHastaClase, TipoCreditoUsado credito = TipoCreditoUsado.Membresia, int creditosIniciales = 3)
    {
        var ctx = NuevoContexto();

        var usuario = new Usuario { Id = 1, Matricula = "M1", Nombre = "Ana", Email = "a@a.com", PasswordHash = "x" };
        var membresia = new Membresia
        {
            Id = 1,
            UsuarioId = 1,
            NombreMembresia = NombreMembresia.MemFit,
            CreditosDisponibles = creditosIniciales,
            FechaInicioPeriodo = DateTime.Now.AddMonths(-1),
            FechaFinPeriodo = DateTime.Now.AddMonths(1)
        };
        var clase = new Clase { Id = 1, FechaHora = DateTime.Now.AddHours(horasHastaClase), AforoMaximo = 5 };
        var reserva = new Reserva
        {
            Id = 1,
            UsuarioId = 1,
            ClaseId = 1,
            FechaReserva = DateTime.Now.AddDays(-1),
            TipoCreditoUsado = credito,
            EstadoReserva = EstadoReserva.Activa
        };

        ctx.AddRange(usuario, membresia, clase, reserva);
        await ctx.SaveChangesAsync();
        return (ctx, reserva, membresia);
    }

    [Fact]
    public async Task Cancelar_reserva_inexistente_devuelve_error()
    {
        await using var ctx = NuevoContexto();
        var sut = new ReservaService(ctx);

        var (success, message) = await sut.CancelarReservaAsync(999, userId: 1);

        Assert.False(success);
        Assert.Equal("Reserva no encontrada", message);
    }

    [Fact]
    public async Task Cancelar_reserva_de_otro_usuario_devuelve_error()
    {
        var (ctx, _, _) = await SembrarAsync(horasHastaClase: 48);
        await using var _ctx = ctx;
        var sut = new ReservaService(ctx);

        var (success, message) = await sut.CancelarReservaAsync(1, userId: 2);

        Assert.False(success);
        Assert.Contains("no es tuya", message);
    }

    [Fact]
    public async Task Cancelar_como_gestor_permite_cancelar_reserva_de_otro_usuario()
    {
        var (ctx, _, membresia) = await SembrarAsync(horasHastaClase: 48, creditosIniciales: 3);
        await using var _ctx = ctx;
        var sut = new ReservaService(ctx);

        var (success, message) = await sut.CancelarReservaAsync(1, userId: 2, esGestor: true);

        Assert.True(success);
        Assert.Equal(EstadoReserva.Cancelada_A_Tiempo, ctx.Reservas.Single().EstadoReserva);
        Assert.Equal(4, ctx.Membresias.Single().CreditosDisponibles);
        _ = membresia;
        _ = message;
    }

    [Fact]
    public async Task Cancelar_reserva_ya_cancelada_devuelve_error()
    {
        var (ctx, reserva, _) = await SembrarAsync(horasHastaClase: 48);
        await using var _ctx = ctx;
        reserva.EstadoReserva = EstadoReserva.Cancelada_A_Tiempo;
        await ctx.SaveChangesAsync();
        var sut = new ReservaService(ctx);

        var (success, message) = await sut.CancelarReservaAsync(1, userId: 1);

        Assert.False(success);
        Assert.Contains("activas", message);
    }

    [Fact]
    public async Task Cancelar_con_mas_de_8h_marca_a_tiempo_y_devuelve_credito()
    {
        var (ctx, _, membresia) = await SembrarAsync(horasHastaClase: 10, creditosIniciales: 3);
        await using var _ctx = ctx;
        var sut = new ReservaService(ctx);

        var (success, _) = await sut.CancelarReservaAsync(1, userId: 1);

        Assert.True(success);
        Assert.Equal(EstadoReserva.Cancelada_A_Tiempo, ctx.Reservas.Single().EstadoReserva);
        Assert.Equal(4, ctx.Membresias.Single().CreditosDisponibles);
        _ = membresia;
    }

    [Fact]
    public async Task Cancelar_entre_30min_y_8h_marca_tarde_y_devuelve_credito()
    {
        var (ctx, _, _) = await SembrarAsync(horasHastaClase: 2, creditosIniciales: 3);
        await using var _ctx = ctx;
        var sut = new ReservaService(ctx);

        var (success, _) = await sut.CancelarReservaAsync(1, userId: 1);

        Assert.True(success);
        Assert.Equal(EstadoReserva.Cancelada_Tarde, ctx.Reservas.Single().EstadoReserva);
        Assert.Equal(4, ctx.Membresias.Single().CreditosDisponibles);
    }

    [Fact]
    public async Task Cancelar_con_menos_de_30min_penaliza_y_no_devuelve_credito()
    {
        var (ctx, _, _) = await SembrarAsync(horasHastaClase: 0.25, creditosIniciales: 3);
        await using var _ctx = ctx;
        var sut = new ReservaService(ctx);

        var (success, _) = await sut.CancelarReservaAsync(1, userId: 1);

        Assert.True(success);
        Assert.Equal(EstadoReserva.Penalizada, ctx.Reservas.Single().EstadoReserva);
        Assert.Equal(3, ctx.Membresias.Single().CreditosDisponibles);
    }
}
