using System.ComponentModel.DataAnnotations;

namespace Gimnasio.Dtos
{
    public class CrearClaseDto
    {
        [Required] public DateTime FechaHora { get; set; }
        [Range(1, 200)] public int AforoMaximo { get; set; }
        [Range(10, 300)] public int DuracionMinutos { get; set; } = 60;
        public List<int> ProfesorIds { get; set; } = [];
    }

    public class ActualizarClaseDto
    {
        public DateTime? FechaHora { get; set; }
        [Range(1, 200)] public int? AforoMaximo { get; set; }
        [Range(10, 300)] public int? DuracionMinutos { get; set; }
        public List<int>? ProfesorIds { get; set; }
    }

    public class ProfesorResumenDto
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = string.Empty;
    }

    public class ClaseResumenDto
    {
        public int Id { get; set; }
        public DateTime FechaHora { get; set; }
        public int DuracionMinutos { get; set; }
        public int AforoMaximo { get; set; }
        public int PlazasOcupadas { get; set; }
        public int PlazasDisponibles { get; set; }
        public List<ProfesorResumenDto> Profesores { get; set; } = [];
    }
}
