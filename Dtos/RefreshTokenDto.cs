using System.ComponentModel.DataAnnotations;

namespace Gimnasio.Dtos
{
    public class RefreshTokenDto
    {
        [Required] public string RefreshToken { get; set; } = string.Empty;
    }
}
