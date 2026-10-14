using Gimnasio.Dtos;
using Gimnasio.Interfaces;
using Gimnasio.Models;
using GymApi.Data;
using Microsoft.EntityFrameworkCore;

namespace Gimnasio.Services
{
    public class BonoService : IBonoService
    {
        private readonly GimnasioDbContext _context;

        public BonoService(GimnasioDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<BonoResumenDto>> ListarPorUsuarioAsync(int usuarioId) =>
            await _context.Bonos
                .Where(b => b.UsuarioId == usuarioId)
                .OrderByDescending(b => b.FechaCaducidad)
                .Select(b => new BonoResumenDto
                {
                    Id = b.Id,
                    UsuarioId = b.UsuarioId,
                    SesionesDisponibles = b.SesionesDisponibles,
                    FechaCaducidad = b.FechaCaducidad
                })
                .ToListAsync();

        public async Task<(bool Success, string Message, BonoResumenDto? Bono)> CrearAsync(CrearBonoDto dto)
        {
            if (!await _context.Usuarios.AnyAsync(u => u.Id == dto.UsuarioId))
                return (false, "Usuario no encontrado", null);

            // Membresía y bono son excluyentes hacia delante: si ya tiene una membresía activa
            // no se le puede dar de alta un bono nuevo. Lo contrario sí está permitido (un
            // usuario puede pasar a tener membresía con sesiones de un bono anterior todavía
            // pendientes de gastar), así que esta comprobación no existe en MembresiaService.
            var ahora = DateTime.Now;
            bool tieneMembresiaActiva = await _context.Membresias.AnyAsync(m =>
                m.UsuarioId == dto.UsuarioId && m.FechaInicioPeriodo <= ahora && m.FechaFinPeriodo >= ahora);
            if (tieneMembresiaActiva)
                return (false, "El usuario ya tiene una membresía activa; no se le puede asignar un bono", null);

            var bono = new Bono
            {
                UsuarioId = dto.UsuarioId,
                SesionesDisponibles = dto.SesionesDisponibles,
                FechaCaducidad = dto.FechaCaducidad
            };

            _context.Bonos.Add(bono);
            await _context.SaveChangesAsync();

            return (true, "Bono creado", new BonoResumenDto
            {
                Id = bono.Id,
                UsuarioId = bono.UsuarioId,
                SesionesDisponibles = bono.SesionesDisponibles,
                FechaCaducidad = bono.FechaCaducidad
            });
        }

        public async Task<(bool Success, string Message)> ActualizarAsync(int id, ActualizarBonoDto dto)
        {
            var bono = await _context.Bonos.FindAsync(id);
            if (bono == null) return (false, "Bono no encontrado");

            if (dto.SesionesDisponibles is { } sesiones) bono.SesionesDisponibles = sesiones;
            if (dto.FechaCaducidad is { } caducidad) bono.FechaCaducidad = caducidad;

            await _context.SaveChangesAsync();
            return (true, "Bono actualizado");
        }

        public async Task<(bool Success, string Message)> EliminarAsync(int id)
        {
            var bono = await _context.Bonos.FindAsync(id);
            if (bono == null) return (false, "Bono no encontrado");

            _context.Bonos.Remove(bono);
            await _context.SaveChangesAsync();
            return (true, "Bono eliminado");
        }
    }
}
