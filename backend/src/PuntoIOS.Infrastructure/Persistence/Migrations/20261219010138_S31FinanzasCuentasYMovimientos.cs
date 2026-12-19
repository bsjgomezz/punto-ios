using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace PuntoIOS.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// S31 (F11): cuentas de dinero por local, mapa método de pago → cuenta, libro único de movimientos (índice único por
    /// origen, id del origen y tipo), permisos de finanzas y caja, y carga histórica de los cobros ya registrados.
    /// Admite mercado_pago en ventas_mostrador (faltaba en su CHECK).
    /// Down borra las tablas (y con ellas el libro): solo para volver atrás una versión del esquema.
    /// </summary>
    public partial class S31FinanzasCuentasYMovimientos : Migration
    {
        /// <summary>
        /// Siembra en CADA local las cuentas Efectivo, Banco y Mercado Pago y el mapa método de pago → cuenta
        /// (efectivo → Efectivo; transferencia, débito y crédito → Banco; mercado_pago → Mercado Pago). Es el mismo mapa que
        /// <c>CuentasDeDineroPorDefecto</c> del dominio (una prueba de integración lo verifica). Idempotente.
        /// </summary>
        public const string SembrarCuentasSql = """
            INSERT INTO cuentas_dinero (id, local_id, nombre, codigo, activa, es_efectivo)
            SELECT gen_random_uuid(), l.id, c.nombre, c.codigo, TRUE, c.es_efectivo
            FROM locales l
            CROSS JOIN (VALUES
                ('Efectivo', 'efectivo', TRUE),
                ('Banco', 'banco', FALSE),
                ('Mercado Pago', 'mercado_pago', FALSE)) AS c(nombre, codigo, es_efectivo)
            ON CONFLICT (local_id, codigo) DO NOTHING;

            INSERT INTO cuentas_metodos_pago (id, local_id, metodo_pago, cuenta_id)
            SELECT gen_random_uuid(), cu.local_id, m.metodo, cu.id
            FROM (VALUES
                ('efectivo', 'efectivo'),
                ('transferencia_bancaria', 'banco'),
                ('tarjeta_debito', 'banco'),
                ('tarjeta_credito', 'banco'),
                ('mercado_pago', 'mercado_pago')) AS m(metodo, cuenta)
            JOIN cuentas_dinero cu ON cu.codigo = m.cuenta
            ON CONFLICT (local_id, metodo_pago) DO NOTHING;
            """;

        /// <summary>
        /// Permisos nuevos a los roles creados a mano, por nombre normalizado (como en F10): un rol "Gestión" recibe
        /// finanzas.ver, finanzas.gastos y caja.operar (no los retiros); un rol "Recepción", "Recepción/Ventas" o
        /// "Recepción y ventas" recibe caja.operar. Los roles de sistema ya los reciben por la siembra del modelo. Corre una
        /// sola vez (si el dueño después se los quita, no vuelven).
        /// </summary>
        public const string PermisosPorRolSql = """
            INSERT INTO roles_permisos (rol_id, permiso_codigo)
            SELECT r.id, p.codigo
            FROM roles r
            CROSS JOIN (VALUES ('finanzas.ver'), ('finanzas.gastos'), ('caja.operar')) AS p(codigo)
            WHERE r.nombre_normalizado = 'gestion'
            ON CONFLICT (rol_id, permiso_codigo) DO NOTHING;

            INSERT INTO roles_permisos (rol_id, permiso_codigo)
            SELECT r.id, 'caja.operar'
            FROM roles r
            WHERE r.nombre_normalizado IN ('recepcion', 'recepcion/ventas', 'recepcion y ventas')
            ON CONFLICT (rol_id, permiso_codigo) DO NOTHING;
            """;

        /// <summary>
        /// Carga histórica: los cobros y devoluciones ya registrados pasan al libro con las mismas reglas que usan hoy los
        /// casos de uso (cuenta por el mapa del local; un contraasiento va a la cuenta del movimiento que revierte; misma
        /// categoría). Entregas de reparación con cobro, señas de reservas (y su devolución), saldo de ventas de celulares,
        /// ventas de mostrador (y su anulación). Los pedidos web entregados y las compras no tenían cobro/pago registrado:
        /// no generan movimientos. Idempotente: <c>ON CONFLICT DO NOTHING</c> sobre el índice único (origen, origen_id, tipo).
        /// </summary>
        public const string CargaHistoricaSql = """
            -- Entregas de reparación con cobro.
            INSERT INTO movimientos_dinero
                (id, local_id, cuenta_id, fecha, tipo, categoria, monto, origen, origen_id, descripcion, usuario_id, creado_en)
            SELECT gen_random_uuid(), o.local_id, m.cuenta_id, COALESCE(o.entregado_en, o.creado_en), 'ingreso', 'Reparación',
                   o.monto_cobrado, 'reparacion', o.id, 'Reparación ' || o.numero, NULL, now()
            FROM ordenes_reparacion o
            JOIN cuentas_metodos_pago m ON m.local_id = o.local_id AND m.metodo_pago = o.metodo_pago
            WHERE o.monto_cobrado > 0
            ON CONFLICT (origen, origen_id, tipo) DO NOTHING;

            -- Señas de reservas de celulares (anticipo: entra al reservar).
            INSERT INTO movimientos_dinero
                (id, local_id, cuenta_id, fecha, tipo, categoria, monto, origen, origen_id, descripcion, usuario_id, creado_en)
            SELECT gen_random_uuid(), r.local_id, m.cuenta_id, r.creada_en, 'ingreso', 'Seña reserva', r.monto_sena,
                   'sena', r.id, btrim('Seña reserva ' || c.marca || ' ' || c.modelo), r.creada_por_usuario_id, now()
            FROM reservas_celular r
            JOIN celulares_en_venta c ON c.id = r.celular_id
            JOIN cuentas_metodos_pago m ON m.local_id = r.local_id AND m.metodo_pago = r.metodo_pago_sena
            WHERE r.monto_sena > 0
            ON CONFLICT (origen, origen_id, tipo) DO NOTHING;

            -- Señas devueltas: egreso en la cuenta donde entró la seña.
            INSERT INTO movimientos_dinero
                (id, local_id, cuenta_id, fecha, tipo, categoria, monto, origen, origen_id, descripcion, usuario_id, creado_en)
            SELECT gen_random_uuid(), i.local_id, i.cuenta_id, COALESCE(r.decidida_en, r.creada_en), 'egreso', i.categoria,
                   i.monto, 'sena', r.id, 'Devolución de seña', r.decidida_por_usuario_id, now()
            FROM reservas_celular r
            JOIN movimientos_dinero i ON i.origen = 'sena' AND i.origen_id = r.id AND i.tipo = 'ingreso'
            WHERE r.destino_sena = 'devuelta'
            ON CONFLICT (origen, origen_id, tipo) DO NOTHING;

            -- Ventas de celulares: solo el saldo (la seña aplicada ya entró al reservar).
            INSERT INTO movimientos_dinero
                (id, local_id, cuenta_id, fecha, tipo, categoria, monto, origen, origen_id, descripcion, usuario_id, creado_en)
            SELECT gen_random_uuid(), v.local_id, m.cuenta_id, v.vendida_en, 'ingreso', 'Venta celular', v.saldo,
                   'venta_celular', v.id, btrim('Venta celular ' || c.marca || ' ' || c.modelo), v.vendida_por_usuario_id, now()
            FROM ventas_celular v
            JOIN celulares_en_venta c ON c.id = v.celular_id
            JOIN cuentas_metodos_pago m ON m.local_id = v.local_id AND m.metodo_pago = v.metodo_pago_saldo
            WHERE v.saldo > 0
            ON CONFLICT (origen, origen_id, tipo) DO NOTHING;

            -- Ventas de mostrador (también las anuladas: el cobro existió).
            INSERT INTO movimientos_dinero
                (id, local_id, cuenta_id, fecha, tipo, categoria, monto, origen, origen_id, descripcion, usuario_id, creado_en)
            SELECT gen_random_uuid(), v.local_id, m.cuenta_id, v.registrada_en, 'ingreso', 'Venta mostrador', v.total,
                   'mostrador', v.id, 'Venta mostrador ' || v.numero, v.usuario_id, now()
            FROM ventas_mostrador v
            JOIN cuentas_metodos_pago m ON m.local_id = v.local_id AND m.metodo_pago = v.metodo_pago
            WHERE v.total > 0
            ON CONFLICT (origen, origen_id, tipo) DO NOTHING;

            -- Anulaciones de mostrador: egreso en la cuenta donde entró la venta.
            INSERT INTO movimientos_dinero
                (id, local_id, cuenta_id, fecha, tipo, categoria, monto, origen, origen_id, descripcion, usuario_id, creado_en)
            SELECT gen_random_uuid(), i.local_id, i.cuenta_id, COALESCE(v.anulada_en, v.registrada_en), 'egreso', i.categoria,
                   i.monto, 'mostrador', v.id, 'Anulación venta mostrador ' || v.numero, v.anulada_por_usuario_id, now()
            FROM ventas_mostrador v
            JOIN movimientos_dinero i ON i.origen = 'mostrador' AND i.origen_id = v.id AND i.tipo = 'ingreso'
            WHERE v.estado = 'anulada'
            ON CONFLICT (origen, origen_id, tipo) DO NOTHING;
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ventas_mostrador_metodo_pago",
                table: "ventas_mostrador");

            migrationBuilder.CreateTable(
                name: "cuentas_dinero",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    local_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    codigo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    activa = table.Column<bool>(type: "boolean", nullable: false),
                    es_efectivo = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cuentas_dinero", x => x.id);
                    table.ForeignKey(
                        name: "FK_cuentas_dinero_locales_local_id",
                        column: x => x.local_id,
                        principalTable: "locales",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "cuentas_metodos_pago",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    local_id = table.Column<Guid>(type: "uuid", nullable: false),
                    metodo_pago = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    cuenta_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cuentas_metodos_pago", x => x.id);
                    table.ForeignKey(
                        name: "FK_cuentas_metodos_pago_cuentas_dinero_cuenta_id",
                        column: x => x.cuenta_id,
                        principalTable: "cuentas_dinero",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_cuentas_metodos_pago_locales_local_id",
                        column: x => x.local_id,
                        principalTable: "locales",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "movimientos_dinero",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    local_id = table.Column<Guid>(type: "uuid", nullable: false),
                    cuenta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    fecha = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    tipo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    categoria = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    monto = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    origen = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    origen_id = table.Column<Guid>(type: "uuid", nullable: false),
                    descripcion = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: true),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_movimientos_dinero", x => x.id);
                    table.CheckConstraint("CK_movimientos_dinero_monto", "monto > 0");
                    table.CheckConstraint("CK_movimientos_dinero_origen", "origen IN ('reparacion','sena','venta_celular','mostrador','pedido_web','compra','gasto','retiro','transferencia','cierre')");
                    table.CheckConstraint("CK_movimientos_dinero_tipo", "tipo IN ('ingreso','egreso','transferencia','ajuste_cierre')");
                    table.ForeignKey(
                        name: "FK_movimientos_dinero_cuentas_dinero_cuenta_id",
                        column: x => x.cuenta_id,
                        principalTable: "cuentas_dinero",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_movimientos_dinero_locales_local_id",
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
                    { "caja.operar", "Abrir y cerrar la caja diaria del local" },
                    { "finanzas.gastos", "Cargar gastos operativos (queda registrado)" },
                    { "finanzas.retiros", "Cargar retiros personales (queda registrado)" },
                    { "finanzas.ver", "Ver finanzas: cuentas, movimientos, caja y reportes" }
                });

            migrationBuilder.InsertData(
                table: "roles_permisos",
                columns: new[] { "permiso_codigo", "rol_id" },
                values: new object[,]
                {
                    { "caja.operar", new Guid("0195a000-0000-7000-8000-000000000001") },
                    { "finanzas.gastos", new Guid("0195a000-0000-7000-8000-000000000001") },
                    { "finanzas.retiros", new Guid("0195a000-0000-7000-8000-000000000001") },
                    { "finanzas.ver", new Guid("0195a000-0000-7000-8000-000000000001") },
                    { "caja.operar", new Guid("0195a000-0000-7000-8000-000000000002") },
                    { "caja.operar", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "finanzas.gastos", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "finanzas.ver", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "caja.operar", new Guid("0195a000-0000-7000-8000-000000000005") },
                    { "finanzas.gastos", new Guid("0195a000-0000-7000-8000-000000000005") },
                    { "finanzas.retiros", new Guid("0195a000-0000-7000-8000-000000000005") },
                    { "finanzas.ver", new Guid("0195a000-0000-7000-8000-000000000005") }
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_ventas_mostrador_metodo_pago",
                table: "ventas_mostrador",
                sql: "metodo_pago IN ('efectivo', 'transferencia_bancaria', 'tarjeta_debito', 'tarjeta_credito', 'mercado_pago')");

            migrationBuilder.CreateIndex(
                name: "IX_cuentas_dinero_local_id_codigo",
                table: "cuentas_dinero",
                columns: new[] { "local_id", "codigo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_cuentas_metodos_pago_cuenta_id",
                table: "cuentas_metodos_pago",
                column: "cuenta_id");

            migrationBuilder.CreateIndex(
                name: "IX_cuentas_metodos_pago_local_id_metodo",
                table: "cuentas_metodos_pago",
                columns: new[] { "local_id", "metodo_pago" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_movimientos_dinero_cuenta_id",
                table: "movimientos_dinero",
                column: "cuenta_id");

            migrationBuilder.CreateIndex(
                name: "IX_movimientos_dinero_local_id_cuenta_id_fecha",
                table: "movimientos_dinero",
                columns: new[] { "local_id", "cuenta_id", "fecha" });

            migrationBuilder.CreateIndex(
                name: "IX_movimientos_dinero_local_id_fecha",
                table: "movimientos_dinero",
                columns: new[] { "local_id", "fecha" });

            migrationBuilder.CreateIndex(
                name: "IX_movimientos_dinero_origen_unico",
                table: "movimientos_dinero",
                columns: new[] { "origen", "origen_id", "tipo" },
                unique: true);

            migrationBuilder.Sql(SembrarCuentasSql);
            migrationBuilder.Sql(PermisosPorRolSql);
            migrationBuilder.Sql(CargaHistoricaSql);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "cuentas_metodos_pago");

            migrationBuilder.DropTable(
                name: "movimientos_dinero");

            migrationBuilder.DropTable(
                name: "cuentas_dinero");

            // Los permisos nuevos pueden estar en cualquier rol (la migración de datos o la pantalla de roles): se quitan de
            // todos antes de borrar los permisos del catálogo (si no, la FK de roles_permisos impide borrarlos).
            migrationBuilder.Sql("""
                DELETE FROM roles_permisos
                WHERE permiso_codigo IN ('finanzas.ver', 'finanzas.gastos', 'finanzas.retiros', 'caja.operar');
                """);

            migrationBuilder.DropCheckConstraint(
                name: "CK_ventas_mostrador_metodo_pago",
                table: "ventas_mostrador");

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "caja.operar", new Guid("0195a000-0000-7000-8000-000000000001") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "finanzas.gastos", new Guid("0195a000-0000-7000-8000-000000000001") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "finanzas.retiros", new Guid("0195a000-0000-7000-8000-000000000001") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "finanzas.ver", new Guid("0195a000-0000-7000-8000-000000000001") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "caja.operar", new Guid("0195a000-0000-7000-8000-000000000002") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "caja.operar", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "finanzas.gastos", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "finanzas.ver", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "caja.operar", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "finanzas.gastos", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "finanzas.retiros", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "finanzas.ver", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "caja.operar");

            migrationBuilder.DeleteData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "finanzas.gastos");

            migrationBuilder.DeleteData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "finanzas.retiros");

            migrationBuilder.DeleteData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "finanzas.ver");

            // Vuelve la regla anterior (sin mercado_pago) solo para las filas nuevas: NOT VALID no revisa las ventas ya cobradas
            // con Mercado Pago, que no se pueden borrar ni cambiar.
            migrationBuilder.Sql("""
                ALTER TABLE ventas_mostrador ADD CONSTRAINT "CK_ventas_mostrador_metodo_pago"
                CHECK (metodo_pago IN ('efectivo', 'transferencia_bancaria', 'tarjeta_debito', 'tarjeta_credito')) NOT VALID;
                """);
        }
    }
}
