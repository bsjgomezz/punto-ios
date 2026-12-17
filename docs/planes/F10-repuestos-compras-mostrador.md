# F10 — Repuestos en stock, compras a proveedores y venta de mostrador

Estado (15 dic 2026): **S29a ✅, S29b ✅, S30a + S30a-bis ✅, S30b ✅ y S30c ✅ (backend y frontend).**
Roadmap: completa la Fase 10 (S29 proveedores y compras, S30 venta de accesorios y consumo de repuestos).
S27 y S28 ya están hechos por S23.9 (productos, variantes, movimientos) y S23.10 (reserva de stock).

## Decisiones del usuario

1. **Repuestos en el mismo inventario.** Un tipo más de producto (`repuesto`), con variantes, SKU, costo y stock.
   Un repuesto **nunca** aparece en la tienda pública, aunque esté publicado.
2. **Consumo en reparaciones: se reserva al aprobar el presupuesto y se descuenta al terminar.**
3. **Compras con costo promedio ponderado.**
4. **Venta rápida de mostrador** de accesorios y repuestos, sin pedido web.

5. **Sección Repuestos propia en el panel** (8 dic, agregado): separada de Accesorios. La maneja quien tenga el
   rol **Gestión**, que el dueño ya creó en su base. Una migración de datos (una sola vez, en SQL de la migración,
   no en el arranque) le asigna los permisos nuevos al rol cuyo nombre normalizado sea `gestion` en cada local, si
   existe; si después el dueño le quita uno, no vuelve. El Administrador los tiene todos.
   Los técnicos la ven **solo para consultar stock**, sin costos, compras ni ajustes.
6. **Control del taller** para gestión: uso de repuestos por técnico, tablero de trabajo (órdenes por técnico y
   estado, atrasadas, tiempos) e historial de stock (quién movió, compró o ajustó y cuándo).

## Permisos nuevos (todos sembrados; Administrador los recibe)

| Permiso | Para |
|---|---|
| `repuestos.ver` | ver la sección Repuestos (stock y reservas, sin costos). Se le da también a Técnico. |
| `repuestos.ver_costos` | ver costos de repuestos |
| `repuestos.gestionar` | alta/edición de repuestos, ajustes de stock |
| `compras.ver` / `compras.gestionar` | compras y proveedores |
| `control.ver` | Control del taller |

Los endpoints de productos (`/api/v1/accesorios`) aceptan `repuestos.*` en lugar de `accesorios.*` cuando el
producto es de tipo `repuesto`, y `accesorios.*` deja de alcanzar para los repuestos (cada sección es de su rol).
El listado de Accesorios del panel excluye los repuestos; la sección Repuestos lista solo repuestos.

## Lo que ya existe y se reutiliza

- `Producto` + `VarianteDeProducto` (`StockActual`, `StockReservado`, `Disponible`, costo, mínimo, aviso de stock
  bajo una vez) y `MovimientoDeStock` (ingreso, ajustes, devolución, venta), siempre con la variante `FOR UPDATE`.
- `Proveedor` (alta y búsqueda desde el presupuesto, nombre normalizado único).
- `ItemDePresupuesto` (tipo `mano_obra` | `repuesto`, descripción, marca, calidad, proveedor).
- Máquina de estados de la orden: `AprobarPresupuesto` (esperando_aprobacion → aprobado),
  `EnviarPresupuesto` también desde `aprobado` (nueva versión), `Terminar` (aprobado → listo_para_retirar),
  `RechazarPresupuesto`/`NoRealizar` → devolucion_sin_reparar, `Cancelar`.

## S29a — Repuestos como tipo de producto ✅

- `TiposDeAccesorio`: sumar `repuesto` ("Repuesto"). Mantener el nombre de la clase (renombrar es ruido).
- Tienda pública (`/api/v1/publico/accesorios`, carrito, pedidos): excluir `tipo = repuesto` siempre (filtro en la
  consulta, 404 uniforme `producto_no_disponible` si piden uno por id). Prueba de integración que lo garantice.
- Panel: filtro "Tipo: Repuesto" ya sale del catálogo de tipos. En la ficha de un repuesto se oculta lo que solo
  tiene sentido en la tienda (exigir foto para publicar no aplica: un repuesto puede quedar `publicado` sin foto,
  o directamente usar solo borrador/oculto — **decisión de implementación: repuestos no exigen foto**).

## S29b — Proveedores y compras ✅ backend y frontend (8 dic 2026)

