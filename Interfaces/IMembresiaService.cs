using Gimnasio.Dtos;
using Gimnasio.Models;

namespace Gimnasio.Interfaces
{
    public interface IMembresiaService
    {
        Task<Membresia?> ObtenerPorUsuarioAsync(int usuarioId);
        Task<(bool Success, string Message, Membresia? Membresia)> CrearAsync(CrearMembresiaDto dto);
        Task<(bool Success, string Message)> ActualizarAsync(int id, ActualizarMembresiaDto dto);
        Task<(bool Success, string Message)> EliminarAsync(int id);
    }
}
