using Gimnasio.Dtos;
using Gimnasio.Models;
using Gimnasio.Services;
using GymApi.Data;
using Microsoft.EntityFrameworkCore;

namespace Gimnasio.Tests;

/// <summary>Renovación: una membresía nueva sustituye a la caducada o espera a que acabe la vigente.</summary>
public class MembresiaServiceTests
{
    private static GimnasioDbContext NuevoContexto() =>
        new(new DbContextOptionsBuilder<GimnasioDbContext>()
            .UseInMemoryDatabase($"gym-membresia-{Guid.NewGuid()}")
            .Options);

    private static async Task<Usuario> SembrarUsuarioAsync(GimnasioDbContext ctx)
    {
        var usuario = new Usuario { Matricula = "M1", Nombre = "Test", Email = "test@test.com", PasswordHash = "x" };
        ctx.Usuarios.Add(usuario);
        await ctx.SaveChangesAsync();
        return usuario;
    }

    private static Membresia Membresia(int usuarioId, DateTime inicio, DateTime fin, int creditos = 8,
        NombreMembresia nombre = NombreMembresia.MemFit) => new()
    {
        UsuarioId = usuarioId,
        NombreMembresia = nombre,
        CreditosTotalesPeriodo = creditos,
        CreditosDisponibles = creditos,
        FechaInicioPeriodo = inicio,
        FechaFinPeriodo = fin
    };

    private static CrearMembresiaDto Nueva(int usuarioId, DateTime inicio, int dias = 30) => new()
    {
        UsuarioId = usuarioId,
        NombreMembresia = NombreMembresia.MemPro,
        CreditosTotalesPeriodo = 12,
        FechaInicioPeriodo = inicio,
        FechaFinPeriodo = inicio.AddDays(dias)
    };

    [Fact]
    public async Task Crear_sobre_una_caducada_la_sustituye()
    {
        await using var ctx = NuevoContexto();
        var usuario = await SembrarUsuarioAsync(ctx);
        var hoy = DateTime.Today;
        ctx.Membresias.Add(Membresia(usuario.Id, hoy.AddDays(-40), hoy.AddDays(-10)));
        await ctx.SaveChangesAsync();

        var (success, message, creada) = await new MembresiaService(ctx).CrearAsync(Nueva(usuario.Id, hoy));

        Assert.True(success, message);
        Assert.Equal("Membresía creada", message);
        var unica = Assert.Single(ctx.Membresias);
        Assert.Equal(creada!.Id, unica.Id);
        Assert.Equal(NombreMembresia.MemPro, unica.NombreMembresia);
        Assert.Equal(hoy, unica.FechaInicioPeriodo);
    }

    [Fact]
    public async Task Crear_con_una_vigente_la_deja_como_renovacion_que_empieza_al_acabar()
    {
        await using var ctx = NuevoContexto();
        var usuario = await SembrarUsuarioAsync(ctx);
        var hoy = DateTime.Today;
        var actual = Membresia(usuario.Id, hoy.AddDays(-20), hoy.AddDays(10), creditos: 8);
        actual.CreditosDisponibles = 3;
        ctx.Membresias.Add(actual);
        await ctx.SaveChangesAsync();
        var sut = new MembresiaService(ctx);

        var (success, message, renovacion) = await sut.CrearAsync(Nueva(usuario.Id, hoy, dias: 30));

        Assert.True(success, message);
        Assert.StartsWith("Membresía renovada", message);
        Assert.Equal(actual.FechaFinPeriodo, renovacion!.FechaInicioPeriodo);
        Assert.Equal(actual.FechaFinPeriodo.AddDays(30), renovacion.FechaFinPeriodo);
        Assert.False(renovacion.EnEspera);

        // La actual sigue siendo la que se gasta, con sus créditos; la renovación va aparte.
        var vista = await sut.ObtenerPorUsuarioAsync(usuario.Id);
        Assert.Equal(actual.Id, vista!.Id);
        Assert.Equal(3, vista.CreditosDisponibles);
        Assert.Equal(renovacion.Id, vista.Renovacion!.Id);
        Assert.Equal(12, vista.Renovacion.CreditosDisponibles);
    }

    [Fact]
    public async Task Solo_se_admite_una_renovacion_pendiente()
    {
        await using var ctx = NuevoContexto();
        var usuario = await SembrarUsuarioAsync(ctx);
        var hoy = DateTime.Today;
        ctx.Membresias.Add(Membresia(usuario.Id, hoy.AddDays(-5), hoy.AddDays(25)));
        await ctx.SaveChangesAsync();
        var sut = new MembresiaService(ctx);
        await sut.CrearAsync(Nueva(usuario.Id, hoy));

        var (success, message, _) = await sut.CrearAsync(Nueva(usuario.Id, hoy));

        Assert.False(success);
        Assert.Equal("El usuario ya tiene una renovación pendiente", message);
        Assert.Equal(2, ctx.Membresias.Count());
    }

