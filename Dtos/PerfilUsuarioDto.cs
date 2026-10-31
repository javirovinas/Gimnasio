namespace Gimnasio.Dtos
{
    public class PerfilUsuarioDto
    {
        public int Id { get; set; }
        public string Matricula { get; set; } = string.Empty;
        public string Nombre { get; set; } = string.Empty;
        public string? Telefono { get; set; }
        public string Email { get; set; } = string.Empty;
        public string Rol { get; set; } = string.Empty;
        public string? TipoMembresia { get; set; }
        public int CreditosDisponibles { get; set; }
        public DateTime? VencimientoMembresia { get; set; }
        // Membresía renovada que empezará al acabar la actual.
        public string? TipoRenovacion { get; set; }
        public DateTime? InicioRenovacion { get; set; }
    }

    /// <summary>Cuerpo para que el usuario actualice sus propios datos de contacto.</summary>
    public class ActualizarPerfilDto
    {
        public string? Nombre { get; set; }
        public string? Telefono { get; set; }
    }
}
