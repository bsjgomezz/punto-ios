# Fase 8c — Reporte de ejecución A (S23.6) + B (S23.7)

Ejecutado por OpenCode el 2026-11-29 / 2026-11-30, siguiendo `docs/planes/F8c-cuentas-roles-tienda.md` (sección 0 y etapas A y B, en ese orden). Sin commit, sin push, sin tocar `.env`, `.env.local`, `antes-flujo.dump` ni el PNG. **Frenado aquí: no se empezaron C, D ni E.**

## Qué se hizo

### Etapa A — S23.6 Separar clientes y personal

**Backend**
- Dominio nuevo `PuntoIOS.Domain.Cuentas.CuentaCliente` (UUID v7, uid único, email normalizado opcional, verificación, nombre, fechas; `Crear`, `Refrescar`, `RegistrarIngreso`, `Difiere`). Sin foto/teléfono/vínculo con `Cliente` (queda para C).
- Persistencia `cuentas_cliente` (índice único en `firebase_uid`, índice en `email`) con puerto `ICuentaClienteRepositorio`, repositorio, configuración EF y DI.
- Migración `20261130014356_CuentasDeCliente`: copia las filas de `solicitudes_acceso` antes de borrar la tabla; `Down()` la recrea vacía.
- Eliminados entidad `SolicitudAcceso`, repositorio, puertos, handlers y endpoints `GET/DELETE /usuarios/solicitudes`, y el efecto secundario en `IdentificarUsuarioHandler` (que conserva uid→usuario, vínculo por email verificado, desactivado y último ingreso).
- `GET /api/v1/sesion` con política propia `sesion-valida` (token Firebase válido, sin exigir usuario local), límite por IP de 30/minuto en la sección `Sesion` (429 `demasiadas_consultas` con `Retry-After`), y caso de uso `ObtenerSesion`: personal activo → `{tipo:"personal",nombre,rol,permisos}`; cualquier otro caso → busca/crea/refresca cuenta de cliente, ingreso cada 15 min, carrera de creación resuelta releyendo por uid.
- `GET /api/v1/usuarios/cuentas-cliente` (búsqueda, paginado tope 50, orden con whitelist, excluye personal por uid o email) y `POST /api/v1/usuarios/desde-cuenta/{id}` (404 `cuenta_inexistente`, 409 `ya_es_personal`, 422 `rol_inexistente`, auditoría; la cuenta se conserva).
- Pruebas: dominio, handler de sesión (personal, cliente nuevo/existente, desactivado, refresco, 15 min, carrera), endpoints 401/429, listado/promoción/auditoría, migración con copia, y 403 con token de cliente en un endpoint de cada controlador del personal (clientes, dispositivos, reparaciones, presupuestos, celulares, usuarios, roles, notificaciones).

**Frontend**
- `useSesion()` + helper de redirección segura; `RequirePersonal` en todas las pantallas internas (`/panel`, `/clientes/**`, `/reparaciones/**`, `/celulares/**` del panel, `/notificaciones`, `/usuarios`, `/estado`, `/roles`), con indicador neutro mientras carga; `/equipos/[id]` sigue público.
- Ingreso/registro (email y Google) redirigen según el tipo de sesión; `volver` solo se acepta si es ruta relativa interna (se ignoró `//sitio.com`).
- `/mi-cuenta` con cartel "Cuenta de cliente", datos, accesos al catálogo y seguimiento, cierre de sesión y enlace "Ir al panel" para personal; estilo del catálogo, no del panel.
- Encabezado público: "Ingresar" / "Mi cuenta" / "Panel" según sesión.
- Usuarios: sección "Cuentas de clientes" con buscador, listado, verificación de email, paginado y diálogo accesible "Pasar a personal" con elección de rol, nombre opcional y advertencias; errores 404/409/422 en castellano.

### Etapa B — S23.7 Gestión de roles y permisos

**Backend**
- Permiso `roles.gestionar` sembrado y concedido **solo** al Administrador (migración `20261130031355_GestionDeRoles`); Admin2 conserva `roles.ver` pero no gestiona roles; Gestión no ve roles.
- `Permisos.Grupos` con los seis grupos del plan y prueba que falla si un permiso del catálogo queda sin grupo.
- Dominio `Rol`: `Renombrar` (2–50, descripción ≤200), `ReemplazarPermisos` (catálogo, sin duplicados), nombre normalizado sin mayúsculas/acentos con índice único, detección de Administrador por `RolesDeSistema.AdministradorId`.
- Migración `GestionDeRoles`: backfill de `nombre_normalizado` con `translate(...)`, validación en español de duplicados/rangos antes del índice único, columna `xmin` mapeada como token de concurrencia (no se crea con `ALTER TABLE`).
- Endpoints `GET /roles`, `GET /roles/permisos`, `POST /roles`, `PUT /roles/{id}`, `DELETE /roles/{id}` con `roles.ver`/`roles.gestionar`, DTOs propios, ProblemDetails y auditoría entidad `rol` (nombre, descripción, permisos agregados/quitados, alta y baja).
- Protecciones: Administrador no se elimina ni renombra, siempre tiene todo el catálogo (422 `rol_administrador_protegido` si se quitan permisos); roles de sistema no se eliminan (409 `rol_de_sistema`); rol con usuarios no se elimina (409 `rol_con_usuarios` con cantidad); nombre duplicado 409; concurrencia con `version` (`xmin`) → 409 `rol_modificado`.
- Último administrador: se reforzó la regla existente para no desactivar ni cambiar el rol al último usuario activo con rol Administrador ni hacérselo a uno mismo (409 `ultimo_administrador` / `administrador_protegido`), conservando la guardia por permiso para Admin2/Gestión.
- Integración: cambio de permisos de un rol rige en la solicitud siguiente sin re-login (`UsuarioLocalClaims` relee la base por request; sin caché).
- Revisión de nombres de rol: **no había comparaciones ejecutables en backend**; solo constantes, seeds, comentarios y textos de DTO.

