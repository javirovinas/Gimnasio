using Gimnasio.Models;
using GymApi.Data;
using Microsoft.EntityFrameworkCore;

namespace Gimnasio.Services
{
    /// <summary>
    /// Membresía y bono pueden coexistir, pero solo se gasta uno a la vez: lo que se contrata
    /// mientras lo otro sigue vigente queda <c>EnEspera</c>. Cuando lo vigente se agota, lo que
    /// esperaba se activa:
    /// - Membresía en espera tras un bono: su periodo arranca en ese momento (conserva la duración).
    /// - Bono en espera tras una membresía: su caducidad se desplaza lo que haya durado la espera.
    /// Una membresía ilimitada solo se agota al terminar su periodo.
    ///
    /// La activación es perezosa (se evalúa al reservar y al consultar o editar membresía/bonos),
    /// sin tarea programada. No guarda: el llamador hace <c>SaveChangesAsync</c>.
    /// </summary>
    public static class ColaCreditos
    {
        public static bool MembresiaVigente(Membresia m, DateTime ahora) =>
            !m.EnEspera && m.FechaFinPeriodo >= ahora && (m.EsIlimitada || m.CreditosDisponibles > 0);

        public static bool BonoVigente(Bono b, DateTime ahora) =>
            !b.EnEspera && b.FechaCaducidad >= ahora && b.SesionesDisponibles > 0;

        // Un bono nuevo espera si hay una membresía por gastar (vigente o ella misma en espera).
        public static async Task<bool> BonoNuevoDebeEsperarAsync(GimnasioDbContext context, int usuarioId, DateTime ahora)
        {
            var membresia = await context.Membresias.FirstOrDefaultAsync(m => m.UsuarioId == usuarioId);
            return membresia != null && (membresia.EnEspera || MembresiaVigente(membresia, ahora));
        }

        public static async Task<bool> MembresiaNuevaDebeEsperarAsync(GimnasioDbContext context, int usuarioId, DateTime ahora)
        {
            var bonos = await context.Bonos.Where(b => b.UsuarioId == usuarioId).ToListAsync();
            return bonos.Any(b => BonoVigente(b, ahora));
        }

        /// <returns><c>true</c> si se ha activado algo.</returns>
        public static async Task<bool> ActivarEnEsperaAsync(GimnasioDbContext context, int usuarioId, DateTime ahora)
        {
            var membresia = await context.Membresias.FirstOrDefaultAsync(m => m.UsuarioId == usuarioId);
            var bonos = await context.Bonos.Where(b => b.UsuarioId == usuarioId).ToListAsync();
            bool cambios = false;

            // Activar algo puede dejar paso a lo siguiente (bono → membresía → bono comprado
            // durante la membresía en espera), así que se repite hasta que no cambie nada.
            for (int i = 0; i < 3; i++)
            {
                if (membresia is { EnEspera: true } && !bonos.Any(b => BonoVigente(b, ahora)))
                {
                    var momento = MomentoAgotamientoBonos(bonos.Where(b => !b.EnEspera), ahora);
                    var duracion = membresia.FechaFinPeriodo - membresia.FechaInicioPeriodo;
                    if (membresia.FechaInicioPeriodo < momento) membresia.FechaInicioPeriodo = momento;
                    membresia.FechaFinPeriodo = membresia.FechaInicioPeriodo + duracion;
                    membresia.EnEspera = false;
                    cambios = true;
                    continue;
                }

                var bonosEnEspera = bonos.Where(b => b.EnEspera).ToList();
                bool membresiaAgotada = membresia == null || (!membresia.EnEspera && !MembresiaVigente(membresia, ahora));
                if (bonosEnEspera.Count > 0 && membresiaAgotada)
                {
                    // Si caducó por fecha, la espera terminó en FechaFinPeriodo; si se quedó sin
                    // créditos (o se borró), termina ahora.
                    var momento = membresia != null && membresia.FechaFinPeriodo < ahora ? membresia.FechaFinPeriodo : ahora;
                    foreach (var bono in bonosEnEspera)
                    {
                        var espera = momento - bono.FechaAlta;
                        if (espera > TimeSpan.Zero) bono.FechaCaducidad += espera;
                        bono.EnEspera = false;
                    }
                    cambios = true;
                    continue;
                }

                break;
            }

            return cambios;
        }

        // Cuándo dejaron de servir los bonos activos: en su caducidad si caducaron con sesiones
        // sin gastar, ahora si se gastaron (o no hay ninguno).
        private static DateTime MomentoAgotamientoBonos(IEnumerable<Bono> bonosActivos, DateTime ahora)
        {
            var finales = bonosActivos
                .Select(b => b.SesionesDisponibles > 0 && b.FechaCaducidad < ahora ? b.FechaCaducidad : ahora)
                .ToList();
            return finales.Count == 0 ? ahora : finales.Max();
        }
    }
}
