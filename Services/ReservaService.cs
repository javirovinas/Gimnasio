using Gimnasio.Dtos;
using Gimnasio.Enums;
using Gimnasio.Interfaces;
using Gimnasio.Models;
using GymApi.Data;
using Microsoft.EntityFrameworkCore;

namespace Gimnasio.Services
{
    public class ReservaService : IReservaService
    {
        private readonly GimnasioDbContext _context;

        public ReservaService(GimnasioDbContext context)
        {
            _context = context;
        }

        public async Task<(bool Success, string Message)> CrearReservaAsync(int userId, int classId)
        {
            var currentTime = DateTime.Now;

            // Transacción + bloqueo pesimista de la fila de la clase: serializa las reservas
            // concurrentes sobre el mismo aforo y evita el sobrecupo (comprobar + insertar sin aislar).
            await using var transaction = await _context.Database.BeginTransactionAsync();

            var clase = (await _context.Clases
                .FromSql($"SELECT * FROM \"Clases\" WHERE \"Id\" = {classId} FOR UPDATE")
                .ToListAsync())
                .FirstOrDefault();
            if (clase == null) { return (false, "Clase no encontrada"); }

            if (clase.FechaHora <= currentTime) { return (false, "No se puede reservar una clase que ya ha comenzado o finalizado"); }

            await _context.Entry(clase).Collection(c => c.Reservas).LoadAsync();

            int reservasActivas = clase.Reservas.Count(r => r.EstadoReserva == EstadoReserva.Activa);
            if (reservasActivas >= clase.AforoMaximo) { return (false, "Clase llena"); }

            bool yaReservado = clase.Reservas.Any(r => r.UsuarioId == userId && r.EstadoReserva == EstadoReserva.Activa);
            if (yaReservado) { return (false, "Usuario ya tiene una reserva activa para esta clase"); }

            // Lo que estaba en espera tras una membresía o bono ya agotados pasa a estar activo.
            await ColaCreditos.ActivarEnEsperaAsync(_context, userId, currentTime);

            var membresia = await _context.Membresias
                .Where(m => m.UsuarioId == userId && !m.EnEspera && m.FechaInicioPeriodo <= currentTime && m.FechaFinPeriodo >= currentTime)
                .OrderBy(m => m.FechaInicioPeriodo)
                .FirstOrDefaultAsync();
            var bono = await _context.Bonos
                .Where(b => b.UsuarioId == userId && !b.EnEspera && b.FechaCaducidad >= currentTime && b.SesionesDisponibles > 0)
                .OrderBy(b => b.FechaCaducidad)
                .FirstOrDefaultAsync();

            var tipoCreditoUsado = TipoCreditoUsado.Ninguno;

            if (membresia != null)
            {
                if (membresia.EsIlimitada)
                {
                    var inicioDia = clase.FechaHora.Date;
                    var finDia = inicioDia.AddDays(1);
                    bool yaTieneReservaEseDia = await _context.Reservas.AnyAsync(r => r.UsuarioId == userId
                                                                            && r.EstadoReserva == EstadoReserva.Activa
                                                                            && r.Clase.FechaHora >= inicioDia && r.Clase.FechaHora < finDia);

                    if (yaTieneReservaEseDia) { return (false, "Tu Tarifa Premium ilimitada sólo permite una clase por día"); }

                    tipoCreditoUsado = TipoCreditoUsado.Ilimitada;
                }
                else if (membresia.CreditosDisponibles > 0)
                {
                    membresia.CreditosDisponibles--;
                    tipoCreditoUsado = TipoCreditoUsado.Membresia;
                }
            }

            if (tipoCreditoUsado == TipoCreditoUsado.Ninguno && bono != null)
            {
                bono.SesionesDisponibles--;
                tipoCreditoUsado = TipoCreditoUsado.Bono;
            }

            if (tipoCreditoUsado == TipoCreditoUsado.Ninguno) { return (false, "No tienes créditos ni membresías activas disponibles para reservar esta clase"); }

            var nuevaReserva = new Reserva
            {
                UsuarioId = userId,
                ClaseId = classId,
                FechaReserva = currentTime,
                TipoCreditoUsado = tipoCreditoUsado,
                EstadoReserva = EstadoReserva.Activa
            };

            _context.Reservas.Add(nuevaReserva);

            // Si con esta reserva se ha gastado el último crédito, lo que esperaba arranca ahora.
            await ColaCreditos.ActivarEnEsperaAsync(_context, userId, currentTime);

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            return (true, "Reserva creada exitosamente");
        }

