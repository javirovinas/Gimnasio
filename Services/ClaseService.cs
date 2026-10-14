using Gimnasio.Dtos;
using Gimnasio.Enums;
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

        public async Task<IEnumerable<ClaseResumenDto>> ListarAsync(bool soloFuturas)
        {
            var query = _context.Clases.Include(c => c.Reservas).Include(c => c.Profesores).AsQueryable();
            if (soloFuturas)
            {
                var ahora = DateTime.Now;
                query = query.Where(c => c.FechaHora >= ahora);
            }
            var clases = await query.OrderBy(c => c.FechaHora).ToListAsync();
            return clases.Select(MapResumen);
        }

        public async Task<ClaseResumenDto?> ObtenerAsync(int id)
        {
            var clase = await _context.Clases
                .Include(c => c.Reservas)
                .Include(c => c.Profesores)
                .FirstOrDefaultAsync(c => c.Id == id);
            return clase == null ? null : MapResumen(clase);
        }

        public async Task<(bool Success, string Message, ClaseResumenDto? Clase)> CrearAsync(CrearClaseDto dto)
        {
            var (success, message, profesores) = await ValidarProfesoresAsync(dto.ProfesorIds);
            if (!success) return (false, message, null);

            var clase = new Clase
            {
                FechaHora = dto.FechaHora,
                AforoMaximo = dto.AforoMaximo,
                DuracionMinutos = dto.DuracionMinutos,
                Profesores = profesores
            };

            _context.Clases.Add(clase);
            await _context.SaveChangesAsync();
            return (true, "Clase creada", MapResumen(clase));
        }

        public async Task<(bool Success, string Message)> ActualizarAsync(int id, ActualizarClaseDto dto)
        {
            var clase = await _context.Clases
                .Include(c => c.Reservas)
                .Include(c => c.Profesores)
                .FirstOrDefaultAsync(c => c.Id == id);
            if (clase == null) return (false, "Clase no encontrada");

            int reservasActivas = clase.Reservas.Count(r => r.EstadoReserva == EstadoReserva.Activa);
            if (dto.AforoMaximo is int nuevoAforo)
            {
                if (nuevoAforo < reservasActivas)
                    return (false, $"El aforo no puede ser menor que las {reservasActivas} reservas activas");
                clase.AforoMaximo = nuevoAforo;
            }
            if (dto.FechaHora is DateTime nuevaFecha) clase.FechaHora = nuevaFecha;
            if (dto.DuracionMinutos is int nuevaDuracion) clase.DuracionMinutos = nuevaDuracion;

            if (dto.ProfesorIds != null)
            {
                var (success, message, profesores) = await ValidarProfesoresAsync(dto.ProfesorIds);
                if (!success) return (false, message);
                clase.Profesores.Clear();
                foreach (var profesor in profesores) clase.Profesores.Add(profesor);
            }

            await _context.SaveChangesAsync();
            return (true, "Clase actualizada");
        }

        public async Task<(bool Success, string Message)> EliminarAsync(int id)
        {
            var clase = await _context.Clases.Include(c => c.Reservas).FirstOrDefaultAsync(c => c.Id == id);
            if (clase == null) return (false, "Clase no encontrada");
            if (clase.Reservas.Any(r => r.EstadoReserva == EstadoReserva.Activa))
                return (false, "No se puede eliminar una clase con reservas activas");

            _context.Clases.Remove(clase);
            await _context.SaveChangesAsync();
            return (true, "Clase eliminada");
        }

        private async Task<(bool Success, string Message, List<Usuario> Profesores)> ValidarProfesoresAsync(List<int> profesorIds)
        {
            if (profesorIds.Count == 0)
                return (false, "La clase necesita al menos un profesor asignado", []);

            var idsUnicos = profesorIds.Distinct().ToList();
            var usuarios = await _context.Usuarios.Where(u => idsUnicos.Contains(u.Id)).ToListAsync();

            if (usuarios.Count != idsUnicos.Count)
                return (false, "Alguno de los profesores indicados no existe", []);

            if (usuarios.Any(u => u.Rol != Rol.Profesor))
                return (false, "Alguno de los usuarios indicados no tiene rol de Profesor", []);

            return (true, string.Empty, usuarios);
        }

        private static ClaseResumenDto MapResumen(Clase clase)
        {
            int ocupadas = clase.Reservas.Count(r => r.EstadoReserva == EstadoReserva.Activa);
            return new ClaseResumenDto
            {
                Id = clase.Id,
                FechaHora = clase.FechaHora,
                DuracionMinutos = clase.DuracionMinutos,
                AforoMaximo = clase.AforoMaximo,
                PlazasOcupadas = ocupadas,
                PlazasDisponibles = clase.AforoMaximo - ocupadas,
                Profesores = clase.Profesores.Select(p => new ProfesorResumenDto { Id = p.Id, Nombre = p.Nombre }).ToList()
            };
        }
    }
}
