using Gimnasio.Enums;

namespace Gimnasio.Models
{
    public class Reserva : BaseEntity
    {
        public int UsuarioId { get; set; }
        public int ClaseId { get; set; }
        public DateTime FechaReserva { get; set; }
        public TipoCreditoUsado TipoCreditoUsado { get; set; }
        public EstadoReserva EstadoReserva { get; set; } = EstadoReserva.Activa;

        public Clase Clase { get; set; } = null!;
        public Usuario Usuario { get; set; } = null!;
    }
}
