# Decisiones del local: contrato para la pantalla

Parte de servidor de [2026-12-23-decisiones-del-local-design.md](../superpowers/specs/2026-12-23-decisiones-del-local-design.md).
Rutas bajo `/api/v1`. Los errores son ProblemDetails con `codigo` y un `title` en castellano que se puede mostrar tal cual; lo que
diga "con `x`" viaja como campo extra del mismo objeto. `operacionId` es un UUID que genera la pantalla al abrir el formulario y
repite al reintentar: el mismo envío dos veces no registra dos veces; el mismo id con otro contenido, 409 `operacion_repetida`.

```ts
type Problema = { status: number; title: string; codigo: string; [extra: string]: unknown };
```

## Permisos nuevos (en `GET /roles/permisos`, en su grupo)

| Código | Descripción | Grupo | De fábrica |
|---|---|---|---|
| `precios.definir` | Poner y cambiar precios | Precios y entregas | Administrador, Admin2, Gestión (también un "Gestión" hecho a mano) |
| `entregas.anular` | Deshacer entregas y ventas ya cobradas | Precios y entregas | Solo Administrador |

Los demás roles hechos a mano **no** reciben `precios.definir`, aunque hoy carguen celulares o accesorios: el Administrador se lo
tilda en Roles si corresponde. Mientras tanto siguen editando todo menos el precio.

## 1. Email confirmado para reservar un iPhone

`POST /mi-cuenta/pedidos` con al menos un iPhone en el carrito guardado y un token sin `email_verified: true`:

```ts
// 403 — no se reservó nada y el carrito sigue igual
{ status: 403, codigo: "email_sin_confirmar", title: "Confirmá tu email para reservar el iPhone: abrí el enlace que te mandamos por correo." }
```

Vale lo que dice el **token**, no la base: después de "Ya lo confirmé" hay que hacer `user.reload()` y `user.getIdToken(true)` antes de
reintentar. Con un token viejo sigue dando 403. Pedidos solo de accesorios y canjes: sin cambios.

## 2. Precios

Error común, 403 en todos los casos:

```ts
{ status: 403, codigo: "precio_no_permitido", title: "El precio lo cambia Gestión. ...", precio?: number, celularId?: string, varianteId?: string }
// precio: el que corresponde cobrar. Si no coincide con el de la pantalla es que cambió: refrescar.
```

Sin `precios.definir`:

| Ruta | Regla |
|---|---|
| `POST /celulares` | `precioVenta` sin mandar o null. Con un número: 403 |
| `PUT /celulares/{id}` | `precioVenta` null o sin mandar **deja el que está** (no lo borra); igual al actual, bien; otro: 403 con `precio` |
| `POST /celulares/{id}/venta` | `precioFinal` sin mandar, o igual al publicado (al acordado, si viene de una reserva). Otro: 403 con `precio` |
| `POST /mostrador/ventas` | `celulares[].precio` sin mandar o igual al publicado. Otro: 403 con `celularId` y `precio`. Accesorios: sigue `ventas_mostrador.descuento` |
| `POST /accesorios/{id}/variantes` | Siempre 403: una variante no puede quedar sin precio, así que la crea Gestión |
| `PUT /accesorios/{id}/variantes/{varianteId}` | `precio` null o sin mandar deja el que está; otro distinto: 403 con `varianteId` y `precio` |
| `POST /canjes/{id}/ofertas` | Siempre 403 (hace falta además `canjes.gestionar`). Ver y cerrar siguen igual |
| `POST /pedidos/{id}/estado` con `entregado` | `montoCobrado` igual al `total`. Otro: 403 con `precio` = total |
| `POST /reparaciones/{id}/entrega` | Lista para retirar y con presupuesto aprobado: `montoCobrado` igual a su total. Otro: 403 con `precio` = total. Sin presupuesto aprobado, o una devolución sin reparar: como hoy |

Los repuestos usan las mismas rutas de variantes y la misma regla. La reserva con seña nunca llevó precio: usa el publicado.
Con `precios.definir` no cambia nada (incluido que `precioVenta: null` borra el precio y `precio: null` en una variante es 400).

## 3. Retiros personales y movimientos que no se ven

Qué se oculta, según a quién:

- Sin `finanzas.retiros`: los retiros personales y sus anulaciones.
- Sin `celulares.ver_costos`: lo pagado por equipos y arreglos (origen `compra_celular` y `arreglo_celular`). Es el costo del equipo, que
  ese rol no puede ver en ningún otro lado.

