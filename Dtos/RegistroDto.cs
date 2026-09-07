using System.ComponentModel.DataAnnotations;

namespace Gimnasio.Dtos
{
    public class RegistroDto
    {
        [Required] public string Matricula { get; set; } = string.Empty;
        [Required] public string Nombre { get; set; } = string.Empty;
        [Phone] public string? Telefono { get; set; }
        [Required, EmailAddress] public string Email { get; set; } = string.Empty;
        [Required, MinLength(8)] public string Password { get; set; } = string.Empty;
    }
}
