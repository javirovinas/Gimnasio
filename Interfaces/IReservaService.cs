using Gimnasio.Dtos;

namespace Gimnasio.Interfaces
{
    public interface IReservaService
    {
        Task<(bool Success, string Message)> CrearReservaAsync(int userId, int classId);
        Task<(bool Success, string Message)> CancelarReservaAsync(int reservaId, int userId, bool esGestor = false);
        Task<IEnumerable<ClaseResumenDto>> ObtenerClasesPorRangoAsync(DateTime fechaInicio, DateTime fechaFinal);
        Task<IEnumerable<ReservaResumenDto>> ObtenerReservasUsuarioAsync(int userId);
    }
}
