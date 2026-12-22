# Compra de iPhones en la tienda y "Volver a publicar" — diseño

Fecha: 2026-12-22. Decidido con el dueño en conversación. Extiende S23.10 (carrito y pedidos), el pago por transferencia
(`2026-12-19-compra-online-y-plan-canje-design.md`) y la Fase 9 (reservas y ventas de celulares).

## Para qué

Que un cliente compre un iPhone desde la app igual que un accesorio: carrito, transferencia con comprobante (o coordinar
por WhatsApp) y entrega coordinada por WhatsApp. Las señas las sigue manejando Gestión a mano desde el panel.

## No objetivos

- Señas online: no hay pago parcial en la tienda.
- **Canjes en el carrito** (descartado por el dueño): el canje lo atiende y lo cobra Gestión a mano.
- Pasarela de pago, envío pagado online, cuotas.

## A. "Volver a publicar" (reservas con seña hechas por el local)

- Si una reserva se **cancela** o se **vence** sin venta, el celular **ya no vuelve solo a `disponible`**: queda `oculto`,
  fuera de la tienda, con todos sus datos y fotos. La seña queda por decidir, como hoy.
- El panel lo muestra con el botón **"Volver a publicar"** (acción que ya existe para `oculto`) y al lado un botón con ícono
  de **lápiz** ("Editar") que abre el formulario con los datos cargados. Se ven en la ficha y en la lista de celulares.
- La lista distingue los que esperan volver a publicarse por una venta caída de los que el local ocultó a propósito.

## B. Compra de iPhones

- La ficha pública y la tarjeta de cada celular `disponible` **con precio** tienen **"Agregar al carrito"**. Reservados, sin
  precio o vendidos no. Siguen "Entregá tu iPhone como parte de pago" y la consulta por WhatsApp.
- El carrito mezcla iPhones y accesorios. Un iPhone es una unidad única: cantidad 1, sin selector.
- Al confirmar, en la misma transacción y con las filas bloqueadas, el celular pasa a `reservado` **por el pedido** (no se
  crea una reserva con seña) y se congela el precio. Si otro lo compró o el local lo reservó antes: 409, se dice cuál es y se
  ofrece sacarlo del carrito; no se crea un pedido a medias.
- Todo lo demás es igual a los accesorios: 12 h de reserva, comprobante, 2 h como mínimo tras un rechazo, WhatsApp.
- **Tope contra abuso:** hasta 2 iPhones reservados sin pagar por cuenta (decisión de Claude).
- **Se cae la compra:** si vence o la cancela el cliente, el iPhone vuelve solo a la tienda (no hubo seña). Si la cancela el
  local, queda `oculto` para "Volver a publicar" (decisión de Claude: puede haber un problema con el equipo).
- **Entrega:** al marcar entregado, el local elige la garantía de cada iPhone (mismas opciones que la venta actual). Se crea
  la venta del celular (costo y ganancia congelados como en la Fase 9) y pasa a `vendido`. El ingreso entra **una sola vez**
  en el libro de dinero, y resúmenes y ganancias no cuentan dos veces el pedido y la venta.
- **Convivencia con la venta manual:** un celular reservado por un pedido no se puede reservar, vender, ocultar ni editar a
  mano; el panel muestra "Reservado por el pedido PED-…" con enlace.
- Mis compras, detalle del pedido y panel de Pedidos muestran el iPhone con modelo, almacenamiento, color y foto. El IMEI y
  el costo **nunca** viajan al cliente ni a la API pública.
- Con el pago confirmado, el cliente ve el pedido con un botón destacado **"Coordinar la entrega por WhatsApp"** con el
  mensaje escrito (vale para todos los pedidos).

## C. Canje aceptado

- Con la oferta aceptada, "Mis canjes" muestra destacado **"Coordinar por WhatsApp"** con el número de solicitud, el equipo
  y el monto aceptado. Nada más cambia: Gestión vende y cobra a mano.

## Enfoques considerados

1. **Elegido:** el pedido admite ítems de celular y reserva el equipo directamente. Un solo carrito, un solo pago.
2. Pedido separado para iPhones: menos cambios en Pedidos, pero dos compras y dos transferencias si suma una funda.
3. Usar la reserva con seña existente con seña = total: mezcla plata cobrada a mano con pagos sin confirmar. Descartado.

## Orden

A → B (backend, tienda, Mis compras, panel) → C.
