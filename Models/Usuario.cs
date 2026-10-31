using System.Text.Json.Serialization;
using Gimnasio.Enums;

namespace Gimnasio.Models
{
    public class Usuario : BaseEntity
    {
        public required string Matricula { get; set; }
        public required string Nombre { get; set; }
        public string? Telefono { get; set; }
        public required string Email { get; set; }
        public Rol Rol { get; set; } = Rol.Socio;

        // No es 'required' a propósito: una propiedad required no puede llevar [JsonIgnore].
        // La fija siempre AuthService al registrar y EF al materializar.
        [JsonIgnore]
        public string PasswordHash { get; set; } = null!;

        // La actual y, como mucho, una renovación que empieza al acabar la actual (ver ColaCreditos).
        public ICollection<Membresia> Membresias { get; set; } = new List<Membresia>();
        public ICollection<Reserva> Reservas { get; set; } = new List<Reserva>();
        public ICollection<Bono> Bonos { get; set; } = new List<Bono>();
        public ICollection<Clase> ClasesComoProfesor { get; set; } = new List<Clase>();

        [JsonIgnore]
        public ICollection<RefreshToken> RefreshTokens { get; set; } = new List<RefreshToken>();
    }
}
