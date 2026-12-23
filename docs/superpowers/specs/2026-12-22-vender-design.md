# Vender: una sola pantalla para celulares y accesorios (panel simple, parte 2)

Aprobado por el usuario el 22/12/2026 con un dibujo de la pantalla. Parte 1: `2026-12-22-panel-simple-design.md`.

## Para qué

Hoy el Mostrador no vende celulares: un iPhone con una funda son dos ventas en dos pantallas. El equipo tiene que ver lo que hay,
tocar "Agregar", cobrar una vez, y que stock, celular, caja y ganancia se actualicen solos.

## Reglas

- **Una venta lleva accesorios y celulares** (1 a 50 renglones en total), un método de pago, un comprobante y **un solo ingreso** en el
  libro y la caja por el total.
- **Repuestos: nunca se venden** (decisión del usuario). No aparecen al buscar y el servidor los rechaza. Las ventas viejas que los
  tengan se siguen viendo y se pueden anular.
- **Celular en la venta:** tiene que estar disponible (no reservado) y con precio. Precio: el de lista, u otro con
  `celulares.vender` (como hoy). Garantía obligatoria por celular. Cliente opcional para la venta.
- **Permisos sin cambios:** la pantalla pide `ventas_mostrador.registrar`; llevar un celular pide además `celulares.vender`; bajar el
  precio de un accesorio, `ventas_mostrador.descuento`; anular, `ventas_mostrador.anular`.
- **Todo o nada:** si un renglón no se puede vender, no se guarda ninguno y se dice cuál.
- **Anular** devuelve la plata y el stock, y cada celular queda **oculto en "Volver a publicar"** (con sus datos, precio, fotos y
  costos). Después se puede volver a publicar y vender. Su venta anulada no cuenta en ningún lado y no tiene garantía vigente.
- **Los reservados con seña** se siguen vendiendo desde su ficha, como hoy. Para uno disponible, "Vender" en la ficha abre esta
  pantalla con el celular ya agregado; quien no tiene `ventas_mostrador.registrar` conserva el formulario actual.

## Datos (migración)

- Renglón de la venta de mostrador: `celular_id` nullable y `variante_id`/`producto_id` nullable; un CHECK exige accesorio o celular,
  nunca los dos ni ninguno. El renglón del celular copia nombre, almacenamiento y color; cantidad 1; su costo va null, porque
  el costo de un celular vive en su `VentaDeCelular`.
- `ventas_celular`: `venta_mostrador_id` nullable (igual que `pedido_id`; nunca los dos) y `anulada_en` nullable. La unicidad por
  celular pasa a ser sobre las no anuladas.
- Las filas actuales no cambian.

## La plata no se cuenta dos veces

Mismo criterio que los pedidos web con celulares:

- El único ingreso es el de la venta de mostrador, por el total. La `VentaDeCelular` con `venta_mostrador_id` no escribe en el libro.
- Resumen de Finanzas y sección Ventas: el importe se cuenta una vez, dentro de la venta de mostrador; el costo suma los accesorios
  del renglón y el `CostoTotalSnapshot` de cada celular. Un celular sin costo cuenta como vendido, no como ganancia, y se avisa.
- "Recalcular ganancia" y el pendiente `celulares_sin_costo` funcionan igual para estos celulares.
- **Toda** lectura de `ventas_celular` excluye las anuladas (resumen, Ventas, pendientes, listados, ficha, historial del cliente,
  recalcular). La ficha de un celular vuelto a vender muestra la venta vigente.

## API

- `GET /mostrador/productos?q=&page=&pageSize=`: con `q` vacío trae los accesorios en venta. **Con `page`** responde paginado
  `{ items, page, pageSize, totalCount, totalPages }`, con stock primero y después por nombre. **Sin `page`** responde la lista de hoy
  (hasta 20), para que la app publicada siga andando. Sin repuestos en los dos. Cada ítem suma `portadaFotoId`, `productoId`.
