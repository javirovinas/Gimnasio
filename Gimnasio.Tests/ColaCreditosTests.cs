using Gimnasio.Enums;
using Gimnasio.Models;
using Gimnasio.Services;
using GymApi.Data;
using Microsoft.EntityFrameworkCore;

namespace Gimnasio.Tests;

/// <summary>
/// Membresía y bono en cola: lo contratado en segundo lugar queda en espera y arranca
/// cuando lo primero se agota (ColaCreditos, MembresiaService, BonoService).
/// </summary>
public class ColaCreditosTests
{
    private static GimnasioDbContext NuevoContexto() =>
        new(new DbContextOptionsBuilder<GimnasioDbContext>()
            .UseInMemoryDatabase($"gym-cola-{Guid.NewGuid()}")
            .Options);

    private static async Task<Usuario> SembrarUsuarioAsync(GimnasioDbContext ctx)
    {
        var usuario = new Usuario { Matricula = "M1", Nombre = "Test", Email = "test@test.com", PasswordHash = "x" };
        ctx.Usuarios.Add(usuario);
        await ctx.SaveChangesAsync();
        return usuario;
    }

    [Fact]
    public async Task Membresia_creada_con_bono_vigente_queda_en_espera()
    {
        await using var ctx = NuevoContexto();
        var usuario = await SembrarUsuarioAsync(ctx);
        ctx.Bonos.Add(new Bono { UsuarioId = usuario.Id, SesionesDisponibles = 3, FechaCaducidad = DateTime.Now.AddMonths(1), FechaAlta = DateTime.Now });
        await ctx.SaveChangesAsync();
        var sut = new MembresiaService(ctx);

        var (success, message, membresia) = await sut.CrearAsync(new Dtos.CrearMembresiaDto
        {
            UsuarioId = usuario.Id,
            NombreMembresia = NombreMembresia.MemFit,
            CreditosTotalesPeriodo = 8,
            FechaInicioPeriodo = DateTime.Now,
            FechaFinPeriodo = DateTime.Now.AddDays(30)
        });

        Assert.True(success);
        Assert.Contains("en espera", message);
        Assert.True(membresia!.EnEspera);
    }

    [Fact]
    public async Task Membresia_en_espera_arranca_al_gastar_el_bono_conservando_la_duracion()
    {
        await using var ctx = NuevoContexto();
        var usuario = await SembrarUsuarioAsync(ctx);
        var inicioProvisional = DateTime.Now.AddDays(-10);
        ctx.Bonos.Add(new Bono { UsuarioId = usuario.Id, SesionesDisponibles = 0, FechaCaducidad = DateTime.Now.AddMonths(1), FechaAlta = DateTime.Now.AddDays(-20) });
        ctx.Membresias.Add(new Membresia
        {
            UsuarioId = usuario.Id,
            NombreMembresia = NombreMembresia.MemFit,
            CreditosDisponibles = 8,
            FechaInicioPeriodo = inicioProvisional,
            FechaFinPeriodo = inicioProvisional.AddDays(30),
            EnEspera = true
        });
        await ctx.SaveChangesAsync();
        var ahora = DateTime.Now;

        var cambios = await ColaCreditos.ActivarEnEsperaAsync(ctx, usuario.Id, ahora);

        Assert.True(cambios);
        var membresia = ctx.Membresias.Single();
        Assert.False(membresia.EnEspera);
        Assert.Equal(ahora, membresia.FechaInicioPeriodo);
        Assert.Equal(ahora.AddDays(30), membresia.FechaFinPeriodo);
    }

