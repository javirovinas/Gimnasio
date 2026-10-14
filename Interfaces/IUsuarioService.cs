using Gimnasio.Dtos;
using Gimnasio.Enums;

namespace Gimnasio.Interfaces
{
    public interface IUsuarioService
    {
        Task<PerfilUsuarioDto?> GetPerfilUsuarioAsync(int usuarioId);
        Task<IEnumerable<PerfilUsuarioDto>> ListarAsync(Rol? filtroRol = null);
        Task<(bool Success, string Message)> ActualizarPerfilAsync(int usuarioId, ActualizarPerfilDto dto);
        Task<(bool Success, string Message)> EliminarAsync(int usuarioId);
        Task<(bool Success, string Message)> CambiarRolAsync(int usuarioId, Rol nuevoRol);
    }
}
