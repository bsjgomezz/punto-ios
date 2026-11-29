using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace PuntoIOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class FlujoSimplificadoDeReparaciones : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Roles creados a mano: se les quitan los permisos retirados antes de borrarlos del catálogo.
            migrationBuilder.Sql(@"DELETE FROM roles_permisos WHERE permiso_codigo IN ('reparaciones.cambiar_estado','reparaciones.entregar') AND rol_id NOT IN ('0195a000-0000-7000-8000-000000000001','0195a000-0000-7000-8000-000000000002','0195a000-0000-7000-8000-000000000003','0195a000-0000-7000-8000-000000000004','0195a000-0000-7000-8000-000000000005');");

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "reparaciones.cambiar_estado", new Guid("0195a000-0000-7000-8000-000000000001") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "reparaciones.entregar", new Guid("0195a000-0000-7000-8000-000000000001") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "reparaciones.cambiar_estado", new Guid("0195a000-0000-7000-8000-000000000002") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "reparaciones.entregar", new Guid("0195a000-0000-7000-8000-000000000002") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "reparaciones.cambiar_estado", new Guid("0195a000-0000-7000-8000-000000000003") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "reparaciones.cambiar_estado", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "reparaciones.entregar", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "reparaciones.cambiar_estado", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "reparaciones.entregar", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "reparaciones.cambiar_estado");

            migrationBuilder.DeleteData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "reparaciones.entregar");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "enviada_en",
                table: "versiones_presupuesto",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "enviada_por_usuario_id",
                table: "versiones_presupuesto",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "informe_no_realizado",
                table: "ordenes_reparacion",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "plazo_retiro_desde",
                table: "ordenes_reparacion",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.UpdateData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "presupuestos.gestionar",
                column: "descripcion",
                value: "Armar, enviar y eliminar versiones del presupuesto y registrar su aprobación o rechazo (queda registrado)");

            migrationBuilder.InsertData(
                table: "permisos",
                columns: new[] { "codigo", "descripcion" },
                values: new object[,]
                {
                    { "reparaciones.cancelar", "Cancelar una orden a la espera de recibir o recibida (queda registrado)" },
                    { "reparaciones.recepcion", "Marcar el equipo recibido y entregarlo, con el cobro y la garantía (queda registrado)" },
                    { "reparaciones.trabajo_tecnico", "Empezar a diagnosticar, no realizar la reparación (con informe) y marcarla terminada (queda registrado)" }
                });

            migrationBuilder.InsertData(
                table: "roles_permisos",
                columns: new[] { "permiso_codigo", "rol_id" },
                values: new object[,]
                {
                    { "reparaciones.cancelar", new Guid("0195a000-0000-7000-8000-000000000001") },
                    { "reparaciones.recepcion", new Guid("0195a000-0000-7000-8000-000000000001") },
                    { "reparaciones.trabajo_tecnico", new Guid("0195a000-0000-7000-8000-000000000001") },
                    { "reparaciones.recepcion", new Guid("0195a000-0000-7000-8000-000000000002") },
                    { "reparaciones.trabajo_tecnico", new Guid("0195a000-0000-7000-8000-000000000003") },
                    { "reparaciones.cancelar", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "reparaciones.recepcion", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "reparaciones.trabajo_tecnico", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "reparaciones.cancelar", new Guid("0195a000-0000-7000-8000-000000000005") },
                    { "reparaciones.recepcion", new Guid("0195a000-0000-7000-8000-000000000005") },
                    { "reparaciones.trabajo_tecnico", new Guid("0195a000-0000-7000-8000-000000000005") }
                });

            // Datos: el plazo de retiro arranca cuando la orden llegó a su estado actual (según la auditoría) y
            // después se pasan los estados viejos a los nuevos. Los presupuestos existentes quedan como enviados.
            migrationBuilder.Sql(@"
UPDATE ordenes_reparacion o SET plazo_retiro_desde = COALESCE(
  (SELECT max(a.fecha) FROM auditoria a
    WHERE a.entidad = 'reparacion' AND a.entidad_id = o.id
      AND a.cambios @> jsonb_build_array(jsonb_build_object('Campo', 'estado', 'Nuevo', o.estado))),
  now())
WHERE o.estado IN ('listo_para_retirar', 'presupuesto_rechazado', 'irreparable');

UPDATE ordenes_reparacion SET estado = CASE estado
  WHEN 'en_pruebas' THEN 'diagnosticando'
  WHEN 'en_diagnostico' THEN 'diagnosticando'
  WHEN 'esperando_presupuesto' THEN 'diagnosticando'
  WHEN 'presupuesto_enviado' THEN 'esperando_aprobacion'
  WHEN 'en_reparacion' THEN 'aprobado'
  WHEN 'esperando_repuesto' THEN 'aprobado'
  WHEN 'reparacion_completada' THEN 'aprobado'
  WHEN 'presupuesto_rechazado' THEN 'devolucion_sin_reparar'
  WHEN 'irreparable' THEN 'devolucion_sin_reparar'
  ELSE estado END
WHERE estado IN ('en_pruebas', 'en_diagnostico', 'esperando_presupuesto', 'presupuesto_enviado',
                 'en_reparacion', 'esperando_repuesto', 'reparacion_completada', 'presupuesto_rechazado', 'irreparable');

UPDATE versiones_presupuesto SET enviada_en = creado_en, enviada_por_usuario_id = creado_por_usuario_id
WHERE enviada_en IS NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Reversión aproximada (ver SDD §6): los estados finos originales no se pueden reconstruir.
            migrationBuilder.Sql(@"
DELETE FROM roles_permisos WHERE permiso_codigo IN ('reparaciones.recepcion', 'reparaciones.trabajo_tecnico', 'reparaciones.cancelar') AND rol_id NOT IN ('0195a000-0000-7000-8000-000000000001','0195a000-0000-7000-8000-000000000002','0195a000-0000-7000-8000-000000000003','0195a000-0000-7000-8000-000000000004','0195a000-0000-7000-8000-000000000005');

UPDATE versiones_presupuesto SET eliminada_en = now() WHERE enviada_en IS NULL AND eliminada_en IS NULL;

UPDATE ordenes_reparacion o SET estado = CASE
  WHEN o.estado = 'esperando_recepcion' THEN 'recibido'
  WHEN o.estado = 'diagnosticando' THEN 'en_diagnostico'
  WHEN EXISTS (SELECT 1 FROM versiones_presupuesto v
                WHERE v.orden_id = o.id AND v.eliminada_en IS NULL AND v.respuesta_aprobada = false
                  AND NOT EXISTS (SELECT 1 FROM versiones_presupuesto w
                                   WHERE w.orden_id = o.id AND w.eliminada_en IS NULL AND w.numero > v.numero))
    THEN 'presupuesto_rechazado'
  ELSE 'irreparable' END
WHERE o.estado IN ('esperando_recepcion', 'diagnosticando', 'devolucion_sin_reparar');");

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "reparaciones.cancelar", new Guid("0195a000-0000-7000-8000-000000000001") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "reparaciones.recepcion", new Guid("0195a000-0000-7000-8000-000000000001") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "reparaciones.trabajo_tecnico", new Guid("0195a000-0000-7000-8000-000000000001") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "reparaciones.recepcion", new Guid("0195a000-0000-7000-8000-000000000002") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "reparaciones.trabajo_tecnico", new Guid("0195a000-0000-7000-8000-000000000003") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "reparaciones.cancelar", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "reparaciones.recepcion", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "reparaciones.trabajo_tecnico", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "reparaciones.cancelar", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "reparaciones.recepcion", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "reparaciones.trabajo_tecnico", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "reparaciones.cancelar");

            migrationBuilder.DeleteData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "reparaciones.recepcion");

            migrationBuilder.DeleteData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "reparaciones.trabajo_tecnico");

            migrationBuilder.DropColumn(
                name: "enviada_en",
                table: "versiones_presupuesto");

            migrationBuilder.DropColumn(
                name: "enviada_por_usuario_id",
                table: "versiones_presupuesto");

            migrationBuilder.DropColumn(
                name: "informe_no_realizado",
                table: "ordenes_reparacion");

            migrationBuilder.DropColumn(
                name: "plazo_retiro_desde",
                table: "ordenes_reparacion");

            migrationBuilder.UpdateData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "presupuestos.gestionar",
                column: "descripcion",
                value: "Crear versiones del presupuesto y registrar su aprobación o rechazo (queda registrado)");

            migrationBuilder.InsertData(
                table: "permisos",
                columns: new[] { "codigo", "descripcion" },
                values: new object[,]
                {
                    { "reparaciones.cambiar_estado", "Cambiar el estado de una orden de reparación (queda registrado)" },
                    { "reparaciones.entregar", "Entregar el equipo, registrar el cobro y la garantía (queda registrado)" }
                });

            migrationBuilder.InsertData(
                table: "roles_permisos",
                columns: new[] { "permiso_codigo", "rol_id" },
                values: new object[,]
                {
                    { "reparaciones.cambiar_estado", new Guid("0195a000-0000-7000-8000-000000000001") },
                    { "reparaciones.entregar", new Guid("0195a000-0000-7000-8000-000000000001") },
                    { "reparaciones.cambiar_estado", new Guid("0195a000-0000-7000-8000-000000000002") },
                    { "reparaciones.entregar", new Guid("0195a000-0000-7000-8000-000000000002") },
                    { "reparaciones.cambiar_estado", new Guid("0195a000-0000-7000-8000-000000000003") },
                    { "reparaciones.cambiar_estado", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "reparaciones.entregar", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "reparaciones.cambiar_estado", new Guid("0195a000-0000-7000-8000-000000000005") },
                    { "reparaciones.entregar", new Guid("0195a000-0000-7000-8000-000000000005") }
                });
        }
    }
}
