namespace Gimnasio.Models
{
    public class Membresia: BaseEntity
    {
        public int UsuarioId { get; set; }
        public bool EsIlimitada { get; set; }
        public int? CreditosTotalesPeriodo { get; set; }
        public int? CreditosDisponibles { get; set; }
        public DateTime FechaInicioPeriodo { get; set; }
        public DateTime FechaFinPeriodo { get; set; }

    }
}
