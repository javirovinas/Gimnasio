using Gimnasio.Enums;
using Gimnasio.Models;
using Gimnasio.Tasks;
using GymApi.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Gimnasio.Tests;

public class AperturaCalendarioTaskTests
{
    // Viernes: la tarea abre la semana del lunes 2 al sábado 7 de noviembre de 2026.
    private static readonly DateTime Viernes = new(2026, 10, 30);
    private static readonly DateTime LunesSiguiente930 = new(2026, 11, 2, 9, 30, 0);

    private static GimnasioDbContext NuevoContexto() =>
        new(new DbContextOptionsBuilder<GimnasioDbContext>()
            .UseInMemoryDatabase($"gym-apertura-{Guid.NewGuid()}")
            .Options);

    private static Usuario NuevoUsuario(string nombre, Rol rol) =>
        new() { Matricula = nombre, Nombre = nombre, Email = $"{nombre}@test.com", PasswordHash = "x", Rol = rol };

    private static async Task<Clase> ClaseCreadaAsync(GimnasioDbContext ctx, DateTime fechaHora) =>
        await ctx.Clases.Include(c => c.Profesores).SingleAsync(c => c.FechaHora == fechaHora);

    [Fact]
    public async Task Copia_los_profesores_de_la_misma_clase_de_la_semana_anterior()
    {
        await using var ctx = NuevoContexto();
        var ana = NuevoUsuario("ana", Rol.Profesor);
        var luis = NuevoUsuario("luis", Rol.Profesor);
        ctx.Clases.Add(new Clase { FechaHora = LunesSiguiente930.AddDays(-7), AforoMaximo = 5, Profesores = [ana, luis] });
        await ctx.SaveChangesAsync();
        var logger = new LoggerDePrueba();

        await new AperturaCalendarioTask(ctx, logger).AbrirSemanaSiguienteAsync(Viernes);

        var clase = await ClaseCreadaAsync(ctx, LunesSiguiente930);
        Assert.Equal(["ana", "luis"], clase.Profesores.Select(p => p.Nombre).OrderBy(n => n));
        // Solo avisa de los huecos sin clase previa: todos menos este.
        Assert.Equal(await ctx.Clases.CountAsync(c => c.FechaHora > Viernes) - 1, logger.Avisos.Count);
    }

    [Fact]
    public async Task Sin_clase_la_semana_anterior_la_crea_sin_profesor_y_avisa()
    {
        await using var ctx = NuevoContexto();
        var logger = new LoggerDePrueba();

        await new AperturaCalendarioTask(ctx, logger).AbrirSemanaSiguienteAsync(Viernes);

        var clase = await ClaseCreadaAsync(ctx, LunesSiguiente930);
        Assert.Empty(clase.Profesores);
        // Un aviso por cada clase creada (la semana tiene 56 huecos).
        Assert.Equal(await ctx.Clases.CountAsync(), logger.Avisos.Count);
        Assert.All(logger.Avisos, a => Assert.Contains("sin profesor", a));
    }

    [Fact]
    public async Task No_copia_a_quien_ya_no_es_profesor()
    {
        await using var ctx = NuevoContexto();
        var activa = NuevoUsuario("activa", Rol.Profesor);
        var revocado = NuevoUsuario("revocado", Rol.Socio);
        var soloRevocado = NuevoUsuario("solorevocado", Rol.Socio);
        ctx.Clases.AddRange(
            new Clase { FechaHora = LunesSiguiente930.AddDays(-7), AforoMaximo = 5, Profesores = [activa, revocado] },
            new Clase { FechaHora = LunesSiguiente930.AddDays(-7).AddHours(1), AforoMaximo = 5, Profesores = [soloRevocado] });
        await ctx.SaveChangesAsync();

        await new AperturaCalendarioTask(ctx, new LoggerDePrueba()).AbrirSemanaSiguienteAsync(Viernes);

        Assert.Equal("activa", Assert.Single((await ClaseCreadaAsync(ctx, LunesSiguiente930)).Profesores).Nombre);
        Assert.Empty((await ClaseCreadaAsync(ctx, LunesSiguiente930.AddHours(1))).Profesores);
    }

    [Fact]
    public async Task Ejecutarla_dos_veces_no_duplica_clases()
    {
        await using var ctx = NuevoContexto();
        var tarea = new AperturaCalendarioTask(ctx, new LoggerDePrueba());

        await tarea.AbrirSemanaSiguienteAsync(Viernes);
        int primeraVez = await ctx.Clases.CountAsync();
        await tarea.AbrirSemanaSiguienteAsync(Viernes);

        Assert.Equal(primeraVez, await ctx.Clases.CountAsync());
        Assert.True(primeraVez > 0);
    }

    private sealed class LoggerDePrueba : ILogger<AperturaCalendarioTask>
    {
        public List<string> Avisos { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Warning) Avisos.Add(formatter(state, exception));
        }
    }
}