**Frontend**
- `/roles` dentro de `RequirePersonal`, enlace en el panel gated por `roles.ver`, solo lectura si no hay `roles.gestionar`.
- Lista con nombre, descripción, cantidad de personas y marcas "del sistema"/Administrador; editor con nombre, descripción, casillas agrupadas por sección con descripción en castellano y "Marcar todos/Ninguno" por grupo.
- Administrador: casillas marcadas y deshabilitadas con el texto "El rol Administrador siempre tiene todos los permisos."; Guardar/Descartar, aviso de cambios sin guardar (incluye `beforeunload`), conflicto `rol_modificado` con "Recargar", eliminar deshabilitado con explicación o confirmación accesible.
- `roles.gestionar` agregado al mapa de textos; selector de roles de Usuarios tolera los campos nuevos.
- **Único lugar con dependencia del nombre de rol:** `features/reparaciones/reparaciones-page.tsx` usaba `me.rol === "Técnico"` para el default de "Solo mis reparaciones"; ahora usa `reparaciones.trabajo_tecnico && !reparaciones.recepcion`, con pruebas de que renombrar el rol no cambia el filtro.

## Pruebas ejecutadas (resultados reales)

| Fecha | Comando | Resultado |
|---|---|---|
| 2026-11-29 | `dotnet test -c Release --nologo -v:q` (backend, tras A) | 889/889 correctas: 682 unitarias, 3 arquitectura, 204 integración |
| 2026-11-29 | `npx vitest run --reporter=dot` (frontend, tras A) | 40 archivos, 447/447 pruebas |
| 2026-11-29 | `npm run lint` / `npx tsc --noEmit` (tras A) | exit 0 / exit 0 |
| 2026-11-30 | `dotnet test -c Release --nologo -v:q` (backend, tras B) | 905/905 correctas: 690 unitarias, 3 arquitectura, 212 integración |
| 2026-11-30 | `npx vitest run --reporter=dot` (frontend, tras B) | 43 archivos, 462/462 pruebas |
| 2026-11-30 | `npm run lint` / `npx tsc --noEmit` (tras B) | exit 0 / exit 0 |
| 2026-11-29 y 2026-11-30 | `graphify update .` | 4669 nodos, 17205 aristas, 170 comunidades (última ejecución) |

`dotnet build -c Release` terminó con 0 errores; quedan 3 advertencias `MSB3277` preexistentes por versiones distintas de `Microsoft.EntityFrameworkCore.Relational` (10.0.4 vs 10.0.14) en los proyectos de tests. Las migraciones se generaron con `dotnet ef migrations add ...` y **no** se aplicaron a mano.

Documentación: `docs/ROADMAP.md` (S23.6 y S23.7 marcados con los resultados reales), `docs/SDD.md` (§3 ampliado y §3bis "Cuentas de cliente"), `docs/planes/PROGRESO-OPENCODE.md` actualizado tras cada paso.

## Desvíos y decisiones tomadas

1. Se agregó `TipoError.EntidadNoProcesable` → 422 porque el proyecto solo tenía 400/404/409/429; el plan exigía 422 para roles inexistentes y protección del Administrador. Los 400 existentes no cambiaron.
2. `/sesion` necesita una política nueva (`sesion-valida`): la política por defecto exige el claim `UsuarioId`, que precisamente no existe en una cuenta de cliente. El 429 reutiliza el `OnRejected` del catálogo con opciones propias de la sección `Sesion`.
3. Una cuenta sin email entra como cliente, pero no se puede promover: `Usuario.Registrar` exige email y responde 422 `email_obligatorio`.
4. `Down()` de `CuentasDeCliente` deja `solicitudes_acceso` vacía (no restaura datos), como pide el plan.
5. `/estado` no tenía `RequireAuth` en el código original; se le agregó `RequirePersonal` para cumplir el alcance.
6. Si `/sesion` falla justo después del ingreso, el login cae a `/panel`, pero `RequirePersonal` impide ver el panel; el hook nunca marca `personal` ante errores.
7. `version` del rol viaja como string (valor de `xmin`) y se reenvía tal cual; no se inventó una versión numérica de negocio.
8. La migración `GestionDeRoles` falla con mensaje en español si una base existente tuviera nombres normalizados duplicados o campos fuera de rango; en las bases de pruebas no ocurre.
9. El editor de roles muestra el rótulo corto de `permisos.ts` y debajo la descripción completa que devuelve `/roles/permisos`.
10. `graphify update .` actualizó el grafo de código, pero avisó que los cambios semánticos de documentos requerirían `/graphify --update` (no se ejecutó para no gastar tokens de LLM).

## Preguntas abiertas para Claude

- ¿Se quiere que una cuenta sin email pueda pasar a personal de otro modo, o está bien el 422 `email_obligatorio`?
- El plan dice "`roles.gestionar` solo al Administrador"; Admin2 quedó sin ese permiso aunque antes tenía el mismo catálogo. ¿Se confirma o se le concede también?
- ¿Unificamos el rótulo del editor de roles (usar solo la descripción del backend o solo `permisos.ts`)?
- ¿Mantenemos el fallback a `/panel` si `/sesion` falla tras el ingreso, o bloqueamos el ingreso con un mensaje?
- Las etapas S23.4 y S23.5 (Fase 8b) y C/D/E siguen pendientes; no se tocó su código.
