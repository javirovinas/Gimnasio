using Gimnasio.Dtos;

namespace Gimnasio.Interfaces
{
    public interface IBonoService
    {
        Task<IEnumerable<BonoResumenDto>> ListarPorUsuarioAsync(int usuarioId);
        Task<(bool Success, string Message, BonoResumenDto? Bono)> CrearAsync(CrearBonoDto dto);
        Task<(bool Success, string Message)> ActualizarAsync(int id, ActualizarBonoDto dto);
        Task<(bool Success, string Message)> EliminarAsync(int id);
    }
}
