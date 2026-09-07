using Gimnasio.Models;

namespace Gimnasio.Interfaces
{
    public interface IJwtTokenService
    {
        (string Token, DateTime ExpiraEn) GenerarToken(Usuario usuario);
    }
}
