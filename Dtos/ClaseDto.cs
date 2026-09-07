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
}
