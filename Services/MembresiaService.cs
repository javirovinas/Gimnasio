using Gimnasio.Dtos;
using Gimnasio.Interfaces;
using Gimnasio.Models;
using GymApi.Data;
using Microsoft.EntityFrameworkCore;

namespace Gimnasio.Services
{
    public class MembresiaService : IMembresiaService
    {
        private readonly GimnasioDbContext _context;

        public MembresiaService(GimnasioDbContext context)
        {
            _context = context;
        }

        public async Task<MembresiaResumenDto?> ObtenerPorUsuarioAsync(int usuarioId)
        {
            var membresia = await _context.Membresias.FirstOrDefaultAsync(m => m.UsuarioId == usuarioId);
            return membresia == null ? null : MapResumen(membresia);
        }

        public async Task<(bool Success, string Message, MembresiaResumenDto? Membresia)> CrearAsync(CrearMembresiaDto dto)
        {
            if (!await _context.Usuarios.AnyAsync(u => u.Id == dto.UsuarioId))
                return (false, "Usuario no encontrado", null);

            if (await _context.Membresias.AnyAsync(m => m.UsuarioId == dto.UsuarioId))
                return (false, "El usuario ya tiene una membresía", null);

            if (dto.FechaFinPeriodo <= dto.FechaInicioPeriodo)
                return (false, "La fecha de fin debe ser posterior a la de inicio", null);

            var membresia = new Membresia
            {
                UsuarioId = dto.UsuarioId,
                NombreMembresia = dto.NombreMembresia,
                EsIlimitada = dto.EsIlimitada,
                CreditosTotalesPeriodo = dto.EsIlimitada ? null : dto.CreditosTotalesPeriodo,
                CreditosDisponibles = dto.EsIlimitada ? null : dto.CreditosTotalesPeriodo,
                FechaInicioPeriodo = dto.FechaInicioPeriodo,
                FechaFinPeriodo = dto.FechaFinPeriodo
            };

            _context.Membresias.Add(membresia);
            await _context.SaveChangesAsync();
            return (true, "Membresía creada", MapResumen(membresia));
        }

        public async Task<(bool Success, string Message)> ActualizarAsync(int id, ActualizarMembresiaDto dto)
        {
            var membresia = await _context.Membresias.FindAsync(id);
            if (membresia == null) return (false, "Membresía no encontrada");

            if (dto.NombreMembresia is { } nombre) membresia.NombreMembresia = nombre;
            if (dto.EsIlimitada is { } ilimitada) membresia.EsIlimitada = ilimitada;
            if (dto.CreditosTotalesPeriodo is { } totales) membresia.CreditosTotalesPeriodo = totales;
            if (dto.CreditosDisponibles is { } disponibles) membresia.CreditosDisponibles = disponibles;
            if (dto.FechaInicioPeriodo is { } inicio) membresia.FechaInicioPeriodo = inicio;
            if (dto.FechaFinPeriodo is { } fin) membresia.FechaFinPeriodo = fin;

            if (membresia.FechaFinPeriodo <= membresia.FechaInicioPeriodo)
                return (false, "La fecha de fin debe ser posterior a la de inicio");

            await _context.SaveChangesAsync();
            return (true, "Membresía actualizada");
        }

        public async Task<(bool Success, string Message)> EliminarAsync(int id)
        {
            var membresia = await _context.Membresias.FindAsync(id);
            if (membresia == null) return (false, "Membresía no encontrada");

            _context.Membresias.Remove(membresia);
            await _context.SaveChangesAsync();
            return (true, "Membresía eliminada");
        }

        private static MembresiaResumenDto MapResumen(Membresia m) => new()
        {
            Id = m.Id,
            UsuarioId = m.UsuarioId,
            EsIlimitada = m.EsIlimitada,
            NombreMembresia = m.NombreMembresia,
            CreditosTotalesPeriodo = m.CreditosTotalesPeriodo,
            CreditosDisponibles = m.CreditosDisponibles,
            FechaInicioPeriodo = m.FechaInicioPeriodo,
            FechaFinPeriodo = m.FechaFinPeriodo
        };
    }
}
