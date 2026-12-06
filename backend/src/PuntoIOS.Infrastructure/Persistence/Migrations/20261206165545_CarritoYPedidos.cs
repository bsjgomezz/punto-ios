using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace PuntoIOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CarritoYPedidos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence(
                name: "pedidos_numero_seq");

            migrationBuilder.AddColumn<int>(
                name: "stock_reservado",
                table: "variantes_producto",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "items_carrito",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    cuenta_cliente_id = table.Column<Guid>(type: "uuid", nullable: false),
                    variante_id = table.Column<Guid>(type: "uuid", nullable: false),
                    cantidad = table.Column<int>(type: "integer", nullable: false),
                    agregado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_items_carrito", x => x.id);
                    table.CheckConstraint("CK_items_carrito_cantidad", "cantidad >= 1 AND cantidad <= 10");
                    table.ForeignKey(
                        name: "FK_items_carrito_cuentas_cliente_cuenta_cliente_id",
                        column: x => x.cuenta_cliente_id,
                        principalTable: "cuentas_cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_items_carrito_variantes_producto_variante_id",
                        column: x => x.variante_id,
                        principalTable: "variantes_producto",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "pedidos_tienda",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    local_id = table.Column<Guid>(type: "uuid", nullable: false),
                    numero = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    cuenta_cliente_id = table.Column<Guid>(type: "uuid", nullable: false),
                    cliente_id = table.Column<Guid>(type: "uuid", nullable: true),
                    nombre_cliente = table.Column<string>(type: "character varying(170)", maxLength: 170, nullable: false),
                    telefono_cliente = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    localidad_cliente = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    provincia_cliente = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    entrega = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    direccion = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    nota = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    total = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    texto_busqueda = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: false),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    vence_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    preparado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    preparado_por_usuario_id = table.Column<Guid>(type: "uuid", nullable: true),
                    entregado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    entregado_por_usuario_id = table.Column<Guid>(type: "uuid", nullable: true),
                    cancelado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    cancelado_por = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    cancelado_por_usuario_id = table.Column<Guid>(type: "uuid", nullable: true),
                    motivo_cancelacion = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    items = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_pedidos_tienda", x => x.id);
                    table.CheckConstraint("CK_pedidos_tienda_entrega", "entrega IN ('retiro', 'envio')");
                    table.CheckConstraint("CK_pedidos_tienda_estado", "estado IN ('pendiente', 'preparado', 'entregado', 'cancelado')");
                    table.CheckConstraint("CK_pedidos_tienda_total", "total >= 0");
                    table.ForeignKey(
                        name: "FK_pedidos_tienda_clientes_cliente_id",
                        column: x => x.cliente_id,
                        principalTable: "clientes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_pedidos_tienda_cuentas_cliente_cuenta_cliente_id",
                        column: x => x.cuenta_cliente_id,
                        principalTable: "cuentas_cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_pedidos_tienda_locales_local_id",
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
                    { "pedidos.gestionar", "Preparar, entregar y cancelar pedidos" },
                    { "pedidos.ver", "Ver los pedidos de la tienda" }
                });

            migrationBuilder.InsertData(
                table: "roles_permisos",
                columns: new[] { "permiso_codigo", "rol_id" },
                values: new object[,]
                {
                    { "pedidos.gestionar", new Guid("0195a000-0000-7000-8000-000000000001") },
                    { "pedidos.ver", new Guid("0195a000-0000-7000-8000-000000000001") },
                    { "pedidos.gestionar", new Guid("0195a000-0000-7000-8000-000000000002") },
                    { "pedidos.ver", new Guid("0195a000-0000-7000-8000-000000000002") },
                    { "pedidos.gestionar", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "pedidos.ver", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "pedidos.gestionar", new Guid("0195a000-0000-7000-8000-000000000005") },
                    { "pedidos.ver", new Guid("0195a000-0000-7000-8000-000000000005") }
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_variantes_producto_stock_reservado",
                table: "variantes_producto",
                sql: "stock_reservado >= 0 AND stock_reservado <= stock_actual");

            migrationBuilder.CreateIndex(
                name: "IX_items_carrito_cuenta_cliente_id_variante_id",
                table: "items_carrito",
                columns: new[] { "cuenta_cliente_id", "variante_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_items_carrito_variante_id",
                table: "items_carrito",
                column: "variante_id");

            migrationBuilder.CreateIndex(
                name: "IX_pedidos_tienda_cliente_id",
                table: "pedidos_tienda",
                column: "cliente_id");

            migrationBuilder.CreateIndex(
                name: "IX_pedidos_tienda_cuenta_cliente_id_creado_en",
                table: "pedidos_tienda",
                columns: new[] { "cuenta_cliente_id", "creado_en" });

            migrationBuilder.CreateIndex(
                name: "IX_pedidos_tienda_local_id_estado_vence_en",
                table: "pedidos_tienda",
                columns: new[] { "local_id", "estado", "vence_en" });

            migrationBuilder.CreateIndex(
                name: "IX_pedidos_tienda_local_id_numero",
                table: "pedidos_tienda",
                columns: new[] { "local_id", "numero" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "items_carrito");

            migrationBuilder.DropTable(
                name: "pedidos_tienda");

            migrationBuilder.DropCheckConstraint(
                name: "CK_variantes_producto_stock_reservado",
                table: "variantes_producto");

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "pedidos.gestionar", new Guid("0195a000-0000-7000-8000-000000000001") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "pedidos.ver", new Guid("0195a000-0000-7000-8000-000000000001") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "pedidos.gestionar", new Guid("0195a000-0000-7000-8000-000000000002") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "pedidos.ver", new Guid("0195a000-0000-7000-8000-000000000002") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "pedidos.gestionar", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "pedidos.ver", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "pedidos.gestionar", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "pedidos.ver", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "pedidos.gestionar");

            migrationBuilder.DeleteData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "pedidos.ver");

            migrationBuilder.DropColumn(
                name: "stock_reservado",
                table: "variantes_producto");

            migrationBuilder.DropSequence(
                name: "pedidos_numero_seq");
        }
    }
}
