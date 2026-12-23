using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace PuntoIOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DecisionesDelLocal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ventas_celular_reserva_id",
                table: "ventas_celular");

            migrationBuilder.DropCheckConstraint(
                name: "CK_movimientos_dinero_origen",
                table: "movimientos_dinero");

            migrationBuilder.AddColumn<Guid>(
                name: "cobro_id",
                table: "pedidos_tienda",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "cobro_id",
                table: "ordenes_reparacion",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "pago_en",
                table: "gastos_reacondicionamiento",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "pago_forma",
                table: "gastos_reacondicionamiento",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "pago_monto",
                table: "gastos_reacondicionamiento",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "pago_movimiento_id",
                table: "gastos_reacondicionamiento",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "pago_compra_en",
                table: "celulares_en_venta",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "pago_compra_forma",
                table: "celulares_en_venta",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "pago_compra_monto",
                table: "celulares_en_venta",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "pago_compra_movimiento_id",
                table: "celulares_en_venta",
                type: "uuid",
                nullable: true);

            migrationBuilder.InsertData(
                table: "permisos",
                columns: new[] { "codigo", "descripcion" },
                values: new object[,]
                {
                    { "entregas.anular", "Deshacer entregas y ventas ya cobradas (queda registrado)" },
                    { "precios.definir", "Poner y cambiar precios" }
                });

            migrationBuilder.InsertData(
                table: "roles_permisos",
                columns: new[] { "permiso_codigo", "rol_id" },
                values: new object[,]
                {
                    { "entregas.anular", new Guid("0195a000-0000-7000-8000-000000000001") },
                    { "precios.definir", new Guid("0195a000-0000-7000-8000-000000000001") },
                    { "precios.definir", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "precios.definir", new Guid("0195a000-0000-7000-8000-000000000005") }
                });

            migrationBuilder.UpdateData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "finanzas.retiros",
                column: "descripcion",
                value: "Ver y cargar los retiros personales (queda registrado)");

            migrationBuilder.CreateIndex(
                name: "IX_ventas_celular_reserva_id",
                table: "ventas_celular",
                column: "reserva_id",
                unique: true,
                filter: "reserva_id IS NOT NULL AND anulada_en IS NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_movimientos_dinero_origen",
                table: "movimientos_dinero",
                sql: "origen IN ('reparacion','sena','venta_celular','mostrador','pedido_web','compra','gasto','retiro','transferencia','cierre','efectivo_inicial','compra_celular','arreglo_celular')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_gastos_reacondicionamiento_pago",
                table: "gastos_reacondicionamiento",
                sql: "pago_forma IS NULL OR (pago_forma IN ('efectivo', 'transferencia', 'pendiente', 'sin_plata') AND pago_monto IS NOT NULL AND pago_monto BETWEEN 0 AND monto)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_celulares_en_venta_pago_compra",
                table: "celulares_en_venta",
                sql: "pago_compra_forma IS NULL OR (pago_compra_forma IN ('efectivo', 'transferencia', 'pendiente', 'sin_plata') AND costo_compra IS NOT NULL AND pago_compra_monto IS NOT NULL AND pago_compra_monto BETWEEN 0 AND costo_compra)");

            // Un rol "Gestión" creado a mano (no el de sistema) recibe el permiso de precios una sola vez. No corre en el arranque:
            // si el dueño después se lo quita, no vuelve. Los demás roles hechos a mano no lo reciben, aunque carguen celulares o
            // accesorios: el que tenga que poner precios lo decide el Administrador.
            migrationBuilder.Sql("""
                INSERT INTO roles_permisos (rol_id, permiso_codigo)
                SELECT r.id, 'precios.definir'
                FROM roles r
                WHERE r.nombre_normalizado = 'gestion'
                   OR lower(btrim(translate(r.nombre, 'ÁÉÍÓÚÜÀÈÌÒÙáéíóúüàèìòù', 'AEIOUUAEIOUaeiouuaeiou'))) = 'gestion'
                ON CONFLICT (rol_id, permiso_codigo) DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Si ya hay plata registrada por equipos o arreglos, o una reserva vendida dos veces (una venta deshecha), las
            // restricciones de antes no se pueden volver a poner y esto falla sin cambiar nada: el libro no se borra.

            // Los puede tener cualquier rol (la migración de datos o la pantalla de roles).
            migrationBuilder.Sql("DELETE FROM roles_permisos WHERE permiso_codigo IN ('precios.definir', 'entregas.anular') AND rol_id NOT IN ('0195a000-0000-7000-8000-000000000001', '0195a000-0000-7000-8000-000000000004', '0195a000-0000-7000-8000-000000000005');");
            migrationBuilder.Sql("DELETE FROM roles_permisos WHERE permiso_codigo = 'entregas.anular' AND rol_id <> '0195a000-0000-7000-8000-000000000001';");

            migrationBuilder.DropIndex(
                name: "IX_ventas_celular_reserva_id",
                table: "ventas_celular");

            migrationBuilder.DropCheckConstraint(
                name: "CK_movimientos_dinero_origen",
                table: "movimientos_dinero");

            migrationBuilder.DropCheckConstraint(
                name: "CK_gastos_reacondicionamiento_pago",
                table: "gastos_reacondicionamiento");

            migrationBuilder.DropCheckConstraint(
                name: "CK_celulares_en_venta_pago_compra",
                table: "celulares_en_venta");

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "entregas.anular", new Guid("0195a000-0000-7000-8000-000000000001") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "precios.definir", new Guid("0195a000-0000-7000-8000-000000000001") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "precios.definir", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "precios.definir", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "entregas.anular");

            migrationBuilder.DeleteData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "precios.definir");

            migrationBuilder.UpdateData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "finanzas.retiros",
                column: "descripcion",
                value: "Cargar retiros personales (queda registrado)");

            migrationBuilder.DropColumn(
                name: "cobro_id",
                table: "pedidos_tienda");

            migrationBuilder.DropColumn(
                name: "cobro_id",
                table: "ordenes_reparacion");

            migrationBuilder.DropColumn(
                name: "pago_en",
                table: "gastos_reacondicionamiento");

            migrationBuilder.DropColumn(
                name: "pago_forma",
                table: "gastos_reacondicionamiento");

            migrationBuilder.DropColumn(
                name: "pago_monto",
                table: "gastos_reacondicionamiento");

            migrationBuilder.DropColumn(
                name: "pago_movimiento_id",
                table: "gastos_reacondicionamiento");

            migrationBuilder.DropColumn(
                name: "pago_compra_en",
                table: "celulares_en_venta");

            migrationBuilder.DropColumn(
                name: "pago_compra_forma",
                table: "celulares_en_venta");

            migrationBuilder.DropColumn(
                name: "pago_compra_monto",
                table: "celulares_en_venta");

            migrationBuilder.DropColumn(
                name: "pago_compra_movimiento_id",
                table: "celulares_en_venta");

            migrationBuilder.CreateIndex(
                name: "IX_ventas_celular_reserva_id",
                table: "ventas_celular",
                column: "reserva_id",
                unique: true,
                filter: "reserva_id IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_movimientos_dinero_origen",
                table: "movimientos_dinero",
                sql: "origen IN ('reparacion','sena','venta_celular','mostrador','pedido_web','compra','gasto','retiro','transferencia','cierre','efectivo_inicial')");
        }
    }
}
