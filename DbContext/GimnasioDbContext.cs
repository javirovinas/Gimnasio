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

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Configuraciones adicionales si se requieren (ej. índices o precisión de fechas)
        modelBuilder.Entity<Clase>().Property(c => c.FechaHora).HasColumnType("timestamp without time zone");
        modelBuilder.Entity<Reserva>().Property(r => r.FechaReserva).HasColumnType("timestamp without time zone");
    }
}