> Backend hecho (permisos, migración de Gestión, sección Repuestos con autorización por tipo, proveedores y compras;
> ver SDD). Pendiente: el frontend (`/repuestos`, `/compras`, `/proveedores`). Decisiones de implementación: lecturas por
> id de un repuesto sin `repuestos.ver` → 403 `sin_permiso_repuestos` (no 404: el endpoint ya admitió a quien llama);
> listado paginado de proveedores en `GET /api/v1/proveedores/listado` (la búsqueda del presupuesto queda en
> `GET /api/v1/proveedores`); la fecha de la compra es opcional (hoy, día de Argentina) y no puede ser futura; sin
> `Idempotency-Key` porque el proyecto todavía no lo usa. Los permisos nuevos los reciben los roles de administración y
> el rol "Gestión" (migración); `compras.gestionar` NO se da a los roles con `accesorios.gestionar` (Recepción), según la
> decisión 5.

**Dominio**
- `Proveedor`: sumar teléfono, nota y `Activo` (baja lógica). Pantalla `/proveedores`: listado, alta, edición, baja.
- `CompraAProveedor` (tabla `compras`): proveedor, fecha, número de comprobante opcional, nota, ítems
  (`ItemDeCompra`: variante, cantidad 1–9999, costo unitario), total, usuario. Estados: `registrada` → `anulada`
  (anular con motivo revierte el stock solo si alcanza: 409 `stock_insuficiente`).
- Registrar una compra, en **una transacción**, con las variantes bloqueadas `FOR UPDATE` ordenadas por id:
  por cada ítem un `MovimientoDeStock` tipo nuevo `compra` (motivo "Compra C-000123") y el **costo promedio**:
  `costoNuevo = (stockAntes × costoAntes + cantidad × costoUnitario) / (stockAntes + cantidad)`, redondeado a 2
  decimales. Si `costoAntes` es null o `stockAntes` ≤ 0 → `costoNuevo = costoUnitario`.
  Anular no recalcula el costo hacia atrás (se documenta: el costo promedio no se "des-promedia").
- Número `C-` + 6 dígitos (secuencia `compras_numero_seq`, único por local).
- Permisos nuevos: `compras.ver`, `compras.gestionar` (sembrados en IdentidadConfiguraciones; Administrador los
  tiene; roles con `accesorios.gestionar` reciben `compras.gestionar`).
- Auditoría: entidad `compra`.

**API** `/api/v1/compras` (GET paginado con filtro por proveedor y fechas, GET por id, POST, POST `/{id}/anular`),
`/api/v1/proveedores` (GET, POST, PUT, POST `/{id}/baja`).

**Frontend**: `/compras` (listado + "Registrar compra": proveedor con el selector existente, filas variante +
cantidad + costo unitario con `CampoMonto`, total en vivo, muestra el costo promedio resultante por fila antes de
confirmar), ficha de compra, `/proveedores`. Módulos nuevos en el inicio del panel con su `IconoModulo`.

## S30a — Repuestos del stock en el presupuesto y la reparación

**Dominio**
- `ItemDePresupuesto` suma `VarianteId?` y `Cantidad` (default 1, 1–20). Un ítem `repuesto` puede venir "del
  stock" (con `VarianteId`; descripción = nombre del producto + variante, copiada) o "a comprar" (como hoy).
- Entidad nueva `ReservaDeRepuesto` (tabla `reservas_repuesto`): orden, versión de presupuesto, variante, cantidad,
  estado `reservada` → `consumida` | `liberada`.
- **Al aprobar** (portal o personal): en la misma transacción que el cambio de estado, por cada ítem con
  `VarianteId` se suma `StockReservado` (variantes `FOR UPDATE` ordenadas por id). Si no alcanza el disponible:
  **la aprobación igual se registra** (es decisión del cliente) y el ítem queda `reservada` con `faltante`
  → notificación `repuesto_faltante` a `compras.gestionar` y aviso en la orden ("Falta stock de …").
  _Alternativa descartada: rechazar la aprobación; el cliente no puede resolver un problema de stock._
- **Nueva versión enviada desde `aprobado`**: libera las reservas de la versión anterior (`liberada`).
- **Al terminar** (`Terminar`): por cada reserva `reservada` se libera la reserva y se registra un movimiento
  nuevo `consumo_reparacion` (motivo "Orden 1040"), la reserva pasa a `consumida`. Si falta stock físico:
  409 `repuesto_sin_stock` con la lista; el técnico tiene que cargar la compra o ajustar antes de terminar.
