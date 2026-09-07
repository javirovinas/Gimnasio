using Gimnasio.Dtos;
using Gimnasio.Models;

namespace Gimnasio.Interfaces
{
    public interface IReservaService
    {
        Task<(bool Success, string Message)> CrearReservaAsync(int userId, int classId);
        Task<(bool Success, string Message)> CancelarReservaAsync(int reservaId, int userId);
        Task<IEnumerable<Clase>> ObtenerClasesPorRangoAsync(DateTime fechaInicio, DateTime fechaFinal);
        Task<IEnumerable<ReservaResumenDto>> ObtenerReservasUsuarioAsync(int userId);
    }
}
