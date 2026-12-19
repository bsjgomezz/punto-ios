# F11 — Finanzas (S31–S34)

Estado: decisiones del dueño tomadas (18 dic 2026). S31 ✅ backend (19 dic 2026); Caja diaria y S32 ✅ backend (19 dic 2026);
S33 ✅ backend y S34 CSV de movimientos ✅ backend (19 dic 2026); el resto sin implementar.
Roadmap: Fase 11 → Hito C. Estilo de pantallas: "Consola del taller" (`src/app/consola.css`).

## Decisiones del dueño
1. **Caja diaria con cierre**: se abre con el efectivo inicial, se cierra contando y queda la diferencia.
2. **Plata separada por cuenta**: Efectivo, Banco y Mercado Pago, cada una con su saldo.
3. **Acceso**: Administrador y Gestión ven todo y cargan gastos; Recepción solo abre y cierra la caja del día.
   Los retiros personales los carga solo el Administrador (propuesta de Claude, confirmar al revisar).
4. **Pedidos de la tienda web se cobran al retirar o entregar**: al marcar "Entregado" se anota monto y método.

## Lo que ya existe (fuentes de plata)
| Origen | Dónde está hoy | Qué genera en F11 |
|---|---|---|
| Entrega de reparación | `OrdenReparacion.MontoCobrado` + `MetodoPago` | ingreso "Reparación N" |
| Seña de reserva de celular | `ReservaDeCelular` (monto, método) | ingreso "Seña reserva"; si se devuelve, egreso |
| Venta de celular (saldo) | `VentaDeCelular` (saldo, método, costo) | ingreso "Venta celular" |
| Venta de mostrador | `VentaDeMostrador` (total, método); anulación | ingreso; anulación = egreso |
| Pedido web entregado | `PedidoDeTienda.Entregar` (sin cobro hoy) | **nuevo**: monto + método al entregar |
| Compra a proveedor | `CompraAProveedor` (sin pago hoy) | **nuevo**: cuenta de pago opcional; egreso |

## Diseño (propuesta de Claude sobre las decisiones)
### S31 — Cuentas y movimientos de dinero ✅ backend
- `CuentaDeDinero` por local: Efectivo, Banco, Mercado Pago (sembradas; el dueño puede renombrar y agregar).
  Mapa método → cuenta configurable: efectivo → Efectivo; transferencia, débito y crédito → Banco;
  mercado_pago → Mercado Pago (si el método no existe en `MetodosDePago`, agregarlo).
- `MovimientoDeDinero` (libro único, inmutable): fecha, cuenta, tipo (`ingreso`, `egreso`, `transferencia`,
  `ajuste_cierre`), categoría, monto (> 0, el signo lo da el tipo), origen (`reparacion`, `sena`,
  `venta_celular`, `mostrador`, `pedido_web`, `compra`, `gasto`, `retiro`, `transferencia`, `cierre`), id del
  origen, descripción, usuario. **Único por (origen, id del origen, tipo)**: el mismo cobro nunca se registra dos
  veces (anti doble conteo e idempotencia).
- Cada cobro/devolución existente escribe su movimiento **en la misma transacción** que hoy registra el cobro.
- Migración con **carga histórica**: movimientos desde los registros existentes (entregas, señas, ventas,
  mostrador), así los reportes cubren el pasado.
- Pedido web: `Entregar` pide monto y método (409 si faltan); la pantalla de pedido los pide al entregar.
- Compra: campo opcional "Pagada con" (cuenta) → egreso categoría "Mercadería".

### S32 — Gastos y retiros ✅ backend
- Gasto operativo: fecha, cuenta, categoría (Alquiler, Servicios, Sueldos, Impuestos, Publicidad, Insumos, Otros;
  editable), monto, nota. Retiro por gasto personal: **categoría separada**, nunca entra en gastos operativos.
- Anular con motivo (movimiento contrario, no se borra nada).
- Transferencias entre cuentas (ej. depositar efectivo en el banco).
- Implementado (backend): sin tabla propia, un gasto/retiro es el **egreso** del libro con origen `gasto`/`retiro` (su id
  es el id del origen) y la anulación es el **ingreso** contrario (mismo origen e id, descripción = motivo). Catálogo fijo
  en el dominio (`CategoriasDeGasto`; "editable" queda para más adelante). Endpoints y códigos en `docs/SDD.md` §9.

