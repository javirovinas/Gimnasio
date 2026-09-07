using System.ComponentModel.DataAnnotations;
using Gimnasio.Enums;

namespace Gimnasio.Dtos
{
    /// <summary>Cuerpo para crear una reserva. El usuario se toma del token, no del cuerpo.</summary>
    public class CrearReservaDto
    {
        [Range(1, int.MaxValue)] public int ClaseId { get; set; }
    }

    public class ReservaResumenDto
    {
        public int Id { get; set; }
        public int ClaseId { get; set; }
        public DateTime FechaClase { get; set; }
        public DateTime FechaReserva { get; set; }
        public TipoCreditoUsado TipoCreditoUsado { get; set; }
        public EstadoReserva EstadoReserva { get; set; }
    }
}