`hayMovimientosOcultos: true` = mostrar **una** línea "Hay movimientos que no podés ver", sin monto ni cantidad.

```ts
// GET /finanzas/movimientos  — totalCount cuenta solo lo visible
type PaginaDeMovimientos = { items: MovimientoDeDinero[]; page: number; pageSize: number; totalCount: number; totalPages: number;
  hayMovimientosOcultos: boolean };   // dentro de los filtros pedidos

// GET /finanzas/efectivo
type Efectivo = { tieneQueHaber: number; ultimoConteo: Conteo | null; entro: number; salio: number;
  movimientos: MovimientoDeDinero[]; cantidadDeMovimientos: number; hayMovimientosOcultos: boolean };

// GET /finanzas/resumen — lo de siempre, más:
{ retiros: number | null;             // null = no lo puede ver: no dibujar el renglón
  pusisteEnEquipos: number | null;    // "Pusiste en equipos"; null = no lo puede ver
  hayMovimientosOcultos: boolean; }
```

- `tieneQueHaber` y los saldos son siempre los verdaderos. `entro`, `salio` y los `ingresos`/`egresos` de cada cuenta **no** suman lo oculto:
  con `hayMovimientosOcultos: true` la cuenta "contado + entró − salió" no da `tieneQueHaber`. No mostrar esa resta.
- `GET /finanzas/movimientos?origen=retiro` sin permiso: lista vacía con `hayMovimientosOcultos` según corresponda.
- `GET /finanzas/retiros` ahora pide `finanzas.retiros` (403 sin él). Antes alcanzaba con `finanzas.ver`: no pedirlo sin el permiso.
- Planilla (`GET /finanzas/movimientos/exportar`): sin lo oculto y, si lo hay, un último renglón con ese texto en Descripción.

## 4. Cómo se pagó un equipo o un arreglo

```ts
type FormaDePagoDelCosto = "efectivo" | "transferencia" | "pendiente" | "sin_plata";
// Efectivo · Transferencia · Todavía no · No puse plata (canje)

type PagoDelCosto = {
  formaDePago: FormaDePagoDelCosto;
  montoPagado: number;       // cuánta plata puso; con "pendiente", cuánta va a poner; con "sin_plata", 0
  pagadoEn: string | null;   // cuándo salió la plata; null si no salió
};

// CostosCelular (dentro de la ficha y como respuesta de estas rutas), más:
{ pagoCompra: PagoDelCosto | null;            // null = "sin dato" (cargado antes de esto, o sin costo)
  gastos: { id; concepto; monto; creadoEn; pago: PagoDelCosto | null }[] }
```

| Ruta | Cuerpo | Respuesta |
|---|---|---|
| `PUT /celulares/{id}/costo` | `{ costoCompra: number \| null, formaDePago?, montoPagado?, operacionId? }` | `CostosCelular` |
| `POST /celulares/{id}/gastos` | `{ concepto, monto, formaDePago?, montoPagado?, operacionId? }` | `CostosCelular` |
| `PUT /celulares/{id}/costo/pago` | `{ formaDePago, montoPagado?, operacionId? }` | `CostosCelular` |
| `PUT /celulares/{id}/gastos/{gastoId}/pago` | igual | `CostosCelular` |
| `DELETE /celulares/{id}/gastos/{gastoId}` | — | 204; si había salido plata, vuelve |

Permisos de todas: `celulares.gestionar` y `celulares.ver_costos`, como hasta ahora.

- `montoPagado` sin mandar = todo el costo (0 con `sin_plata`). No puede superar el costo.
- La pantalla nueva manda siempre `formaDePago`. Sin mandarla queda "sin dato" y no se mueve plata; pero si ese costo ya tenía cargado
  cómo se pagó y el monto cambia, 400 `forma_de_pago_requerida`. Con `costoCompra: null` no se manda (y se deshace lo pagado).
- Las rutas `/pago` marcan pagado un "Todavía no" o corrigen el medio o el monto **sin tocar el costo**. Funcionan en cualquier estado,
  también vendido o archivado. La plata sale con la fecha de ese momento.
- Cambiar monto o medio registra la vuelta de lo anterior y la salida nueva; mandar lo mismo no registra nada.
- En el libro: orígenes `compra_celular` ("Compra de celular") y `arreglo_celular` ("Arreglo de celular"). Hay que agregarlos a
  `nombreDeOrigen`. No son gasto: la ganancia ya los descuenta como costo al vender.