### Caja diaria (efectivo) ✅ backend
- Abrir: efectivo inicial (sugiere el cierre contado anterior). Una sola caja abierta por local.
- Durante el día los movimientos en Efectivo quedan asociados a la caja abierta.
- Cerrar: efectivo contado; el sistema muestra esperado = inicial + ingresos − egresos, y la diferencia;
  si hay diferencia queda un `ajuste_cierre` con nota obligatoria. Caja cerrada no se reabre (Administrador
  puede corregir con un ajuste).
- Cobros en efectivo sin caja abierta: se permiten, pero el panel avisa "Abrí la caja" (no se bloquea la venta).
- Implementado (backend): el ajuste NO usa el tipo `ajuste_cierre` (no tiene dirección): es un **ingreso** (sobrante) o
  un **egreso** (faltante) por el valor absoluto, origen `cierre` (id = la caja), categoría "Ajuste de caja". Detalle en
  `docs/SDD.md` §9.

### S33 — Ganancias y flujo de caja (reglas anti doble conteo, ADR) ✅ backend
- **Ventas** = ingresos de reparación + venta de celular (precio final) + mostrador + pedidos web.
  La seña no es venta: es anticipo; cuenta como venta recién cuando se vende el celular (una sola vez).
- **Costo de lo vendido** = costo del celular vendido + costo promedio de accesorios/repuestos vendidos +
  repuestos consumidos en reparaciones (ya guardados en los movimientos de stock).
- **Ganancia bruta** = ventas − costo de lo vendido. **Ganancia neta** = bruta − gastos operativos.
- **Compras de mercadería NO son gasto** (ya se cuentan como costo cuando se vende o consume).
- **Retiros personales NO restan ganancia**: restan del flujo de caja.
- **Flujo de caja** = entradas − salidas reales de dinero por cuenta (incluye compras y retiros).
- Escribir esto como ADR en `docs/adr/`.
- Implementado (backend): `docs/ADR/0002-reglas-de-ganancia-y-flujo.md` y `GET /api/v1/finanzas/resumen?desde&hasta`
  (contrato en `docs/SDD.md` §9). Las ventas y su costo salen de los orígenes; el libro da gastos, retiros, ajustes y el
  flujo por cuenta. El mostrador y los pedidos web **guardan el costo en sus líneas** (copia del costo promedio de la
  variante al vender / al entregar; migración `CostoEnLineasDeVenta`, histórico aproximado con el costo actual): solo
  las líneas sin costo siguen como advertencia `costo_faltante`.

### S34 — Reportes (CSV de movimientos ✅ backend)
- Pantalla `/finanzas`: hoy / semana / mes / rango; tarjetas Ventas, Ganancia bruta, Gastos, Ganancia neta,
  Retiros; saldo por cuenta; ventas por origen; gastos por categoría; lista de movimientos con filtros.
- Exportar CSV (movimientos y resumen) con separador `;` y coma decimal (Excel argentino).
  Backend de movimientos ✅: `GET /api/v1/finanzas/movimientos/exportar?desde&hasta&cuentaId` (detalle en SDD §9). El CSV
  del resumen queda para el frontend o un paso siguiente.
- Gráfico simple de ventas y ganancia por día (sin dependencias nuevas: SVG propio).

## Permisos nuevos
| Permiso | Roles |
|---|---|
| `finanzas.ver` | Administrador, Gestión |
| `finanzas.gastos` | Administrador, Gestión |
| `finanzas.retiros` | Administrador |
| `caja.operar` (abrir/cerrar, ver la caja del día) | Administrador, Gestión, Recepción |
Migración de datos asigna a los roles existentes por nombre normalizado (como en F10).

## Orden de trabajo
1. ✅ S31 backend (cuentas, libro, cobros existentes escriben movimientos, carga histórica, pedido web y compra).
   Detalle en `docs/SDD.md` §9. Pendiente del frontend: la entrega de pedido manda monto y método; la compra, "Pagada con".
2. ✅ Caja diaria backend. 3. ✅ S32 backend. 4. ✅ S33 cálculo + ADR (backend). 5. Frontend: caja, gastos/retiros,
   `/finanzas`, cambios en entrega de pedido y compra. 6. S34: ✅ CSV de movimientos (backend); gráfico (frontend, con la
   `serieDiaria` del resumen).
Cada paso con pruebas: dominio, integración (Testcontainers, incluido cobro duplicado y concurrencia de caja),
frontend, y los cálculos con casos reales.