    [Fact]
    public async Task Membresia_en_espera_no_arranca_mientras_el_bono_tenga_sesiones()
    {
        await using var ctx = NuevoContexto();
        var usuario = await SembrarUsuarioAsync(ctx);
        ctx.Bonos.Add(new Bono { UsuarioId = usuario.Id, SesionesDisponibles = 2, FechaCaducidad = DateTime.Now.AddMonths(1), FechaAlta = DateTime.Now });
        ctx.Membresias.Add(new Membresia
        {
            UsuarioId = usuario.Id,
            NombreMembresia = NombreMembresia.MemFit,
            CreditosDisponibles = 8,
            FechaInicioPeriodo = DateTime.Now,
            FechaFinPeriodo = DateTime.Now.AddDays(30),
            EnEspera = true
        });
        await ctx.SaveChangesAsync();

        var cambios = await ColaCreditos.ActivarEnEsperaAsync(ctx, usuario.Id, DateTime.Now);

        Assert.False(cambios);
        Assert.True(ctx.Membresias.Single().EnEspera);
    }

    [Fact]
    public async Task Membresia_en_espera_tras_bono_caducado_arranca_en_la_fecha_de_caducidad()
    {
        await using var ctx = NuevoContexto();
        var usuario = await SembrarUsuarioAsync(ctx);
        var hoy = DateTime.Now;
        var caducidad = hoy.AddDays(-3);
        ctx.Bonos.Add(new Bono { UsuarioId = usuario.Id, SesionesDisponibles = 2, FechaCaducidad = caducidad, FechaAlta = hoy.AddMonths(-1) });
        ctx.Membresias.Add(new Membresia
        {
            UsuarioId = usuario.Id,
            NombreMembresia = NombreMembresia.MemFit,
            CreditosDisponibles = 8,
            FechaInicioPeriodo = hoy.AddDays(-20),
            FechaFinPeriodo = hoy.AddDays(10),
            EnEspera = true
        });
        await ctx.SaveChangesAsync();

        await ColaCreditos.ActivarEnEsperaAsync(ctx, usuario.Id, DateTime.Now);

        var membresia = ctx.Membresias.Single();
        Assert.Equal(caducidad, membresia.FechaInicioPeriodo);
        Assert.Equal(caducidad.AddDays(30), membresia.FechaFinPeriodo);
    }

    [Fact]
    public async Task Bono_en_espera_arranca_al_gastar_los_creditos_y_desplaza_su_caducidad()
    {
        await using var ctx = NuevoContexto();
        var usuario = await SembrarUsuarioAsync(ctx);
        var alta = DateTime.Now.AddDays(-10);
        ctx.Membresias.Add(new Membresia
        {
            UsuarioId = usuario.Id,
            NombreMembresia = NombreMembresia.MemFit,
            CreditosDisponibles = 0,
            FechaInicioPeriodo = DateTime.Now.AddDays(-15),
            FechaFinPeriodo = DateTime.Now.AddDays(15)
        });
        ctx.Bonos.Add(new Bono { UsuarioId = usuario.Id, SesionesDisponibles = 5, FechaAlta = alta, FechaCaducidad = alta.AddDays(30), EnEspera = true });
        await ctx.SaveChangesAsync();
        var ahora = DateTime.Now;

        await ColaCreditos.ActivarEnEsperaAsync(ctx, usuario.Id, ahora);

        var bono = ctx.Bonos.Single();
        Assert.False(bono.EnEspera);
        Assert.Equal(ahora.AddDays(30), bono.FechaCaducidad);
    }

