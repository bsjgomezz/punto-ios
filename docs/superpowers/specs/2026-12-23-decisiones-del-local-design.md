# Decisiones del local: email, precios, retiros, pago de usados y deshacer entregas

Respuestas del usuario del 23/12/2026 después de la revisión completa.

## 1. Email confirmado para reservar un iPhone

- `POST` de pedidos web con al menos un iPhone exige `email_verified` en el token (Google ya lo trae). Si no: 403
  `email_sin_confirmar` y no se reserva nada. Pedidos solo de accesorios y canjes: igual que hoy.
- En el carrito, si hay un iPhone y el email no está confirmado, antes de los datos se ve "Confirmá tu email para reservar el
  iPhone": "Te mandamos un correo a ana@…", botón para mandarlo (o mandarlo de nuevo, con espera), y "Ya lo confirmé", que renueva
  la sesión y sigue. El carrito y lo escrito no se pierden. Avisa de mirar en no deseados. El enlace del correo vuelve al carrito.

## 2. Los precios los pone Gestión

- Permiso nuevo `precios.definir` ("Poner y cambiar precios"): Administrador, Admin2, Gestión (también uno creado a mano). Recepción y Técnico no.
- Sin ese permiso, el servidor (403 `precio_no_permitido`):
  - Vender o reservar un iPhone, por mostrador o por la ficha: solo al precio publicado. Una venta que viene de una reserva, al
    precio de la reserva.
  - Accesorios: crear o editar variantes sin tocar precio. Una variante nueva queda sin precio y no se vende ni se publica hasta que
    Gestión lo ponga (si el modelo no admite precio vacío: no puede crear variantes, solo editar lo demás y mover stock).
  - Canje: cargar ofertas pasa a necesitarlo; ver y cerrar solicitudes sigue igual.
  - Entregar un pedido o una reparación con presupuesto aprobado: solo por el total. Sin presupuesto aprobado, como hoy.
- `ventas_mostrador.descuento` sigue para accesorios de mostrador.
- La pantalla muestra el precio como texto, sin campo, y "El precio lo cambia Gestión". Presupuestos de reparación: no cambian.

## 3. Retiros personales

- Solo los ve quien tiene `finanzas.retiros` (hoy Administrador y Admin2). En ninguna respuesta le llegan a otro rol: movimientos de
  caja, resumen, planilla, avisos ni auditoría.
- El efectivo esperado sigue contándolos (si no, faltaría plata al contar). A quien no puede verlos se le muestra una sola línea "Hay
  movimientos que no podés ver", sin monto ni cantidad, si los hay en ese período.
- Quien ve "Cuánto quedó" sin ese permiso ve sus totales sin el renglón de retiros.

## 4. Lo que se paga por usados, canjes y arreglos

- Al cargar el costo de un celular o un arreglo: **¿Cómo lo pagaste?** Efectivo, Transferencia, Todavía no, No puse plata (canje).
  "¿Cuánta plata pusiste?" viene con el costo y se puede bajar (canje con diferencia). No puede superar el costo.
- Con efectivo o transferencia sale del libro (`cuentas_dinero`) con origen propio `compra_celular` / `arreglo_celular`. **No es un gasto**:
  la ganancia ya lo cuenta como costo al vender, así que no se resta dos veces. En "Cuánto quedó" va aparte: "Pusiste en equipos".
  Al contar la plata, se descuenta.
- "Todavía no" se ve en la ficha y se puede marcar pagado después (con la fecha de ese día). Cambiar monto o medio, o borrar un
  arreglo, revierte lo anterior y registra lo nuevo; nunca se edita ni se borra un movimiento.
- Costos ya cargados: quedan como "sin dato" y no mueven plata. Acepta `operacionId`.
- Permisos: los que hoy cargan costos.

## 5. Deshacer una entrega cobrada

- Permiso nuevo `entregas.anular` ("Deshacer entregas y ventas ya cobradas"): solo Administrador. Pide motivo (5 a 300). Auditado, con aviso
  en la campanita a los otros Administradores.
- **Reparación:** vuelve a "listo para retirar", sale del libro lo que se cobró en esa entrega (movimiento contrario, con fecha de hoy) y se
  anula la garantía. Los repuestos usados siguen usados. Se vuelve a entregar con el monto correcto.
- **Pedido web:** vuelve a "preparado", con sus celulares y accesorios otra vez apartados, se revierte lo registrado al entregar (y solo
  eso: una transferencia ya confirmada sigue confirmada) y se anulan las garantías. Después se entrega de nuevo o se cancela.
- **Celular vendido desde la ficha:** se anula la venta, se revierte la plata, y queda en "Volver a publicar", igual que al anular una de
  mostrador. Si vino de una reserva con seña, la seña queda como estaba antes de la venta.
- 409 con motivo claro si ya no se puede: otra persona lo hizo, el IMEI volvió a entrar o el estado cambió. Repetir no revierte dos veces.
- El comentario del cliente deja de verse solo (ya depende de "entregado").
- Seguimiento y Mi cuenta muestran el estado real. No se avisa al cliente.

## Migraciones

Seguras sobre datos existentes; los permisos llegan a los roles de fábrica y a los "Gestión" hechos a mano una sola vez.
