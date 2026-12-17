# Punto iOS — Software Design Document (SDD)

**Versión:** 2.0 · **Estado:** base de conocimiento para Codex / Claude Code
**Idioma de interfaz:** español · **Moneda:** ARS · **Zona horaria de negocio:** America/Argentina (UTC-3). En base de datos todo se guarda en UTC.
**Precedencia:** ante cualquier contradicción, este SDD (v2) prevalece sobre versiones anteriores. Las decisiones se registran en `docs/ADR/`.

## 1. Visión

Punto iOS es una PWA de gestión para un negocio de reparación avanzada de iPhone (incluida microsoldadura), venta de celulares usados/reacondicionados, accesorios y repuestos. Centraliza: reparaciones, clientes y dispositivos, presupuestos, ventas y reservas con seña, inventario, compras, proveedores, finanzas, catálogo público, portal de seguimiento para clientes, notificaciones internas y trabajo offline.

Primera etapa: un solo negocio y un solo local. La arquitectura queda preparada para varios locales y, a futuro, para comercializarla a otros técnicos.

Prioridades: integridad de datos, seguridad, trazabilidad, precisión financiera, usabilidad en celular, desarrollo incremental con pruebas.

## 2. Stack (obligatorio; no cambiar sin consultar)

| Capa | Tecnología |
|---|---|
| Frontend | Next.js (App Router), React, TypeScript `strict`, diseño responsive, PWA instalable, IndexedDB |
| Backend | C#, ASP.NET Core Web API, Hexagonal + Vertical Slice, Modular Monolith |
| Datos | PostgreSQL, Entity Framework Core, Npgsql. Roles y permisos en PostgreSQL |
| Auth | Firebase Authentication; el backend valida el Firebase ID Token |
| Pruebas | xUnit, integración con PostgreSQL real (Testcontainers), Playwright, pruebas de sync offline |

Complementos propuestos (justificar en ADR si se adoptan): FluentValidation, React Hook Form + Zod, TanStack Query, Recharts, una librería liviana para IndexedDB (p. ej. Dexie), un plugin/estrategia de Service Worker (p. ej. Serwist).

## 3. Roles y permisos

Roles iniciales (sembrados en PostgreSQL, **editables**): 

- **Administrador/Propietario:** todo, incluidos finanzas, costos, usuarios, configuración.
- **Recepción/Ventas:** clientes, recepción de equipos, estados, presupuestos y consultas, ventas, reservas, cobros autorizados. Sin acceso por defecto a costos internos, márgenes ni finanzas globales.
- **Técnico:** reparaciones asignadas, pruebas, diagnósticos, estados técnicos, trabajos, repuestos usados, fotos y notas técnicas.

Modelo: `Role` ↔ `Permission` (códigos como `repairs.diagnose`, `finance.view`, `devices.view_imei`) ↔ `UserRole`. Los permisos se verifican **siempre en backend** con políticas de autorización; el frontend solo oculta UI. Los roles de sistema tienen IDs fijos (`RolesDeSistema.*Id`); la lógica nunca depende del nombre del rol, que se puede renombrar.

Gestión (Fase 8c, S23.7): el catálogo de códigos y sus descripciones vive en `Permisos.Catalogo` y sus grupos en `Permisos.Grupos` ("Usuarios y roles", "Clientes", "Equipos de clientes", "Reparaciones", "Presupuestos", "Celulares en venta"); se edita qué permisos tiene cada rol, nunca el catálogo. `roles.ver` permite consultar roles y el catálogo agrupado; `roles.gestionar` (solo Administrador) permite crear, renombrar, eliminar y cambiar permisos. Nombre 2–50 caracteres, único sin mayúsculas ni acentos (índice sobre `nombre_normalizado`); descripción hasta 200. Concurrencia optimista con `xmin` (`version` en el DTO; conflicto 409 `rol_modificado`). El rol Administrador no se elimina ni se renombra y siempre conserva todos los permisos; los demás roles de sistema no se eliminan; un rol con usuarios asignados no se elimina. No se puede desactivar ni cambiar el rol al último administrador activo, ni hacérselo a uno mismo. Toda alta, edición y baja se audita (entidad `rol`). Los permisos se releen de la base en cada solicitud, así que un cambio rige desde la próxima acción sin volver a ingresar.

## 3bis. Cuentas de cliente (Fase 8c, S23.6)

Toda cuenta de Firebase válida que **no** corresponde a un usuario activo del personal es una **cuenta de cliente** (`cuentas_cliente`, clave única `firebase_uid`). `GET /api/v1/sesion` la busca o crea, refresca email/verificación/nombre informados por Firebase y registra el último ingreso como máximo cada 15 minutos; responde `{ tipo: "personal", nombre, rol, permisos }` o `{ tipo: "cliente", email, nombre }`. Límite por IP 30/minuto (sección `Sesion`, 429 `demasiadas_consultas` con `Retry-After`).

