using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace PuntoIOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CelularesEnVenta : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "celulares_en_venta",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    local_id = table.Column<Guid>(type: "uuid", nullable: false),
                    marca = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    modelo = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    almacenamiento = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    color = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    estado_fisico = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    salud_bateria = table.Column<int>(type: "integer", nullable: true),
                    imei = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    defectos = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    accesorios = table.Column<List<string>>(type: "text[]", nullable: false),
                    otros_accesorios = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    creado_por_usuario_id = table.Column<Guid>(type: "uuid", nullable: true),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_celulares_en_venta", x => x.id);
                    table.ForeignKey(
                        name: "FK_celulares_en_venta_locales_local_id",
                        column: x => x.local_id,
                        principalTable: "locales",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "fotos_celular",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    local_id = table.Column<Guid>(type: "uuid", nullable: false),
                    celular_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ruta = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    tipo_contenido = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    tamano = table.Column<long>(type: "bigint", nullable: false),
                    creado_por_usuario_id = table.Column<Guid>(type: "uuid", nullable: true),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    eliminada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    eliminada_por_usuario_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_fotos_celular", x => x.id);
                    table.ForeignKey(
                        name: "FK_fotos_celular_celulares_en_venta_celular_id",
                        column: x => x.celular_id,
                        principalTable: "celulares_en_venta",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_fotos_celular_locales_local_id",
                        column: x => x.local_id,
                        principalTable: "locales",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "permisos",
                columns: new[] { "codigo", "descripcion" },
                values: new object[,]
                {
                    { "celulares.gestionar", "Cargar y editar celulares en venta" },
                    { "celulares.ver", "Ver celulares en venta" },
                    { "celulares.ver_imei", "Ver el IMEI completo de los celulares en venta (queda registrado)" }
                });

            migrationBuilder.InsertData(
                table: "roles_permisos",
                columns: new[] { "permiso_codigo", "rol_id" },
                values: new object[,]
                {
                    { "celulares.gestionar", new Guid("0195a000-0000-7000-8000-000000000001") },
                    { "celulares.ver", new Guid("0195a000-0000-7000-8000-000000000001") },
                    { "celulares.ver_imei", new Guid("0195a000-0000-7000-8000-000000000001") },
                    { "celulares.ver", new Guid("0195a000-0000-7000-8000-000000000002") },
                    { "celulares.ver", new Guid("0195a000-0000-7000-8000-000000000003") },
                    { "celulares.gestionar", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "celulares.ver", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "celulares.ver_imei", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "celulares.gestionar", new Guid("0195a000-0000-7000-8000-000000000005") },
                    { "celulares.ver", new Guid("0195a000-0000-7000-8000-000000000005") },
                    { "celulares.ver_imei", new Guid("0195a000-0000-7000-8000-000000000005") }
                });

            migrationBuilder.CreateIndex(
                name: "IX_celulares_en_venta_local_id_estado_creado_en",
                table: "celulares_en_venta",
                columns: new[] { "local_id", "estado", "creado_en" });

            migrationBuilder.CreateIndex(
                name: "IX_celulares_en_venta_local_id_imei",
                table: "celulares_en_venta",
                columns: new[] { "local_id", "imei" },
                unique: true,
                filter: "estado <> 'archivado'");

            migrationBuilder.CreateIndex(
                name: "IX_fotos_celular_celular_id",
                table: "fotos_celular",
                column: "celular_id");

            migrationBuilder.CreateIndex(
                name: "IX_fotos_celular_local_id_celular_id_creado_en",
                table: "fotos_celular",
                columns: new[] { "local_id", "celular_id", "creado_en" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "fotos_celular");

            migrationBuilder.DropTable(
                name: "celulares_en_venta");

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "celulares.gestionar", new Guid("0195a000-0000-7000-8000-000000000001") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "celulares.ver", new Guid("0195a000-0000-7000-8000-000000000001") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "celulares.ver_imei", new Guid("0195a000-0000-7000-8000-000000000001") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "celulares.ver", new Guid("0195a000-0000-7000-8000-000000000002") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "celulares.ver", new Guid("0195a000-0000-7000-8000-000000000003") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "celulares.gestionar", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "celulares.ver", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "celulares.ver_imei", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "celulares.gestionar", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "celulares.ver", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "celulares.ver_imei", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "celulares.gestionar");

            migrationBuilder.DeleteData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "celulares.ver");

            migrationBuilder.DeleteData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "celulares.ver_imei");
        }
    }
}
