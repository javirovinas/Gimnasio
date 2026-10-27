using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Gimnasio.Dtos;
using GymApi.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace Gimnasio.Tests.E2E;

/// <summary>
/// Batería E2E: la API completa (Program.cs real: JWT, roles, validación, JSON, controllers)
/// en memoria con WebApplicationFactory, contra un Postgres desechable en Docker.
/// La BD empieza vacía, así que el primer registro es el Admin (regla de arranque); a
/// continuación se registra un Profesor y el Admin lo promociona. Requiere Docker.
/// </summary>
public class ApiFixture : IAsyncLifetime
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:16-alpine")
        .WithDatabase("gimnasio_e2e")
        .WithUsername("test")
        .WithPassword("test")
        .Build();

    private WebApplicationFactory<Program> _factory = null!;

    public ClienteApi Admin { get; private set; } = null!;
    public ClienteApi Profesor { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            // "Testing" para no cargar los user secrets de Development.
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:DefaultConnection", _container.GetConnectionString());
            builder.UseSetting("Jwt:Key", "clave-de-pruebas-e2e-de-al-menos-32-caracteres");
        });

        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<GimnasioDbContext>();
            await context.Database.MigrateAsync();
        }

        Admin = await RegistrarAsync("admin");
        var profesor = await RegistrarAsync("profe");
        var respuesta = await Admin.PutJsonAsync($"/api/usuarios/{profesor.UsuarioId}/rol", new { rol = "Profesor" });
        respuesta.EnsureSuccessStatusCode();
        // El rol va en el JWT: hay que volver a entrar para obtener un token de Profesor.
        Profesor = await LoginAsync(profesor.Email, profesor.Password);
    }

    public async Task DisposeAsync()
    {
        await _factory.DisposeAsync();
        await _container.DisposeAsync();
    }

    public HttpClient NuevoHttp() => _factory.CreateClient();

    public async Task<ClienteApi> RegistrarAsync(string prefijo, string password = "clave1234")
    {
        var sufijo = Guid.NewGuid().ToString("N")[..8];
        var email = $"{prefijo}-{sufijo}@e2e.test";
        var http = NuevoHttp();
        var respuesta = await http.PostAsJsonAsync("/api/auth/registro", new
        {
            matricula = $"{prefijo}-{sufijo}",
            nombre = $"Usuario {prefijo}",
            telefono = "600000000",
            email,
            password
        });
        respuesta.EnsureSuccessStatusCode();
        var auth = (await respuesta.Content.ReadFromJsonAsync<AuthRespuestaDto>(Json))!;
        return await ClienteApi.CrearAsync(http, auth, email, password);
    }

    public async Task<ClienteApi> LoginAsync(string email, string password)
    {
        var http = NuevoHttp();
        var respuesta = await http.PostAsJsonAsync("/api/auth/login", new { email, password });
        respuesta.EnsureSuccessStatusCode();
        var auth = (await respuesta.Content.ReadFromJsonAsync<AuthRespuestaDto>(Json))!;
        return await ClienteApi.CrearAsync(http, auth, email, password);
    }

    // --- Atajos de gestión (como Admin) ---

    public async Task<ClaseResumenDto> CrearClaseAsync(DateTime fechaHora, int aforo = 5)
    {
        var respuesta = await Admin.PostJsonAsync("/api/clases", new
        {
            fechaHora = Fecha(fechaHora),
            aforoMaximo = aforo,
            duracionMinutos = 60,
            profesorIds = new[] { Profesor.UsuarioId }
        });
        respuesta.EnsureSuccessStatusCode();
        return (await respuesta.LeerAsync<ClaseResumenDto>())!;
    }

    public async Task<BonoResumenDto> DarBonoAsync(int usuarioId, int sesiones, int diasValidez = 30)
    {
        var respuesta = await Admin.PostJsonAsync("/api/bonos", new
        {
            usuarioId,
            sesionesDisponibles = sesiones,
            fechaCaducidad = Fecha(DateTime.Now.AddDays(diasValidez))
        });
        respuesta.EnsureSuccessStatusCode();
        return (await respuesta.LeerAsync<BonoResumenDto>())!;
    }

    public async Task<MembresiaResumenDto> DarMembresiaAsync(int usuarioId, int? creditos, int dias = 30)
    {
        bool ilimitada = creditos is null;
        var respuesta = await Admin.PostJsonAsync("/api/membresias", new
        {
            usuarioId,
            nombreMembresia = ilimitada ? "MemIlimitada" : "MemFit",
            esIlimitada = ilimitada,
            creditosTotalesPeriodo = creditos,
            fechaInicioPeriodo = Fecha(DateTime.Now.AddMinutes(-1)),
            fechaFinPeriodo = Fecha(DateTime.Now.AddDays(dias))
        });
        respuesta.EnsureSuccessStatusCode();
        return (await respuesta.LeerAsync<MembresiaResumenDto>())!;
    }

    /// <summary>
    /// Hora de pared local sin zona, como hace el cliente web (fechaLocalIso): la API trabaja
    /// con timestamp without time zone.
    /// </summary>
    public static string Fecha(DateTime fecha) => fecha.ToString("yyyy-MM-ddTHH:mm:ss");
}

