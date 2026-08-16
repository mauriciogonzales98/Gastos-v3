using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace GestionGastos.Api.Datos.Migrations
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "Monedas",
                columns: table => new
                {
                    Codigo = table.Column<string>(type: "varchar(3)", maxLength: 3, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    NombreParaMostrar = table.Column<string>(type: "varchar(60)", maxLength: 60, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Decimales = table.Column<byte>(type: "tinyint unsigned", nullable: false),
                    EsPredeterminada = table.Column<bool>(type: "tinyint(1)", nullable: false, defaultValue: false),
                    PredeterminadaUnica = table.Column<int>(type: "int", nullable: true, computedColumnSql: "IF(`EsPredeterminada`, 1, NULL)", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Monedas", x => x.Codigo);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "Usuarios",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    Email = table.Column<string>(type: "varchar(254)", maxLength: 254, nullable: false, collation: "utf8mb4_0900_as_cs")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    HashContrasena = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    IntentosFallidos = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    BloqueadoHasta = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    CreadoEn = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Usuarios", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "Categorias",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    UsuarioId = table.Column<long>(type: "bigint", nullable: true),
                    Nombre = table.Column<string>(type: "varchar(60)", maxLength: 60, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Tipo = table.Column<byte>(type: "tinyint unsigned", nullable: false),
                    Activa = table.Column<bool>(type: "tinyint(1)", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Categorias", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Categorias_Usuarios_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "Sesiones",
                columns: table => new
                {
                    Id = table.Column<string>(type: "varchar(36)", maxLength: 36, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    UsuarioId = table.Column<long>(type: "bigint", nullable: false),
                    Ticket = table.Column<byte[]>(type: "varbinary(2048)", maxLength: 2048, nullable: false),
                    ExpiraEn = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    UltimoAccesoEn = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Sesiones", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Sesiones_Usuarios_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "Movimientos",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    UsuarioId = table.Column<long>(type: "bigint", nullable: false),
                    Tipo = table.Column<byte>(type: "tinyint unsigned", nullable: false),
                    Monto = table.Column<decimal>(type: "decimal(17,4)", nullable: false),
                    MonedaCodigo = table.Column<string>(type: "varchar(3)", maxLength: 3, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CategoriaId = table.Column<long>(type: "bigint", nullable: false),
                    Fecha = table.Column<DateOnly>(type: "date", nullable: false),
                    Nota = table.Column<string>(type: "varchar(120)", maxLength: 120, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreadoEn = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    ActualizadoEn = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Movimientos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Movimientos_Categorias_CategoriaId",
                        column: x => x.CategoriaId,
                        principalTable: "Categorias",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Movimientos_Monedas_MonedaCodigo",
                        column: x => x.MonedaCodigo,
                        principalTable: "Monedas",
                        principalColumn: "Codigo",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Movimientos_Usuarios_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.InsertData(
                table: "Categorias",
                columns: new[] { "Id", "Activa", "Nombre", "Tipo", "UsuarioId" },
                values: new object[,]
                {
                    { -10L, true, "Otros", (byte)2, null },
                    { -9L, true, "Ingreso extra", (byte)2, null },
                    { -8L, true, "Sueldo", (byte)2, null },
                    { -7L, true, "Otros", (byte)1, null },
                    { -6L, true, "Ocio", (byte)1, null },
                    { -5L, true, "Salud", (byte)1, null },
                    { -4L, true, "Servicios", (byte)1, null },
                    { -3L, true, "Vivienda", (byte)1, null },
                    { -2L, true, "Transporte", (byte)1, null },
                    { -1L, true, "Comida", (byte)1, null }
                });

            migrationBuilder.InsertData(
                table: "Monedas",
                columns: new[] { "Codigo", "Decimales", "EsPredeterminada", "NombreParaMostrar" },
                values: new object[] { "ARS", (byte)2, true, "Peso argentino" });

            migrationBuilder.InsertData(
                table: "Monedas",
                columns: new[] { "Codigo", "Decimales", "NombreParaMostrar" },
                values: new object[] { "USD", (byte)2, "Dólar estadounidense" });

            migrationBuilder.CreateIndex(
                name: "IX_Categorias_Usuario_Tipo_Activa",
                table: "Categorias",
                columns: new[] { "UsuarioId", "Tipo", "Activa" });

            migrationBuilder.CreateIndex(
                name: "UQ_Categorias_Usuario_Tipo_Nombre",
                table: "Categorias",
                columns: new[] { "UsuarioId", "Tipo", "Nombre" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_Monedas_Nombre",
                table: "Monedas",
                column: "NombreParaMostrar",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_Monedas_Predeterminada",
                table: "Monedas",
                column: "PredeterminadaUnica",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Movimientos_CategoriaId",
                table: "Movimientos",
                column: "CategoriaId");

            migrationBuilder.CreateIndex(
                name: "IX_Movimientos_Dashboard",
                table: "Movimientos",
                columns: new[] { "UsuarioId", "Fecha", "MonedaCodigo", "Tipo" });

            migrationBuilder.CreateIndex(
                name: "IX_Movimientos_Listado",
                table: "Movimientos",
                columns: new[] { "UsuarioId", "Fecha", "Id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "IX_Movimientos_MonedaCodigo",
                table: "Movimientos",
                column: "MonedaCodigo");

            migrationBuilder.CreateIndex(
                name: "IX_Sesiones_ExpiraEn",
                table: "Sesiones",
                column: "ExpiraEn");

            migrationBuilder.CreateIndex(
                name: "IX_Sesiones_UsuarioId",
                table: "Sesiones",
                column: "UsuarioId");

            migrationBuilder.CreateIndex(
                name: "UQ_Usuarios_Email",
                table: "Usuarios",
                column: "Email",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Movimientos");

            migrationBuilder.DropTable(
                name: "Sesiones");

            migrationBuilder.DropTable(
                name: "Categorias");

            migrationBuilder.DropTable(
                name: "Monedas");

            migrationBuilder.DropTable(
                name: "Usuarios");
        }
    }
}
