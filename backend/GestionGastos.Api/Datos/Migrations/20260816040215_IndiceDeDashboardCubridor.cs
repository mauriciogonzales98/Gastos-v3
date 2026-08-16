using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GestionGastos.Api.Datos.Migrations
{
    /// <inheritdoc />
    public partial class IndiceDeDashboardCubridor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Movimientos_Dashboard",
                table: "Movimientos");

            migrationBuilder.CreateIndex(
                name: "IX_Movimientos_Dashboard",
                table: "Movimientos",
                columns: new[] { "UsuarioId", "Tipo", "Fecha", "CategoriaId", "MonedaCodigo", "Monto" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Movimientos_Dashboard",
                table: "Movimientos");

            migrationBuilder.CreateIndex(
                name: "IX_Movimientos_Dashboard",
                table: "Movimientos",
                columns: new[] { "UsuarioId", "Fecha", "MonedaCodigo", "Tipo" });
        }
    }
}