Las cuentas de cliente **nunca** ven el panel: `RequirePersonal` envía a `/mi-cuenta` a quien no es personal y a `/ingresar` a quien no tiene sesión, sin mostrar menú ni datos mientras se verifica. El administrador las lista con `GET /api/v1/usuarios/cuentas-cliente` y las convierte en personal con `POST /api/v1/usuarios/desde-cuenta/{id}` (auditado). La fila de la cuenta se conserva: si el usuario se desactiva o elimina, esa persona vuelve a ser cliente. Se retiraron las solicitudes de acceso (`solicitudes_acceso`); la migración copió sus filas a cuentas de cliente.

**Perfil, foto y vínculo (S23.8).** En `/mi-cuenta` la persona completa su perfil (nombre y apellido obligatorios, 1–60; teléfono opcional con al menos 8 dígitos; localidad; provincia del catálogo de 23 provincias + CABA). Desde que lo guarda (`perfil_editado_en`), el nombre que informa Firebase ya no pisa el suyo. Puede subir una foto (JPEG, PNG o WebP reconocidos por contenido, hasta 5 MB) que se guarda en el mismo almacén de archivos que las fotos de órdenes y celulares; reemplazarla borra la anterior. Para ver sus reparaciones escribe **una sola vez** su código de seguimiento: pasa por el mismo control de intentos y el mismo error uniforme del portal (§7) y deja la cuenta vinculada con su ficha de cliente (`cliente_id`, único: una ficha, a lo sumo una cuenta). Con la cuenta vinculada ve lo mismo que el portal y responde el presupuesto sin el código, con la misma lógica e idempotencia (auditoría con `canal = cuenta`). Endpoints en `/api/v1/mi-cuenta` (política `sesion-valida`; sin cuenta de cliente para el uid, 404 `cuenta_inexistente`); escrituras limitadas por IP (sección `MiCuenta`, 30/minuto). Los cambios se auditan en la entidad `cuenta_cliente`. Contrato completo: `docs/planes/S23.8-perfil-del-cliente.md`.

**Cuentas web en Clientes y fichas anuladas (S23.8b).** Las cuentas web sin ficha (que no son personal, misma exclusión que la gestión de cuentas) se listan en Clientes (`GET /api/v1/clientes/cuentas-web`, búsqueda por email, nombre, apellido o teléfono) y el personal puede crear la ficha desde una cuenta (`cuentaWebId` al crear) o vincularla con una ficha existente sin código (`POST/DELETE /api/v1/clientes/{id}/cuenta-web`, `clientes.editar`); la regla de una ficha por cuenta es la misma de S23.8 (índice único). Ante un teléfono duplicado, quien tiene `clientes.anular` puede **anular la ficha anterior y crear la nueva** (`anularClienteId`): en una transacción con las fichas y las cuentas bloqueadas (`SELECT … FOR UPDATE`) la ficha nueva recibe los equipos, las órdenes, el código de seguimiento (misma huella, cifrado y fecha: el cliente sigue usando el mismo código) y la cuenta web de la anterior; si la anterior estaba vinculada con otra cuenta distinta de la que origina el alta, 409 `ficha_vinculada_a_otra_cuenta` y no se hace nada. Una ficha anulada no se borra: queda con `anulada_en`, `anulada_por_usuario_id` y `reemplazada_por_cliente_id`, en solo lectura (409 `ficha_anulada` al editarla, agregarle equipos u órdenes o tocar su código), fuera de listados, búsquedas, detección de duplicados y del portal; su ficha (`GET /clientes/{id}`) informa la anulación y la ficha que la reemplazó. Todo se audita en las dos fichas (con las cantidades movidas) y en la cuenta. Contrato: `docs/planes/S23.8b-cuentas-web-en-clientes.md`.

## 4. Arquitectura

**Hexagonal + Vertical Slice + Modular Monolith.** Sin microservicios. El dominio no depende de EF Core, PostgreSQL, Firebase ni ASP.NET.

Regla de dependencias: `Api → Application → Domain` e `Infrastructure → Application/Domain`. Application define puertos (interfaces); Infrastructure los implementa. Se verifica con **pruebas de arquitectura** (`PuntoIOS.ArchitectureTests`).

Módulos (límites claros; comunicación por contratos de aplicación o eventos de dominio, nunca tocando tablas ajenas): Identidad y Permisos · Clientes y Dispositivos · Reparaciones · Presupuestos · Portal Público · Catálogo de Celulares · Reservas y Ventas · Inventario y Compras · Finanzas · Notificaciones · Sincronización · Auditoría.

Cada caso de uso es un slice: `Features/<Modulo>/<CasoDeUso>/` con comando/consulta, validador, handler y DTOs. Sin lógica de negocio en controladores.

