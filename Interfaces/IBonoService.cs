using Gimnasio.Dtos;
using Gimnasio.Models;

namespace Gimnasio.Interfaces
{
    public interface IBonoService
    {
        Task<IEnumerable<Bono>> ListarPorUsuarioAsync(int usuarioId);
        Task<(bool Success, string Message, Bono? Bono)> CrearAsync(CrearBonoDto dto);
        Task<(bool Success, string Message)> ActualizarAsync(int id, ActualizarBonoDto dto);
        Task<(bool Success, string Message)> EliminarAsync(int id);
    }
}
