using Gimnasio.Dtos;
using Gimnasio.Models;

namespace Gimnasio.Interfaces
{
    public interface IClaseService
    {
        Task<IEnumerable<Clase>> ListarAsync(bool soloFuturas);
        Task<Clase?> ObtenerAsync(int id);
        Task<Clase> CrearAsync(CrearClaseDto dto);
        Task<(bool Success, string Message)> ActualizarAsync(int id, ActualizarClaseDto dto);
        Task<(bool Success, string Message)> EliminarAsync(int id);
    }
}