### Estructura del repositorio
```text
backend/
  src/
    PuntoIOS.Api/             (controllers/endpoints, middleware, auth, config)
    PuntoIOS.Application/     (Features/<Modulo>/<CasoDeUso>, puertos, Common)
    PuntoIOS.Domain/          (entidades, value objects, reglas, eventos)
    PuntoIOS.Infrastructure/  (EF Core, repos, Firebase, almacenamiento de archivos)
  tests/
    PuntoIOS.UnitTests/  PuntoIOS.IntegrationTests/  PuntoIOS.ArchitectureTests/
frontend/
  src/ app/(public)  app/(dashboard)  features/  components/  lib/  hooks/  types/
  e2e/  (Playwright)
docs/  (SDD.md, ROADMAP.md, ADR/)
docker-compose.yml  .env.example  README.md  AGENTS.md
```
Nombres de dominio y features en español; infraestructura técnica en inglés.

### Preparación multi-local
Toda entidad operativa lleva `LocalId` (en la etapa 1 hay un único local sembrado). Los filtros por local se aplican de forma centralizada (query filter de EF Core). No se implementa multi-tenant completo en la etapa 1.

## 5. Modelo de dominio (resumen)

**Cliente:** nombre*, apellido*, teléfono*, email, dirección, observaciones; `CodigoSeguimiento` (ver §7). Tiene N dispositivos.
**Dispositivo (del cliente):** marca, modelo, almacenamiento, color, IMEI/serie (texto, sensible), observaciones; historial de reparaciones. El IMEI pertenece al dispositivo, no al cliente.
**Orden de reparación:** cliente, dispositivo, problema informado, estado, técnico responsable, tipo(s) de reparación (diagnóstico, pantalla, batería, conector de carga, cámara, audio, software, microsoldadura, Face ID, cambio de IC, placa, recuperación de datos, otros con descripción), pruebas, diagnóstico, mediciones, componentes afectados, trabajo realizado, piezas usadas, fotos, notas internas (privadas), checklist de ingreso (todo opcional), garantía, fechas. Los campos técnicos son opcionales.
**Checklist de ingreso (opcional):** pantalla rota/rayada, tapa dañada, marco golpeado, cámaras, Face ID, batería, botones, conectores, humedad/líquido, no enciende, accesorios recibidos, otros, fotos.
**Presupuesto:** versionado. Cada cambio crea versión nueva y exige nueva aprobación. Registra respuesta (aprobado/rechazado) con **timestamp del servidor**; quién respondió no es obligatorio.
**Garantía:** opciones Sin garantía, 15, 30, 45, 60 días. Se copian (duración y fechas) a la reparación; cambios de configuración no alteran las históricas.
**Celular en venta (ficha individual):** marca, modelo, almacenamiento, color, estado físico, salud de batería, IMEI (acceso restringido), fotos, defectos, accesorios, costo de compra, gastos de reacondicionamiento, costo total, precio, estado: Borrador · Disponible · Reservado · Vendido · Oculto · Archivado. Al venderse sale del catálogo público y conserva su historial.
**Reserva:** cliente, celular, seña, método de pago, fecha/hora, vencimiento (duración configurable), saldo, estado. Sin venta en cuotas.
**Producto de inventario:** SKU, producto, variante (p. ej. modelo de iPhone + color), stock actual/mínimo, costo, precio. Categorías: fundas, protectores, cargadores, cables, repuestos, otros. Todo cambio de stock genera un `MovimientoStock` (compra, venta, devolución, consumo en reparación, ajuste con motivo).
**Compra/Proveedor, Pago, Gasto, Retiro personal, Notificación, Auditoría.**

**Pedido web (S23.4):** la orden guarda `SolicitudWeb` (jsonb: nombre, apellido, teléfono, marca, modelo y fecha informados por quien completó el formulario), aunque el cliente ya exista y no se modifique. Es dato interno: nunca viaja en los DTO públicos del portal.

**Plazo de retiro vencido (S23.5):** la orden guarda `PlazoVencidoNotificadoEn` para que el aviso interno se genere una sola vez; se borra junto con `PlazoRetiroDesde` al entregar o cancelar.

**Accesorios (S23.9, adelanta S27/S28):** `Producto` (por local: tipo del catálogo fijo `TiposDeAccesorio`, nombre, marca, descripción, modelos compatibles como etiquetas libres —vacía = universal—, hasta 6 fotos; estados borrador → publicado ↔ oculto, cualquiera → archivado, terminal; publicar exige una foto y una variante activa) con `VarianteDeProducto` (nombre único en el producto, SKU único por local —si falta se genera `ACC-` + 6 dígitos de la secuencia `variantes_producto_sku_seq`—, precio, costo solo con `accesorios.ver_costos`, stock mínimo, activa). El stock (`StockActual`, nunca negativo, con check en la base) cambia **solo** con `MovimientoDeStock` (ingreso, ajustes con motivo, devolución; `venta` la registra el sistema al entregar un pedido de S23.10), en una transacción con la fila de la variante bloqueada `FOR UPDATE` (409 `stock_insuficiente`). Al cruzar hacia abajo el mínimo se avisa una vez (`AvisoStockBajoEn`, se rearma cuando el stock vuelve a superar el mínimo) a quienes tienen `accesorios.gestionar`. Panel en `/api/v1/accesorios` (auditado en la entidad `producto`); tienda pública anónima en `/api/v1/publico/accesorios` (mismos límites que el catálogo, DTO propio sin SKU, costos, stock exacto ni mínimos: `disponible` / `ultimas_unidades` (1 a 3) / `sin_stock`; 404 uniforme `producto_no_disponible`). Contrato: `docs/planes/S23.9-accesorios.md`.