    [Fact]
    public async Task Al_acabar_el_periodo_la_renovacion_pasa_a_ser_la_actual_y_la_vieja_se_borra()
    {
        await using var ctx = NuevoContexto();
        var usuario = await SembrarUsuarioAsync(ctx);
        var hoy = DateTime.Today;
        var vieja = Membresia(usuario.Id, hoy.AddDays(-31), hoy.AddDays(-1));
        var renovacion = Membresia(usuario.Id, hoy.AddDays(-1), hoy.AddDays(29), creditos: 12, nombre: NombreMembresia.MemPro);
        ctx.Membresias.AddRange(vieja, renovacion);
        await ctx.SaveChangesAsync();

        var vista = await new MembresiaService(ctx).ObtenerPorUsuarioAsync(usuario.Id);

        Assert.Equal(renovacion.Id, vista!.Id);
        Assert.Null(vista.Renovacion);
        Assert.Equal(renovacion.Id, Assert.Single(ctx.Membresias).Id);
    }

    [Fact]
    public async Task Borrar_la_actual_hace_empezar_ya_la_renovacion()
    {
        await using var ctx = NuevoContexto();
        var usuario = await SembrarUsuarioAsync(ctx);
        var hoy = DateTime.Today;
        var actual = Membresia(usuario.Id, hoy.AddDays(-5), hoy.AddDays(25));
        ctx.Membresias.Add(actual);
        await ctx.SaveChangesAsync();
        var sut = new MembresiaService(ctx);
        var (_, _, renovacion) = await sut.CrearAsync(Nueva(usuario.Id, hoy, dias: 30));

        var antes = DateTime.Now;
        await sut.EliminarAsync(actual.Id);

        var restante = Assert.Single(ctx.Membresias);
        Assert.Equal(renovacion!.Id, restante.Id);
        Assert.InRange(restante.FechaInicioPeriodo, antes, DateTime.Now);
        Assert.Equal(TimeSpan.FromDays(30), restante.FechaFinPeriodo - restante.FechaInicioPeriodo);
    }

    [Fact]
    public async Task Cambiar_el_fin_de_la_actual_mueve_la_renovacion()
    {
        await using var ctx = NuevoContexto();
        var usuario = await SembrarUsuarioAsync(ctx);
        var hoy = DateTime.Today;
        var actual = Membresia(usuario.Id, hoy.AddDays(-5), hoy.AddDays(25));
        ctx.Membresias.Add(actual);
        await ctx.SaveChangesAsync();
        var sut = new MembresiaService(ctx);
        var (_, _, renovacion) = await sut.CrearAsync(Nueva(usuario.Id, hoy, dias: 30));

        var (success, _) = await sut.ActualizarAsync(actual.Id, new ActualizarMembresiaDto { FechaFinPeriodo = hoy.AddDays(40) });

        Assert.True(success);
        var movida = ctx.Membresias.Single(m => m.Id == renovacion!.Id);
        Assert.Equal(hoy.AddDays(40), movida.FechaInicioPeriodo);
        Assert.Equal(hoy.AddDays(70), movida.FechaFinPeriodo);

        var adelantar = await sut.ActualizarAsync(renovacion!.Id, new ActualizarMembresiaDto { FechaInicioPeriodo = hoy.AddDays(10) });
        Assert.False(adelantar.Success);
        Assert.Equal("La renovación no puede empezar antes de que acabe la membresía actual", adelantar.Message);
    }

    [Fact]
    public async Task Con_una_membresia_en_espera_de_un_bono_no_se_puede_crear_otra()
    {
        await using var ctx = NuevoContexto();
        var usuario = await SembrarUsuarioAsync(ctx);
        var hoy = DateTime.Today;
        ctx.Bonos.Add(new Bono { UsuarioId = usuario.Id, SesionesDisponibles = 5, FechaCaducidad = hoy.AddDays(30), FechaAlta = hoy });
        await ctx.SaveChangesAsync();
        var sut = new MembresiaService(ctx);
        var (_, _, enEspera) = await sut.CrearAsync(Nueva(usuario.Id, hoy));
        Assert.True(enEspera!.EnEspera);

        var (success, message, _) = await sut.CrearAsync(Nueva(usuario.Id, hoy));

        Assert.False(success);
        Assert.Equal("El usuario ya tiene una membresía en espera de que se agote su bono", message);
    }
}
