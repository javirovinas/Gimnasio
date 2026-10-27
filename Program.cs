using System.Text;
using System.Text.Json.Serialization;
using Coravel;
using Gimnasio.Auth;
using Gimnasio.Interfaces;
using Gimnasio.Services;
using Gimnasio.Tasks;
using GymApi.Data;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

// --- Base de datos ---
builder.Services.AddDbContext<GimnasioDbContext>(options =>
{
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection"));

    // Falso positivo conocido de EF Core con HasConversion<string>() sobre enums: el
    // comparador de la conversión no es estable entre ejecuciones y EF cree que el
    // modelo cambió aunque el 'diff' real esté vacío (verificado con una migración de
    // prueba sin operaciones). Si en el futuro hay un cambio real sin migrar, "dotnet
    // ef migrations add" seguirá generando las operaciones correctas; esto solo evita
    // que el aviso se trate como error al arrancar o al hacer 'database update'.
    options.ConfigureWarnings(w => w.Ignore(RelationalEventId.PendingModelChangesWarning));
});

// --- Autenticación JWT ---
var jwtSettings = builder.Configuration.GetSection(JwtSettings.SeccionConfig).Get<JwtSettings>()
                  ?? throw new InvalidOperationException("Falta la sección de configuración 'Jwt'.");
if (string.IsNullOrWhiteSpace(jwtSettings.Key) || jwtSettings.Key.Length < 32)
    throw new InvalidOperationException("'Jwt:Key' no está configurada o es demasiado corta (mín. 32 caracteres). Defínela en user secrets o variables de entorno.");

builder.Services.Configure<JwtSettings>(builder.Configuration.GetSection(JwtSettings.SeccionConfig));
builder.Services.AddSingleton<IJwtTokenService, JwtTokenService>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtSettings.Issuer,
            ValidAudience = jwtSettings.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.Key)),
            ClockSkew = TimeSpan.FromMinutes(1)
        };
    });
builder.Services.AddAuthorization();

// --- CORS (cliente web en Gimnasio.Web) ---
var corsOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options =>
{
    options.AddPolicy("ClienteWeb", policy =>
    {
        if (corsOrigins.Length > 0)
            policy.WithOrigins(corsOrigins).AllowAnyHeader().AllowAnyMethod();
    });
});

// --- Servicios de dominio ---
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IReservaService, ReservaService>();
builder.Services.AddScoped<IUsuarioService, UsuarioService>();
builder.Services.AddScoped<IClaseService, ClaseService>();
builder.Services.AddScoped<IMembresiaService, MembresiaService>();
builder.Services.AddScoped<IBonoService, BonoService>();

// --- Tareas programadas ---
builder.Services.AddScheduler();
builder.Services.AddTransient<AperturaCalendarioTask>();

// --- API + Swagger ---
builder.Services.AddControllers()
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "API Gestión Gimnasio",
        Version = "v1",
        Description = "API REST para gestionar reservas, membresías y aforos"
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Introduce el token JWT (sin el prefijo 'Bearer')."
    });
    options.AddSecurityRequirement(doc => new OpenApiSecurityRequirement
    {
        { new OpenApiSecuritySchemeReference("Bearer", doc, null), new List<string>() }
    });
});

var app = builder.Build();

app.Services.UseScheduler(scheduler =>
{
    scheduler.Schedule<AperturaCalendarioTask>()
         .DailyAt(0, 0)
         .Friday();
});

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "API Gestión Gimnasio v1");
    });
}

app.UseHttpsRedirection();

app.UseCors("ClienteWeb");

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();

// Expone Program a WebApplicationFactory en los tests E2E (Gimnasio.Tests/E2E).
public partial class Program { }
