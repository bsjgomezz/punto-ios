# Encargo para OpenCode — Fase 8c: cuentas de cliente, roles y tienda

Autor del plan: Claude (cerebro). Ejecuta: OpenCode (obrero). Aprobado por el dueño el 2026-11-29.

## 0. Reglas de trabajo (OBLIGATORIAS, leer antes de empezar)

1. **Progreso continuo, por si se te terminan los créditos.** Mantené SIEMPRE actualizado
   `docs/planes/PROGRESO-OPENCODE.md`. Actualizalo **después de cada paso terminado** (no al final),
   con este formato:
   ```
   # Progreso OpenCode — Fase 8c
   Última actualización: <fecha y hora>
   Etapa actual: <A|B>
   ## Hecho
   - [x] paso … (archivos tocados)
   ## Falta
   - [ ] paso …
   ## Estado de pruebas
   backend: <resultado del último dotnet test o "sin correr">; frontend: <vitest/lint/tsc>
   ## Problemas / decisiones que tomé / preguntas para Claude
   ```
   Si ves un aviso de límite de uso o créditos bajos, **lo primero** es actualizar ese archivo con lo
   hecho, lo que falta y en qué archivo/línea quedaste. Claude lo lee para continuar.
2. Leé `docs/SDD.md` y `graphify-out/GRAPH_REPORT.md` para ubicarte; abrí código solo donde haga falta.
3. Respetá la arquitectura: slices `Features/<Modulo>/<CasoDeUso>/`, sin lógica en controladores,
   permisos siempre verificados en backend, DTOs propios, auditoría de cambios críticos.
4. **No** hagas commit ni push. **No** toques `.env`, `.env.local`, `antes-flujo.dump` ni el PNG sin seguimiento.
5. Migraciones: generalas con `dotnet ef migrations add <Nombre>` desde `backend` (proyecto Infrastructure,
   startup Api, como las anteriores). No hace falta la base para generarlas. No las apliques a mano:
   el backend las aplica al arrancar en Development. Si `dotnet ef` falla, escribilo en el progreso.
6. Si el backend del dueño está corriendo y bloquea el build (MSB3027 / acceso denegado), compilá y probá
   en Release (`dotnet build -c Release`, `dotnet test -c Release`) como la vez anterior y anotalo.
7. Al terminar cada etapa: backend `dotnet test` completo, frontend `npx vitest run`, `npm run lint`,
   `npx tsc --noEmit`. Nunca digas que pasan sin correrlas. Actualizá `docs/ROADMAP.md` (marcá la etapa
   con el resultado real de las pruebas), `docs/SDD.md` (§3 Roles y permisos y la sección nueva
   "Cuentas de cliente") y corré `graphify update .`.
8. Al terminar la etapa B escribí `docs/planes/F8c-AB-reporte.md` (qué hiciste, desvíos del plan,
   pruebas, preguntas abiertas) y **frená**: las etapas siguientes las planifica Claude después de revisar.
9. Textos de la interfaz en castellano rioplatense, claros, sin tecnicismos (ej.: "Pasar a personal",
   no "promover usuario").

## Orden general acordado con el dueño

A (este encargo) → B (este encargo) → S23.4 y S23.5 → C → D → E.
Decisiones ya tomadas: el carrito genera un **pedido sin pago online** (se coordina pago y retiro/envío
por WhatsApp; Mercado Pago queda para después); entrega por **retiro en el local o envío con costo a
coordinar**. C, D y E se detallan en encargos posteriores; no las empieces.

---

## Etapa A — S23.6 Separar clientes y personal

**Problema:** cualquier cuenta de Firebase que se registra ve el panel (el frontend solo pide sesión
iniciada; el backend le responde 403 pero el menú interno se ve). Hoy esas cuentas generan una
"solicitud de acceso" (`solicitudes_acceso`, tope 200).

**Objetivo:** toda cuenta que no sea del personal es una **cuenta de cliente**, nunca ve el panel y va a
`/mi-cuenta`. El personal sigue entrando al panel. Para sumar un empleado, el admin pasa una cuenta de
cliente a personal.

### Backend