**Carrito y pedidos de la tienda (S23.10):** sin pago online (pago y entrega por WhatsApp). `VarianteDeProducto` suma `StockReservado` (check en la base `stock_reservado >= 0 AND stock_reservado <= stock_actual`) y `Disponible = StockActual − StockReservado`; un movimiento que resta no puede dejar el stock por debajo de lo reservado (409 `stock_reservado`); el stock bajo sigue sobre `StockActual`. La tienda pública calcula la disponibilidad sobre `Disponible` y `VariantePublicaDto` suma `cantidadMaxima` (`min(Disponible, 10)`). `ItemDeCarrito` (tabla `items_carrito`, de la cuenta de cliente: único por cuenta y variante, cantidad 1–10, hasta 20) guarda el carrito con sesión; sin sesión vive en el navegador y `POST /api/v1/publico/accesorios/carrito` solo devuelve precios y problemas (`no_disponible`, `sin_stock`, `cantidad_reducida`). `PedidoDeTienda` (tabla `pedidos_tienda`, por local con filtro global; número `PED-` + 6 dígitos de la secuencia `pedidos_numero_seq`, único por local; copia del perfil y de los ítems —JSON `items`— con precios congelados; entrega `retiro`/`envio`; estados pendiente → preparado → entregado, pendiente → entregado, pendiente/preparado → cancelado). Crear (`POST /api/v1/mi-cuenta/pedidos`, solo cuentas de cliente, 10 por minuto por IP, sección `Pedidos`) corre en una transacción con la cuenta y las variantes bloqueadas `FOR UPDATE` (variantes siempre ordenadas por id): 409 `perfil_incompleto` / `carrito_vacio` / `demasiados_pedidos` (3 activos) / `sin_stock_suficiente` / `precios_cambiaron`; reserva, vacía el carrito, audita (entidad `pedido`) y avisa `pedido_tienda` a quienes tienen `pedidos.gestionar`. Entregar libera la reserva y después registra una `venta` por ítem (motivo `Pedido PED-000012`); cancelar (cliente solo pendiente; local con motivo) y vencer (vigilante cada 5 minutos, `Pedidos:HorasDeReserva` = 48, `canceladoPor = "vencimiento"`) liberan la reserva. Panel `/api/v1/pedidos` con `pedidos.ver` y `pedidos.gestionar` (los roles con `accesorios.gestionar`). Contrato: `docs/planes/S23.10-carrito-y-pedidos.md`.

