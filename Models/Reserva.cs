namespace Gimnasio.Models
{
    public class Reserva: BaseEntity
    {
        public int UsuarioId { get; set; }
        public int ClaseId { get; set; }
        public DateTime FechaReserva { get; set; }
        public string TipoCreditoUsado { get; set; } = string.Empty;
        public string EstadoReserva { get; set; } = "Activa";

        public Clase Clase { get; set; } = null!;
    }
}