1. **Dominio** `PuntoIOS.Domain.Cuentas.CuentaCliente`: `Id` (UUID v7), `FirebaseUid` (único, máx. 128),
   `Email` (normalizado como `Usuario.NormalizarEmail`, máx. 254, puede faltar si Firebase no lo da),
   `EmailVerificado`, `Nombre` (el de Firebase, máx. 100, opcional), `CreadaEn`, `UltimoIngresoEn`.
   Métodos `Crear(...)`, `Refrescar(email, verificado, nombre, ahora)` y `RegistrarIngreso(ahora)`.
   (Foto, teléfono, localidad, provincia y vínculo con `Cliente` llegan en la etapa C: no los agregues ahora.)
2. **Persistencia**: tabla `cuentas_cliente` con índice único en `firebase_uid` e índice en `email`.
3. **Migración `CuentasDeCliente`**: crea la tabla, **copia** las filas de `solicitudes_acceso` a
   `cuentas_cliente` (uid, email, verificado, nombre, fechas; UUID nuevo con `gen_random_uuid()` sirve)
   y **elimina** `solicitudes_acceso`. Down: recrea la tabla vacía.
4. **Quitar las solicitudes de acceso**: entidad `SolicitudAcceso`, su repositorio, los handlers
   `ListarSolicitudesAcceso` y `DescartarSolicitudAcceso`, los endpoints `GET/DELETE /usuarios/solicitudes`
   y el efecto secundario en `IdentificarUsuarioHandler` (ese handler sigue igual en todo lo demás:
   uid → usuario, vínculo por email verificado, desactivado, último ingreso).
5. **`GET /api/v1/sesion`** (cualquier token de Firebase válido; 401 sin token). Caso de uso
   `ObtenerSesion`:
   - usuario del personal activo → `{ tipo: "personal", nombre, rol, permisos }`;
   - cualquier otro caso (no registrado o personal desactivado) → busca o crea la `CuentaCliente` por uid,
     la refresca si cambiaron email/verificado/nombre, actualiza el último ingreso como mucho cada 15 min
     → `{ tipo: "cliente", email, nombre }`.
   - Creación segura ante dos pedidos simultáneos: si el insert choca con el índice único, se vuelve a
     leer y se devuelve la existente (probarlo).
   - Límite por IP con el rate limiter de ASP.NET Core (sección de configuración `Sesion`, 30 por minuto,
     429 `demasiadas_consultas` con `Retry-After`), igual que `CatalogoPublico`.
6. **Pasar una cuenta a personal** (permiso `usuarios.gestionar`):
   - `GET /api/v1/usuarios/cuentas-cliente?buscar=&pagina=&tamano=` → cuentas que **no** son personal
     (ni por uid ni por email ya registrado), con email, nombre, verificado, creada y último ingreso.
     Búsqueda por email o nombre, paginado (tamaño por defecto 20, máximo 50).
   - `POST /api/v1/usuarios/desde-cuenta/{cuentaId}` con `{ rolId, nombre? }` → crea el `Usuario` ya
     vinculado al `FirebaseUid` de esa cuenta (y su email). 404 `cuenta_inexistente`; 409
     `ya_es_personal` si el uid o el email ya pertenecen a un usuario; 422 si el rol no existe.
     Auditado (quién, cuándo, cuenta, rol). La cuenta de cliente **se conserva**: si el día de mañana se
     elimina o desactiva al usuario, esa persona vuelve a ser cliente sola.
   - El alta de personal por email que ya existe (`POST /usuarios`) se mantiene.
7. **Garantía de seguridad** (pruebas de integración): con el token de una cuenta de cliente, al menos un
   endpoint de cada controlador del personal (clientes, dispositivos, reparaciones, presupuestos,
   celulares, usuarios, roles, notificaciones) responde 403.

### Frontend

1. Hook `useSesion()` que consulta `/api/v1/sesion` (con el token) y expone
   `{ estado: "cargando" | "sin-sesion" | "personal" | "cliente", ... }`. Reutilizá lo que haya en
   `use-me.ts`/`server-identity` si conviene, sin duplicar.