**Repuestos, proveedores y compras (S29b):** permisos nuevos `repuestos.ver`, `repuestos.ver_costos`, `repuestos.gestionar`, `compras.ver`, `compras.gestionar` y `control.ver` (grupos "Repuestos", "Compras y proveedores" y "Control del taller"); los tienen los roles de administración, el Técnico solo `repuestos.ver`, y la migración `ComprasProveedoresYPermisosDeRepuestos` se los da una sola vez (SQL de la migración, no en el arranque; `ON CONFLICT DO NOTHING`) al rol cuyo nombre normalizado es `gestion`. **Autorización por tipo:** el listado `GET /api/v1/accesorios` nunca trae repuestos (aunque se pida `tipo=repuesto`); la sección `GET /api/v1/repuestos` (listado, ficha y movimientos, `repuestos.ver`) trae solo repuestos y responde 404 `producto_inexistente` para otro tipo. Los endpoints por id de `/api/v1/accesorios` admiten los permisos de las dos secciones (políticas combinadas) y el caso de uso exige el del tipo: sobre un repuesto ver pide `repuestos.ver` y todo cambio (datos, estado, variantes, fotos, stock) `repuestos.gestionar`; sobre otro tipo, `accesorios.*`; si falta, 403 `sin_permiso_repuestos` / `sin_permiso_accesorios`. Los costos de un repuesto (variantes y movimientos) piden `repuestos.ver_costos`. Un producto no pasa entre repuesto y otro tipo (409 `cambio_de_tipo_no_permitido`). El aviso de stock bajo de un repuesto va a `repuestos.gestionar` con enlace `/repuestos/{id}`. **Proveedores:** `Proveedor` suma teléfono (30), nota (500) y `Activo` (baja lógica; la columna nace en true). `GET /api/v1/proveedores` (búsqueda del presupuesto, solo activos) sigue con `presupuestos.gestionar`; `POST` (alta, con teléfono y nota) acepta `presupuestos.gestionar` o `compras.gestionar`; `GET /listado` (paginado, `incluirInactivos`) y `GET /{id}` piden `compras.ver`; `PUT /{id}`, `POST /{id}/baja` y `POST /{id}/alta` piden `compras.gestionar` (409 `proveedor_existente`, `proveedor_ya_inactivo`, `proveedor_ya_activo`). Auditados en la entidad `proveedor`. **Compras:** `CompraAProveedor` (tabla `compras`, por local con filtro global; número `C-` + 6 dígitos de la secuencia `compras_numero_seq`, único por local; proveedor activo —409 `proveedor_inactivo`—, fecha del comprobante no futura, comprobante hasta 60, nota hasta 500, ítems JSON `items` de 1 a 100 sin variantes repetidas con cantidad 1–9999, costo unitario 0–99.999.999,99 y copia de los nombres; total `numeric(16,2)`; estados `registrada` → `anulada` con motivo 3–300, fecha y usuario). Registrar (`POST /api/v1/compras`, `compras.gestionar`, accesorios y repuestos por igual) corre en una transacción con las variantes `FOR UPDATE` ordenadas por id: por ítem un movimiento `compra` (motivo `Compra C-000123`, con el costo unitario) y el costo de la variante pasa al promedio ponderado (`costoAntes` null o `stockAntes` ≤ 0 → costo de la compra; si no `(stockAntes × costoAntes + cantidad × costoUnitario) / (stockAntes + cantidad)` redondeado a 2 decimales, el medio centavo lejos del cero); el aviso de stock bajo se rearma al superar el mínimo. Anular (`POST /{id}/anular`) bloquea la compra y sus variantes y registra un `anulacion_compra` por ítem; si alguna variante no tiene `StockActual − StockReservado` suficiente no anula nada (409 `stock_insuficiente` con `items`); no recalcula el costo (el promedio no se des-promedia). `GET /api/v1/compras` (paginado, filtros `proveedorId`, `desde`/`hasta` sobre el día de la compra y `estado`) y `GET /{id}` piden `compras.ver`, que ve los costos de las compras. Sin `Idempotency-Key` (el proyecto todavía no lo usa en ninguna mutación). Auditadas en la entidad `compra` (y cada variante con su `stock_movido` en el producto). Contrato: `docs/planes/F10-repuestos-compras-mostrador.md`.

**Control del taller (S30c):** `GET /api/v1/control/tablero`, `/control/consumos` y `/control/movimientos` (policy `control.ver`, solo lectura, sin migración). El tablero devuelve conteos de órdenes por estado, atrasadas (`FechaEstimadaEntrega < hoy` en hora Argentina UTC-3, solo estados activos distintos de `listo_para_retirar` y `devolucion_sin_reparar`) y promedios de reparación 30/90 días (recibido → `listo_para_retirar`) calculados desde la auditoría (`auditoria`, `estado_cambiado`, campo `estado`), con fallback a `CreadoEn` cuando no hay transición a `recibido`. Consumos: movimientos `consumo_reparacion` enlazados a la orden por motivo exacto `"Orden {n}"` (muestra costo/costo total; endpoint de gestión). Movimientos: siempre incluye repuestos y solo incluye accesorios si el caller tiene claim `accesorios.ver`; filtros por tipo/fechas y paginado. Frontend `/control` (tabs Tablero/Consumos/Movimientos), módulo visible en panel con `control.ver`. Contrato: `docs/planes/F10-repuestos-compras-mostrador.md`.

## 6. Estados de reparación y transiciones

Flujo simplificado definido por el dueño (2026-11-29). Reemplaza los 15 estados originales; implementación en la Fase 8b del roadmap.

Estados: A la espera de recibir, Recibido, Diagnosticando, Esperando aprobación, Aprobado, Listo para retirar, Devolución sin reparar, Entregado, Cancelado.

| Desde | Hacia | Quién / cómo |
|---|---|---|
| (pedido web del cliente) | A la espera de recibir | Formulario público "Solicitá tu reparación" |
| (orden cargada en el local) | Recibido | Recepción al crear la orden |
| A la espera de recibir | Recibido | Recepción: "Dispositivo recibido" |
| A la espera de recibir, Recibido | Cancelado | Administrador (p. ej., pedido web que nunca llegó) |
| Recibido | Diagnosticando | Técnico: "Empezar a diagnosticar" |
| Diagnosticando | Esperando aprobación | Técnico: "Presupuestar reparación" → "Guardar y enviar" ("Guardar borrador" no cambia el estado) |
| Diagnosticando | Devolución sin reparar | Técnico: "No realizarlo" con informe obligatorio; el portal muestra disculpa + informe |
| Esperando aprobación | Aprobado | Cliente desde el portal: "Aceptar reparación" |
| Esperando aprobación | Devolución sin reparar | Cliente desde el portal: "Rechazar" |
| Esperando aprobación | Esperando aprobación | Técnico envía una nueva versión (p. ej., repuesto más barato tras consulta por WhatsApp) |
| Aprobado | Listo para retirar | Técnico: "Reparación terminada" (confirma que terminó y volvió a testear) |
| Listo para retirar, Devolución sin reparar | Entregado | Recepción: "Dispositivo entregado" (con cobro y garantía si fue reparado) |
| Entregado, Cancelado | (terminales) | |

