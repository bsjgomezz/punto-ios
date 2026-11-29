using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace PuntoIOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CostosDeCelular : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "costo_compra",
                table: "celulares_en_venta",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "precio_venta",
                table: "celulares_en_venta",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "gastos_reacondicionamiento",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    local_id = table.Column<Guid>(type: "uuid", nullable: false),
                    celular_id = table.Column<Guid>(type: "uuid", nullable: false),
                    concepto = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    monto = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    creado_por_usuario_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_gastos_reacondicionamiento", x => x.id);
                    table.ForeignKey(
                        name: "FK_gastos_reacondicionamiento_celulares_en_venta_celular_id",
                        column: x => x.celular_id,
                        principalTable: "celulares_en_venta",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_gastos_reacondicionamiento_locales_local_id",
                        column: x => x.local_id,
                        principalTable: "locales",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "permisos",
                columns: new[] { "codigo", "descripcion" },
                values: new object[] { "celulares.ver_costos", "Ver el costo de compra, los gastos de reacondicionamiento y la ganancia estimada de los celulares en venta (con celulares.gestionar, también cargarlos)" });

            migrationBuilder.InsertData(
                table: "roles_permisos",
                columns: new[] { "permiso_codigo", "rol_id" },
                values: new object[,]
                {
                    { "celulares.ver_costos", new Guid("0195a000-0000-7000-8000-000000000001") },
                    { "celulares.ver_costos", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "celulares.ver_costos", new Guid("0195a000-0000-7000-8000-000000000005") }
                });

            migrationBuilder.CreateIndex(
                name: "IX_gastos_reacondicionamiento_celular_id",
                table: "gastos_reacondicionamiento",
                column: "celular_id");

            migrationBuilder.CreateIndex(
                name: "IX_gastos_reacondicionamiento_local_id_celular_id",
                table: "gastos_reacondicionamiento",
                columns: new[] { "local_id", "celular_id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "gastos_reacondicionamiento");

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "celulares.ver_costos", new Guid("0195a000-0000-7000-8000-000000000001") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "celulares.ver_costos", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "celulares.ver_costos", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "celulares.ver_costos");

            migrationBuilder.DropColumn(
                name: "costo_compra",
                table: "celulares_en_venta");

            migrationBuilder.DropColumn(
                name: "precio_venta",
                table: "celulares_en_venta");
        }
    }
}