2. **`RequirePersonal`** envolviendo TODAS las pantallas internas: `/panel`, `/clientes/**`,
   `/reparaciones/**`, `/celulares/**` (las del panel, no `/equipos/[id]` que es pública),
   `/notificaciones`, `/usuarios`, `/roles` (etapa B) y `/estado`.
   - sin sesión → `/ingresar?volver=<ruta>`; cliente → `router.replace("/mi-cuenta")`;
   - mientras carga, un indicador neutro: **nunca** mostrar el menú ni datos del panel a un cliente,
     ni siquiera un instante.
3. **Ingreso**: después de iniciar sesión o registrarse (email o Google), redirigir según el tipo:
   personal → `volver` si es una ruta interna del panel, o `/panel`; cliente → `/mi-cuenta`.
   Solo rutas relativas que empiecen con `/` y no con `//` (evitar redirecciones abiertas).
4. **`/mi-cuenta`** (requiere sesión; si es personal, mostrar además un enlace "Ir al panel"):
   - cartel destacado: **"Cuenta de cliente"** — "Con tu cuenta vas a poder seguir tus reparaciones y
     ver tus compras.";
   - email y nombre;
   - accesos: "Ver celulares en venta" (`/`), "Seguir una reparación" (`/seguimiento`);
   - "Cerrar sesión".
   Mismo lenguaje visual del catálogo público (no el del panel).
5. **Encabezado del catálogo público y de `/equipos/[id]`**: "Ingresar" sin sesión; "Mi cuenta" para
   clientes; "Panel" para el personal.
6. **Usuarios**: reemplazar la sección de solicitudes por **"Cuentas de clientes"**: buscador, lista con
   email, nombre y si verificó el email, y el botón **"Pasar a personal"** que abre un diálogo accesible
   (foco atrapado, Escape) para elegir el rol y opcionalmente el nombre, con el aviso: "Esta persona va
   a poder entrar al panel con los permisos del rol que elijas." Si el email no está verificado,
   mostrar una advertencia ("Todavía no verificó su email: asegurate de que sea la persona correcta").

### Pruebas mínimas
- Backend: `ObtenerSesion` (personal, cliente nuevo, cliente existente, personal desactivado → cliente,
  refresco de datos, ingreso cada 15 min, carrera de creación), endpoints de sesión (401, 429),
  listar cuentas (excluye personal, búsqueda, paginado, 403 sin permiso), pasar a personal (ok, 404, 409,
  422, auditoría), 403 de clientes en endpoints del personal, migración (copia de solicitudes).
- Frontend: `RequirePersonal` (cliente redirigido sin ver el panel, sin sesión → ingresar, personal ve),
  redirección después del ingreso (incluye `volver` malicioso `//sitio.com`), `/mi-cuenta`, encabezado
  público según sesión, sección "Cuentas de clientes" y diálogo.

---

## Etapa B — S23.7 Gestión de roles y permisos

**Objetivo:** el administrador crea, renombra y elimina roles, y elige con casillas qué permisos tiene
cada uno. El catálogo de permisos sigue definido en código (`Permisos.Catalogo`); lo que se edita es qué
rol tiene cuáles.

### Backend

1. **Permiso nuevo `roles.gestionar`** — "Crear, renombrar y eliminar roles y cambiar sus permisos".
   Sembrado y concedido **solo al Administrador** (migración `GestionDeRoles`, que también agrega lo que
   haga falta para nombres únicos). Agregalo también al mapa de textos del frontend (`permisos.ts`).
2. **Grupos de permisos** para mostrarlos ordenados: `Permisos.Grupos` (o similar) que asigne cada código a
   una sección con nombre en castellano: "Usuarios y roles", "Clientes", "Equipos de clientes",
   "Reparaciones", "Presupuestos", "Celulares en venta". Una prueba debe fallar si un permiso del catálogo
   queda sin grupo.
3. **Dominio `Rol`**: `Renombrar(nombre, descripcion)`, `ReemplazarPermisos(codigos)` (valida que todos
   existan en el catálogo, sin duplicados). Nombre recortado, 2–50 caracteres, **único sin distinguir
   mayúsculas ni acentos** (índice único en la base sobre el nombre normalizado). Descripción hasta 200.
