using Gimnasio.Auth;
using Gimnasio.Dtos;
using Gimnasio.Models;
using Gimnasio.Services;
using GymApi.Data;
using Microsoft.EntityFrameworkCore;

namespace Gimnasio.Tests;

public class AuthServiceRefreshTokenTests
{
    private static GimnasioDbContext NuevoContexto() =>
        new(new DbContextOptionsBuilder<GimnasioDbContext>()
            .UseInMemoryDatabase($"gym-refresh-{Guid.NewGuid()}")
            .Options);

    private static AuthService NuevoSut(GimnasioDbContext ctx) =>
        new(ctx, new JwtTokenServiceFalso(), Microsoft.Extensions.Options.Options.Create(new JwtSettings { DiasExpiracionRefreshToken = 30 }));

    private static RegistroDto NuevoRegistro(string matricula, string email) => new()
    {
        Matricula = matricula,
        Nombre = "Usuario de prueba",
        Email = email,
        Password = "clave-1234567"
    };

    [Fact]
    public async Task Registrar_devuelve_un_refresh_token()
    {
        await using var ctx = NuevoContexto();
        var sut = NuevoSut(ctx);

        var (_, _, respuesta) = await sut.RegistrarAsync(NuevoRegistro("M001", "a@test.com"));

        Assert.NotNull(respuesta);
        Assert.False(string.IsNullOrWhiteSpace(respuesta!.RefreshToken));
        Assert.Single(ctx.RefreshTokens);
    }

    [Fact]
    public async Task Refrescar_con_token_valido_rota_el_token_y_devuelve_uno_nuevo()
    {
        await using var ctx = NuevoContexto();
        var sut = NuevoSut(ctx);
        var (_, _, registro) = await sut.RegistrarAsync(NuevoRegistro("M001", "a@test.com"));

        var (success, _, respuesta) = await sut.RefrescarAsync(registro!.RefreshToken);

        Assert.True(success);
        Assert.NotEqual(registro.RefreshToken, respuesta!.RefreshToken);

        var original = ctx.RefreshTokens.Single(rt => rt.TokenHash == RefreshTokenGenerator.Hash(registro.RefreshToken));
        Assert.NotNull(original.FechaRevocacion);
    }

    [Fact]
    public async Task Refrescar_con_un_token_ya_rotado_falla()
    {
        await using var ctx = NuevoContexto();
        var sut = NuevoSut(ctx);
        var (_, _, registro) = await sut.RegistrarAsync(NuevoRegistro("M001", "a@test.com"));

        await sut.RefrescarAsync(registro!.RefreshToken);
        var (success, message, _) = await sut.RefrescarAsync(registro.RefreshToken);

        Assert.False(success);
        Assert.Contains("no válido", message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Refrescar_con_token_inexistente_falla()
    {
        await using var ctx = NuevoContexto();
        var sut = NuevoSut(ctx);

        var (success, _, respuesta) = await sut.RefrescarAsync("token-que-no-existe");

        Assert.False(success);
        Assert.Null(respuesta);
    }

    [Fact]
    public async Task Refrescar_con_token_expirado_falla()
    {
        await using var ctx = NuevoContexto();
        var usuario = new Usuario { Matricula = "M001", Nombre = "Ana", Email = "a@test.com", PasswordHash = "x" };
        ctx.Usuarios.Add(usuario);
        await ctx.SaveChangesAsync();

        const string tokenCrudo = "token-de-prueba-expirado";
        ctx.RefreshTokens.Add(new RefreshToken
        {
            UsuarioId = usuario.Id,
            TokenHash = RefreshTokenGenerator.Hash(tokenCrudo),
            FechaCreacion = DateTime.Now.AddDays(-31),
            FechaExpiracion = DateTime.Now.AddDays(-1)
        });
        await ctx.SaveChangesAsync();

        var sut = NuevoSut(ctx);
        var (success, message, _) = await sut.RefrescarAsync(tokenCrudo);

        Assert.False(success);
        Assert.Contains("expirado", message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CerrarSesion_revoca_el_token_y_evita_refrescos_posteriores()
    {
        await using var ctx = NuevoContexto();
        var sut = NuevoSut(ctx);
        var (_, _, registro) = await sut.RegistrarAsync(NuevoRegistro("M001", "a@test.com"));

        var (logoutSuccess, _) = await sut.CerrarSesionAsync(registro!.RefreshToken);
        var (refrescarSuccess, _, _) = await sut.RefrescarAsync(registro.RefreshToken);

        Assert.True(logoutSuccess);
        Assert.False(refrescarSuccess);
    }
}
