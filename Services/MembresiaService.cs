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
            if (await ColaCreditos.ActivarEnEsperaAsync(_context, usuarioId, DateTime.Now))
                await _context.SaveChangesAsync();

            var membresias = await _context.Membresias.Where(m => m.UsuarioId == usuarioId).ToListAsync();
            var actual = ColaCreditos.MembresiaActual(membresias, DateTime.Now);
            if (actual == null) return null;

            var dto = MapResumen(actual);
            if (ColaCreditos.Renovacion(membresias, DateTime.Now) is { } renovacion) dto.Renovacion = MapResumen(renovacion);
            return dto;
        }

        public async Task<(bool Success, string Message, MembresiaResumenDto? Membresia)> CrearAsync(CrearMembresiaDto dto)
        {
            if (!await _context.Usuarios.AnyAsync(u => u.Id == dto.UsuarioId))
                return (false, "Usuario no encontrado", null);

            if (dto.FechaFinPeriodo <= dto.FechaInicioPeriodo)
                return (false, "La fecha de fin debe ser posterior a la de inicio", null);

            var ahora = DateTime.Now;
            await ColaCreditos.ActivarEnEsperaAsync(_context, dto.UsuarioId, ahora);
            var membresias = await _context.Membresias.Where(m => m.UsuarioId == dto.UsuarioId).ToListAsync();
            var actual = ColaCreditos.MembresiaActual(membresias, ahora);

            if (ColaCreditos.Renovacion(membresias, ahora) != null)
                return (false, "El usuario ya tiene una renovación pendiente", null);
            if (actual is { EnEspera: true })
                return (false, "El usuario ya tiene una membresía en espera de que se agote su bono", null);

            var inicio = dto.FechaInicioPeriodo;
            var fin = dto.FechaFinPeriodo;
            bool renovacion = actual != null && actual.FechaFinPeriodo >= ahora;
            if (renovacion)
            {
                // Renovación antes de que acabe el periodo actual: empieza cuando termine, con la
                // duración indicada. Hasta entonces se siguen gastando los créditos de la actual.
                if (inicio < actual!.FechaFinPeriodo)
                {
                    fin = actual.FechaFinPeriodo + (fin - inicio);
                    inicio = actual.FechaFinPeriodo;
                }
            }
            else if (actual != null)
            {
                // La caducada se sustituye por la nueva.
                _context.Membresias.Remove(actual);
            }

            // Con un bono por gastar, la membresía queda en espera: su periodo arrancará cuando
            // el bono se agote, conservando la duración indicada (ver ColaCreditos).
            bool enEspera = !renovacion && await ColaCreditos.MembresiaNuevaDebeEsperarAsync(_context, dto.UsuarioId, ahora);

            var membresia = new Membresia
            {
                UsuarioId = dto.UsuarioId,
                NombreMembresia = dto.NombreMembresia,
                EsIlimitada = dto.EsIlimitada,
                CreditosTotalesPeriodo = dto.EsIlimitada ? null : dto.CreditosTotalesPeriodo,
                CreditosDisponibles = dto.EsIlimitada ? null : dto.CreditosTotalesPeriodo,
                FechaInicioPeriodo = inicio,
                FechaFinPeriodo = fin,
                EnEspera = enEspera
            };

            _context.Membresias.Add(membresia);
            await _context.SaveChangesAsync();
            var mensaje = renovacion ? $"Membresía renovada: empezará el {inicio:dd/MM/yyyy}, cuando acabe la actual"
                : enEspera ? "Membresía creada en espera: su periodo empezará cuando se agote el bono"
                : "Membresía creada";
            return (true, mensaje, MapResumen(membresia));
        }

        public async Task<(bool Success, string Message)> ActualizarAsync(int id, ActualizarMembresiaDto dto)
        {
            var membresia = await _context.Membresias.FindAsync(id);
            if (membresia == null) return (false, "Membresía no encontrada");

            var ahora = DateTime.Now;
            var membresias = await _context.Membresias.Where(m => m.UsuarioId == membresia.UsuarioId).ToListAsync();
            var actual = ColaCreditos.MembresiaActual(membresias, ahora);
            var renovacion = ColaCreditos.Renovacion(membresias, ahora);

            if (dto.NombreMembresia is { } nombre) membresia.NombreMembresia = nombre;
            if (dto.EsIlimitada is { } ilimitada) membresia.EsIlimitada = ilimitada;
            if (dto.CreditosTotalesPeriodo is { } totales) membresia.CreditosTotalesPeriodo = totales;
            if (dto.CreditosDisponibles is { } disponibles) membresia.CreditosDisponibles = disponibles;
            if (dto.FechaInicioPeriodo is { } inicio) membresia.FechaInicioPeriodo = inicio;
            if (dto.FechaFinPeriodo is { } fin) membresia.FechaFinPeriodo = fin;

            if (membresia.FechaFinPeriodo <= membresia.FechaInicioPeriodo)
                return (false, "La fecha de fin debe ser posterior a la de inicio");

            if (membresia == renovacion && actual != null && membresia.FechaInicioPeriodo < actual.FechaFinPeriodo)
                return (false, "La renovación no puede empezar antes de que acabe la membresía actual");

            // La renovación sigue empezando justo cuando acaba la actual.
            if (membresia == actual && renovacion != null && renovacion.FechaInicioPeriodo != membresia.FechaFinPeriodo)
                MoverInicio(renovacion, membresia.FechaFinPeriodo);

            // Si se ha dejado sin créditos o con el periodo cerrado, los bonos que esperaban arrancan ya.
            await ColaCreditos.ActivarEnEsperaAsync(_context, membresia.UsuarioId, DateTime.Now);
            await _context.SaveChangesAsync();
            return (true, "Membresía actualizada");
        }

        public async Task<(bool Success, string Message)> EliminarAsync(int id)
        {
            var membresia = await _context.Membresias.FindAsync(id);
            if (membresia == null) return (false, "Membresía no encontrada");

            // Si se borra la actual con una renovación pendiente, la renovación empieza ya.
            var ahora = DateTime.Now;
            var membresias = await _context.Membresias.Where(m => m.UsuarioId == membresia.UsuarioId).ToListAsync();
            var renovacion = ColaCreditos.Renovacion(membresias, ahora);
            if (membresia == ColaCreditos.MembresiaActual(membresias, ahora) && renovacion != null && renovacion.FechaInicioPeriodo > ahora)
                MoverInicio(renovacion, ahora);

            _context.Membresias.Remove(membresia);
            await _context.SaveChangesAsync();

            if (await ColaCreditos.ActivarEnEsperaAsync(_context, membresia.UsuarioId, DateTime.Now))
                await _context.SaveChangesAsync();
            return (true, "Membresía eliminada");
        }

        // Cambia el inicio del periodo conservando su duración.
        private static void MoverInicio(Membresia membresia, DateTime inicio)
        {
            var duracion = membresia.FechaFinPeriodo - membresia.FechaInicioPeriodo;
            membresia.FechaInicioPeriodo = inicio;
            membresia.FechaFinPeriodo = inicio + duracion;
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
            FechaFinPeriodo = m.FechaFinPeriodo,
            EnEspera = m.EnEspera
        };
    }
}