    [Fact]
    public async Task Bono_en_espera_tras_membresia_ilimitada_no_arranca_hasta_el_fin_del_periodo()
    {
        await using var ctx = NuevoContexto();
        var usuario = await SembrarUsuarioAsync(ctx);
        var finPeriodo = DateTime.Now.AddDays(-2);
        var alta = DateTime.Now.AddDays(-20);
        ctx.Membresias.Add(new Membresia
        {
            UsuarioId = usuario.Id,
            NombreMembresia = NombreMembresia.MemIlimitada,
            EsIlimitada = true,
            FechaInicioPeriodo = DateTime.Now.AddDays(-32),
            FechaFinPeriodo = finPeriodo
        });
        ctx.Bonos.Add(new Bono { UsuarioId = usuario.Id, SesionesDisponibles = 5, FechaAlta = alta, FechaCaducidad = alta.AddDays(30), EnEspera = true });
        await ctx.SaveChangesAsync();

        // Con el periodo aún en curso el bono sigue esperando.
        Assert.False(await ColaCreditos.ActivarEnEsperaAsync(ctx, usuario.Id, finPeriodo.AddDays(-1)));
        Assert.True(ctx.Bonos.Single().EnEspera);

        await ColaCreditos.ActivarEnEsperaAsync(ctx, usuario.Id, DateTime.Now);

        var bono = ctx.Bonos.Single();
        Assert.False(bono.EnEspera);
        Assert.Equal(finPeriodo.AddDays(30), bono.FechaCaducidad);
    }

    [Fact]
    public async Task Cadena_bono_membresia_bono_activa_solo_el_siguiente()
    {
        // Bono 1 gastado → arranca la membresía; el bono 2 (comprado con la membresía en espera)
        // sigue esperando a que se agote la membresía.
        await using var ctx = NuevoContexto();
        var usuario = await SembrarUsuarioAsync(ctx);
        ctx.Bonos.Add(new Bono { UsuarioId = usuario.Id, SesionesDisponibles = 0, FechaCaducidad = DateTime.Now.AddMonths(1), FechaAlta = DateTime.Now.AddDays(-5) });
        ctx.Membresias.Add(new Membresia
        {
            UsuarioId = usuario.Id,
            NombreMembresia = NombreMembresia.MemFit,
            CreditosDisponibles = 8,
            FechaInicioPeriodo = DateTime.Now,
            FechaFinPeriodo = DateTime.Now.AddDays(30),
            EnEspera = true
        });
        ctx.Bonos.Add(new Bono { UsuarioId = usuario.Id, SesionesDisponibles = 5, FechaCaducidad = DateTime.Now.AddMonths(2), FechaAlta = DateTime.Now, EnEspera = true });
        await ctx.SaveChangesAsync();

        await ColaCreditos.ActivarEnEsperaAsync(ctx, usuario.Id, DateTime.Now);

        Assert.False(ctx.Membresias.Single().EnEspera);
        Assert.True(ctx.Bonos.Single(b => b.SesionesDisponibles == 5).EnEspera);
    }

    [Fact]
    public async Task Cancelar_reserva_de_bono_no_devuelve_la_sesion_a_un_bono_en_espera()
    {
        await using var ctx = NuevoContexto();
        var usuario = await SembrarUsuarioAsync(ctx);
        var bonoActivo = new Bono { UsuarioId = usuario.Id, SesionesDisponibles = 1, FechaCaducidad = DateTime.Now.AddMonths(2), FechaAlta = DateTime.Now };
        var bonoEnEspera = new Bono { UsuarioId = usuario.Id, SesionesDisponibles = 5, FechaCaducidad = DateTime.Now.AddMonths(1), FechaAlta = DateTime.Now, EnEspera = true };
        var clase = new Clase { FechaHora = DateTime.Now.AddDays(2), AforoMaximo = 5 };
        ctx.AddRange(bonoActivo, bonoEnEspera, clase);
        await ctx.SaveChangesAsync();
        var reserva = new Reserva
        {
            UsuarioId = usuario.Id,
            ClaseId = clase.Id,
            FechaReserva = DateTime.Now,
            TipoCreditoUsado = TipoCreditoUsado.Bono,
            EstadoReserva = EstadoReserva.Activa
        };
        ctx.Reservas.Add(reserva);
        await ctx.SaveChangesAsync();

        var (success, _) = await new ReservaService(ctx).CancelarReservaAsync(reserva.Id, usuario.Id);

        Assert.True(success);
        Assert.Equal(2, bonoActivo.SesionesDisponibles);
        Assert.Equal(5, bonoEnEspera.SesionesDisponibles);
    }
}