Portal del cliente:
- En Esperando aprobación: "Aceptar reparación", "Rechazar" y "Gestionar una reparación más barata" (abre WhatsApp del local con: "Hola, buenas. Soy el cliente {nombre y apellido} que dejó el dispositivo {modelo}. Necesito saber si se puede gestionar un repuesto más barato para mi dispositivo. Quedo a la espera."; no cambia el estado).
- Plazo de retiro de 30 días desde que la orden pasa a Listo para retirar o Devolución sin reparar, con la fecha límite visible.
  - Devolución sin reparar: cartel de advertencia destacado: pasados los 30 días el local se reserva el derecho de admisión del equipo.
  - Listo para retirar: aviso de que, si no se retira en 30 días, las piezas empleadas se retirarán para cubrir los gastos, y que el precio final tendrá un recargo por el espacio ocupado y la devaluación de la moneda (texto informativo; el monto se define al cobrar).
- Al vencer el plazo (30 días exactos en el límite), la orden se marca "Plazo vencido" en el panel y se genera una notificación interna. `VigilanteDePlazosDeRetiro` corre al arrancar y cada `PlazosDeRetiro:IntervaloMinutos` (60 por defecto; `Habilitado=false` lo desactiva en integración). El caso de uso `NotificarPlazosVencidos` reclama las ordenes pendientes con un `UPDATE ... WHERE plazo_vencido_notificado_en IS NULL` (seguro ante dos instancias o corridas superpuestas) y avisa a quienes tienen `reparaciones.recepcion` o `reparaciones.cancelar`. Al entregar se borran `PlazoRetiroDesde` y la marca de aviso.

Migración de órdenes existentes: Recibido → Recibido · En pruebas, En diagnóstico, Esperando presupuesto → Diagnosticando · Presupuesto enviado, Esperando aprobación → Esperando aprobación · Aprobado, En reparación, Esperando repuesto, Reparación completada → Aprobado · Listo para retirar → Listo para retirar · Presupuesto rechazado, Irreparable → Devolución sin reparar · Entregado → Entregado · Cancelado → Cancelado.

Cada transición exige permiso, se audita (quién, cuándo, desde/hacia) y puede disparar notificaciones. Las órdenes cerradas no se borran físicamente.

## 7. Portal público de seguimiento

- Cada cliente recibe un **código de seguimiento** aleatorio, no secuencial, de alta entropía (CSPRNG, mínimo 128 bits o equivalente legible con checksum), **no derivado** de teléfono, DNI ni ID interno. Se guarda hasheado o con índice único; es regenerable.
- Sin cuenta de cliente. Con el código se consulta: dispositivos, reparaciones anteriores, estado actual, fechas, presupuestos pendientes/aprobados/rechazados, "listo para retirar". El cliente puede aprobar o rechazar presupuestos vigentes.
- **Nunca** se expone: notas privadas, costos internos, márgenes, IMEI completo (solo últimos dígitos), datos de otros clientes, finanzas.
- DTOs públicos separados de los privados. Rate limiting estricto por IP y por código, respuestas uniformes ante código inválido, bloqueo progresivo, sin enumeración, registro de intentos sin guardar el código completo.
- Aprobar/rechazar es una mutación crítica: idempotente, con timestamp de servidor y protección contra repetición.

## 7bis. Pedido público de reparación (S23.4)

- `POST /api/v1/publico/solicitudes-reparacion` es anónimo y valida en backend: nombre y apellido 1–60, teléfono con 8–15 dígitos, modelo 2–60, problema 10–1000; marca opcional (por defecto "Apple").
- Anti-spam invisible: `sitioWeb` es campo trampa y `abiertoHaceMs < 3000` (o ausente) se descarta igual que un éxito —202 con número reservado— sin crear cliente, equipo ni orden; la bitácora registra solo IP y motivo.
- Límites por IP: 3 cada 10 minutos y 10 por día (`PedidosWeb:...`); el 429 es `demasiados_pedidos` con `Retry-After`. Límite por teléfono: 409 `pedido_pendiente` al existir 2 órdenes en "A la espera de recibir".
- El cliente con ese teléfono se reutiliza sin modificar sus datos; si no existe se crea sin `CreadoPorUsuarioId`. Se crea un dispositivo sin IMEI y la orden en "A la espera de recibir", con auditoría `canal = web` y aviso a Recepción/Administración.
- La única respuesta es `{ numeroOrden }`. El código de seguimiento se entrega en el local; el DTO público del portal no expone `solicitudWeb`.

