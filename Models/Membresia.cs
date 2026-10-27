using System.ComponentModel;

namespace Gimnasio.Models
{
    public class Membresia : BaseEntity
    {
        public int UsuarioId { get; set; }
        public bool EsIlimitada { get; set; }
        public NombreMembresia NombreMembresia { get; set; }
        public int? CreditosTotalesPeriodo { get; set; }
        public int? CreditosDisponibles { get; set; }
        public DateTime FechaInicioPeriodo { get; set; }
        public DateTime FechaFinPeriodo { get; set; }
        // Contratada mientras el usuario gastaba un bono: no se usa y sus fechas son
        // provisionales hasta que el bono se agota (ver ColaCreditos).
        public bool EnEspera { get; set; }

        public Usuario Usuario { get; set; } = null!;
    }

    public enum NombreMembresia
    {
        [Description("Ilimitada")] MemIlimitada,
        [Description("Básica")] MemBasic,
        [Description("Fit")] MemFit,
        [Description("Pro")] MemPro,
        [Description("Intensiva")] MemIntensivo,
        [Description("Bono Básico")] BonoBasic,
        [Description("Bono Fit")] BonoFit,
        [Description("Bono Pro")] BonoPro,
        [Description("Bono Súper Fit")] BonoSuperFit
    }
}