4. **Rol Administrador protegido** (`RolesDeSistema.AdministradorId`): no se puede eliminar, **siempre tiene
   todos los permisos** (un intento de quitarle alguno → 422 `rol_administrador_protegido`), su nombre no
   se cambia (la descripción sí). Los demás roles de sistema se pueden renombrar y cambiar sus permisos,
   pero no eliminar (409 `rol_de_sistema`). Un rol con usuarios asignados no se elimina (409
   `rol_con_usuarios`, informando cuántos).
5. **No depender del nombre del rol en la lógica.** Buscá en backend y frontend todo lo que compare el
   nombre del rol ("Técnico", "Administrador", etc.). Ejemplo conocido: en Reparaciones, "Solo mis
   reparaciones" arranca marcado cuando el rol es Técnico. Reemplazalo por permisos (ej.: tiene
   `reparaciones.trabajo_tecnico` y no tiene `reparaciones.recepcion`) o por `RolesDeSistema.*Id`, para
   que renombrar un rol no rompa nada. Listá en el reporte cada lugar que cambiaste.
6. **Endpoints** (`roles.ver` para leer, `roles.gestionar` para escribir):
   - `GET /api/v1/roles` → id, nombre, descripción, esDeSistema, esAdministrador, permisos, cantidadUsuarios;
   - `GET /api/v1/roles/permisos` → catálogo agrupado (código, descripción, grupo);
   - `POST /api/v1/roles` `{ nombre, descripcion, permisos[] }` → 201;
   - `PUT /api/v1/roles/{id}` `{ nombre, descripcion, permisos[], version }` → concurrencia optimista
     (`xmin`); si otro lo cambió antes → 409 `rol_modificado`;
   - `DELETE /api/v1/roles/{id}`.
   Errores de validación con el formato ProblemDetails que ya usa el proyecto. Todo auditado (entidad
   `rol`: nombre y descripción antes/después, permisos agregados y quitados, alta y baja).
7. Verificá que los permisos se lean de la base en cada solicitud (hoy `UsuarioLocalClaims` lo hace por
   request): el cambio rige desde la próxima acción del usuario, sin volver a ingresar. Si hay alguna
   caché, invalidala al guardar.
8. Revisá que ya exista (y si no, agregá) la regla de que no se puede desactivar, eliminar ni cambiar de
   rol al **último usuario activo con rol Administrador**, ni el administrador a sí mismo (409 con código
   claro). Pruebas.

### Frontend

1. Pantalla **`/roles`** ("Roles y permisos"), dentro de `RequirePersonal`, con enlace en el panel visible
   con `roles.ver`. Con `roles.ver` sin `roles.gestionar` es solo lectura.
2. Lista de roles: nombre, descripción, cuántas personas lo tienen, marca "del sistema".
3. Editor (al elegir un rol o "Crear rol"): nombre, descripción y los permisos agrupados por sección, una
   casilla por permiso con su descripción en castellano debajo, y "Marcar todos / ninguno" por sección.
   - Administrador: todas marcadas y deshabilitadas, con el texto "El rol Administrador siempre tiene
     todos los permisos."
   - "Guardar cambios" y "Descartar"; aviso si se intenta salir con cambios sin guardar.
   - Si el servidor responde `rol_modificado`: "Otra persona cambió este rol mientras lo editabas.
     Recargá para ver los cambios." con botón "Recargar".
4. "Eliminar rol": deshabilitado con explicación si es del sistema o tiene personas asignadas; si no,
   confirmación accesible.
5. En Usuarios, el selector de rol debe listar los roles nuevos.

### Pruebas mínimas
- Backend: dominio de `Rol` (validaciones, unicidad normalizada, protección del Administrador),
  handlers y endpoints (crear, editar, eliminar, 403 sin `roles.gestionar`, 409 de concurrencia, de
  sistema y con usuarios, 422), cambio de permisos efectivo en la solicitud siguiente (integración), grupo
  para cada permiso, último administrador, que renombrar "Técnico" no cambie el filtro por defecto.
- Frontend: lista, editor, solo lectura, Administrador bloqueado, eliminar deshabilitado/confirmación,
  conflicto de concurrencia, cambios sin guardar.
