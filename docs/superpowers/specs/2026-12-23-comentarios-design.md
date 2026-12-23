# Comentarios de clientes

Pedido por el usuario el 23/12/2026: que comente quien tuvo una reparación o una compra en el local, y poder borrar desde Ajustes.

## Reglas

- **Solo comentarios de clientes de verdad.** Cada uno sale de una compra o reparación **entregada** y dice cuál. No se cargan comentarios
  inventados ni de ejemplo, tampoco en la siembra. Si no hay ninguno, la sección pública no aparece.
- **Quién puede:**
  - Con cuenta: por cada pedido web entregado de su cuenta y, si vinculó su ficha de cliente, por cada reparación entregada y cada
    venta del local (mostrador o celular) a su nombre, sin anular.
  - Sin cuenta: desde el seguimiento, con su código, por cada reparación entregada de su ficha.
- **Uno por compra o reparación**, sea por la cuenta o por el código. Un celular vendido dentro de una venta de mostrador o de un pedido
  cuenta en esa venta o pedido, no aparte.
- Lleva de 1 a 5 estrellas y un texto de 10 a 500 caracteres. Sin enlaces (400 `texto_con_enlaces`). Se publica en el momento.
- **Se muestra** el nombre y la inicial del apellido ("Ana P."), las estrellas, el texto, el mes y el año, y "Reparación · iPhone 13" o
  "Compra". Nunca apellido completo, teléfono, email, IMEI, número de orden o de pedido, montos ni falla. Antes de publicar se le avisa
  cómo va a aparecer su nombre. El nombre queda copiado al comentar.
- No se muestra promedio: con comentarios borrados sería engañoso.
- **El cliente** puede borrar el suyo desde su cuenta y volver a escribir. No se edita.
- **El local** puede borrar cualquiera: sale de la web al instante, el cliente ve "El local quitó este comentario" y no puede escribir
  otro por esa compra. Queda guardado quién y cuándo; en "Borrados" se puede volver a mostrar, por si fue un error. No se avisa al
  cliente.
- Si la venta se anula, su comentario deja de verse.
- Aviso en la campanita a quien puede borrar: "Ana P. dejó un comentario".

## Permiso

`comentarios.gestionar`: "Ver los comentarios de los clientes y borrarlos". Grupo nuevo "Comentarios". Lo tienen Administrador, Admin2 y
Gestión (los que hoy tienen `tienda.configurar`), también en bases ya creadas.

## API

`Comentario` público: `{ id, nombre, estrellas, texto, mes: "2026-12", motivo: "reparacion" | "compra", equipo: string | null }`.

- `GET {base pública del catálogo}/comentarios?page=&pageSize=` → página de `Comentario`, el más nuevo primero (hasta 12). Sin sesión,
  con el límite por IP de lo público y sin caché que muestre uno borrado por más de 60 s.
- `GET /mi-cuenta/comentarios` → `{ nombrePublico, paraComentar: [{ tipo, id, titulo, fecha }], hechos: [{ id, tipo, referenciaId, titulo, estrellas,
  texto, fecha, quitadoPorElLocal }] }`. `tipo`: `reparacion | pedido | venta | celular`. Cada elemento de las dos listas lleva
  además `numero`: el número de orden en `reparacion` (la pantalla lo usa para ubicar la fila), null en el resto.
- `POST /mi-cuenta/comentarios` `{ tipo, id, estrellas, texto }` → 201. 400 `estrellas_invalidas`, `texto_invalido`, `texto_con_enlaces`; 404
  `compra_inexistente` (también si es de otra persona o no está entregada); 409 `ya_comentado`.
- `DELETE /mi-cuenta/comentarios/{id}` → 204.
- `POST /portal/comentarios/consulta` `{ codigo }` → la misma forma que `GET /mi-cuenta/comentarios`, solo con reparaciones;
  `POST /portal/comentarios` `{ codigo, id, estrellas, texto }` → 201, mismos errores. Mismos límites y mismo trato del código que el portal.
- `GET /comentarios?estado=visibles|borrados&q=&page=&pageSize=` → `{ id, nombre, estrellas, texto, fecha, motivo, equipo, referencia: { tipo, id,
  numero }, estado, borradoPor, borradoEn }`. `POST /comentarios/{id}/borrar` y `POST /comentarios/{id}/mostrar` → el comentario; repetir
  no falla. Auditado.
  En `referencia`, `id` es el de la pantalla que se abre: para `celular`, el id del celular (su ficha), no el de la venta.

## Pantallas

- **Página de inicio**, después del catálogo y antes del pie: "Lo que dicen nuestros clientes". Los tres más nuevos y "Ver más". Sin
  carrusel que se mueva solo. Si falla o no hay, no se ve nada. No demora ni mueve el catálogo.
- **Mi cuenta** (Mis compras y Mis reparaciones) y **seguimiento**: en cada entregada, "Contanos cómo te fue". Abre ahí mismo las estrellas, el
  texto y "Se publica como Ana P.". Después: "¡Gracias! Ya se ve en la página", y su comentario con "Borrar". Las ventas del local, que hoy
  no están en Mis compras, van en un bloque corto, "Compras en el local", solo con lo que se puede comentar.
- **Ajustes → pestaña Comentarios** `/comentarios` (la ruedita de arriba): Publicados / Borrados, buscador, cada comentario con su compra
  enlazada si el usuario puede verla, y **Borrar**, que pide confirmar ("Se quita de la página ahora"). En Borrados, "Volver a mostrar".

## Fuera de alcance

Responder comentarios, fotos, traer comentarios de Google o Instagram, aprobar antes de publicar.
