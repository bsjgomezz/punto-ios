# Punto iOS — Roadmap de desarrollo

**Versión:** 2.0 · **Metodología:** Vertical Slice sobre arquitectura Hexagonal (Modular Monolith)
**Referencia de reglas y dominio:** `docs/SDD.md` (v2 prevalece ante cualquier contradicción).

## 1. Ciclo de cada slice
1. Criterios de aceptación explícitos → 2. caso de uso y dominio → 3. contrato API y persistencia → 4. backend → 5. frontend → 6. pruebas → 7. ejecutar tests, build y lint → 8. verificación manual → 9. actualizar docs y roadmap → 10. commit pequeño.
No se avanza con errores críticos pendientes. Cada fase termina con: código compilable, pruebas ejecutadas (resultado real), migraciones revisadas, docs actualizadas, resumen, comandos de ejecución, problemas conocidos y próximo paso.

## 2. Hitos de uso real
- **Hito A (fin Fase 5):** ya se puede usar en el local para recibir, presupuestar y entregar reparaciones, con portal de seguimiento.
- **Hito B (fin Fase 9):** ventas de celulares con reservas y catálogo público.
- **Hito C (fin Fase 11):** inventario y finanzas completos.
- **Hito D (fin Fase 13):** offline, seguridad y servidor listos para producción.

## 3. Fases

### Fase 1 — Inspección y cimientos (Fase 0 del repositorio) ✅ COMPLETADA (2026-11-05)
Backend ASP.NET Core con solución por capas, frontend Next.js (TS estricto), PostgreSQL con Docker Compose, `.env.example`, health check (`/health`, `/health/ready`), página inicial, pruebas mínimas (xUnit, arquitectura, Playwright smoke), README, ADR-0001, CI inicial (GitHub Actions) si aplica.
**Aceptación:** backend y frontend corren en local, PostgreSQL disponible, build y pruebas base pasan. *No incluye Firebase ni lógica de negocio.*

**Resultado verificado:** `dotnet build` y `dotnet test` (24/24), `npm run lint`, `typecheck`, `npm test` (7/7), `npm run test:e2e` (4/4, escritorio y celular) y `npm run build` OK. Verificación manual: las 4 luces de estado en verde, y la base se detecta al apagarla/prenderla. Commit `c3e136d`.

**CI con GitHub Actions** ✅ (2026-11-28): `.github/workflows/ci.yml` corre en cada push a `main` y en cada PR: backend (restore, build Release y `dotnet test` con Testcontainers) y frontend (`npm ci`, lint, typecheck y Vitest). Primera corrida en verde con backend 549/549 y frontend 257/257.

### Fase 2 — Autenticación y permisos ✅
- S1 Login/logout Firebase en frontend, rutas protegidas.
- S2 Validación del Firebase ID Token en backend, mapeo `uid` → usuario local.
- S3 Roles y permisos en PostgreSQL (Administrador, Recepción/Ventas, Técnico), políticas de autorización, gestión básica de usuarios. ✅ *(backend 74/74 pruebas con PostgreSQL real; frontend 35/35 Vitest, lint y typecheck limpios; verificado a mano: el panel reconoce al administrador. Pendiente: pantalla de gestión de usuarios en el frontend, la API ya existe)*
**Pruebas:** token inválido/expirado, acceso sin permiso por rol, matriz de autorización.
**Aceptación:** el usuario inicia sesión y accede solo a lo que su rol permite.

