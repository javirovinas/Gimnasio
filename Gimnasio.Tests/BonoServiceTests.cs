using Gimnasio.Models;
using Gimnasio.Services;
using GymApi.Data;
using Microsoft.EntityFrameworkCore;

namespace Gimnasio.Tests;

public class BonoServiceTests
{
    private static GimnasioDbContext NuevoContexto() =>
        new(new DbContextOptionsBuilder<GimnasioDbContext>()
            .UseInMemoryDatabase($"gym-bono-{Guid.NewGuid()}")
            .Options);

    private static async Task<Usuario> SembrarUsuarioAsync(GimnasioDbContext ctx)
    {
        var usuario = new Usuario { Matricula = "M1", Nombre = "Test", Email = "test@test.com", PasswordHash = "x" };
        ctx.Usuarios.Add(usuario);
        await ctx.SaveChangesAsync();
        return usuario;
    }

    [Fact]
    public async Task Crear_bono_sin_membresia_funciona()
    {
        await using var ctx = NuevoContexto();
        var usuario = await SembrarUsuarioAsync(ctx);
        var sut = new BonoService(ctx);

        var (success, _, bono) = await sut.CrearAsync(new Dtos.CrearBonoDto
        {
            UsuarioId = usuario.Id,
            SesionesDisponibles = 10,
            FechaCaducidad = DateTime.Now.AddMonths(1)
        });

        Assert.True(success);
        Assert.NotNull(bono);
    }

    [Fact]
    public async Task Crear_bono_con_membresia_activa_lo_deja_en_espera()
    {
        await using var ctx = NuevoContexto();
        var usuario = await SembrarUsuarioAsync(ctx);
        ctx.Membresias.Add(new Membresia
        {
            UsuarioId = usuario.Id,
            NombreMembresia = NombreMembresia.MemFit,
            CreditosDisponibles = 4,
            FechaInicioPeriodo = DateTime.Now.AddDays(-5),
            FechaFinPeriodo = DateTime.Now.AddDays(25)
        });
        await ctx.SaveChangesAsync();
        var sut = new BonoService(ctx);

        var (success, message, bono) = await sut.CrearAsync(new Dtos.CrearBonoDto
        {
            UsuarioId = usuario.Id,
            SesionesDisponibles = 10,
            FechaCaducidad = DateTime.Now.AddMonths(1)
        });

        Assert.True(success);
        Assert.Contains("en espera", message);
        Assert.True(bono!.EnEspera);
    }

    [Fact]
    public async Task Crear_bono_con_membresia_ya_caducada_funciona()
    {
        await using var ctx = NuevoContexto();
        var usuario = await SembrarUsuarioAsync(ctx);
        ctx.Membresias.Add(new Membresia
        {
            UsuarioId = usuario.Id,
            NombreMembresia = NombreMembresia.MemFit,
            FechaInicioPeriodo = DateTime.Now.AddMonths(-2),
            FechaFinPeriodo = DateTime.Now.AddDays(-1)
        });
        await ctx.SaveChangesAsync();
        var sut = new BonoService(ctx);

        var (success, _, bono) = await sut.CrearAsync(new Dtos.CrearBonoDto
        {
            UsuarioId = usuario.Id,
            SesionesDisponibles = 10,
            FechaCaducidad = DateTime.Now.AddMonths(1)
        });

        Assert.True(success);
        Assert.False(bono!.EnEspera);
    }
}
