namespace Gimnasio.Models
{
    public class RefreshToken : BaseEntity
    {
        public int UsuarioId { get; set; }
        public string TokenHash { get; set; } = null!;
        public DateTime FechaCreacion { get; set; }
        public DateTime FechaExpiracion { get; set; }
        public DateTime? FechaRevocacion { get; set; }

        public Usuario Usuario { get; set; } = null!;
    }
}