### Fase 3 — Clientes y dispositivos ✅
- S4 Crear/buscar cliente (nombre, apellido, teléfono obligatorios; email, dirección, observaciones opcionales; duplicados por teléfono). ✅ *(backend 99/99, frontend 43/43; verificado a mano)*
- S5 Listado paginado, filtros, detalle y edición con historial. ✅ *(tabla `auditoria` con cambios campo a campo y quién/cuándo; permiso `clientes.editar` para Administrador y Recepción. Backend 114/114, frontend 48/48; verificado a mano. Pendiente: búsqueda sin distinguir acentos, control de concurrencia en ediciones simultáneas)*
- S6 Dispositivos del cliente (marca, modelo, almacenamiento, color, IMEI/serie protegido). ✅ *(IMEI enmascarado en listados; ver completo con `dispositivos.ver_imei` (Admin, Recepción y Técnico) y cada consulta queda en el historial; IMEI repetido bloqueado, con índice único en la base; dígito verificador de Luhn para IMEI de 15 dígitos. Backend 145/145, frontend 53/53. Pendiente: transferir un equipo a otro cliente)*
- S7 Código de seguimiento seguro por cliente (generación, regeneración). ✅ *(26 caracteres CSPRNG en Base32 de Crockford + 2 de control (módulo 37); se guarda huella SHA-256 con índice único y el código cifrado con Data Protection; ver/enviar/regenerar con `clientes.seguimiento` (Admin y Recepción), todo auditado; envío por WhatsApp. La página pública `/seguimiento/{código}` es provisoria hasta el portal)*
**Aceptación:** gestionar clientes y dispositivos sin perder historial.

### Fase 4 — Recepción de reparaciones
- S8 Crear orden (cliente, dispositivo, problema informado, técnico, tipo de reparación). ✅ *(número correlativo desde 1 con secuencia de PostgreSQL; equipo existente o nuevo en la misma operación; tipos de reparación múltiples; técnico opcional entre quienes tienen `reparaciones.reparar`; fecha estimada con aviso de que es orientativa; desbloqueo PIN/contraseña/patrón cifrado, visible solo con `reparaciones.ver_desbloqueo` (Técnico y Admin) y auditado; se borra al entregar (S10))*
- S9 Checklist de ingreso opcional y fotos (validación de archivos). ✅ *(catálogo fijo "Enciende/Carga/Pantalla/Táctil", "Funciones" y "Batería y cuenta" — ítems no revisados no se guardan; salud de batería 0-100% y notas; si "Enciende" se marca que no, no se permite fecha estimada (validado en dominio y en la aplicación) y la pantalla la reemplaza por "No se puede determinar" + motivo; fotos en disco local del servidor (no Firebase Storage, decisión que también aplica al futuro catálogo de celulares), formato detectado por contenido (no por nombre), hasta 10 MB y 10 fotos por orden, cada subida auditada. Backend 198/198, frontend 85/85; lint y typecheck limpios; verificado por el usuario)*
- S10 Máquina de estados con transiciones controladas y auditoría. ✅ *(15 estados del SDD §6, tabla de transiciones completa; nuevo permiso `reparaciones.cambiar_estado` (Recepción, Técnico y Admin); cada cambio audita estado anterior y nuevo y aparece en el historial; al llegar a "Entregado" se borra el desbloqueo (S8) automáticamente; `GET /reparaciones/estados` y `POST /reparaciones/{id}/estado`. Backend 234/234, frontend 91/91; lint y typecheck limpios; verificado por el usuario)*
- S11 Listados y bandeja por rol (técnico ve asignadas). ✅ *(`GET /reparaciones` suma los filtros opcionales `tecnicoId` y `soloActivas` (excluye Entregado/Cancelado), sin cambiar el comportamiento por defecto — la ficha del cliente sigue viendo todo su historial. La bandeja general del frontend arranca con "Solo activas" marcado para todos, y "Solo mis reparaciones" marcado por defecto (desmarcable) cuando el rol es Técnico. Backend 240/240, frontend 95/95; lint y typecheck limpios; verificado por el usuario)*

