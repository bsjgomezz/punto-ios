using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PuntoIOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CompraDeIphones : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "pedido_id",
                table: "ventas_celular",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "celulares",
                table: "pedidos_tienda",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "reservado_por_pedido_id",
                table: "celulares_en_venta",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "celulares_carrito",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    cuenta_cliente_id = table.Column<Guid>(type: "uuid", nullable: false),
                    celular_id = table.Column<Guid>(type: "uuid", nullable: false),
                    agregado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_celulares_carrito", x => x.id);
                    table.ForeignKey(
                        name: "FK_celulares_carrito_celulares_en_venta_celular_id",
                        column: x => x.celular_id,
                        principalTable: "celulares_en_venta",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_celulares_carrito_cuentas_cliente_cuenta_cliente_id",
                        column: x => x.cuenta_cliente_id,
                        principalTable: "cuentas_cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ventas_celular_pedido_id",
                table: "ventas_celular",
                column: "pedido_id");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ventas_celular_un_origen",
                table: "ventas_celular",
                sql: "pedido_id IS NULL OR reserva_id IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_celulares_en_venta_reservado_por_pedido_id",
                table: "celulares_en_venta",
                column: "reservado_por_pedido_id");

            migrationBuilder.AddCheckConstraint(
                name: "CK_celulares_en_venta_reservado_por_pedido",
                table: "celulares_en_venta",
                sql: "reservado_por_pedido_id IS NULL OR estado = 'reservado'");

            migrationBuilder.CreateIndex(
                name: "IX_celulares_carrito_celular_id",
                table: "celulares_carrito",
                column: "celular_id");

            migrationBuilder.CreateIndex(
                name: "IX_celulares_carrito_cuenta_cliente_id_celular_id",
                table: "celulares_carrito",
                columns: new[] { "cuenta_cliente_id", "celular_id" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_celulares_en_venta_pedidos_tienda_reservado_por_pedido_id",
                table: "celulares_en_venta",
                column: "reservado_por_pedido_id",
                principalTable: "pedidos_tienda",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ventas_celular_pedidos_tienda_pedido_id",
                table: "ventas_celular",
                column: "pedido_id",
                principalTable: "pedidos_tienda",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // Los pedidos que ya existían se leen con la lista de celulares vacía (en null también se lee así).
            migrationBuilder.Sql("UPDATE pedidos_tienda SET celulares = '[]' WHERE celulares IS NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_celulares_en_venta_pedidos_tienda_reservado_por_pedido_id",
                table: "celulares_en_venta");

            migrationBuilder.DropForeignKey(
                name: "FK_ventas_celular_pedidos_tienda_pedido_id",
                table: "ventas_celular");

            migrationBuilder.DropTable(
                name: "celulares_carrito");

            migrationBuilder.DropIndex(
                name: "IX_ventas_celular_pedido_id",
                table: "ventas_celular");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ventas_celular_un_origen",
                table: "ventas_celular");

            migrationBuilder.DropIndex(
                name: "IX_celulares_en_venta_reservado_por_pedido_id",
                table: "celulares_en_venta");

            migrationBuilder.DropCheckConstraint(
                name: "CK_celulares_en_venta_reservado_por_pedido",
                table: "celulares_en_venta");

            migrationBuilder.DropColumn(
                name: "pedido_id",
                table: "ventas_celular");

            migrationBuilder.DropColumn(
                name: "celulares",
                table: "pedidos_tienda");

            migrationBuilder.DropColumn(
                name: "reservado_por_pedido_id",
                table: "celulares_en_venta");
        }
    }
}
