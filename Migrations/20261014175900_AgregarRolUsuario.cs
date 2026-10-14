using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gimnasio.Migrations
{
    /// <inheritdoc />
    public partial class AgregarRolUsuario : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Rol",
                table: "Usuarios",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Socio");

            // Backfill coherente con la regla de AuthService: el primer usuario (Id más bajo)
            // se considera el Admin de arranque; el resto queda como Socio.
            migrationBuilder.Sql(
                "UPDATE \"Usuarios\" SET \"Rol\" = 'Admin' WHERE \"Id\" = (SELECT MIN(\"Id\") FROM \"Usuarios\")");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Rol",
                table: "Usuarios");
        }
    }
}
