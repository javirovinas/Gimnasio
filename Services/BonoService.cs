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

        public async Task<IEnumerable<Bono>> ListarPorUsuarioAsync(int usuarioId) =>
            await _context.Bonos
                .Where(b => b.UsuarioId == usuarioId)
                .OrderByDescending(b => b.FechaCaducidad)
                .ToListAsync();

        public async Task<(bool Success, string Message, Bono? Bono)> CrearAsync(CrearBonoDto dto)
        {
            if (!await _context.Usuarios.AnyAsync(u => u.Id == dto.UsuarioId))
                return (false, "Usuario no encontrado", null);

            var bono = new Bono
            {
                UsuarioId = dto.UsuarioId,
                SesionesDisponibles = dto.SesionesDisponibles,
                FechaCaducidad = dto.FechaCaducidad
            };

            _context.Bonos.Add(bono);
            await _context.SaveChangesAsync();
            return (true, "Bono creado", bono);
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
