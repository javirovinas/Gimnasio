using Gimnasio.Dtos;

namespace Gimnasio.Interfaces
{
    public interface IMembresiaService
    {
        Task<MembresiaResumenDto?> ObtenerPorUsuarioAsync(int usuarioId);
        Task<(bool Success, string Message, MembresiaResumenDto? Membresia)> CrearAsync(CrearMembresiaDto dto);
        Task<(bool Success, string Message)> ActualizarAsync(int id, ActualizarMembresiaDto dto);
        Task<(bool Success, string Message)> EliminarAsync(int id);
    }
}
