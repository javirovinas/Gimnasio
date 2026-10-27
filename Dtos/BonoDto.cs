using System.ComponentModel.DataAnnotations;

namespace Gimnasio.Dtos
{
    public class CrearBonoDto
    {
        [Range(1, int.MaxValue)] public int UsuarioId { get; set; }
        [Range(1, 500)] public int SesionesDisponibles { get; set; }
        [Required] public DateTime FechaCaducidad { get; set; }
    }

    public class ActualizarBonoDto
    {
        [Range(0, 500)] public int? SesionesDisponibles { get; set; }
        public DateTime? FechaCaducidad { get; set; }
    }

    public class BonoResumenDto
    {
        public int Id { get; set; }
        public int UsuarioId { get; set; }
        public int SesionesDisponibles { get; set; }
        public DateTime FechaCaducidad { get; set; }
        public bool EnEspera { get; set; }
    }
}