## 8. Reservas, ventas y concurrencia

- Reservar/vender una unidad es transaccional y bloquea contra concurrencia (`xmin` / token de concurrencia optimista de Npgsql, o `SELECT ... FOR UPDATE`; restricción única parcial: una unidad solo puede tener una reserva activa). Dos clientes no pueden reservar o comprar la misma unidad.
- Reserva vencida → la unidad vuelve a Disponible mediante un proceso programado (con notificación previa "próxima a vencer" y "vencida").
- Al convertir reserva en venta, la seña **se aplica como pago de esa venta**, no se registra otra vez como ingreso.
- En offline, reservar o vender queda **Pendiente de confirmación** hasta que el backend confirme disponibilidad.

### 8bis. Reservas con seña y venta de celulares (Fase 9, S24–S26)

- Contrato: `docs/planes/F9-reservas-y-venta-de-celulares.md`. Solo el personal reserva y vende (`celulares.vender`: Admin, Admin2, Gestión, Recepción/Ventas). Ajustes por local (`locales.porcentaje_sena_reserva` 0–100, por defecto 20; `locales.horas_de_reserva` 1–720, por defecto 72), editables con `celulares.vender` + `celulares.ver_costos`.
- `reservas_celular`: precio copiado al reservar, seña > 0 y ≤ precio, vencimiento futuro y ≤ creada + 30 días. Estados `activa` → `convertida` / `vencida` / `cancelada`; `destino_sena` `pendiente` → `por_decidir` → `devuelta` | `retenida` (una sola vez), o `aplicada` al vender. Índice único filtrado `IX_reservas_celular_celular_id_activa` (una activa por celular).
- `ventas_celular`: una por celular; `saldo = precio_final − sena_aplicada` (la seña no se vuelve a contar como ingreso); garantía con su vencimiento, costo total (compra + gastos; null sin costo de compra) y ganancia copiados al vender. Costo y ganancia solo con `celulares.ver_costos`.
- Concurrencia: toda mutación corre en una transacción con `SELECT … FOR UPDATE` sobre el celular y después sobre la reserva (orden fijo). El vigilante `VigilanteDeReservasVencidas` (sección `ReservasDeCelulares`, cada 5 min) vence cada reserva en su propia transacción y la vuelve a mirar ya bloqueada; avisa `reserva_vencida` a quienes tienen `celulares.vender`. El cambio de estado manual hacia o desde reservado/vendido responde 409 `usar_reserva` / `usar_venta`.
- Auditoría en `celular`: `reservado`, `reserva_extendida`, `reserva_cancelada`, `reserva_vencida`, `sena_devuelta`, `sena_retenida`, `vendido` (con montos, sin costos); los ajustes, en `local` (`editado`).

## 9. Finanzas

- `decimal` en C#, `NUMERIC(18,2)` (o la escala definida por ADR) en PostgreSQL. Nunca `float`/`double`.
- Métodos de pago: Efectivo, Transferencia bancaria, Tarjeta de débito, Tarjeta de crédito.
- Movimientos: ingresos, egresos, pagos, compras, gastos, señas, devoluciones, retiros personales. Categoría de gasto exacta: **Retiro por gasto personal**, separada de gastos operativos.
- **Ganancia bruta:** ventas menos costos directos atribuibles. **Ganancia neta:** ganancia bruta menos gastos operativos (los retiros personales **no** son gasto operativo). **Flujo de caja:** entradas reales menos salidas reales, con retiros identificados.
- Una seña, pago o venta se cuenta **una sola vez**: reglas de reconocimiento documentadas por ADR (la seña es cobro de caja al recibirse; el ingreso/venta se reconoce al concretarse la venta).
- **Snapshots** de costo, precio y garantía en cada operación; cambios futuros no alteran reportes históricos.
- No se borran físicamente movimientos financieros; se anulan con contraasiento trazable.

## 10. Notificaciones internas

Presupuesto pendiente/aprobado/rechazado · reparación recibida/en diagnóstico/en reparación/esperando repuesto/lista/entregada · **pedido web** (`pedido_web`) y **plazo de retiro vencido** (`plazo_vencido`) · reserva por vencer/vencida · stock bajo · pago registrado · error o conflicto de sincronización. Se pueden marcar leídas y enlazan al registro. WhatsApp y email quedan fuera de la primera versión.

## 11. PWA y offline

