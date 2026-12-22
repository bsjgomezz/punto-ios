# Fase 9 (S24–S26) — Reservas con seña y venta de celulares

Autor: Claude (orquestador). Sigue a S21–S23 (celulares en venta, costos, catálogo público). Todo en pesos.

## Decisiones del dueño
- **Solo el personal reserva** (desde el panel). El cliente consulta por WhatsApp; la web pública solo muestra
  "Reservado" como hoy.
- **Seña = porcentaje configurable** del precio (por defecto 20 %), editable en cada reserva.
- **Duración por defecto 72 h**, configurable y editable en cada reserva.
- **Si la reserva vence** (o se cancela), **la seña la decide el local**: el sistema avisa y el personal marca
  "Seña devuelta" o "Seña retenida".
- Mercado Pago queda en pausa (`docs/planes/S23.11-pago-online-mercado-pago.md`); nada de esto lo necesita.

## Estado actual relevante
`CelularEnVenta` (Domain/Celulares) con estados borrador, disponible, reservado, vendido, oculto, archivado. Hoy no hay
transición manual hacia `reservado` ni `vendido` (`MaquinaDeEstadosDeCelular`): esta fase crea las únicas vías.
`MetodosDePago` y `OpcionesDeGarantia` están en `Domain/Reparaciones/Entrega.cs` (reusarlos, no duplicarlos).
Costos: `CostoCompra` + gastos de reacondicionamiento (S22), visibles solo con `celulares.ver_costos`.

## Dominio
### Ajustes por local (`Local` suma columnas)
- `PorcentajeSenaReserva` (int 0–100, por defecto 20) y `HorasDeReserva` (int 1–720, por defecto 72).

### `ReservaDeCelular` (tabla `reservas_celular`, por local, filtro global)
| Campo | Regla |
|---|---|
| `CelularId` | FK restrict. **Una sola reserva `activa` por celular** (índice único filtrado) |
| `ClienteId` | FK restrict a `clientes` (ficha no anulada; 409 `ficha_anulada`) |
| `PrecioAcordado` | snapshot del `PrecioVenta` al reservar |
| `MontoSena` | > 0 y ≤ `PrecioAcordado` |
| `MetodoPagoSena` | uno de `MetodosDePago` |
| `CreadaEn`, `VenceEn` | `VenceEn` > ahora y ≤ creada + 30 días |
| `Nota` | opcional ≤ 500 |
| `Estado` | `activa` → `convertida` (venta) · `vencida` (vigilante) · `cancelada` (personal) |
| `DestinoSena` | `pendiente` mientras está activa; al vencer/cancelar queda `por_decidir` hasta `devuelta` o `retenida`; al vender `aplicada` |
| `CanceladaEn`, `MotivoCancelacion` (3–200, obligatorio al cancelar), `DecididaEn`, usuarios de cada acción | |

Reglas:
- Reservar: celular `disponible` con precio → pasa a `reservado` (en la misma transacción, celular bloqueado `FOR
  UPDATE`). Si ya está reservado → 409 `celular_no_disponible`.
- Extender: cambia `VenceEn` (misma validación) solo si está activa.
- Cancelar (personal): reserva `cancelada`, `DestinoSena = por_decidir`, celular a `oculto` (desde el 2026-12-22; antes volvía a
  `disponible`): el personal lo vuelve a publicar.
- Vencer (vigilante cada 5 min, como `VigilanteDePlazosDeRetiro`/`VigilanteDePedidosVencidos`): activa con `VenceEn` <
  ahora → `vencida`, `por_decidir`, celular a `oculto` (si sigue `reservado`). Cada una en su transacción, celular y
  reserva bloqueados, re-chequeo ya bloqueado.
- Decidir seña: solo `por_decidir` → `devuelta` o `retenida` (una sola vez).
- El cambio de estado genérico del celular sigue sin permitir ir a `reservado`/`vendido` ni salir de ellos (409
  `usar_reserva` / `usar_venta` si se intenta). Editar un celular reservado sigue prohibido como hoy.

### `VentaDeCelular` (tabla `ventas_celular`, por local, una por celular)
| Campo | Regla |
|---|---|
| `CelularId` | único |
| `ClienteId` | opcional (null = consumidor final); obligatorio si viene de una reserva (el de la reserva) |
| `ReservaId` | si se vendió con reserva activa |
| `PrecioFinal` | > 0; por defecto `PrecioAcordado` de la reserva o `PrecioVenta` |
| `SenaAplicada` | la seña de la reserva (0 sin reserva). **No se vuelve a contar como ingreso**: el ingreso nuevo es el saldo |
| `Saldo` = `PrecioFinal − SenaAplicada` (≥ 0; si diera negativo → 400 `precio_menor_que_sena`) | |
| `MetodoPagoSaldo` | obligatorio si `Saldo > 0` |
| `Garantia` (`OpcionesDeGarantia`), `GarantiaVenceEn` (snapshot, como S17) | |
| `CostoTotalSnapshot` (compra + gastos al momento de vender, null si no había costo), `GananciaSnapshot` | |
| `VendidaEn`, `VendidaPorUsuarioId` | |
Vender: celular `disponible` (venta directa) o `reservado` con reserva activa (se convierte) → `vendido`. Sale del
catálogo público (ya pasa por estado). Celular bloqueado `FOR UPDATE`.

Auditoría: entidad `celular` (acciones `reservado`, `reserva_extendida`, `reserva_cancelada`, `reserva_vencida`,
`sena_devuelta`, `sena_retenida`, `vendido`) con los montos.
Avisos internos: `reserva_vencida` (a quienes tienen `celulares.vender`, enlace `/celulares/{id}`): "Venció la reserva
del iPhone 13 128 GB de Ana Pérez: decidí qué hacer con la seña. El celular quedó fuera de la tienda".

