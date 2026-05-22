using Gimnasio.Enums;
using Gimnasio.Interfaces;
using Gimnasio.Models;
using GymApi.Data;
using Microsoft.EntityFrameworkCore;

namespace Gimnasio.Services
{
    public class ReservaService: IReservaService
    {
        private readonly GimnasioDbContext _context;

        public ReservaService(GimnasioDbContext context)
        {
            _context = context;
        }

        public async Task<(bool Sucess, string Message)> CrearReservaAsync(int userId, int classId)
        {
            var clase = await _context.Clases.Include(c => c.Reservas).FirstOrDefaultAsync(c => c.Id == classId);
            if (clase == null) { return (false, "Clase no encontrada"); }

            int reservasActivas = clase.Reservas.Count(r => r.EstadoReserva == EstadoReserva.Activa.GetDescription());
            if (reservasActivas >= clase.AforoMaximo) { return (false, "Clase llena"); }

            bool yaReservado = clase.Reservas.Any(r => r.UsuarioId == userId && r.EstadoReserva == EstadoReserva.Activa.GetDescription());
            if (yaReservado) { return (false, "Usuario ya tiene una reserva activa para esta clase"); }

            var currentTime = DateTime.Now;

            var membresia = await _context.Membresias.FirstOrDefaultAsync(m => m.UsuarioId == userId && m.FechaInicioPeriodo > currentTime);
            var bono = await _context.Bonos.FirstOrDefaultAsync(b => b.UsuarioId == userId && b.FechaCaducidad >= currentTime && b.SesionesDisponibles > 0);

            string tipoCreditoUsado = string.Empty;

            if (membresia != null) { 
            
                if (membresia.EsIlimitada)
                {
                    bool yaTieneReservaHoy = await _context.Reservas.AnyAsync(r => r.UsuarioId == userId 
                                                                            && r.ClaseId == classId && r.EstadoReserva == EstadoReserva.Activa.GetDescription() 
                                                                            && r.FechaReserva.Date == clase.FechaHora.Date);

                    if (yaTieneReservaHoy) { return (false, "Tu Tarifa Premium ilimitada sólo permite una clase por día"); }

                    tipoCreditoUsado = TipoCreditoUsado.Ilimitada.GetDescription();

                } 
                else if (membresia.CreditosDisponibles > 0) 
                {
                    membresia.CreditosDisponibles--;
                    tipoCreditoUsado = TipoCreditoUsado.Ilimitada.GetDescription();
                }
            }

            if (string.IsNullOrEmpty(tipoCreditoUsado) && bono != null)
            {
                bono.SesionesDisponibles--;
                tipoCreditoUsado = TipoCreditoUsado.Bono.GetDescription();
            }

            if (string.IsNullOrEmpty(tipoCreditoUsado)) { return (false, "No tienes créditos ni membresías activas disponibles para reservar esta clase"); }

            var nuevaReserva = new Reserva
            {
                UsuarioId = userId,
                ClaseId = classId,
                FechaReserva = currentTime,
                TipoCreditoUsado = tipoCreditoUsado,
                EstadoReserva = EstadoReserva.Activa.GetDescription()
            };

            _context.Reservas.Add(nuevaReserva);
            await _context.SaveChangesAsync();

            return (true, "Reserva creada exitosamente");
        }

        public async Task<(bool Success, string Message)> CancelarReservaAsync(int reservaId)
        {
            var reserva = await _context.Reservas.Include(r => r.Clase).FirstOrDefaultAsync(r => r.Id == reservaId);

            if (reserva == null) { return (false, "Reserva no encontrada"); }
            if (reserva.EstadoReserva != EstadoReserva.Activa.GetDescription()) { return (false, "Solo se pueden cancelar reservas activas"); }

            var currentTime = DateTime.Now;
            var timeLeftForClass = reserva.Clase.FechaHora - currentTime;

            if (timeLeftForClass.TotalHours >= 8)
            {
                reserva.EstadoReserva = EstadoReserva.Cancelada_A_Tiempo.GetDescription();
                await DevolverCreditoAsync(reserva);
                await _context.SaveChangesAsync();
                return (true, "Reserva cancelada a tiempo, crédito devuelto");
            }
            else if (timeLeftForClass.TotalHours < 8 && timeLeftForClass.TotalMinutes >= 30)
            {
                reserva.EstadoReserva = EstadoReserva.Cancelada_Tarde.GetDescription();
                await DevolverCreditoAsync(reserva);
                await _context.SaveChangesAsync();
                return (true, "La cancelación se ha registrado fuera de plazo. Deberás recuperar la sesión en el mismo mes para no perder el crédito.");
            }
            else
            {
                reserva.EstadoReserva = EstadoReserva.Penalizada.GetDescription();
                await _context.SaveChangesAsync();
                return (true, "La cancelación se ha registrado fuera de plazo. Has perdido el crédito utilizado para esta reserva.");
            }
        }

        private async Task DevolverCreditoAsync(Reserva reserva)
        {
            var currentTime = DateTime.Now;
            if (reserva.TipoCreditoUsado == TipoCreditoUsado.Membresía.GetDescription())
            {
                var membresia = await _context.Membresias.FirstOrDefaultAsync(m => m.UsuarioId == reserva.UsuarioId
                    && m.FechaInicioPeriodo <= currentTime && m.FechaFinPeriodo >= currentTime);
                if (membresia != null) membresia.CreditosDisponibles++;

            }
            else if (reserva.TipoCreditoUsado == TipoCreditoUsado.Bono.GetDescription())
            {
                var bono = await _context.Bonos.FirstOrDefaultAsync(b => b.UsuarioId == reserva.UsuarioId && b.FechaCaducidad >= currentTime);
                if (bono != null) bono.SesionesDisponibles++;
            }
        }
    }
}
