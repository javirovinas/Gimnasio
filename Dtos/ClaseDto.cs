using System.ComponentModel.DataAnnotations;

namespace Gimnasio.Dtos
{
    public class CrearClaseDto
    {
        [Required] public DateTime FechaHora { get; set; }
        [Range(1, 200)] public int AforoMaximo { get; set; }
    }

    public class ActualizarClaseDto
    {
        public DateTime? FechaHora { get; set; }
        [Range(1, 200)] public int? AforoMaximo { get; set; }
    }

    public class ClaseResumenDto
    {
        public int Id { get; set; }
        public DateTime FechaHora { get; set; }
        public int AforoMaximo { get; set; }
        public int PlazasOcupadas { get; set; }
        public int PlazasDisponibles { get; set; }
    }
}