- PWA instalable: manifest, iconos, Service Worker (cache del shell), actualizaciones controladas, indicador de conexión y de sincronización.
- IndexedDB: datos locales, borradores de formularios, **cola de operaciones pendientes**.
- Estados visuales por registro: Pendiente · Sincronizando · Sincronizado · Error.
- **Decisiones de diseño tomadas desde el inicio** (aunque la sincronización se implemente en la fase 12): IDs generados en el cliente (UUID, preferentemente v7), cada mutación crítica lleva `Idempotency-Key`, el backend responde de forma idempotente, el cliente nunca muestra dinero/stock/reserva como confirmado hasta recibir confirmación del backend.
- Conflictos de dinero, stock, reservas y estados **no** se resuelven con "última escritura gana": se rechazan y se presentan al usuario para resolución explícita; se genera notificación.
- Datos que se pueden crear offline sin riesgo: clientes, dispositivos, recepciones, notas, borradores. Lo que requiere confirmación global (reservas, ventas, pagos) queda pendiente.

## 12. API

- REST bajo `/api/v1`. DTOs específicos; nunca se devuelven entidades de EF.
- Endpoints públicos propios: `POST /publico/solicitudes-reparacion` (pedido web, 202 con solo `{ numeroOrden }`) y filtros del panel como `GET /reparaciones?plazoVencido=true`. Los DTO del panel incluyen plazo y pedido web; los del portal son separados y no incluyen datos internos.
- Toda colección: `page`, `pageSize` (máximo definido, p. ej. 100), `sortBy`, `sortDirection` (lista blanca) y filtros específicos. Respuesta: `{ items, page, pageSize, totalCount, totalPages }`.
- Validación en backend. Errores con **ProblemDetails** (RFC 9457) consistentes.
- Mutaciones críticas aceptan `Idempotency-Key`.
- OpenAPI/Swagger en desarrollo. Health check: `GET /health` (liveness) y `/health/ready` (incluye PostgreSQL).
- Configuración por variables de entorno para localhost y servidor futuro.

## 13. Seguridad y auditoría

- Firebase ID Token: el backend verifica firma, emisor, audiencia, expiración y claims; mapea `uid` de Firebase a un usuario local con roles en PostgreSQL. Nunca se confía en IDs de usuario del cliente.
- Sin contraseñas almacenadas; sin secretos en el código ni en el frontend; sin tokens ni datos sensibles en logs.
- IMEI y datos identificatorios protegidos (permiso específico; enmascarados por defecto en listados).
- Rate limiting en endpoints públicos; HTTPS en servidor; validación de archivos subidos (tipo, tamaño, contenido) y almacenamiento fuera del webroot.
- Auditoría de cambios críticos (estados, precios, pagos, stock, permisos, aprobaciones).
- Sin borrado físico de órdenes cerradas ni movimientos financieros.
- Pruebas de autorización por rol en cada endpoint.

## 14. Pruebas

Las pruebas acompañan cada slice. El objetivo es **cubrir con rigor las reglas de negocio y los flujos críticos**, no perseguir 100 % de líneas (ver ADR-0001).

- **Unitarias (xUnit):** reglas de dominio, transiciones, cálculos financieros, validaciones, casos límite.
- **Integración:** PostgreSQL real (Testcontainers), migraciones, transacciones, endpoints, autenticación y autorización, **concurrencia** de reservas y stock.
- **End-to-end (Playwright):** login, cliente + reparación, presupuesto aprobado desde el portal, entrega con garantía, venta de celular con reserva, accesorios, finanzas, navegación móvil.
- **Offline/sync:** cola, reintentos, idempotencia, conflictos, pérdida de conexión durante un registro.
- **Arquitectura:** el dominio no referencia EF/Firebase/ASP.NET.
- Al cerrar un slice se reportan comandos y resultados **reales**.

## 15. Diseño visual

Moderno, profesional, claro y responsive (PC, tablet, celular). Estética morado + negro/grafito con buen contraste y legibilidad. Estados de carga, vacío, error y éxito en toda pantalla. Indicadores visibles de conexión y sincronización. Panel privado orientado a eficiencia operativa; portal público simple.

## 16. Observabilidad

Logs estructurados, correlation ID, duración de solicitudes, eventos de auditoría. Sin tokens ni datos sensibles.

## 17. Definition of Done por slice

Requisitos y criterios de aceptación cumplidos · backend + frontend · validaciones y manejo de errores · migraciones revisadas · pruebas pertinentes ejecutadas y aprobadas · documentación y roadmap actualizados · compila · sin errores críticos conocidos · verificación manual · commit pequeño.

## 18. Decisiones pendientes

Transiciones de estado definitivas (§6) · permisos finos por rol · reglas de reconocimiento financiero y de anulaciones/devoluciones · duración por defecto de reservas · política de seña no reembolsable o reembolsable · backups y retención · hosting (se sugiere VPS + Docker Compose + HTTPS) · almacenamiento de fotos · proyecto de Firebase y método de login (email/contraseña, Google) · integración WhatsApp (posterior) · estrategia de comercialización multi-local.