- `GET /mostrador/celulares?q=&page=&pageSize=` (`ventas_mostrador.registrar` y `celulares.vender`): los disponibles con precio, mismo
  buscador que `/celulares`, el más nuevo primero. Ítem: `{ celularId, nombre, almacenamiento, color, estadoFisico, saludBateria,
  precio, portadaFotoId }`. Sin IMEI ni costos. Con `id=` trae solo ese (para llegar desde la ficha).
- `POST /mostrador/ventas`: suma `celulares: [{ celularId, precio?, garantia }]`; `items` puede faltar si hay celulares. Errores nuevos:
  400 `garantia_invalida`, `precio_invalido`, `celulares_repetidos`; 403 `sin_permiso_celulares`; 409 `celulares_no_disponibles` con
  `celulares: [{ celularId, nombre }]`; 409 `repuesto_no_se_vende`.
- La venta (alta, lectura, lista) suma `celulares: [{ celularId, nombre, precio, garantia, garantiaVenceEn }]`. `items` sigue siendo
  solo de accesorios.
- `POST /mostrador/ventas/{id}/anular`: 409 `celular_no_vendido` si un celular de la venta ya no está vendido por ella.
- Orden de bloqueo del proyecto: venta → celulares (por id) → variantes (por id) → caja, con `FOR NO KEY UPDATE` y lectura después de
  bloquear.
- Auditoría del celular: `vendido` al vender y `venta_anulada` al anular; esta última entra en las acciones de venta caída.

## Pantallas

La sección **Vender** pasa a tener tres pestañas: **Vender** `/mostrador`, **Reservas** `/celulares/reservas`, **Ventas de hoy**
`/mostrador/ventas`. `/celulares` y `/accesorios` siguen existiendo (fichas, "Para hacer hoy", enlaces guardados); son pestaña solo
para quien los ve y no tiene `ventas_mostrador.registrar`. Desde ellas, la sección marcada es Vender.

**Vender**
- Arriba: buscador que filtra al escribir (con espera corta) y botón **Nuevo** → "Celular" o "Accesorio", según permiso: abre el
  formulario que ya existe y al guardar va a la ficha. Un SKU exacto con Enter se agrega solo (escáner), como hoy.
- Filtros **Todo / Celulares / Accesorios**. En Todo, primero los celulares y después los accesorios, cada grupo con "Ver más". Sin
  permiso de celulares, no hay filtros ni celulares.
- **Ver también** (solo quien ve esos listados): reservados, vendidos, ocultos, para volver a publicar y todos los accesorios. Abre
  `/celulares` o `/accesorios` ya filtrados con el mecanismo de `useLlegadaFiltrada`.
- Cada producto: foto, nombre, dato corto (batería y estado físico, o cuántos quedan), precio y **Agregar**. El nombre abre la ficha.
  Sin stock se ve pero no se agrega.
- **Esta venta:** renglones con cantidad (los celulares, siempre uno), quitar, precio editable con permiso, garantía por celular,
  cliente opcional si hay un celular, total grande, método en botones, nota y **Cobrar**. En la computadora queda a la derecha y a la
  vista; en el teléfono, abajo, con una barra fija "N productos · $ total · Ver venta" cuando no está a la vista.
- Ir a una ficha y volver no pierde la venta a medio cargar. Tampoco un error al cobrar. Recargar la página, sí.
- Al cobrar: comprobante único con la garantía de cada celular, imprimir y WhatsApp como hoy.
- Con "no disponible" se marca el renglón y se ofrece quitarlo; el resto queda.

**Ventas de hoy:** lo que hoy está abajo del Mostrador (total por método, lista, anular) más los celulares con seña entregados hoy. Al
anular con un celular se avisa antes: "El iPhone 13 va a quedar en Volver a publicar". `/mostrador?venta={id}` sigue andando.

**Servidor anterior:** si `GET /mostrador/celulares` da 404, la pantalla vende accesorios como hoy, sin romperse.

## Fuera de alcance

Reservar varios a la vez, señas desde esta pantalla, anular una venta hecha desde la ficha de un reservado, pagos con dos métodos.
