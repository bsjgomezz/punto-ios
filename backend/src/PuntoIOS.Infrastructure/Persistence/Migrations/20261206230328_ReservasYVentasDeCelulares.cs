using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace PuntoIOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ReservasYVentasDeCelulares : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "horas_de_reserva",
                table: "locales",
                type: "integer",
                nullable: false,
                defaultValue: 72);

            migrationBuilder.AddColumn<int>(
                name: "porcentaje_sena_reserva",
                table: "locales",
                type: "integer",
                nullable: false,
                defaultValue: 20);

            migrationBuilder.CreateTable(
                name: "reservas_celular",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    local_id = table.Column<Guid>(type: "uuid", nullable: false),
                    celular_id = table.Column<Guid>(type: "uuid", nullable: false),
                    cliente_id = table.Column<Guid>(type: "uuid", nullable: false),
                    precio_acordado = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    monto_sena = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    metodo_pago_sena = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    creada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    creada_por_usuario_id = table.Column<Guid>(type: "uuid", nullable: true),
                    vence_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    nota = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    destino_sena = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    cancelada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    cancelada_por_usuario_id = table.Column<Guid>(type: "uuid", nullable: true),
                    motivo_cancelacion = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    vencida_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    convertida_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    decidida_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    decidida_por_usuario_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_reservas_celular", x => x.id);
                    table.CheckConstraint("CK_reservas_celular_destino_sena", "destino_sena IN ('pendiente', 'por_decidir', 'devuelta', 'retenida', 'aplicada')");
                    table.CheckConstraint("CK_reservas_celular_estado", "estado IN ('activa', 'convertida', 'vencida', 'cancelada')");
                    table.CheckConstraint("CK_reservas_celular_monto_sena", "monto_sena > 0 AND monto_sena <= precio_acordado");
                    table.ForeignKey(
                        name: "FK_reservas_celular_celulares_en_venta_celular_id",
                        column: x => x.celular_id,
                        principalTable: "celulares_en_venta",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_reservas_celular_clientes_cliente_id",
                        column: x => x.cliente_id,
                        principalTable: "clientes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_reservas_celular_locales_local_id",
                        column: x => x.local_id,
                        principalTable: "locales",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ventas_celular",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    local_id = table.Column<Guid>(type: "uuid", nullable: false),
                    celular_id = table.Column<Guid>(type: "uuid", nullable: false),
                    cliente_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reserva_id = table.Column<Guid>(type: "uuid", nullable: true),
                    precio_final = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    sena_aplicada = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    saldo = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    metodo_pago_saldo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    garantia = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    garantia_dias = table.Column<int>(type: "integer", nullable: true),
                    garantia_vence_en = table.Column<DateOnly>(type: "date", nullable: true),
                    costo_total_snapshot = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                    ganancia_snapshot = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                    vendida_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    vendida_por_usuario_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ventas_celular", x => x.id);
                    table.CheckConstraint("CK_ventas_celular_precio_final", "precio_final > 0");
                    table.CheckConstraint("CK_ventas_celular_saldo", "saldo >= 0 AND saldo = precio_final - sena_aplicada");
                    table.CheckConstraint("CK_ventas_celular_sena_aplicada", "sena_aplicada >= 0");
                    table.ForeignKey(
                        name: "FK_ventas_celular_celulares_en_venta_celular_id",
                        column: x => x.celular_id,
                        principalTable: "celulares_en_venta",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ventas_celular_clientes_cliente_id",
                        column: x => x.cliente_id,
                        principalTable: "clientes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ventas_celular_locales_local_id",
                        column: x => x.local_id,
                        principalTable: "locales",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ventas_celular_reservas_celular_reserva_id",
                        column: x => x.reserva_id,
                        principalTable: "reservas_celular",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.UpdateData(
                table: "locales",
                keyColumn: "id",
                keyValue: new Guid("0195a000-0000-7000-8000-0000000000a1"),
                columns: new[] { "horas_de_reserva", "porcentaje_sena_reserva" },
                values: new object[] { 72, 20 });

            migrationBuilder.InsertData(
                table: "permisos",
                columns: new[] { "codigo", "descripcion" },
                values: new object[] { "celulares.vender", "Reservar y vender celulares (cobrar seña y saldo)" });

            migrationBuilder.InsertData(
                table: "roles_permisos",
                columns: new[] { "permiso_codigo", "rol_id" },
                values: new object[,]
                {
                    { "celulares.vender", new Guid("0195a000-0000-7000-8000-000000000001") },
                    { "celulares.vender", new Guid("0195a000-0000-7000-8000-000000000002") },
                    { "celulares.vender", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "celulares.vender", new Guid("0195a000-0000-7000-8000-000000000005") }
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_locales_horas_de_reserva",
                table: "locales",
                sql: "horas_de_reserva >= 1 AND horas_de_reserva <= 720");

            migrationBuilder.AddCheckConstraint(
                name: "CK_locales_porcentaje_sena_reserva",
                table: "locales",
                sql: "porcentaje_sena_reserva >= 0 AND porcentaje_sena_reserva <= 100");

            migrationBuilder.CreateIndex(
                name: "IX_reservas_celular_celular_id_activa",
                table: "reservas_celular",
                column: "celular_id",
                unique: true,
                filter: "estado = 'activa'");

            migrationBuilder.CreateIndex(
                name: "IX_reservas_celular_celular_id_creada_en",
                table: "reservas_celular",
                columns: new[] { "celular_id", "creada_en" });

            migrationBuilder.CreateIndex(
                name: "IX_reservas_celular_cliente_id",
                table: "reservas_celular",
                column: "cliente_id");

            migrationBuilder.CreateIndex(
                name: "IX_reservas_celular_local_id_destino_sena",
                table: "reservas_celular",
                columns: new[] { "local_id", "destino_sena" });

            migrationBuilder.CreateIndex(
                name: "IX_reservas_celular_local_id_estado_vence_en",
                table: "reservas_celular",
                columns: new[] { "local_id", "estado", "vence_en" });

            migrationBuilder.CreateIndex(
                name: "IX_ventas_celular_celular_id",
                table: "ventas_celular",
                column: "celular_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ventas_celular_cliente_id",
                table: "ventas_celular",
                column: "cliente_id");

            migrationBuilder.CreateIndex(
                name: "IX_ventas_celular_local_id_vendida_en",
                table: "ventas_celular",
                columns: new[] { "local_id", "vendida_en" });

            migrationBuilder.CreateIndex(
                name: "IX_ventas_celular_reserva_id",
                table: "ventas_celular",
                column: "reserva_id",
                unique: true,
                filter: "reserva_id IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ventas_celular");

            migrationBuilder.DropTable(
                name: "reservas_celular");

            migrationBuilder.DropCheckConstraint(
                name: "CK_locales_horas_de_reserva",
                table: "locales");

            migrationBuilder.DropCheckConstraint(
                name: "CK_locales_porcentaje_sena_reserva",
                table: "locales");

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "celulares.vender", new Guid("0195a000-0000-7000-8000-000000000001") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "celulares.vender", new Guid("0195a000-0000-7000-8000-000000000002") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "celulares.vender", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "celulares.vender", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "celulares.vender");

            migrationBuilder.DropColumn(
                name: "horas_de_reserva",
                table: "locales");

            migrationBuilder.DropColumn(
                name: "porcentaje_sena_reserva",
                table: "locales");
        }
    }
}
