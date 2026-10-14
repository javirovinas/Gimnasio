using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gimnasio.Migrations
{
    /// <inheritdoc />
    public partial class AgregarProfesoresYDuracionClase : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DuracionMinutos",
                table: "Clases",
                type: "integer",
                nullable: false,
                defaultValue: 60);

            migrationBuilder.CreateTable(
                name: "ClaseProfesor",
                columns: table => new
                {
                    ClasesComoProfesorId = table.Column<int>(type: "integer", nullable: false),
                    ProfesoresId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClaseProfesor", x => new { x.ClasesComoProfesorId, x.ProfesoresId });
                    table.ForeignKey(
                        name: "FK_ClaseProfesor_Clases_ClasesComoProfesorId",
                        column: x => x.ClasesComoProfesorId,
                        principalTable: "Clases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ClaseProfesor_Usuarios_ProfesoresId",
                        column: x => x.ProfesoresId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ClaseProfesor_ProfesoresId",
                table: "ClaseProfesor",
                column: "ProfesoresId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ClaseProfesor");

            migrationBuilder.DropColumn(
                name: "DuracionMinutos",
                table: "Clases");
        }
    }
}
