using Coravel.Invocable;
using Gimnasio.Enums;
using Gimnasio.Models;
using GymApi.Data;
using Microsoft.EntityFrameworkCore;

namespace Gimnasio.Tasks
{
    public class AperturaCalendarioTask : IInvocable
    {
        private readonly GimnasioDbContext _context;
        private readonly ILogger<AperturaCalendarioTask> _logger;

        public AperturaCalendarioTask(GimnasioDbContext context, ILogger<AperturaCalendarioTask> logger)
        {
            _context = context;
            _logger = logger;
        }

        public Task Invoke() => AbrirSemanaSiguienteAsync(DateTime.Today);

        // Separado de Invoke para poder fijar "hoy" en los tests.
        public async Task AbrirSemanaSiguienteAsync(DateTime hoy)
        {

            // 1. Calcular cuántos días faltan para el próximo lunes
            int diasHastaProximoLunes = ((int)DayOfWeek.Monday - (int)hoy.DayOfWeek + 7) % 7;
            if (diasHastaProximoLunes == 0) diasHastaProximoLunes = 7;

            DateTime lunesSiguiente = hoy.AddDays(diasHastaProximoLunes);
            int aforoPorDefecto = 5;

            // 2. Mapear las horas exactas de inicio de clase por cada día de la semana
            // Las clases duran 1 hora, por lo que si cierra a las 13:30, la última clase de la mañana empieza a las 12:30.
            var horarioGimnasio = new Dictionary<DayOfWeek, List<TimeSpan>>
            {
                {
                    DayOfWeek.Monday, new List<TimeSpan> {
                        new(9, 30, 0), new(10, 30, 0), new(11, 30, 0), new(12, 30, 0), // Mañana
                        new(15, 30, 0), new(16, 30, 0), new(17, 30, 0), new(18, 30, 0), new(19, 30, 0), new(20, 30, 0) // Tarde
                    }
                },
                {
                    DayOfWeek.Tuesday, new List<TimeSpan> {
                        new(8, 30, 0), new(9, 30, 0), new(10, 30, 0), new(11, 30, 0), // Mañana
                        new(14, 30, 0), new(15, 30, 0), new(16, 30, 0), new(17, 30, 0), new(18, 30, 0), new(19, 30, 0), new(20, 30, 0) // Tarde
                    }
                },
                {
                    DayOfWeek.Wednesday, new List<TimeSpan> {
                        new(9, 30, 0), new(10, 30, 0), new(11, 30, 0), new(12, 30, 0), // Mañana
                        new(16, 30, 0), new(17, 30, 0), new(18, 30, 0), new(19, 30, 0), new(20, 30, 0) // Tarde
                    }
                },
                {
                    DayOfWeek.Thursday, new List<TimeSpan> {
                        // Continuo: de 09:30 a la última clase que empieza a las 20:30
                        new(9, 30, 0), new(10, 30, 0), new(11, 30, 0), new(12, 30, 0), new(13, 30, 0),
                        new(14, 30, 0), new(15, 30, 0), new(16, 30, 0), new(17, 30, 0), new(18, 30, 0), new(19, 30, 0), new(20, 30, 0)
                    }
                },
                {
                    DayOfWeek.Friday, new List<TimeSpan> {
                        // Continuo abreviado: de 09:30 a la última clase que empieza a las 18:30
                        new(9, 30, 0), new(10, 30, 0), new(11, 30, 0), new(12, 30, 0), new(13, 30, 0),
                        new(14, 30, 0), new(15, 30, 0), new(16, 30, 0), new(17, 30, 0), new(18, 30, 0)
                    }
                },
                {
                    DayOfWeek.Saturday, new List<TimeSpan> {
                        new(9, 30, 0), new(10, 30, 0), new(11, 30, 0), new(12, 30, 0) // Solo mañana
                    }
                }
            };

            for (int i = 0; i < 6; i++)
            {
                DateTime diaClase = lunesSiguiente.AddDays(i);
                DayOfWeek diaDeLaSemana = diaClase.DayOfWeek;

                if (horarioGimnasio.TryGetValue(diaDeLaSemana, out var bloquesHorarios))
                {
                    foreach (TimeSpan horaInicio in bloquesHorarios)
                    {
                        DateTime fechaHoraCompleta = diaClase.Date + horaInicio;

                        // Validación para evitar duplicar datos en la BD
                        bool existe = await _context.Clases.AnyAsync(c => c.FechaHora == fechaHoraCompleta);
                        if (!existe)
                        {
                            _context.Clases.Add(new Clase
                            {
                                FechaHora = fechaHoraCompleta,
                                AforoMaximo = aforoPorDefecto,
                                Profesores = await ProfesoresSemanaAnteriorAsync(fechaHoraCompleta)
                            });
                        }
                    }
                }
            }

            await _context.SaveChangesAsync();
        }

        /// <summary>
        /// Cada clase hereda los profesores de la del mismo día y hora de la semana anterior,
        /// así el staff los ajusta una vez y se propagan. Solo se copian los que siguen siendo
        /// Profesor. Si no hay ninguno (primera semana, hueco nuevo o rol revocado) la clase se
        /// crea sin profesor y se avisa: la regla de "al menos un profesor" aplica al crear o
        /// editar desde la API, y el staff la completa desde la web.
        /// </summary>
        private async Task<List<Usuario>> ProfesoresSemanaAnteriorAsync(DateTime fechaHora)
        {
            var semanaAnterior = fechaHora.AddDays(-7);
            var claseAnterior = await _context.Clases
                .Include(c => c.Profesores)
                .FirstOrDefaultAsync(c => c.FechaHora == semanaAnterior);

            var profesores = claseAnterior?.Profesores.Where(p => p.Rol == Rol.Profesor).ToList() ?? [];
            if (profesores.Count == 0)
                _logger.LogWarning("Clase del {FechaHora:g} creada sin profesor: no hay profesores que copiar de la semana anterior", fechaHora);

            return profesores;
        }
    }
}