| Estado | `codigo` | Cuándo |
|---|---|---|
| 400 | `forma_de_pago_invalida` | No es una de las cuatro, o vino con `costoCompra: null` |
| 400 | `forma_de_pago_requerida` | Ver arriba; o falta en una ruta `/pago` |
| 400 | `monto_pagado_invalido` | Supera el costo (con `maximo`), más de 2 decimales, 0 o menos con efectivo, transferencia o pendiente, o distinto de 0 con `sin_plata` |
| 404 | `gasto_inexistente`, `celular_inexistente` | |
| 409 | `costo_sin_cargar` | `PUT …/costo/pago` sin costo de compra cargado |
| 409 | `cuenta_no_configurada`, `operacion_repetida`, `costos_no_editables` | Los de siempre |

## 5. Deshacer una entrega o una venta cobrada

Permiso `entregas.anular`, más el de ver lo que se deshace (`reparaciones.ver`, `pedidos.ver` o `celulares.ver`). Las tres rutas reciben lo mismo:

```ts
type DeshacerRequest = {
  motivo: string;          // 5 a 300
  visto?: string | null;   // el entregadoEn (o venta.vendidaEn) que muestra la pantalla, tal cual vino. Mandarlo siempre
  operacionId?: string;
};
```

| Ruta | Cuándo ofrecerlo | Respuesta y cómo queda |
|---|---|---|
| `POST /reparaciones/{id}/entrega/deshacer` | estado `entregado` | `OrdenReparacion` en `listo_para_retirar` (o `devolucion_sin_reparar`, si se había devuelto sin reparar), sin garantía ni cobro, con 30 días nuevos para retirar |
| `POST /pedidos/{id}/entrega/deshacer` | estado `entregado` | `PedidoPanel` en `preparado`, con sus celulares y accesorios apartados. El pago vuelve a como estaba antes de entregar: una transferencia ya confirmada sigue `pagado` |
| `POST /celulares/{id}/venta/deshacer` | `vendido`, con `venta.pedido` y `venta.ventaMostradorId` en null | `Celular`, ver abajo |

Celular vendido desde la ficha:
- Sin reserva: `oculto` con `ventaCaida: true` (aparece en "Volver a publicar").
- Con reserva: la reserva vuelve a `activa`, la seña a `pendiente` y el celular a `reservado` para ese cliente. Se puede vender de nuevo
  (descuenta la seña) o cancelar la reserva (y ahí queda en "Volver a publicar" con la seña por decidir). Si la reserva ya había
  vencido o le quedaba menos de un día, se le dan 24 horas.

| Estado | `codigo` | Cuándo |
|---|---|---|
| 400 | `motivo_requerido` / `motivo_invalido` | Vacío / no tiene de 5 a 300 |
| 404 | `orden_inexistente`, `pedido_inexistente`, `celular_inexistente` | |
| 409 | `no_esta_entregado` | Ya no está entregado: otra persona la deshizo antes |
| 409 | `sin_venta` | El celular ya no está vendido |
| 409 | `entrega_cambio` | Se deshizo y se volvió a entregar (o vender) después de lo que muestra la pantalla: refrescar |
| 409 | `venta_de_pedido` (con `pedidoId`, `pedidoNumero`) | Se deshace desde el pedido |
| 409 | `venta_de_mostrador` (con `ventaMostradorId`) | Se anula desde Ventas de mostrador |
| 409 | `celular_recomprado` (con `celulares: { celularId, nombre }[]`) | El equipo volvió al local con otra ficha |
| 409 | `celular_no_vendido` (con `celulares`) | Un celular del pedido ya no figura vendido por él |
| 409 | `stock_maximo` (con `varianteId`) | No se puede devolver el stock de un accesorio |

- La plata vuelve con un movimiento contrario, de hoy, en la misma cuenta. Repetir nunca la devuelve dos veces.
- Repuestos usados siguen usados; el código de desbloqueo no se recupera; al cliente no se le avisa.
- Historial: acción `entrega_deshecha` en la reparación y el pedido (cambios `estado`, `motivo`, `monto_devuelto` y, en el pedido, `estado_de_pago`
  si cambió); `venta_anulada` en cada celular (en el vendido desde la ficha, además `monto_devuelto` y, si tenía seña, `destino_sena`). Movimiento de stock `devolucion` con motivo "Entrega deshecha PED-000012".
- Campanita: tipo `entrega_deshecha`, a los otros Administradores activos, con enlace a la reparación, el pedido o el celular.
- `origenId` de un cobro puede no ser el id del pedido o de la reparación (los que se entregaron más de una vez): no usarlo para enlazar.
