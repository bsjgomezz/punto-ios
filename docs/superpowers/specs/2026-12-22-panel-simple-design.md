# Panel simple: seis secciones y "Para hacer hoy" — diseño

Fecha: 2026-12-22. Aprobado por el dueño ("arranca, asi me gusta") sobre una maqueta. Se construye en tres partes que se
publican por separado:

1. **Secciones con pestañas y "Para hacer hoy"** (este documento la define entera).
2. **Vender:** una sola pantalla para buscar y vender celulares y accesorios (diseño propio antes de empezar).
3. **Plata:** Ventas y Finanzas en una sola cuenta: vendiste, te costó, gastaste, te quedó (diseño propio antes de empezar).

## Para qué

El equipo repara y vende; no sabe de finanzas ni de sistemas. Hoy un administrador ve 19 accesos en el panel. Tiene que ver
pocos, con nombres de lo que se va a hacer, y la app tiene que avisar sola lo que está pendiente.

## Parte 1 — reglas

- **No se pierde nada:** mismas pantallas, funciones, permisos y datos. Las direcciones actuales siguen funcionando (avisos,
  enlaces guardados, app instalada).
- **Secciones y pestañas**, en este orden. Cada pestaña aparece con el permiso que hoy muestra su acceso:

| Sección | Pestañas (dirección) |
|---|---|
| Reparaciones | Órdenes (`/reparaciones`), Tablero (`/control`) |
| Vender | Mostrador (`/mostrador`), Celulares (`/celulares`), Accesorios (`/accesorios`), Reservas (`/celulares/reservas`) |
| Tienda web | Pedidos (`/pedidos`), Canjes (`/canjes`) |
| Repuestos y compras | Repuestos (`/repuestos`), Compras (`/compras`), Proveedores (`/proveedores`), Uso (`/control/uso`), Movimientos (`/control/movimientos`) |
| Plata | Caja (`/caja`), Ventas (`/ventas`), Finanzas (`/finanzas`), Gastos (`/finanzas/gastos`) |
| Clientes | `/clientes`, sin pestañas |

- Tocar una sección abre su primera pestaña permitida. Con una sola pestaña permitida no se muestran pestañas. Sin ninguna, la
  sección no aparece. La pista de la tarjeta nombra lo que ese usuario puede ver adentro.
- **Control del taller** se reparte: sus tres solapas pasan a ser tres direcciones, sin cambiar lo que muestran.
- **Ajustes** (ícono de ruedita en la barra de arriba, con nombre accesible): Tienda (`/configuracion-tienda`), Usuarios
  (`/usuarios`), Roles (`/roles`). Se comporta como una sección. Sin ninguno de esos permisos, no aparece.
- **Notificaciones** queda en la campanita, que ya está en la barra: sin tarjeta en el panel.
- Las pestañas son enlaces (`nav` con `aria-current="page"`), de 44 px de alto, y en el celular pasan a otro renglón en vez de
  esconderse. Las fichas (`/pedidos/{id}`, etc.) no las muestran: conservan su botón de volver.
- Una sola lista en el código define secciones, pestañas y permisos; el panel, las pestañas y Ajustes salen de ahí.

## "Para hacer hoy"

Arriba de las secciones. Cada renglón es un enlace que abre la pantalla ya filtrada en lo que cuenta. Solo aparece lo que hay para
hacer y lo que el usuario **puede resolver** (permiso de gestionar, no solo de ver). Sin nada pendiente: "Todo al día."

`GET /api/v1/panel/pendientes` → `{ pendientes: [{ codigo, cantidad }] }`, en el orden de la tabla y sin ceros. Cualquier usuario
del personal; el contenido depende de sus permisos.

| `codigo` | Qué cuenta | Permiso | Texto (uno / varios) | Abre |
|---|---|---|---|---|
| `comprobantes_por_revisar` | pedidos con pago `informado` | `pedidos.gestionar` | 1 comprobante para revisar / N comprobantes para revisar | Pedidos con ese filtro |
| `devoluciones_por_hacer` | pedidos con pago `a_devolver` | `pedidos.gestionar` | 1 pago para devolver | Pedidos con ese filtro |
| `pedidos_por_entregar` | pagados, pendientes o preparados | `pedidos.gestionar` | 1 pedido pagado para entregar | Pedidos con ese filtro |
| `canjes_por_cotizar` | solicitudes `nueva` | `canjes.gestionar` | 1 canje para cotizar | Canjes con ese filtro |
| `reparaciones_para_entregar` | equipos terminados o sin reparar que esperan retiro | `reparaciones.recepcion` | 1 equipo listo para entregar | Reparaciones con ese filtro |
| `celulares_para_publicar` | `ventaCaida` | `celulares.gestionar` | 1 celular para volver a publicar | Celulares con ese filtro |
| `celulares_sin_costo` | vendidos sin costo en la venta | `celulares.gestionar` + `celulares.ver_costos` | 1 celular vendido sin costo cargado | Celulares con ese filtro |
| `repuestos_por_reponer` | variantes activas con stock bajo de repuestos | `repuestos.gestionar` | 1 repuesto por reponer | Repuestos con ese filtro |
| `accesorios_por_reponer` | ídem accesorios | `accesorios.stock` | 1 accesorio por reponer | Accesorios con ese filtro |
| `caja_sin_cerrar` | caja abierta de un día anterior | `caja.operar` | La caja de un día anterior sigue abierta | Caja |

- Cada cantidad es la misma que muestra la pantalla al abrirla (misma consulta o misma regla, no una copia).
- Si la consulta falla, el panel funciona igual y ofrece reintentar. Se actualiza al volver al panel.
- No lleva datos de clientes, montos ni IMEI.

## No objetivos de la parte 1

Unir pantallas, cambiar textos de adentro, permisos nuevos, migraciones o dependencias.