- **Rechazo, No realizar, Cancelar, Devolución sin reparar**: liberan todas las reservas `reservada`.
- Costo de la reparación: el consumo guarda el costo promedio del momento (para Finanzas, Fase 11).

**Frontend**
- Editor de presupuesto: en un ítem `repuesto`, selector "Del stock / A comprar". Del stock abre un buscador de
  variantes de tipo repuesto (nombre, SKU, modelo compatible) que muestra disponible y precio sugerido (precio de
  la variante, editable). Cantidad visible solo en ítems del stock.
- Ficha de la orden: bloque "Repuestos reservados" en el panel de Estado/Presupuesto, con LED por estado
  (reservada ámbar, faltante rojo, consumida verde, liberada gris).

## S30a-bis — Precio del presupuesto: repuesto ×2 + mano de obra (agregado 8 dic)

Regla del local para el precio que se le pasa al cliente: **cada repuesto se cobra a su costo × 2** (el ×2 incluye
el envío) **más $20.000 de mano de obra**.

- `AjustesDePresupuesto` por local: `MultiplicadorRepuesto` (decimal, default 2.00, entre 1.00 y 10.00),
  `ManoDeObraBase` (decimal, default 20000, 0 a MontoMaximo), `Bloqueado` (bool, default false), con quién y
  cuándo se cambió. `GET/PUT /api/v1/reparaciones/ajustes-presupuesto`.
- Permisos: `presupuestos.ajustes` (cambiar multiplicador y mano de obra **solo si no está bloqueado**; se le da a
  Técnico) y `presupuestos.ajustes_bloquear` (bloquear/desbloquear y cambiar siempre; Administrador).
- Ítem `repuesto` suma `CostoUnitario` (lo que le cuesta al local; del stock = costo promedio de la variante,
  puesto por el servidor; a comprar = lo carga el técnico). **Nunca** se expone en el portal ni en DTOs públicos;
  en el panel solo con `presupuestos.gestionar`.
- Precio sugerido: repuesto `Monto = round(CostoUnitario × Cantidad × MultiplicadorRepuesto, 2)`; al crear un
  presupuesto nuevo se agrega solo un ítem `mano_obra` con `ManoDeObraBase` (se puede quitar si no hay trabajo).
- **Sin bloqueo**: los montos sugeridos se pueden cambiar en cada presupuesto.
- **Con bloqueo**: el backend recalcula y exige esos montos (409 `monto_regulado` si mandan otro); la mano de obra
  es exactamente `ManoDeObraBase`. El técnico ve los ajustes y los montos, sin poder cambiarlos.
- Frontend: en el editor del presupuesto, el ítem repuesto pide "Costo" y muestra "Precio al cliente" calculado
  (editable o con candado según el bloqueo). Pantalla de ajustes en el panel de Reparaciones (o en Control del
  taller para gestión): multiplicador, mano de obra y el interruptor "Regular yo los montos" (solo con permiso de
  bloquear), con el texto de qué cambia para los técnicos.

## S30b — Venta de mostrador ✅ backend y frontend (15 dic 2026)

> Hecho (compilado y probado por Claude; pendiente: prueba del dueño en su PC). Migración `VentaDeMostrador` (tabla
> `ventas_mostrador`, secuencia `ventas_mostrador_numero_seq`, ítems en jsonb, checks de estado, método y total > 0,
> permisos sembrados). `MostradorController` en `/api/v1/mostrador`: `GET /productos?q=` (variantes activas de
> accesorios y repuestos no archivados, SKU exacto primero, hasta 20, sin costos), `GET /ventas?desde&hasta&estado`
> (por defecto hoy, hasta 92 días, con resumen por método), `GET /ventas/{id}`, `POST /ventas` (201),
> `POST /ventas/{id}/anular`. Decisiones de implementación: los métodos de pago reutilizan el catálogo existente
> `MetodosDePago` (`efectivo`, `transferencia_bancaria`, `tarjeta_debito`, `tarjeta_credito`); ítems 1–50, cantidad
> 1–999; precio null = el de lista, menor exige `ventas_mostrador.descuento` (403 `sin_permiso_descuento`), mayor es
> 400 `precio_invalido`; variante dada de baja o producto archivado: 409 `variante_no_disponible`. Permisos: Recepción/
> Ventas recibe `ventas_mostrador.registrar`; descuento y anular son de Administrador, Admin2 y Gestión. Auditoría en la
> entidad `venta_mostrador` y `stock_movido` en cada producto; aviso de stock bajo como cualquier movimiento.
> Frontend `/mostrador` (acceso en el panel con el permiso): buscador grande (un SKU exacto se agrega solo), − / +
> hasta lo disponible, precio editable solo con descuento, total grande, método en botones, "Cobrar", comprobante
> (imprimir y WhatsApp) y ventas del día con total por método y anulación con motivo. Pendiente: elegir el cliente
> (la API lo acepta, la pantalla todavía no lo ofrece) e `Idempotency-Key` (no existe en el proyecto todavía).


