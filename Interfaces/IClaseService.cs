using Gimnasio.Dtos;

namespace Gimnasio.Interfaces
{
    public interface IClaseService
    {
        Task<IEnumerable<ClaseResumenDto>> ListarAsync(bool soloFuturas);
        Task<ClaseResumenDto?> ObtenerAsync(int id);
        Task<(bool Success, string Message, ClaseResumenDto? Clase)> CrearAsync(CrearClaseDto dto);
        Task<(bool Success, string Message)> ActualizarAsync(int id, ActualizarClaseDto dto);
        Task<(bool Success, string Message)> EliminarAsync(int id);
    }
}
