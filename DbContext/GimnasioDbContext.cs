using Gimnasio.Models;
using Microsoft.EntityFrameworkCore;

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

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Todas las fechas se guardan como hora de pared (sin zona horaria). Las clases del
        // gimnasio son horario local; el código usa DateTime.Now de forma consistente.
        configurationBuilder.Properties<DateTime>().HaveColumnType("timestamp without time zone");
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

        // Un usuario tiene como mucho una membresía.
        modelBuilder.Entity<Usuario>()
            .HasOne(u => u.Membresia)
            .WithOne(m => m.Usuario)
            .HasForeignKey<Membresia>(m => m.UsuarioId);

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
    }
}
