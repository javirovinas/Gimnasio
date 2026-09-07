using Gimnasio.Dtos;
using Gimnasio.Interfaces;
using Gimnasio.Models;
using GymApi.Data;
using Microsoft.EntityFrameworkCore;

namespace Gimnasio.Services
{
    public class ClaseService : IClaseService
    {
        private readonly GimnasioDbContext _context;

        public ClaseService(GimnasioDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<Clase>> ListarAsync(bool soloFuturas)
        {
            var query = _context.Clases.Include(c => c.Reservas).AsQueryable();
            if (soloFuturas)
            {
                var ahora = DateTime.Now;
                query = query.Where(c => c.FechaHora >= ahora);
            }
            return await query.OrderBy(c => c.FechaHora).ToListAsync();
        }

        public async Task<Clase?> ObtenerAsync(int id) =>
            await _context.Clases.Include(c => c.Reservas).FirstOrDefaultAsync(c => c.Id == id);

        public async Task<Clase> CrearAsync(CrearClaseDto dto)
        {
            var clase = new Clase { FechaHora = dto.FechaHora, AforoMaximo = dto.AforoMaximo };
            _context.Clases.Add(clase);
            await _context.SaveChangesAsync();
            return clase;
        }

        public async Task<(bool Success, string Message)> ActualizarAsync(int id, ActualizarClaseDto dto)
        {
            var clase = await _context.Clases.Include(c => c.Reservas).FirstOrDefaultAsync(c => c.Id == id);
            if (clase == null) return (false, "Clase no encontrada");

            int reservasActivas = clase.Reservas.Count(r => r.EstadoReserva == Enums.EstadoReserva.Activa);
            if (dto.AforoMaximo is int nuevoAforo)
            {
                if (nuevoAforo < reservasActivas)
                    return (false, $"El aforo no puede ser menor que las {reservasActivas} reservas activas");
                clase.AforoMaximo = nuevoAforo;
            }
            if (dto.FechaHora is DateTime nuevaFecha) clase.FechaHora = nuevaFecha;

            await _context.SaveChangesAsync();
            return (true, "Clase actualizada");
        }

        public async Task<(bool Success, string Message)> EliminarAsync(int id)
        {
            var clase = await _context.Clases.Include(c => c.Reservas).FirstOrDefaultAsync(c => c.Id == id);
            if (clase == null) return (false, "Clase no encontrada");
            if (clase.Reservas.Any(r => r.EstadoReserva == Enums.EstadoReserva.Activa))
                return (false, "No se puede eliminar una clase con reservas activas");

            _context.Clases.Remove(clase);
            await _context.SaveChangesAsync();
            return (true, "Clase eliminada");
        }
    }
}
