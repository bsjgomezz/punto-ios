using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace PuntoIOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RolesGestionYAdmin2 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "roles",
                columns: new[] { "id", "descripcion", "es_de_sistema", "nombre" },
                values: new object[,]
                {
                    { new Guid("0195a000-0000-7000-8000-000000000004"), "Opera clientes, equipos, reparaciones, presupuestos y entregas; no administra usuarios", true, "Gestión" },
                    { new Guid("0195a000-0000-7000-8000-000000000005"), "Mismos permisos que el Administrador", true, "Admin2" }
                });

            migrationBuilder.InsertData(
                table: "roles_permisos",
                columns: new[] { "permiso_codigo", "rol_id" },
                values: new object[,]
                {
                    { "clientes.crear", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "clientes.editar", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "clientes.seguimiento", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "clientes.ver", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "dispositivos.crear", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "dispositivos.editar", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "dispositivos.ver", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "dispositivos.ver_imei", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "presupuestos.gestionar", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "reparaciones.cambiar_estado", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "reparaciones.crear", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "reparaciones.entregar", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "reparaciones.reparar", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "reparaciones.ver", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "reparaciones.ver_desbloqueo", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "clientes.crear", new Guid("0195a000-0000-7000-8000-000000000005") },
                    { "clientes.editar", new Guid("0195a000-0000-7000-8000-000000000005") },
                    { "clientes.seguimiento", new Guid("0195a000-0000-7000-8000-000000000005") },
                    { "clientes.ver", new Guid("0195a000-0000-7000-8000-000000000005") },
                    { "dispositivos.crear", new Guid("0195a000-0000-7000-8000-000000000005") },
                    { "dispositivos.editar", new Guid("0195a000-0000-7000-8000-000000000005") },
                    { "dispositivos.ver", new Guid("0195a000-0000-7000-8000-000000000005") },
                    { "dispositivos.ver_imei", new Guid("0195a000-0000-7000-8000-000000000005") },
                    { "presupuestos.gestionar", new Guid("0195a000-0000-7000-8000-000000000005") },
                    { "reparaciones.cambiar_estado", new Guid("0195a000-0000-7000-8000-000000000005") },
                    { "reparaciones.crear", new Guid("0195a000-0000-7000-8000-000000000005") },
                    { "reparaciones.entregar", new Guid("0195a000-0000-7000-8000-000000000005") },
                    { "reparaciones.reparar", new Guid("0195a000-0000-7000-8000-000000000005") },
                    { "reparaciones.ver", new Guid("0195a000-0000-7000-8000-000000000005") },
                    { "reparaciones.ver_desbloqueo", new Guid("0195a000-0000-7000-8000-000000000005") },
                    { "roles.ver", new Guid("0195a000-0000-7000-8000-000000000005") },
                    { "usuarios.gestionar", new Guid("0195a000-0000-7000-8000-000000000005") },
                    { "usuarios.ver", new Guid("0195a000-0000-7000-8000-000000000005") }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "clientes.crear", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "clientes.editar", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "clientes.seguimiento", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "clientes.ver", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "dispositivos.crear", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "dispositivos.editar", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "dispositivos.ver", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "dispositivos.ver_imei", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "presupuestos.gestionar", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "reparaciones.cambiar_estado", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "reparaciones.crear", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "reparaciones.entregar", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "reparaciones.reparar", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "reparaciones.ver", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "reparaciones.ver_desbloqueo", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "clientes.crear", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "clientes.editar", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "clientes.seguimiento", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "clientes.ver", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "dispositivos.crear", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "dispositivos.editar", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "dispositivos.ver", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "dispositivos.ver_imei", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "presupuestos.gestionar", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "reparaciones.cambiar_estado", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "reparaciones.crear", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "reparaciones.entregar", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "reparaciones.reparar", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "reparaciones.ver", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "reparaciones.ver_desbloqueo", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "roles.ver", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "usuarios.gestionar", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "usuarios.ver", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "roles",
                keyColumn: "id",
                keyValue: new Guid("0195a000-0000-7000-8000-000000000004"));

            migrationBuilder.DeleteData(
                table: "roles",
                keyColumn: "id",
                keyValue: new Guid("0195a000-0000-7000-8000-000000000005"));
        }
    }
}
