using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gimnasio.Migrations
{
    /// <inheritdoc />
    public partial class MembresiaYBonoEnEspera : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "EnEspera",
                table: "Membresias",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "EnEspera",
                table: "Bonos",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "FechaAlta",
                table: "Bonos",
                type: "timestamp without time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            // Los bonos existentes no están en espera, así que la fecha de alta solo es informativa.
            migrationBuilder.Sql("UPDATE \"Bonos\" SET \"FechaAlta\" = LOCALTIMESTAMP;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EnEspera",
                table: "Membresias");

            migrationBuilder.DropColumn(
                name: "EnEspera",
                table: "Bonos");

            migrationBuilder.DropColumn(
                name: "FechaAlta",
                table: "Bonos");
        }
    }
}
