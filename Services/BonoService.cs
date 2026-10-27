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

        public async Task<IEnumerable<BonoResumenDto>> ListarPorUsuarioAsync(int usuarioId)
        {
            if (await ColaCreditos.ActivarEnEsperaAsync(_context, usuarioId, DateTime.Now))
                await _context.SaveChangesAsync();

            return await _context.Bonos
                .Where(b => b.UsuarioId == usuarioId)
                .OrderByDescending(b => b.FechaCaducidad)
                .Select(b => new BonoResumenDto
                {
                    Id = b.Id,
                    UsuarioId = b.UsuarioId,
                    SesionesDisponibles = b.SesionesDisponibles,
                    FechaCaducidad = b.FechaCaducidad,
                    EnEspera = b.EnEspera
                })
                .ToListAsync();
        }

        public async Task<(bool Success, string Message, BonoResumenDto? Bono)> CrearAsync(CrearBonoDto dto)
        {
            if (!await _context.Usuarios.AnyAsync(u => u.Id == dto.UsuarioId))
                return (false, "Usuario no encontrado", null);

            // Con una membresía por gastar, el bono queda en espera hasta que se agote (ver ColaCreditos).
            var ahora = DateTime.Now;
            bool enEspera = await ColaCreditos.BonoNuevoDebeEsperarAsync(_context, dto.UsuarioId, ahora);

            var bono = new Bono
            {
                UsuarioId = dto.UsuarioId,
                SesionesDisponibles = dto.SesionesDisponibles,
                FechaCaducidad = dto.FechaCaducidad,
                FechaAlta = ahora,
                EnEspera = enEspera
            };

            _context.Bonos.Add(bono);
            await _context.SaveChangesAsync();

            return (true, enEspera ? "Bono creado en espera: se empezará a usar cuando se agote la membresía" : "Bono creado",
                new BonoResumenDto
                {
                    Id = bono.Id,
                    UsuarioId = bono.UsuarioId,
                    SesionesDisponibles = bono.SesionesDisponibles,
                    FechaCaducidad = bono.FechaCaducidad,
                    EnEspera = bono.EnEspera
                });
        }

        public async Task<(bool Success, string Message)> ActualizarAsync(int id, ActualizarBonoDto dto)
        {
            var bono = await _context.Bonos.FindAsync(id);
            if (bono == null) return (false, "Bono no encontrado");

            if (dto.SesionesDisponibles is { } sesiones) bono.SesionesDisponibles = sesiones;
            if (dto.FechaCaducidad is { } caducidad) bono.FechaCaducidad = caducidad;

            // Si se ha dejado a 0 sesiones, la membresía que esperaba arranca ya.
            await ColaCreditos.ActivarEnEsperaAsync(_context, bono.UsuarioId, DateTime.Now);
            await _context.SaveChangesAsync();
            return (true, "Bono actualizado");
        }

        public async Task<(bool Success, string Message)> EliminarAsync(int id)
        {
            var bono = await _context.Bonos.FindAsync(id);
            if (bono == null) return (false, "Bono no encontrado");

            _context.Bonos.Remove(bono);
            await _context.SaveChangesAsync();

            if (await ColaCreditos.ActivarEnEsperaAsync(_context, bono.UsuarioId, DateTime.Now))
                await _context.SaveChangesAsync();
            return (true, "Bono eliminado");
        }
    }
}
