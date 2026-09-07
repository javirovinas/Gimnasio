namespace Gimnasio.Dtos
{
    public class RangoFechaDto
    {
        public DateTime FechaInicio { get; set; } = DateTime.Now;
        public DateTime FechaFin { get; set; } = DateTime.Now.AddDays(7);
    }
}
