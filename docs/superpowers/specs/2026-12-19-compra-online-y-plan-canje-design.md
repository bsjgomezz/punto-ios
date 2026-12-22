# Pago por transferencia y Plan canje — diseño

Fecha: 2026-12-19. Decidido con el dueño en conversación.

## Para qué

- **Pago por transferencia**: que el cliente pague el pedido de la tienda sin pasar por WhatsApp, con transferencia
  bancaria y comprobante. Se descartó Mercado Pago para no depender de un tercero en devoluciones ni pagar comisiones.
  El carrito y los pedidos ya existen (S23.10, `docs/planes/S23.10-carrito-y-pedidos.md`); falta el pago.
- **Plan canje**: que un cliente que quiere un iPhone de la tienda ofrezca su iPhone usado como parte de pago, cargando
  los datos que el local necesita para cotizarlo: modelo, almacenamiento, % de batería, IMEI, captura del historial de
  piezas y servicios y fotos opcionales.

## Objetivos

1. Al confirmar un pedido, el cliente elige **"Pagar por transferencia"** o **"Coordinar por WhatsApp"** (lo de hoy).
2. Con transferencia ve alias, CBU, titular y monto exacto (con botón copiar) y sube la captura del comprobante.
3. Gestión ve el comprobante en el panel y confirma o rechaza el pago.
4. Página pública **"Plan canje"** y botón "Entregá tu iPhone como parte de pago" en cada iPhone de la tienda.
5. Sección nueva **"Canjes"** en el panel para ver solicitudes y cargar ofertas; el cliente las ve en *Mi cuenta*.

## No objetivos

- Mercado Pago u otra pasarela. Verificación automática de transferencias (no hay forma práctica con bancos argentinos).
- Pagar iPhones online: el carrito es solo de accesorios. Los iPhones siguen por consulta.
- Cotización automática del canje: el precio lo pone Gestión a mano.
- Reservar el iPhone de la tienda desde el canje: lo maneja Gestión a mano, la app no lo aparta.
- Mandar WhatsApp automático: el panel tiene un botón que abre WhatsApp con el mensaje armado al teléfono del cliente.

## Anti-objetivos

- Que un pedido quede "pagado" sin que alguien del local lo confirme.
- Datos bancarios escritos en el código: los carga el dueño desde el panel.
- Que el formulario de canje deje trabado a alguien cuyo iPhone no muestra el historial de piezas.
- Que una oferta o un canje se den de baja solos.

## Pago por transferencia — reglas

- **Datos bancarios del local**: alias, CBU (22 dígitos con dígitos verificadores válidos), titular, banco y CUIT
  opcional. Se cargan en una pantalla de configuración del panel con permiso nuevo `tienda.configurar` (Admin, Admin2).
  Sin datos cargados, la opción "Pagar por transferencia" no aparece.
- Pedido suma **estado de pago**, separado del estado de preparación (pendiente/preparado/entregado/cancelado):
  `sin_pagar` → `informado` (el cliente subió comprobante) → `pagado` (Gestión confirmó) | `rechazado` (Gestión rechazó
  el comprobante con un motivo; el cliente puede subir otro, vuelve a `informado`). Además `a_devolver` → `devuelto`
  para cancelaciones de pedidos pagados. Se guarda el medio: `transferencia` | `efectivo` | `otro`.
- **Comprobante**: una imagen (JPG/PNG/WebP) o PDF, hasta 10 MB, con el almacén existente (`IAlmacenDeArchivos`). Lo ven el
  cliente dueño y el personal con permiso. Se guarda el historial de comprobantes (no se pisa el rechazado).
- **Vencimiento**: la reserva de un pedido sin pagar pasa de 48 h a **12 h** (`Pedidos:HorasDeReserva` = 12, para todos
  los pedidos, así el stock no queda trabado para otros clientes). Un pedido con pago `informado` o `pagado` **no vence**;
  el vigilante solo cancela pedidos `pendiente` con pago `sin_pagar` o `rechazado`. Si Gestión rechaza el comprobante, el
  cliente tiene por lo menos 2 horas para subir otro (decisión del dueño, 22/12/2026); si le quedaba más, sigue el original. La pantalla de pago avisa: "Subí el comprobante antes de [fecha y hora],
  si no el pedido se cancela y los productos se liberan."
- El cliente puede subir el comprobante en la confirmación del pedido o después desde *Mi cuenta*. Un cliente que eligió
  WhatsApp puede pasar a transferencia desde *Mi cuenta* mientras el pedido esté pendiente.