## Permisos
- `celulares.vender` — "Reservar y vender celulares (cobrar seña y saldo)": Admin, Admin2, Gestión, Recepción/Ventas
  (los mismos que tienen `accesorios.gestionar`). Sembrar como S23.9/S23.10.
- Ajustes de reservas (porcentaje y horas): `celulares.vender` **y** `celulares.ver_costos`.
- Ver reservas y ventas: `celulares.ver`. Costo y ganancia de la venta: solo con `celulares.ver_costos`.

## API (`/api/v1/celulares`)
| Método y ruta | Permiso | Body → respuesta |
|---|---|---|
| `GET /ajustes-reservas` | `celulares.ver` | `{ porcentajeSena, horasDeReserva }` |
| `PUT /ajustes-reservas` | vender + ver_costos | mismo body → mismo DTO (400 por campo) |
| `POST /{id}/reserva` | `celulares.vender` | `{ clienteId, montoSena, metodoPagoSena, venceEn?, nota? }` → 201 `CelularDto` |
| `PUT /{id}/reserva/vencimiento` | vender | `{ venceEn }` → `CelularDto` |
| `POST /{id}/reserva/cancelar` | vender | `{ motivo }` → `CelularDto` |
| `POST /reservas/{reservaId}/sena` | vender | `{ destino: "devuelta" \| "retenida" }` → `ReservaDto` |
| `POST /{id}/venta` | vender | `{ clienteId?, precioFinal, metodoPagoSaldo?, garantia }` → 201 `CelularDto` |
| `GET /reservas?estado=activas\|por_decidir\|todas&page=` | `celulares.ver` | página de `ReservaResumenDto` |
| `GET /ventas?desde=&hasta=&page=` | `celulares.ver` | página de `VentaResumenDto` |

`CelularDto` (S21) suma `reservaActiva` (`ReservaDto` o null) y `venta` (`VentaDto` o null), y `reservas` (historial
corto: las últimas 5 de ese equipo). `ReservaDto`: `{ id, cliente: { id, nombre, telefono }, precioAcordado,
montoSena, metodoPagoSena, creadaEn, venceEn, estado, destinoSena, nota, motivoCancelacion }`. `VentaDto`: `{ id,
cliente (o null), precioFinal, senaAplicada, saldo, metodoPagoSaldo, garantia, garantiaVenceEn, vendidaEn,
costoTotal?, ganancia? }` (los dos últimos solo con `celulares.ver_costos`). `ReservaResumenDto`/`VentaResumenDto`
suman los datos del equipo (marca, modelo, almacenamiento, color). Errores con `codigo`: `celular_no_disponible`,
`sin_precio`, `sena_invalida`, `vencimiento_invalido`, `reserva_inexistente`, `reserva_no_activa`,
`sena_ya_decidida`, `ficha_anulada`, `precio_menor_que_sena`, `metodo_pago_requerido`, `garantia_invalida`,
`usar_reserva`, `usar_venta`.

## Frontend (panel)
- Ficha del celular (`/celulares/[id]`): sección **"Reserva y venta"** según el estado:
  - Disponible con precio y permiso: botones **"Reservar"** y **"Vender"**.
  - Reservar: selector de cliente (reusar el buscador de clientes que ya existe en el alta de reparación/clientes; si
    no hay uno reutilizable, una búsqueda con el endpoint de clientes), seña con el % de ajustes precargado
    ("20 % de $ 900.000 = $ 180.000", editable como monto con el formato argentino de `features/accesorios/monto.ts`),
    método de pago, vence (fecha y hora, precargado con las horas de ajustes), nota.
  - Reservado: tarjeta con cliente (enlace a su ficha y WhatsApp), seña, método, "vence en X h" o "vencida", nota, y
    acciones "Vender", "Extender" y "Cancelar reserva" (motivo obligatorio, aviso "la seña queda por decidir").
  - Vender: precio final (precargado), seña aplicada y saldo calculado en vivo, método del saldo (si saldo > 0),
    garantía, cliente (precargado si hay reserva; si no, opcional con "Consumidor final"). Confirmación con resumen.
  - Vendido: resumen de solo lectura (con costo y ganancia si `celulares.ver_costos`).
  - Seña por decidir (reserva vencida/cancelada reciente): aviso con "Seña devuelta" / "Seña retenida".
- Página **`/celulares/reservas`** (enlace desde Celulares): pestañas "Activas" (vence primero), "Señas por decidir",
  "Ventas" (por fecha); y, para quien tiene vender + ver_costos, la tarjeta **"Ajustes de reservas"** (porcentaje y
  horas).
- Listado de celulares: el chip "Reservado" muestra "vence en X h".
- `features/auth/permisos.ts`: sumar `celulares.vender`.

## Pruebas mínimas
Backend: dominio (reservar, extender, cancelar, vencer, decidir seña una vez, vender con y sin reserva, saldo, snapshot
de costo y garantía), concurrencia (dos reservas simultáneas del mismo equipo: una 201, otra 409; venta y vencimiento
cruzados), handlers, vigilante, endpoints y permisos, ajustes, `usar_reserva`/`usar_venta`, el catálogo público sigue
mostrando reservado y oculta vendido. Frontend: cada estado de la sección, cálculos de seña y saldo, errores, página
de reservas y ajustes, permisos.

## Fuera de alcance
Reserva desde la web, seña online, comprobante imprimible, finanzas (Fase 11 va a leer `ventas_celular` y las señas).

---

Desde el 2026-12-22 el cliente también compra un iPhone desde la tienda, con un pedido (sin seña), y ese equipo se entrega
o se libera desde el pedido: ver `docs/superpowers/plans/2026-12-22-compra-de-iphones.md`.
