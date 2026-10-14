using Gimnasio.Enums;
using Gimnasio.Models;
using Gimnasio.Services;
using GymApi.Data;
using Microsoft.EntityFrameworkCore;

namespace Gimnasio.Tests;

public class UsuarioServiceTests
{
    private static GimnasioDbContext NuevoContexto() =>
        new(new DbContextOptionsBuilder<GimnasioDbContext>()
            .UseInMemoryDatabase($"gym-usuario-{Guid.NewGuid()}")
            .Options);

    private static async Task<Usuario> SembrarUsuarioAsync(GimnasioDbContext ctx, Rol rol, string sufijo)
    {
        var usuario = new Usuario { Matricula = $"M-{sufijo}", Nombre = $"Usuario {sufijo}", Email = $"{sufijo}@test.com", PasswordHash = "x", Rol = rol };
        ctx.Usuarios.Add(usuario);
        await ctx.SaveChangesAsync();
        return usuario;
    }

    [Fact]
    public async Task Eliminar_un_socio_funciona()
    {
        await using var ctx = NuevoContexto();
        var socio = await SembrarUsuarioAsync(ctx, Rol.Socio, "socio");
        var sut = new UsuarioService(ctx);

        var (success, _) = await sut.EliminarAsync(socio.Id);

        Assert.True(success);
        Assert.Empty(ctx.Usuarios);
    }

    [Fact]
    public async Task Eliminar_un_profesor_falla_sin_revocar_antes_el_rol()
    {
        await using var ctx = NuevoContexto();
        var profesor = await SembrarUsuarioAsync(ctx, Rol.Profesor, "prof");
        var sut = new UsuarioService(ctx);

        var (success, message) = await sut.EliminarAsync(profesor.Id);

        Assert.False(success);
        Assert.Contains("revoca primero", message);
        Assert.Single(ctx.Usuarios);
    }

    [Fact]
    public async Task Eliminar_un_admin_falla_sin_revocar_antes_el_rol()
    {
        await using var ctx = NuevoContexto();
        var admin = await SembrarUsuarioAsync(ctx, Rol.Admin, "admin");
        var sut = new UsuarioService(ctx);

        var (success, message) = await sut.EliminarAsync(admin.Id);

        Assert.False(success);
        Assert.Contains("revoca primero", message);
    }

    [Fact]
    public async Task Tras_revocar_el_rol_de_un_profesor_se_puede_eliminar()
    {
        await using var ctx = NuevoContexto();
        var profesor = await SembrarUsuarioAsync(ctx, Rol.Profesor, "prof");
        var sut = new UsuarioService(ctx);

        await sut.CambiarRolAsync(profesor.Id, Rol.Socio);
        var (success, _) = await sut.EliminarAsync(profesor.Id);

        Assert.True(success);
    }

    [Fact]
    public async Task No_se_puede_quitar_el_rol_al_ultimo_administrador()
    {
        await using var ctx = NuevoContexto();
        var admin = await SembrarUsuarioAsync(ctx, Rol.Admin, "unico");
        var sut = new UsuarioService(ctx);

        var (success, message) = await sut.CambiarRolAsync(admin.Id, Rol.Socio);

        Assert.False(success);
        Assert.Contains("último administrador", message);
        Assert.Equal(Rol.Admin, ctx.Usuarios.Single().Rol);
    }

    [Fact]
    public async Task Se_puede_quitar_el_rol_a_un_administrador_si_hay_otro()
    {
        await using var ctx = NuevoContexto();
        var adminUno = await SembrarUsuarioAsync(ctx, Rol.Admin, "uno");
        var adminDos = await SembrarUsuarioAsync(ctx, Rol.Admin, "dos");
        var sut = new UsuarioService(ctx);

        var (success, _) = await sut.CambiarRolAsync(adminUno.Id, Rol.Socio);

        Assert.True(success);
        Assert.Equal(Rol.Socio, (await ctx.Usuarios.FindAsync(adminUno.Id))!.Rol);
        Assert.Equal(Rol.Admin, (await ctx.Usuarios.FindAsync(adminDos.Id))!.Rol);
    }
}