- El cliente no puede cancelar un pedido con pago `informado` o `pagado` (se arregla por WhatsApp). Si el local cancela uno
  pagado, queda `a_devolver`; el dueño devuelve por transferencia y toca "Marqué la devolución" → `devuelto`.
- El local puede marcar un pedido como pagado a mano (efectivo u otro) sin comprobante.
- Aviso interno `pago_informado` a quienes tienen `pedidos.gestionar`. Panel de Pedidos: muestra el estado de pago,
  filtra por él ("Pagos para revisar") y en el detalle muestra el comprobante con "Confirmar pago" / "Rechazar
  comprobante".

## Plan canje — reglas

Formulario (requiere cuenta de cliente con sesión; sin sesión lleva a ingresar y vuelve):

| Campo | Regla |
|---|---|
| iPhone que le interesa | Opcional; viene cargado si entró desde un iPhone de la tienda |
| Modelo | Obligatorio, lista de modelos de iPhone (del iPhone 8 en adelante) |
| Almacenamiento | Obligatorio; solo las capacidades que existen para ese modelo |
| % de batería | Obligatorio, entero 0–100. Instrucciones: Ajustes > Batería > Estado y carga > Capacidad máxima |
| IMEI | Obligatorio, 15 dígitos con dígito verificador válido (Luhn). Instrucciones: marcar \*#06# o Ajustes > General > Información > IMEI |
| Captura del historial de piezas y servicios | Obligatoria, una imagen. Instrucciones: Ajustes > General > Información > "Historial de piezas y servicios". Casilla "No me aparece esa sección" que la vuelve opcional |
| Fotos del equipo | Opcionales, hasta 6 imágenes |
| Aviso | Siempre visible junto a las fotos: "Si el dispositivo de las fotos no es el mismo al momento de la compra o se ocultan los "detalles" del mismo, el precio puede variar considerablemente" |
| Comentario | Opcional, texto corto |

- Imágenes: JPG/PNG/WebP (sin HEIC: el validador `FormatoDeImagen` no lo reconoce y Safari en iPhone ya sube JPEG),
  hasta 10 MB cada una, con `IAlmacenDeArchivos`. Solo las ven el cliente dueño y el personal con permiso.
- Límite: hasta 3 solicitudes abiertas (nueva, cotizada, aceptada) por cuenta y límite por IP como otros formularios.
- **Estados**: `nueva` → `cotizada` → `aceptada` | `rechazada` → `cerrada`. También `cancelada` por el cliente mientras esté
  `nueva` o `cotizada`.
- **Oferta**: monto en pesos, nota y **plazo** (fecha). Gestión puede mandar una oferta nueva cuando está `cotizada` o
  `rechazada` (vuelve a `cotizada`; se guarda el historial de ofertas). Cuando pasa el plazo **no cambia el estado**: el
  panel y *Mi cuenta* muestran "Plazo finalizado". El cliente no puede aceptar una oferta con plazo finalizado.
- Gestión o Administración cierran la solicitud a mano (`cerrada`, con motivo: concretada o se cayó la negociación).
- Panel: sección **Canjes** con lista (filtro por estado y "plazo finalizado"), detalle con datos e imágenes, carga de
  oferta y botón "Avisar por WhatsApp". Aviso interno `canje_nuevo` y `canje_respondido`. Permisos nuevos `canjes.ver` y
  `canjes.gestionar` (Admin, Admin2, Gestión, Recepción/Ventas).
- *Mi cuenta*: pestaña "Canjes" con sus solicitudes, estado, oferta, plazo y botones Aceptar / Rechazar.
- El IMEI completo es **obligatorio** para todo canje (el local verifica con él el estado del equipo) y se muestra completo
  al personal y al cliente dueño de la solicitud.

## Enfoques considerados

Pago:
1. **Elegido — transferencia con comprobante**: sin terceros ni comisiones, devoluciones por transferencia normal; exige
   revisión manual de cada pago.
2. Transferencia sin comprobante ("Ya transferí"): más simple para el cliente, pero difícil identificar quién pagó.
3. Mercado Pago Checkout Pro: confirmación automática, pero comisiones y devoluciones dependientes de un tercero.
   Descartado por el dueño.

Canje:
1. **Elegido — solicitud cotizada a mano** con plazo informativo.
2. Tabla de precios automática: descartada, el dueño quiere ver captura y fotos antes de poner precio.

## Orden sugerido

1. Plan canje. 2. Pago por transferencia. Son independientes.

## Queda para quien construye

- Nombres de tablas, endpoints y componentes, según las convenciones del repo (Hexagonal + Vertical Slice, español).
- Diseño visual según el sistema existente de la tienda y del panel (frontend-design).
- Lista de modelos y capacidades (dato estático compartido, validado en el backend).
