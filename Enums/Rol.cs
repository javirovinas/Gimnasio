namespace Gimnasio.Enums
{
    public enum Rol
    {
        Socio,
        Profesor,
        Admin
    }

    /// <summary>Combinaciones de roles usadas en [Authorize(Roles = ...)] (coma-separado, OR lógico).</summary>
    public static class RolesGestion
    {
        public const string AdminOProfesor = "Admin,Profesor";
    }
}
