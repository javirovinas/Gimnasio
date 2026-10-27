namespace Gimnasio.Models
{
    public class Bono : BaseEntity
    {
        public int UsuarioId { get; set; }
        public int SesionesDisponibles { get; set; }
        public DateTime FechaCaducidad { get; set; }
        public DateTime FechaAlta { get; set; }
        // Comprado con una membresía vigente: no se usa hasta que la membresía se agota, y
        // entonces su caducidad se desplaza lo que haya durado la espera (ver ColaCreditos).
        public bool EnEspera { get; set; }

        public Usuario Usuario { get; set; } = null!;
    }
}
