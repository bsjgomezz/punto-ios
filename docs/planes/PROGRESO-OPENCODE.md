# Progreso OpenCode — S23.4/S23.5
Última actualización: 2026-11-30 12:55
Etapa actual: cerrado. Backend 938/938, frontend 481/481, lint/tsc limpios, docs y reporte escritos

## Hecho
- [x] Leída sección 0 del plan, `docs/SDD.md`, `docs/ROADMAP.md` y `graphify-out/GRAPH_REPORT.md`; ejecutada `graphify query`.
- [x] Reescrito este archivo y reconocido el código con subagentes (backend S23.4, backend S23.5, frontend).
- [x] Dominio: `SolicitudWeb`, `PlazoDeRetiro.Hasta/Vencido`, `OrdenReparacion.SolicitudWeb`/`PlazoVencidoNotificadoEn`/`MarcarPlazoVencidoNotificado`, limpieza de marca al salir del plazo.
- [x] Notificaciones: tipos `pedido_web`/`plazo_vencido`; `NotificadorDeReparaciones.PedidoWebAsync` y `PlazosVencidosAsync` (título con el texto exacto del plan).
- [x] Backend S23.4: caso de uso, endpoint anónimo, DTO de respuesta, bitácora anti-spam, rate limit combinado, DI y mapeo EF.
- [x] Backend S23.5: DTOs con plazo, reloj inyectado, filtro `plazoVencido=true`, consulta y reclamo condicional, caso de uso `NotificarPlazosVencidos` transaccional y `VigilanteDePlazosDeRetiro` (`BackgroundService`, corre al arrancar y cada 60 min, desactivable por `PlazosDeRetiro:Habilitado=false`).
- [x] Migraciones generadas con `dotnet ef migrations add`: `20261130144638_PedidosWebDeReparacion` (jsonb `solicitud_web`) y `20261130144711_AvisoPlazoVencido` (columna `plazo_vencido_notificado_en`). No se aplicaron a mano.
- [x] `dotnet build PuntoIOS.slnx -c Release --nologo -v:q`: **0 errores**, 3 advertencias `MSB3277` preexistentes en UnitTests.

## Cierre
- [x] Pruebas unitarias backend nuevas: validaciones/anti-spam/límites/auditoría/notificaciones S23.4; cálculo en el límite, filtro, caso de uso y concurrencia S23.5 (`PedidoWebTests`, `PlazosVencidosTests`, `ListarOrdenesHandlerTests`, `NotificacionTests`).
- [x] Pruebas de integración creadas: endpoint público (202/409/429, anti-spam sin guardar, cliente reutilizado, validación, filtro `plazoVencido`), migraciones y vigilante desactivado en `TestApi.cs`. Foco `PedidosWebEndpointTests`: **7/7** correctas tras corregir `ReservarNumeroOrdenAsync` (alias `Value` en `SqlQueryRaw<long>`).
- [x] Frontend S23.4 (`/reparar`, encabezado/catálogo, panel pedido web) y S23.5 (etiqueta, recuadro, aviso, filtro) con tests Vitest.
- [x] Ejecución real de `dotnet test -c Release`, `npx vitest run`, `npm run lint`, `npx tsc --noEmit`.
- [x] Docs (`ROADMAP`, `SDD`), `graphify update .` y reporte final en `docs/planes/S23.4-S23.5-reporte.md`. Frenar al terminar.

## Estado de pruebas
- `dotnet build PuntoIOS.slnx -c Release --nologo -v:q`: 0 errores, 3 advertencias `MSB3277` preexistentes.
- `dotnet test tests/PuntoIOS.UnitTests/PuntoIOS.UnitTests.csproj -c Release --no-build --nologo -v:q`: **713/713 correctas**.
- `dotnet test tests/PuntoIOS.IntegrationTests/PuntoIOS.IntegrationTests.csproj -c Release --nologo -v:q`: primera corrida 219/222 (3 fallos: alias de `SqlQueryRaw` y doble lectura del cuerpo en tests); corregido.
- `dotnet test PuntoIOS.slnx -c Release --nologo -v:q` (desde `backend/`): **UnitTests 713/713, ArchitectureTests 3/3, IntegrationTests 222/222** = 938/938; 3 advertencias `MSB3277` preexistentes.
- `npx vitest run` (desde `frontend/`): **44 archivos, 481/481 correctas**.
- `npm run lint` (desde `frontend/`): sin errores. `npx tsc --noEmit` (desde `frontend/`): sin errores.
- El estado anterior (Fase 8c) fue backend 905/905, frontend 462/462, lint y tsc exit 0; no lo reporto como propio de este encargo hasta volver a correrlo.

## Problemas / decisiones que tomé / preguntas para Claude
- Anti-spam: pedido descartado responde 202 con número reservado de la secuencia, sin guardar nada; log `pedido_web_descartado` con IP/motivo sin datos personales.
- Límite por teléfono: 409 `pedido_pendiente`, mensaje exacto `Ya tenemos pedidos tuyos pendientes. Escribinos por WhatsApp.`; umbral 2.
- Rate limit `pedidos-web`: 3/10 min y 10/día con `RateLimiter.CreateChained`; el 429 compartido distingue el endpoint por la ruta (la metadata `IEnableRateLimitingAttribute` no existe en .NET 10).
- Plazo: vence en el límite exacto de 30 días; S23.5 usa `UPDATE ... WHERE plazo_vencido_notificado_en IS NULL` y limpia el ChangeTracker después.
- El `BackgroundService` vive en `PuntoIOS.Api/Plazos` (Infrastructure no referencia `Microsoft.Extensions.Hosting`); la lógica sigue en Application.
- Bug encontrado por integración: `ReservarNumeroOrdenAsync` usaba `SqlQueryRaw<long>` sin alias `Value` y fallaba con `column s.Value does not exist` en la ruta anti-spam; corregido con `AS "Value"`.
- Restricciones: sin commit/push; no tocar `.env`, `.env.local`, `*.dump` ni el PNG.
- Entregable final: `docs/planes/S23.4-S23.5-reporte.md`.
- Sin commit ni push; `git status` revisado al cerrar.