- `VentaDeMostrador` (tabla `ventas_mostrador`): número `V-` + 6 dígitos, ítems (variante, cantidad, precio
  unitario congelado, editable hacia abajo con permiso `ventas_mostrador.descuento`), total, método de pago
  (`efectivo`, `transferencia`, `debito`, `credito`), cliente opcional (ficha), usuario, fecha. Anular con motivo
  (devuelve stock con movimiento `devolucion`).
- Registrar: transacción con variantes `FOR UPDATE` ordenadas; usa `Disponible` (no puede vender lo reservado
  por pedidos web o reparaciones): 409 `sin_stock_suficiente` con detalle. Movimiento `venta` con motivo
  "Venta V-000045".
- Permisos: `ventas_mostrador.registrar`, `ventas_mostrador.descuento`, `ventas_mostrador.anular`.
- Frontend `/mostrador`: pantalla pensada para el celular del local. Buscador grande (nombre, SKU, escaneo con
  teclado), lista de ítems con +/−, total grande, método de pago en botones, "Cobrar". Comprobante simple
  imprimible/compartible por WhatsApp. Listado del día con total por método.

## S30c — Control del taller (`/control`, permiso `control.ver`) ✅ backend y frontend (15 dic 2026)

- **Tablero de trabajo**: por técnico, cantidad de órdenes en cada estado activo, atrasadas (fecha estimada
  vencida y no listas), y tiempo promedio de reparación (recibido → listo_para_retirar) en los últimos 30/90 días,
  a partir del historial de estados de las órdenes.
- **Uso de repuestos por técnico**: consumos (`consumo_reparacion`) agrupados por técnico de la orden, con orden,
  repuesto, cantidad y costo; filtro por fechas.
- **Historial de stock**: todos los movimientos de repuestos (y accesorios si tiene el permiso) con usuario,
  tipo, motivo, cantidad y fecha; filtros por tipo, usuario, fechas; paginado.
- Solo lectura. Endpoints `GET /api/v1/control/tablero`, `/control/consumos`, `/control/movimientos`.

**Implementado (15 dic 2026):** `ControlController` (policy `control.ver`) expone tablero/consumos/movimientos.
Tablero: conteos por estado, atrasadas (`FechaEstimadaEntrega < hoy` Argentina UTC-3, activas no
`listo_para_retirar`/`devolucion_sin_reparar`) y promedios 30/90 días (recibido → listo_para_retirar) calculados
desde auditoría (`estado_cambiado`, campo `estado`), con fallback a `CreadoEn` cuando no hay transición a
`recibido`. Consumos: `consumo_reparacion` enlazados a la orden por motivo exacto `"Orden {n}"` (muestra costo).
Movimientos: repuestos siempre; accesorios solo si el caller tiene claim `accesorios.ver`. Sin migración (solo
lectura). Frontend `/control` (tabs Tablero/Consumos/Movimientos) + link en panel gated por `control.ver`.
Verificado: build OK, 998 unit + 3 arq + 297 integración OK, vitest 820/820, lint/tsc/build OK.

## Orden de trabajo y verificación

1. S29a (chico) → 2. S29b + permisos y sección Repuestos → 3. S30a (el más delicado) → 4. S30b → 5. S30c.
Cada slice: migración EF, pruebas de dominio, pruebas de integración con Testcontainers (concurrencia: dos
compras/ventas/aprobaciones simultáneas sobre la misma variante; invariante `stock = suma de movimientos`),
pruebas de frontend, `dotnet build`, `dotnet test`, `npx vitest run`, `npm run lint`, `npx tsc --noEmit`,
`npm run build`. Estilo visual: el de `src/app/consola.css` (Consola del taller).
