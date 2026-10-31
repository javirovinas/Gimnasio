using Gimnasio.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace GymApi.Data;

public class GimnasioDbContext : DbContext
{
    public GimnasioDbContext(DbContextOptions<GimnasioDbContext> options) : base(options) { }

    public DbSet<Clase> Clases => Set<Clase>();
    public DbSet<Membresia> Membresias => Set<Membresia>();
    public DbSet<Bono> Bonos => Set<Bono>();
    public DbSet<Reserva> Reservas => Set<Reserva>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    /// <summary>
    /// Todas las fechas se guardan como hora de pared (sin zona horaria). Npgsql rechaza
    /// escribir un DateTime con Kind=Utc en una columna "timestamp without time zone"
    /// (puede llegar así desde el model binding de ASP.NET si un cliente manda una fecha
    /// con sufijo "Z", p. ej. Angular con Date.toISOString()). Esto solo retira la
    /// etiqueta Kind; no desplaza el reloj ni hace conversión de zona horaria.
    /// </summary>
    private sealed class DateTimeSinZonaConverter() : ValueConverter<DateTime, DateTime>(
        v => DateTime.SpecifyKind(v, DateTimeKind.Unspecified),
        v => DateTime.SpecifyKind(v, DateTimeKind.Unspecified));

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>().HaveColumnType("timestamp without time zone");
        configurationBuilder.Properties<DateTime>().HaveConversion<DateTimeSinZonaConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Los enums de negocio se persisten como texto legible en lugar de su valor ordinal:
        // así una reordenación del enum no corrompe los datos existentes.
        modelBuilder.Entity<Reserva>()
            .Property(r => r.EstadoReserva)
            .HasConversion<string>()
            .HasMaxLength(32);

        modelBuilder.Entity<Reserva>()
            .Property(r => r.TipoCreditoUsado)
            .HasConversion<string>()
            .HasMaxLength(32);

        modelBuilder.Entity<Membresia>()
            .Property(m => m.NombreMembresia)
            .HasConversion<string>()
            .HasMaxLength(32);

        modelBuilder.Entity<Usuario>()
            .Property(u => u.Rol)
            .HasConversion<string>()
            .HasMaxLength(16);

        // La membresía actual y, si se ha renovado antes de que acabe, la siguiente.
        modelBuilder.Entity<Usuario>()
            .HasMany(u => u.Membresias)
            .WithOne(m => m.Usuario)
            .HasForeignKey(m => m.UsuarioId);

        modelBuilder.Entity<Usuario>()
            .HasMany(u => u.Bonos)
            .WithOne(b => b.Usuario)
            .HasForeignKey(b => b.UsuarioId);

        modelBuilder.Entity<Usuario>()
            .HasMany(u => u.Reservas)
            .WithOne(r => r.Usuario)
            .HasForeignKey(r => r.UsuarioId);

        modelBuilder.Entity<Usuario>()
            .HasMany(u => u.RefreshTokens)
            .WithOne(rt => rt.Usuario)
            .HasForeignKey(rt => rt.UsuarioId);

        modelBuilder.Entity<RefreshToken>()
            .HasIndex(rt => rt.TokenHash)
            .IsUnique();

        modelBuilder.Entity<Usuario>()
            .HasIndex(u => u.Email)
            .IsUnique();

        modelBuilder.Entity<Usuario>()
            .HasIndex(u => u.Matricula)
            .IsUnique();

        modelBuilder.Entity<Clase>()
            .HasMany(c => c.Profesores)
            .WithMany(u => u.ClasesComoProfesor)
            .UsingEntity(j => j.ToTable("ClaseProfesor"));
    }
}
