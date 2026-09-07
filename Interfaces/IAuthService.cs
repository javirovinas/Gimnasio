using Gimnasio.Dtos;

namespace Gimnasio.Interfaces
{
    public interface IAuthService
    {
        Task<(bool Success, string Message, AuthRespuestaDto? Respuesta)> RegistrarAsync(RegistroDto dto);
        Task<(bool Success, string Message, AuthRespuestaDto? Respuesta)> LoginAsync(LoginDto dto);
    }
}