[CollectionDefinition(Nombre)]
public class ColeccionApi : ICollectionFixture<ApiFixture>
{
    public const string Nombre = "API E2E";
}

/// <summary>Un usuario autenticado: su HttpClient lleva ya el Bearer.</summary>
public sealed class ClienteApi
{
    public HttpClient Http { get; }
    public int UsuarioId { get; private init; }
    public string Email { get; }
    public string Password { get; }
    public string RefreshToken { get; }

    private ClienteApi(HttpClient http, string email, string password, string refreshToken)
    {
        Http = http;
        Email = email;
        Password = password;
        RefreshToken = refreshToken;
    }

    public static async Task<ClienteApi> CrearAsync(HttpClient http, AuthRespuestaDto auth, string email, string password)
    {
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        var perfil = await http.GetFromJsonAsync<PerfilUsuarioDto>("/api/usuarios/me", ApiFixture.Json);
        return new ClienteApi(http, email, password, auth.RefreshToken) { UsuarioId = perfil!.Id };
    }

    public Task<HttpResponseMessage> GetAsync(string url) => Http.GetAsync(url);
    public Task<HttpResponseMessage> DeleteAsync(string url) => Http.DeleteAsync(url);
    public Task<HttpResponseMessage> PostJsonAsync(string url, object cuerpo) => Http.PostAsJsonAsync(url, cuerpo);
    public Task<HttpResponseMessage> PutJsonAsync(string url, object cuerpo) => Http.PutAsJsonAsync(url, cuerpo);

    public async Task<T> GetJsonAsync<T>(string url)
    {
        var respuesta = await Http.GetAsync(url);
        respuesta.EnsureSuccessStatusCode();
        return (await respuesta.LeerAsync<T>())!;
    }

    public Task<HttpResponseMessage> ReservarAsync(int claseId) => PostJsonAsync("/api/reservas", new { claseId });
    public Task<HttpResponseMessage> CancelarAsync(int reservaId) => Http.PostAsync($"/api/reservas/{reservaId}/cancelar", null);
}

public static class RespuestaExtensions
{
    public static Task<T?> LeerAsync<T>(this HttpResponseMessage respuesta) =>
        respuesta.Content.ReadFromJsonAsync<T>(ApiFixture.Json);

    public static async Task<string> MensajeAsync(this HttpResponseMessage respuesta)
    {
        var cuerpo = await respuesta.Content.ReadAsStringAsync();
        if (string.IsNullOrWhiteSpace(cuerpo)) return string.Empty;
        try
        {
            using var doc = JsonDocument.Parse(cuerpo);
            return doc.RootElement.TryGetProperty("mensaje", out var m) ? m.GetString() ?? cuerpo : cuerpo;
        }
        catch (JsonException)
        {
            return cuerpo;
        }
    }
}
