using Gimnasio.Dtos;
using Gimnasio.Enums;
using Gimnasio.Models;
using Gimnasio.Services;
using GymApi.Data;
using Microsoft.EntityFrameworkCore;

namespace Gimnasio.Tests;

public class ClaseServiceTests
{
    private static GimnasioDbContext NuevoContexto() =>
        new(new DbContextOptionsBuilder<GimnasioDbContext>()
            .UseInMemoryDatabase($"gym-clase-{Guid.NewGuid()}")
            .Options);

    private static async Task<Usuario> SembrarUsuarioAsync(GimnasioDbContext ctx, Rol rol, string sufijo)
    {
        var usuario = new Usuario { Matricula = $"M-{sufijo}", Nombre = $"Usuario {sufijo}", Email = $"{sufijo}@test.com", PasswordHash = "x", Rol = rol };
        ctx.Usuarios.Add(usuario);
        await ctx.SaveChangesAsync();
        return usuario;
    }

    [Fact]
    public async Task Crear_sin_profesores_falla()
    {
        await using var ctx = NuevoContexto();
        var sut = new ClaseService(ctx);

        var (success, message, clase) = await sut.CrearAsync(new CrearClaseDto
        {
            FechaHora = DateTime.Now.AddDays(1),
            AforoMaximo = 5,
            ProfesorIds = []
        });

        Assert.False(success);
        Assert.Contains("al menos un profesor", message);
        Assert.Null(clase);
    }

    [Fact]
    public async Task Crear_con_id_de_profesor_inexistente_falla()
    {
        await using var ctx = NuevoContexto();
        var sut = new ClaseService(ctx);

        var (success, message, _) = await sut.CrearAsync(new CrearClaseDto
        {
            FechaHora = DateTime.Now.AddDays(1),
            AforoMaximo = 5,
            ProfesorIds = [999]
        });

        Assert.False(success);
        Assert.Contains("no existe", message);
    }

    [Fact]
    public async Task Crear_con_usuario_que_no_es_profesor_falla()
    {
        await using var ctx = NuevoContexto();
        var socio = await SembrarUsuarioAsync(ctx, Rol.Socio, "socio");
        var sut = new ClaseService(ctx);

        var (success, message, _) = await sut.CrearAsync(new CrearClaseDto
        {
            FechaHora = DateTime.Now.AddDays(1),
            AforoMaximo = 5,
            ProfesorIds = [socio.Id]
        });

        Assert.False(success);
        Assert.Contains("rol de Profesor", message);
    }

    [Fact]
    public async Task Crear_con_profesor_valido_asigna_duracion_por_defecto_y_profesor()
    {
        await using var ctx = NuevoContexto();
        var profesor = await SembrarUsuarioAsync(ctx, Rol.Profesor, "prof");
        var sut = new ClaseService(ctx);

        var (success, _, clase) = await sut.CrearAsync(new CrearClaseDto
        {
            FechaHora = DateTime.Now.AddDays(1),
            AforoMaximo = 5,
            ProfesorIds = [profesor.Id]
        });

        Assert.True(success);
        Assert.Equal(60, clase!.DuracionMinutos);
        Assert.Single(clase.Profesores);
        Assert.Equal(profesor.Id, clase.Profesores[0].Id);
    }

    [Fact]
    public async Task Actualizar_reemplaza_el_conjunto_de_profesores()
    {
        await using var ctx = NuevoContexto();
        var profesorA = await SembrarUsuarioAsync(ctx, Rol.Profesor, "profA");
        var profesorB = await SembrarUsuarioAsync(ctx, Rol.Profesor, "profB");
        var sut = new ClaseService(ctx);

        var (_, _, creada) = await sut.CrearAsync(new CrearClaseDto
        {
            FechaHora = DateTime.Now.AddDays(1),
            AforoMaximo = 5,
            ProfesorIds = [profesorA.Id]
        });

        var (success, _) = await sut.ActualizarAsync(creada!.Id, new ActualizarClaseDto { ProfesorIds = [profesorB.Id] });
        var actualizada = await sut.ObtenerAsync(creada.Id);

        Assert.True(success);
        Assert.Single(actualizada!.Profesores);
        Assert.Equal(profesorB.Id, actualizada.Profesores[0].Id);
    }
}
