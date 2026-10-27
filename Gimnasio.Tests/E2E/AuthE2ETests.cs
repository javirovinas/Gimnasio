using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Gimnasio.Dtos;

namespace Gimnasio.Tests.E2E;

[Collection(ColeccionApi.Nombre)]
public class AuthE2ETests
{
    private readonly ApiFixture _api;

    public AuthE2ETests(ApiFixture api) => _api = api;

    [Fact]
    public async Task El_primer_usuario_registrado_es_Admin_y_los_siguientes_Socio()
    {
        var admin = await _api.Admin.GetJsonAsync<PerfilUsuarioDto>("/api/usuarios/me");
        var socio = await _api.RegistrarAsync("socio");
        var perfilSocio = await socio.GetJsonAsync<PerfilUsuarioDto>("/api/usuarios/me");

        Assert.Equal("Admin", admin.Rol);
        Assert.Equal("Socio", perfilSocio.Rol);
    }

    [Fact]
    public async Task Registro_con_email_repetido_falla()
    {
        var socio = await _api.RegistrarAsync("dup");

        var respuesta = await _api.NuevoHttp().PostAsJsonAsync("/api/auth/registro", new
        {
            matricula = $"otra-{Guid.NewGuid():N}"[..20],
            nombre = "Otro",
            email = socio.Email,
            password = "clave1234"
        });

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Theory]
    [InlineData("no-es-un-email", "clave1234")]
    [InlineData("valido@e2e.test", "corta")]
    public async Task Registro_con_datos_invalidos_devuelve_400(string email, string password)
    {
        var respuesta = await _api.NuevoHttp().PostAsJsonAsync("/api/auth/registro", new
        {
            matricula = $"inv-{Guid.NewGuid():N}"[..20],
            nombre = "Inválido",
            email,
            password
        });

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task Login_correcto_y_con_contrasena_erronea()
    {
        var socio = await _api.RegistrarAsync("login");
        var http = _api.NuevoHttp();

        var ok = await http.PostAsJsonAsync("/api/auth/login", new { email = socio.Email, password = socio.Password });
        var mal = await http.PostAsJsonAsync("/api/auth/login", new { email = socio.Email, password = "incorrecta" });
        var inexistente = await http.PostAsJsonAsync("/api/auth/login", new { email = "nadie@e2e.test", password = "clave1234" });

        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var auth = await ok.LeerAsync<AuthRespuestaDto>();
        Assert.False(string.IsNullOrEmpty(auth!.Token));
        Assert.False(string.IsNullOrEmpty(auth.RefreshToken));
        Assert.True(auth.ExpiraEn > DateTime.UtcNow.AddMinutes(-5));
        Assert.Equal(HttpStatusCode.Unauthorized, mal.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, inexistente.StatusCode);
    }

    [Fact]
    public async Task Sin_token_o_con_token_invalido_devuelve_401()
    {
        var sinToken = await _api.NuevoHttp().GetAsync("/api/usuarios/me");

        var http = _api.NuevoHttp();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "esto.no.es-un-jwt");
        var tokenBasura = await http.GetAsync("/api/clases");

        Assert.Equal(HttpStatusCode.Unauthorized, sinToken.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, tokenBasura.StatusCode);
    }

    [Fact]
    public async Task Refresh_rota_el_token_y_el_antiguo_deja_de_servir()
    {
        var socio = await _api.RegistrarAsync("refresh");
        var http = _api.NuevoHttp();

        var primera = await http.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = socio.RefreshToken });
        var reuso = await http.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = socio.RefreshToken });

        Assert.Equal(HttpStatusCode.OK, primera.StatusCode);
        var nueva = await primera.LeerAsync<AuthRespuestaDto>();
        Assert.NotEqual(socio.RefreshToken, nueva!.RefreshToken);
        Assert.Equal(HttpStatusCode.Unauthorized, reuso.StatusCode);

        // El access token nuevo funciona.
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", nueva.Token);
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/api/usuarios/me")).StatusCode);
    }

    [Fact]
    public async Task Logout_revoca_el_refresh_token()
    {
        var socio = await _api.RegistrarAsync("logout");
        var http = _api.NuevoHttp();

        var logout = await http.PostAsJsonAsync("/api/auth/logout", new { refreshToken = socio.RefreshToken });
        var refresh = await http.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = socio.RefreshToken });

        Assert.Equal(HttpStatusCode.OK, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
    }
}
