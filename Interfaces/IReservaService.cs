namespace Gimnasio.Interfaces
{
    public interface IReservaService
    {
        Task<(bool Sucess, string Message)> CrearReservaAsync(int userId, int classId);
        Task<(bool Success, string Message)> CancelarReservaAsync(int reservaId);
    }
}