### Fase 5 — Diagnóstico y presupuestos → Hito A parcial
- S12 Pruebas, diagnóstico, mediciones, componentes afectados, notas técnicas internas. ✅ *(5 campos opcionales de la orden: 4 de texto libre y `componentesAfectados` como lista de etiquetas libres, sin catálogo fijo; solo edita quien tiene `reparaciones.reparar` (Técnico y Admin); reemplazo total al guardar (no parcial); cada cambio se audita campo por campo (acción `editado`, reusando el mecanismo de edición de cliente) y aparece en el historial; `notasInternas` quedan documentadas como privadas, no deben pasar a un futuro DTO público del portal (S18). Backend 266/266, frontend 101/101; lint y typecheck limpios; verificado por el usuario)*
- S13 Presupuesto versionado. ✅ *(versiones de presupuesto con ítems de mano de obra o repuestos y total calculado; nunca se edita una versión existente, crear una nueva es la única forma de "editar"; la vigente es la de número más alto. Nuevo permiso `presupuestos.gestionar` (Recepción, Técnico y Admin); la consulta (`GET`) usa el permiso más amplio `reparaciones.ver` para que cualquiera que vea la orden vea su historial de presupuestos. Crear una versión mueve automáticamente el estado de la orden: esperando presupuesto → presupuesto enviado; presupuesto rechazado → esperando presupuesto → presupuesto enviado (dos transiciones encadenadas); aprobado o en reparación → esperando aprobación; en cualquier otro estado no se toca. No se puede presupuestar una orden entregada o cancelada. Cada paso queda auditado (versión y total anteriores/nuevos, más cada cambio de estado que dispare) y aparece en el historial. `POST /reparaciones/{id}/presupuestos` y `GET /reparaciones/{id}/presupuestos`; `OrdenReparacionDto.PresupuestoVigente` para no pedir un extra al listar. Backend 298/298, frontend 108/108; lint y typecheck limpios; verificado por el usuario)*
- S14 Aprobación/rechazo (primero interno; el portal en Fase 7) con timestamp de servidor. ✅ *(endpoint dedicado `POST /reparaciones/{id}/presupuestos/respuesta` registra aprobado/rechazado + timestamp de servidor + qué usuario del staff lo anotó en la versión vigente (no quién del cliente respondió, eso no se guarda); solo mientras la orden está "esperando_aprobación" y solo una vez por versión. Mueve el estado a "aprobado" o "presupuesto_rechazado". Reusa el permiso `presupuestos.gestionar`. El endpoint genérico de cambiar estado ahora RECHAZA pasar directamente a esos dos estados (código `usar_respuesta_presupuesto`): la única vía es el endpoint dedicado, así nunca queda un cambio de estado sin su respuesta registrada; `EstadosDisponibles` tampoco los ofrece más. Frontend: botones "Aprobar"/"Rechazar" en la sección Presupuesto, visibles solo mientras no hay respuesta; el mensaje de la sección Estado para "esperando_aprobación" señala ir a Presupuesto en vez de decir "estado final". Backend 321/321, frontend 119/119; lint y typecheck limpios; verificado por el usuario)*