        public async Task<(bool Success, string Message)> CancelarReservaAsync(int reservaId, int userId, bool esGestor = false)
        {
            var reserva = await _context.Reservas.Include(r => r.Clase).FirstOrDefaultAsync(r => r.Id == reservaId);

            if (reserva == null) { return (false, "Reserva no encontrada"); }
            if (!esGestor && reserva.UsuarioId != userId) { return (false, "No puedes cancelar una reserva que no es tuya"); }
            if (reserva.EstadoReserva != EstadoReserva.Activa) { return (false, "Solo se pueden cancelar reservas activas"); }

            var currentTime = DateTime.Now;
            var timeLeftForClass = reserva.Clase.FechaHora - currentTime;

            if (timeLeftForClass.TotalHours >= 8)
            {
                reserva.EstadoReserva = EstadoReserva.Cancelada_A_Tiempo;
                await DevolverCreditoAsync(reserva);
                await _context.SaveChangesAsync();
                return (true, "Reserva cancelada a tiempo, crédito devuelto");
            }
            else if (timeLeftForClass.TotalHours < 8 && timeLeftForClass.TotalMinutes >= 30)
            {
                reserva.EstadoReserva = EstadoReserva.Cancelada_Tarde;
                await DevolverCreditoAsync(reserva);
                await _context.SaveChangesAsync();
                return (true, "La cancelación se ha registrado fuera de plazo. Deberás recuperar la sesión en el mismo mes para no perder el crédito.");
            }
            else
            {
                reserva.EstadoReserva = EstadoReserva.Penalizada;
                await _context.SaveChangesAsync();
                return (true, "La cancelación se ha registrado fuera de plazo. Has perdido el crédito utilizado para esta reserva.");
            }
        }

        private async Task DevolverCreditoAsync(Reserva reserva)
        {
            var currentTime = DateTime.Now;
            if (reserva.TipoCreditoUsado == TipoCreditoUsado.Membresia)
            {
                var membresia = await _context.Membresias
                    .Where(m => m.UsuarioId == reserva.UsuarioId && !m.EnEspera
                        && m.FechaInicioPeriodo <= currentTime && m.FechaFinPeriodo >= currentTime)
                    .OrderBy(m => m.FechaInicioPeriodo)
                    .FirstOrDefaultAsync();
                if (membresia != null) membresia.CreditosDisponibles++;
            }
            else if (reserva.TipoCreditoUsado == TipoCreditoUsado.Bono)
            {
                var bono = await _context.Bonos
                    .Where(b => b.UsuarioId == reserva.UsuarioId && !b.EnEspera && b.FechaCaducidad >= currentTime)
                    .OrderBy(b => b.FechaCaducidad)
                    .FirstOrDefaultAsync();
                if (bono != null) bono.SesionesDisponibles++;
            }
        }

        public async Task<IEnumerable<ClaseResumenDto>> ObtenerClasesPorRangoAsync(DateTime fechaInicio, DateTime fechaFinal)
        {
            var clases = await _context.Clases
                .Include(c => c.Reservas)
                .Include(c => c.Profesores)
                .Where(c => c.FechaHora >= fechaInicio && c.FechaHora <= fechaFinal)
                .OrderBy(c => c.FechaHora)
                .ToListAsync();

            return clases.Select(c =>
            {
                int ocupadas = c.Reservas.Count(r => r.EstadoReserva == EstadoReserva.Activa);
                return new ClaseResumenDto
                {
                    Id = c.Id,
                    FechaHora = c.FechaHora,
                    DuracionMinutos = c.DuracionMinutos,
                    AforoMaximo = c.AforoMaximo,
                    PlazasOcupadas = ocupadas,
                    PlazasDisponibles = c.AforoMaximo - ocupadas,
                    Profesores = c.Profesores.Select(p => new ProfesorResumenDto { Id = p.Id, Nombre = p.Nombre }).ToList()
                };
            });
        }

        public async Task<IEnumerable<ReservaResumenDto>> ObtenerReservasUsuarioAsync(int userId)
        {
            return await _context.Reservas
                .Where(r => r.UsuarioId == userId)
                .OrderByDescending(r => r.Clase.FechaHora)
                .Select(r => new ReservaResumenDto
                {
                    Id = r.Id,
                    ClaseId = r.ClaseId,
                    FechaClase = r.Clase.FechaHora,
                    FechaReserva = r.FechaReserva,
                    TipoCreditoUsado = r.TipoCreditoUsado,
                    EstadoReserva = r.EstadoReserva
                })
                .ToListAsync();
        }
    }
}
