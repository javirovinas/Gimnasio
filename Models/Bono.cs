namespace Gimnasio.Models
{
    public class Bono : BaseEntity
    {
        public int UsuarioId { get; set; }
        public int SesionesDisponibles { get; set; }
        public DateTime FechaCaducidad { get; set; }

        public Usuario Usuario { get; set; } = null!;
    }
}