### Fase 6 — Reparación, entrega y garantía
- S15 Trabajo realizado, repuestos usados (cuando exista inventario se descuenta con movimiento), fechas. ✅ *("repuestos usados" se toma directamente de los ítems tipo repuesto de la versión de presupuesto aprobada, sin agregar nada nuevo; las fechas ya están cubiertas por el historial de auditoría de cada cambio de estado. Lo único nuevo es `TrabajoRealizado`: campo de texto libre en la orden, mismo patrón que Pruebas/Diagnóstico/Mediciones/NotasInternas (S12) — mismo permiso `reparaciones.reparar`, mismo límite de 2000 caracteres, reemplazo total al guardar, cada cambio auditado campo por campo. `PUT /reparaciones/{id}/datos-tecnicos` ahora acepta y devuelve seis campos en vez de cinco. Backend 325/325, frontend 120/120; lint y typecheck limpios; verificado por el usuario)*
- S16 Reparación completada → listo para retirar → entregado. ✅ *(sin código nuevo: la máquina de estados genérica de S10 ya cubre esta cadena de transiciones `reparación_completada → listo_para_retirar → entregado`, igual que el resto del flujo; confirmado con el usuario que no hace falta ninguna regla de negocio adicional)*
- S17 Cobro y garantía (Sin garantía/15/30/45/60 días) con snapshot. ✅ *(`POST /reparaciones/{id}/entrega` registra garantía, monto cobrado y método de pago y pasa la orden a `entregado`; solo desde `listo_para_retirar`, `presupuesto_rechazado` o `irreparable`. La garantía es un snapshot: se guardan días y fecha de vencimiento al entregar, así que un cambio futuro del catálogo no altera entregas pasadas. Nuevo permiso `reparaciones.entregar` solo para Administrador y Recepción/Ventas (el Técnico no cobra). El cambio de estado genérico rechaza `entregado` con `usar_entrega`. Entrega y cambio de estado quedan auditados. Frontend: sección "Entrega" en el detalle de la orden, con resumen de solo lectura una vez entregada. Migración `CobroYGarantiaDeEntrega` (6 columnas nullable). Backend 368/368, frontend 134/134; lint y typecheck limpios; verificado por el usuario)*
**Aceptación:** una reparación completa desde ingreso hasta entrega, con historial.

### Fase 7 — Portal de seguimiento y notificaciones → Hito A
- S18 Portal público: consulta por código, DTOs públicos, rate limiting y anti-enumeración. ✅ *(`POST /api/v1/portal/consulta` anónimo, con el código en el cuerpo (no en la URL). DTOs públicos propios: solo nombre de pila, equipos con los últimos 4 dígitos del IMEI y reparaciones con estado, fechas y presupuesto vigente con ítems; nunca notas, diagnóstico, técnico, cobro, garantía, teléfono ni ids. Anti-enumeración: formato roto, código inexistente y código regenerado devuelven el mismo 404 `codigo_invalido`. Límites "muy estrictos" en memoria: 5 consultas/min por IP y 20/min por código; desde el 3.º código inválido la IP se bloquea de forma progresiva (1, 5, 15 y 60 min) y recibe 429 con `Retry-After`, aun con un código válido. Los logs nunca llevan el código (solo IP, motivo y 8 caracteres de la huella). Cabeceras `no-store` y `no-referrer`. Sin migración. Limitación: los contadores son por instancia; con varias instancias haría falta un almacén compartido; detrás de proxy hay que activar `Proxy:ConfiarEnEncabezadosReenviados`. Frontend: `/seguimiento/{código}` y `/seguimiento` (ingreso manual), con presupuesto solo informativo hasta S19. Backend 418/418, frontend 159/159; lint y typecheck limpios; verificado por el usuario)*
- S19 Aprobar/rechazar presupuesto desde el portal (idempotente, timestamp de servidor). ✅ *(`POST /api/v1/portal/presupuesto/respuesta` anónimo: el cliente manda código, número de orden, versión del presupuesto y su respuesta. Hora de servidor, sin usuario del personal; la auditoría lleva `canal = portal`. Idempotente: repetir la misma respuesta devuelve 200 sin escribir ni auditar de nuevo (incluso si la cargó el personal o la orden ya avanzó); la contraria da 409 `presupuesto_ya_respondido`; una versión vieja da 409 `presupuesto_desactualizado`. Una orden ajena o inexistente da el mismo 404 `orden_inexistente`. Comparte el control de intentos de S18. Protegido contra concurrencia con transacción y `SELECT … FOR UPDATE` sobre la orden (probado con solicitudes simultáneas contra PostgreSQL real). Sin migración. Vista del personal: "respondido por el cliente desde el portal" y canal en el historial. Frontend: botones Aprobar/Rechazar con confirmación en pantalla y sin doble envío. Seguimiento: los handlers del personal que mutan una orden (responder presupuesto, crear versión, cambiar estado, entregar y datos técnicos) también corren con la orden bloqueada, con tests de concurrencia taller/portal, versiones simultáneas, doble entrega y cambios de estado simultáneos (backend 463/463). Backend 452/452, frontend 192/192; lint y typecheck limpios; verificado por el usuario)*
- S20 Notificaciones internas (bandeja, leídas, enlaces) para eventos de reparación y presupuestos. ✅ *(Tabla `notificaciones` (migración `NotificacionesInternas`). Se generan en el mismo guardado que la acción, dirigidas por rol: respuesta del cliente desde el portal → técnico asignado + Recepción/Admin; presupuesto creado → Recepción/Admin; cambio de estado → técnico asignado, y además Recepción/Admin en "listo para retirar" e "irreparable"; equipo recibido → técnico asignado. Nunca se avisa a quien hizo la acción, ni dos veces a la misma persona por la misma acción; solo usuarios activos. Recepción/Admin = usuarios con permiso `reparaciones.entregar`. Endpoints propios del usuario: listar (paginado, filtro no leídas), contador, marcar una y marcar todas; una ajena da el mismo 404 que una inexistente. Frontend: campanita con contador en todas las pantallas del panel (consulta cada 30 s con la pestaña visible y al volver a ella), bandeja con las últimas 10, y página `/notificaciones` con filtro y paginado. Backend 518/518, frontend 225/225; lint y typecheck limpios; verificado por el usuario)*

