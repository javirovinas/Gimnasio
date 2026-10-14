using Gimnasio.Auth;
using Gimnasio.Dtos;
using Gimnasio.Enums;
using Gimnasio.Interfaces;
using Gimnasio.Models;
using Gimnasio.Services;
using GymApi.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Gimnasio.Tests;

/// <summary>Stub de IJwtTokenService: no probamos la firma del JWT aquí, solo el rol asignado.</summary>
public class JwtTokenServiceFalso : IJwtTokenService
{
    public (string Token, DateTime ExpiraEn) GenerarToken(Usuario usuario) => ("token-falso", DateTime.UtcNow);
}

public class AuthServiceRolTests
{
    private static GimnasioDbContext NuevoContexto() =>
        new(new DbContextOptionsBuilder<GimnasioDbContext>()
            .UseInMemoryDatabase($"gym-auth-{Guid.NewGuid()}")
            .Options);

    private static IOptions<JwtSettings> SettingsPorDefecto() =>
        Options.Create(new JwtSettings { DiasExpiracionRefreshToken = 30 });

    private static AuthService NuevoSut(GimnasioDbContext ctx) =>
        new(ctx, new JwtTokenServiceFalso(), SettingsPorDefecto());

    private static RegistroDto NuevoRegistro(string matricula, string email) => new()
    {
        Matricula = matricula,
        Nombre = "Usuario de prueba",
        Email = email,
        Password = "clave-1234567"
    };

    [Fact]
    public async Task El_primer_usuario_registrado_se_convierte_en_Admin()
    {
        await using var ctx = NuevoContexto();
        var sut = NuevoSut(ctx);

        var (success, _, _) = await sut.RegistrarAsync(NuevoRegistro("M001", "primero@test.com"));

        Assert.True(success);
        Assert.Equal(Rol.Admin, ctx.Usuarios.Single().Rol);
    }

    [Fact]
    public async Task El_segundo_usuario_registrado_queda_como_Socio()
    {
        await using var ctx = NuevoContexto();
        var sut = NuevoSut(ctx);

        await sut.RegistrarAsync(NuevoRegistro("M001", "primero@test.com"));
        await sut.RegistrarAsync(NuevoRegistro("M002", "segundo@test.com"));

        var segundo = ctx.Usuarios.Single(u => u.Email == "segundo@test.com");
        Assert.Equal(Rol.Socio, segundo.Rol);
    }

    [Fact]
    public async Task No_permite_registrar_dos_usuarios_con_el_mismo_email()
    {
        await using var ctx = NuevoContexto();
        var sut = NuevoSut(ctx);

        await sut.RegistrarAsync(NuevoRegistro("M001", "dup@test.com"));
        var (success, message, _) = await sut.RegistrarAsync(NuevoRegistro("M002", "dup@test.com"));

        Assert.False(success);
        Assert.Contains("email", message, StringComparison.OrdinalIgnoreCase);
        Assert.Single(ctx.Usuarios);
    }
}
