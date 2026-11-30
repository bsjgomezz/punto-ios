using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PuntoIOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CuentasDeCliente : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "cuentas_cliente",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    firebase_uid = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    email_verificado = table.Column<bool>(type: "boolean", nullable: false),
                    nombre = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    creada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ultimo_ingreso_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cuentas_cliente", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_cuentas_cliente_email",
                table: "cuentas_cliente",
                column: "email");

            migrationBuilder.CreateIndex(
                name: "IX_cuentas_cliente_firebase_uid",
                table: "cuentas_cliente",
                column: "firebase_uid",
                unique: true);

            // Las solicitudes de acceso pasan a ser cuentas de cliente. Se conservan el uid, el email, si lo verificó,
            // el nombre (recortado a la nueva columna), la fecha de creación y el último ingreso. El id es nuevo
            // porque el de la solicitud no tiene por qué coincidir con el de la cuenta.
            migrationBuilder.Sql("""
                INSERT INTO cuentas_cliente
                    (id, firebase_uid, email, email_verificado, nombre, creada_en, ultimo_ingreso_en)
                SELECT gen_random_uuid(), firebase_uid, email, email_verificado,
                       CASE WHEN nombre IS NULL THEN NULL ELSE left(nombre, 100) END,
                       creada_en, ultima_vez_en
                FROM solicitudes_acceso;
                """);

            migrationBuilder.DropTable(
                name: "solicitudes_acceso");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "cuentas_cliente");

            migrationBuilder.CreateTable(
                name: "solicitudes_acceso",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    creada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    email_verificado = table.Column<bool>(type: "boolean", nullable: false),
                    firebase_uid = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    nombre = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    ultima_vez_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_solicitudes_acceso", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_solicitudes_acceso_email",
                table: "solicitudes_acceso",
                column: "email");

            migrationBuilder.CreateIndex(
                name: "IX_solicitudes_acceso_firebase_uid",
                table: "solicitudes_acceso",
                column: "firebase_uid",
                unique: true);
        }
    }
}