- Extra (fuera de slice) — Gestión de usuarios y roles. ✅ *(Pantalla `/usuarios` (solo con `usuarios.ver`; alta y edición con `usuarios.gestionar`): registrar por correo con rol, cambiar rol y activar/desactivar. Roles nuevos de sistema (migración `RolesGestionYAdmin2`): **Gestión** = todo el catálogo menos `usuarios.ver`, `usuarios.gestionar` y `roles.ver`; **Admin2** = catálogo completo, cuenta como administrador para la regla `ultimo_administrador`. Login con correo y contraseña sin verificar: aviso y botón para reenviar la verificación. Backend 521/521, frontend 238/238; typecheck limpio; verificado por el usuario con una cuenta Técnico)*

- Extra (fuera de slice) — Acceso y uso remoto. ✅ *(Registro propio desde `/ingresar` ("Creá una": email y contraseña con verificación; "Continuar con Google" crea la cuenta si no existe); crear la cuenta no da acceso. Eliminar usuarios sin actividad (`DELETE /usuarios/{id}`; 409 `usuario_con_historial` si figura en órdenes, clientes, equipos, fotos, presupuestos o auditoría) para liberar el email. Cuentas pendientes de habilitar: quien entra sin estar registrado queda en `solicitudes_acceso` (migración `SolicitudesDeAcceso`) y el admin la elige de un desplegable al registrar. Frontend publicado en Vercel con el backend en la PC vía Tailscale Funnel (`docs/USO-REMOTO.md`) e `iniciar.cmd` para levantar todo. Backend 549/549, frontend 257/257. Pendiente: el límite por IP del portal queda compartido detrás del túnel.)*

- Extra (fuera de slice) — Presupuesto y panel. ✅ *(Mano de obra solo con monto; repuesto con marca y proveedor obligatorios y calidad opcional, guardados en el snapshot del ítem y nunca expuestos en el portal. Proveedores por local con nombre normalizado único (sin mayúsculas, espacios de más ni tildes), búsqueda y alta desde el formulario (migración `ProveedoresYDetalleDeRepuestos`; semilla de S29). Presupuesto con Crear / Editar (nueva versión prellenada) / Eliminar (borrado lógico de la versión vigente no aprobada, migración `EliminarPresupuesto`; la orden vuelve al estado que corresponde) y versiones anteriores en un desplegable. Filas de reparaciones clicables completas, botones uniformes y tarjeta "Tu cuenta" en el panel. Backend 631/631, frontend 277/277.)*

