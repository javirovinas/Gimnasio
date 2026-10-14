namespace Gimnasio.Models
{
    public class Clase : BaseEntity
    {
        public DateTime FechaHora { get; set; }
        public int DuracionMinutos { get; set; } = 60;
        public int AforoMaximo { get; set; }
        public ICollection<Reserva> Reservas { get; set; } = new List<Reserva>();
        public ICollection<Usuario> Profesores { get; set; } = new List<Usuario>();
    }
}
