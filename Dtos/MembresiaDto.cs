using System.ComponentModel.DataAnnotations;
using Gimnasio.Models;

namespace Gimnasio.Dtos
{
    public class CrearMembresiaDto
    {
        [Range(1, int.MaxValue)] public int UsuarioId { get; set; }
        public NombreMembresia NombreMembresia { get; set; }
        public bool EsIlimitada { get; set; }
        public int? CreditosTotalesPeriodo { get; set; }
        public DateTime FechaInicioPeriodo { get; set; }
        public DateTime FechaFinPeriodo { get; set; }
    }

    public class ActualizarMembresiaDto
    {
        public NombreMembresia? NombreMembresia { get; set; }
        public bool? EsIlimitada { get; set; }
        public int? CreditosTotalesPeriodo { get; set; }
        public int? CreditosDisponibles { get; set; }
        public DateTime? FechaInicioPeriodo { get; set; }
        public DateTime? FechaFinPeriodo { get; set; }
    }
}
