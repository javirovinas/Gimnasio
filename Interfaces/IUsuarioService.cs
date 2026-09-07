using Gimnasio.Dtos;

namespace Gimnasio.Interfaces
{
    public interface IUsuarioService
    {
        Task<PerfilUsuarioDto?> GetPerfilUsuarioAsync(int usuarioId);
        Task<IEnumerable<PerfilUsuarioDto>> ListarAsync();
        Task<(bool Success, string Message)> ActualizarPerfilAsync(int usuarioId, ActualizarPerfilDto dto);
        Task<(bool Success, string Message)> EliminarAsync(int usuarioId);
    }
}
