# Sección "Ventas" — diseño

Fecha: 2026-12-22. Aprobado por el dueño en conversación. Se construye **después** de la compra de iPhones
(`2026-12-22-compra-de-iphones-design.md`), para incluir esas ventas desde el principio.

## Para qué

Que el dueño vea en un solo lugar qué se vendió, en el local y por la web, y cuánto ganó: por período, por día y venta por venta.

## Objetivos

1. Sección nueva **Ventas** en el panel, con las partes **Todas / Locales / Web** (filtro que cambia totales, gráfico y lista).
2. Período: Hoy, 7 días, Este mes y Elegir fechas. Días de Argentina.
3. Totales automáticos: **Vendido**, **Costo** y **Ganancia neta**.
4. Gráfico interactivo de una barra por día, con locales y web en distinto color:
   - al pasar el dedo o el mouse, lo vendido y lo ganado ese día;
   - al tocar un día, abajo aparecen sus ventas en orden de hora con la **ganancia acumulada**;
   - al tocar una venta: cuánto se llevaba ganado ese día **antes** de esa venta, cuánto dejó y cuánto quedó **después**.
5. Cada venta enlaza a su origen (venta de mostrador, ficha del celular o pedido).

## No objetivos

- **Reparaciones: quedan afuera** (decisión del dueño): son mano de obra y taparían cuánto rinde vender.
- Restar alquiler, gastos o retiros: se siguen viendo en Finanzas.
- Exportar a CSV o Excel, metas, comparación entre vendedores.

## Reglas

- **Locales:** ventas de mostrador y celulares vendidos a mano desde el panel. **Web:** pedidos de la tienda (accesorios e
  iPhones) en el momento en que se **entregan**. Un iPhone de un pedido cuenta una sola vez, como web.
- **Ganancia neta = precio cobrado − costo congelado** de la venta. La pantalla lo aclara: "No descuenta alquiler ni otros gastos".
- Las ventas anuladas no cuentan en totales, gráfico ni acumulado.
- **Sin costo cargado:** la venta suma a Vendido, aparece marcada "Sin costo cargado" y **no suma a la ganancia**; se avisa
  cuántas hay en el período. Si le falta el costo solo a algunos ítems, la venta entera se trata así.
- El acumulado "antes de esta venta" respeta el filtro elegido y lo dice ("en Locales").
- La seña de un celular no es venta: cuenta el precio final el día de la venta.
- Los totales tienen que coincidir con los del resumen de Finanzas para las mismas fuentes y período (mismas consultas y
  reglas de `docs/ADR/0002-reglas-de-ganancia-y-flujo.md`; no se duplica el cálculo).
- **Permiso:** `finanzas.ver`. Sin él, ni la sección ni sus datos.

## Enfoques considerados

1. **Elegido:** sección propia que reutiliza las fuentes y las reglas del resumen financiero existente, con detalle por venta.
2. Agregar filtros dentro de Finanzas: menos código, pero mezcla ganancia por venta con gastos y caja.
3. Tabla nueva de ventas unificada: duplica datos que ya existen y puede desincronizarse.

## Queda para quien construye

- Componente de gráfico propio en SVG a partir de `grafico-serie-diaria.tsx` (sin dependencias nuevas), usable con teclado y
  lector de pantalla, con botones y lista equivalentes; tocable en celular; sin internet, solo aviso.
- Paginación de la lista y límites del período.

## Agregado: costo de un celular ya vendido y "Recalcular ganancia" (22 dic 2026)

Pedido por el dueño. Hoy un celular vendido sin costo queda para siempre "Sin costo cargado".

- **Cuándo:** solo si el celular está `vendido` y su venta no tiene costo (`CostoTotalSnapshot` null). Una venta que ya tiene
  costo no se toca, y un archivado tampoco.
- **Cargar:** con `celulares.gestionar` y `celulares.ver_costos` se pueden editar el costo de compra y los gastos, como antes de
  vender. Eso no cambia todavía la venta.
- **Recalcular ganancia:** botón en "Costos y ganancia" de la ficha. Muestra la cuenta (vendido − costo total = ganancia) y pide
  confirmar, porque después queda fija. Copia el costo en la venta con la regla de `CostoDeVenta`.
  `POST /api/v1/celulares/{id}/venta/recalcular-ganancia` con `{ costoTotal }` (el que vio la persona). 409 `sin_venta`,
  `ganancia_ya_calculada`, `costo_sin_cargar` o `costo_cambio` (el costo ya no es el visto; no cambia nada).
- **Efecto:** Ventas, Finanzas, la ficha y la lista de ventas usan el costo nuevo en el día en que se vendió. No escribe en el libro
  de dinero ni toca la caja. También sirve para un iPhone vendido por un pedido web.
- **Auditoría** en el celular: `ganancia_recalculada`, con usuario, costo total y ganancia; esos montos se ven solo con
  `celulares.ver_costos`.
- **Desde Ventas:** una venta sin costo por culpa de un celular ofrece "Cargar el costo del celular", que abre su ficha en esa
  sección. `VentaDelDiaDto` suma `celularesSinCosto: [{ id, nombre }]` (vacío si no hay).
- Los accesorios vendidos sin costo quedan afuera de este agregado.