### Fase 8 — Celulares y catálogo
- S21 Ficha individual de celular (estados Borrador…Archivado, IMEI restringido, fotos). ✅ *(Celulares en venta por local con estados Borrador → Publicado → Reservado → Vendido / Archivado (reserva y venta manuales), IMEI único por local salvo archivados y visible completo solo con `celulares.ver_imei` (Admin, Admin2, Gestión). Hasta 6 fotos por equipo, obligatoria al menos una para publicar. Permisos `celulares.ver` (todos los roles), `celulares.gestionar` y `celulares.ver_imei` (migración `CelularesEnVenta`). Sección Celulares con listado, búsqueda, filtro, alta y ficha. Backend 688/688, frontend 299/299.)*
- S22 Reacondicionamiento y costos; precio y rentabilidad estimada.
- S23 Catálogo público (sin IMEI completo, sin costos ni márgenes).

### Fase 9 — Reservas y ventas → Hito B
- S24 Reserva con seña (duración configurable, saldo, vencimiento) con control de concurrencia.
- S25 Vencimiento automático y notificaciones de reserva.
- S26 Venta de celular (la seña se aplica sin duplicar ingreso), snapshot de costo, baja del catálogo.
**Pruebas:** concurrencia (dos clientes, una unidad), no doble conteo.

### Fase 10 — Accesorios, repuestos e inventario
- S27 Productos y variantes (SKU, stock mínimo, costo, precio).
- S28 Movimientos de stock trazables (compra, venta, devolución, consumo, ajuste con motivo).
- S29 Proveedores y compras; alerta de stock bajo.
- S30 Venta de accesorios; consumo de repuestos en reparaciones.
**Pruebas:** concurrencia de stock, stock = suma de movimientos.

### Fase 11 — Finanzas → Hito C
- S31 Pagos y métodos (efectivo, transferencia, débito, crédito), señas, devoluciones.
- S32 Gastos y categoría exacta **Retiro por gasto personal** (separada de gastos operativos).
- S33 Ganancia bruta, ganancia neta y flujo de caja; reglas anti doble conteo documentadas en ADR.
- S34 Reportes diarios/semanales/mensuales y exportación CSV.
**Pruebas:** cálculos financieros con casos reales, snapshots históricos.

### Fase 12 — PWA y sincronización offline
- S35 Manifest, Service Worker, instalación, actualizaciones, indicador de conexión.
- S36 IndexedDB, borradores y cola de operaciones; estados Pendiente/Sincronizando/Sincronizado/Error.
- S37 Sincronización idempotente, reintentos y resolución explícita de conflictos (nunca "última escritura gana" en dinero, stock, reservas o estados).
- S38 Reservas/ventas offline como pendientes de confirmación.
**Pruebas:** corte de conexión durante un registro, reenvío duplicado, conflictos.

### Fase 13 — Seguridad, pruebas finales y servidor → Hito D
Revisión de permisos y secretos, rate limiting, validación de archivos, auditoría completa, pruebas E2E de flujos críticos, HTTPS, backups y recuperación, logs y monitoreo, documentación de despliegue.

## 4. Flujos E2E mínimos (Playwright)
1. Crear cliente + dispositivo + reparación. 2. Presupuesto aprobado desde el portal. 3. Reparar, cobrar y entregar con garantía. 4. Comprar, reservar con seña y vender un celular. 5. Vender accesorios con descuento de stock. 6. Registrar gastos/retiros y consultar ganancias. 7. Navegación en móvil. 8. Flujo offline → sincronización.

## 5. Definition of Done
Backend y frontend implementados · validaciones y errores · migraciones revisadas · pruebas unitarias/integración/E2E aplicables aprobadas · docs actualizadas · compila · sin errores críticos · verificación manual · commit.

## 6. Estrategia Git
Commits pequeños (`feat(clientes): ...`, `test(finanzas): ...`, `fix(ventas): ...`). Nunca un commit que rompa build o pruebas principales.
