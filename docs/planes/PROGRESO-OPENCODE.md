# Progreso OpenCode — F10 S30c (Control del taller)
Última actualización: 2026-12-15
Etapa actual: backend S30c implementado y compila; faltan pruebas backend, luego frontend, luego verificación completa.

## Contexto
- S29a, S29b, S30a, S30a-bis y S30b ya estaban hechos/commiteados.
- Este encargo: SOLO S30c según `docs/planes/F10-repuestos-compras-mostrador.md`.
- Sin commit/push. No tocar `.env`/`.env.local`.

## Hecho
- [x] Leídos `AGENTS.md`, `docs/planes/F10-prompt-opencode.md`, `docs/planes/F10-repuestos-compras-mostrador.md`, `docs/SDD.md` (contexto previo), `docs/ROADMAP.md` (contexto previo) y este progreso. Existe `graphify-out/` (no se consultó detalle por foco en slice concreto).
- [x] Reconocido código modelo: `MostradorController`/handlers/repos, permisos (`Permisos.ControlVer` ya existía en catálogo), entidades `OrdenReparacion` (TecnicoUsuarioId, Estado, FechaEstimadaEntrega, CreadoEn), auditoría (`RegistroAuditoria` con cambios de estado), `MovimientoDeStock`/`TiposDeMovimientoDeStock.ConsumoReparacion`, reservas de repuestos (motivo de consumo `Orden {n}`).
- [x] Backend S30c (solo lectura, permiso `control.ver`):
  - DTOs/queries/errores: `Application/Features/Control/ControlDtos.cs`, `ControlErrores.cs`.
  - Puerto: `Application/Features/Control/Puertos/IControlRepositorio.cs` (tablero activo, reparaciones completadas por historial, consumos, movimientos).
  - Handlers: `Tablero/ObtenerTableroControlHandler.cs` (activos por técnico/estado, atrasadas por fecha estimada vencida y no lista, promedios 30/90 días recibido→listo_para_retirar desde historial de auditoría con fallback a `CreadoEn`), `Consumos/ListarConsumosControlHandler.cs` (filtros fecha/tecnico, paginado), `Movimientos/ListarMovimientosControlHandler.cs` (filtros tipo/usuario/fechas, paginado, repuestos y accesorios solo si `accesorios.ver`).
  - Repo: `Infrastructure/Persistence/ControlRepositorio.cs` (EF, tenant-filtered; completadas calculadas desde auditoría `estado_cambiado`; consumos enlazan movimiento consumo_reparacion con orden por motivo `Orden {n}`).
  - Controller: `Api/Controllers/ControlController.cs` (`GET /api/v1/control/tablero`, `/control/consumos`, `/control/movimientos`).
  - DI: handler registration en `Api/Extensions/ServiceCollectionExtensions.cs`; repo en `Infrastructure/DependencyInjection.cs`.
- [x] `dotnet build --nologo -v:q` (backend): **Compilación correcta, 0 errores, 2 warnings** xUnit1031 preexistentes en `IntegrationTests/ReservasYVentasCelularesEndpointTests.cs`.
- [x] Pruebas unitarias backend S30c: `ControlHandlersTests` (6 tests) cubren tablero (conteos por técnico/estado, atrasadas, promedios 30/90 con corte de fecha), consumos (rango inválido, mapeo técnico/costo total) y movimientos (tipo inválido, flag `IncluirAccesorios`, mapeo de nombres).
- [x] Pruebas de integración backend S30c: `ControlEndpointTests` (3 tests) cubren 401/403 sin permiso, tablero OK con permiso, movimientos filtran accesorios según `accesorios.ver` y consumos lista consumo_reparacion.
- [x] Verificación backend real:
  - `dotnet build --nologo -v:q` => OK (0 errores, 2 warnings preexistentes).
  - `dotnet test tests/PuntoIOS.UnitTests/PuntoIOS.UnitTests.csproj --nologo -v:q` => **998/998 OK**.
  - `dotnet test tests/PuntoIOS.ArchitectureTests/PuntoIOS.ArchitectureTests.csproj --nologo -v:q` => **3/3 OK**.
  - `dotnet test tests/PuntoIOS.IntegrationTests/PuntoIOS.IntegrationTests.csproj --nologo -v:q` => **297/297 OK** (11m 9s).

- [x] Frontend `/control`: módulo en panel (link con permiso `control.ver`), tablero (activos por técnico/estado, atrasadas, promedios 30/90), consumos (filtro fechas) e historial de movimientos (filtro tipo/fechas). Test Vitest de render del tablero.
- [x] Verificación frontend real:
  - `npx vitest run` => **76 archivos, 820/820 OK**.
  - `npm run lint` => OK.
  - `npx tsc --noEmit` => OK.
  - `npm run build` => OK (incluye ruta `/control`).

- [x] Cierre documental S30c:
  - `docs/planes/F10-repuestos-compras-mostrador.md`: S30c marcado ? (estado general + secci?n S30c + nota de implementaci?n/decisiones).
  - `docs/SDD.md`: agregado p?rrafo "Control del taller (S30c)" (endpoints, permiso, promedios desde auditor?a/fallback, atrasadas, filtro accesorios por `accesorios.ver`).
  - `docs/ROADMAP.md`: S30 marcado ? incluyendo S30c (conteos/verificaci?n actualizados a 998/3/297 y 820/820).
  - `graphify update .` ejecutado.

## Falta (siguiente agente)
- [ ] El due?o debe probar en su PC; no commitear.
- [ ] Si se pide seguir roadmap: siguiente fase seg?n `docs/ROADMAP.md` (F11 Finanzas / S31), pero requiere confirmaci?n del due?o (no avanzar sin aprobaci?n).

## Archivos tocados
- `backend/src/PuntoIOS.Application/Features/Control/ControlDtos.cs` (nuevo)
- `backend/src/PuntoIOS.Application/Features/Control/ControlErrores.cs` (nuevo)
- `backend/src/PuntoIOS.Application/Features/Control/Puertos/IControlRepositorio.cs` (nuevo)
- `backend/src/PuntoIOS.Application/Features/Control/Tablero/ObtenerTableroControlHandler.cs` (nuevo)
- `backend/src/PuntoIOS.Application/Features/Control/Consumos/ListarConsumosControlHandler.cs` (nuevo)
- `backend/src/PuntoIOS.Application/Features/Control/Movimientos/ListarMovimientosControlHandler.cs` (nuevo)
- `backend/src/PuntoIOS.Infrastructure/Persistence/ControlRepositorio.cs` (nuevo)
- `backend/src/PuntoIOS.Api/Controllers/ControlController.cs` (nuevo)
- `backend/src/PuntoIOS.Api/Extensions/ServiceCollectionExtensions.cs` (modificado: DI handlers)
- `backend/src/PuntoIOS.Infrastructure/DependencyInjection.cs` (modificado: DI repo)
- `backend/tests/PuntoIOS.UnitTests/Control/ControlHandlersTests.cs` (nuevo)
- `backend/tests/PuntoIOS.IntegrationTests/ControlEndpointTests.cs` (nuevo)
- `frontend/src/features/control/api.ts` (nuevo)
- `frontend/src/features/control/control-page.tsx` (nuevo)
- `frontend/src/features/control/link-control.tsx` (nuevo)
- `frontend/src/features/control/control-page.test.tsx` (nuevo)
- `frontend/src/app/control/page.tsx` (nuevo)
- `frontend/src/components/icono-modulo.tsx` (modificado)
- `frontend/src/app/panel/page.tsx` (modificado)
- `docs/planes/F10-repuestos-compras-mostrador.md` (modificado: S30c ?)
- `docs/SDD.md` (modificado: p?rrafo S30c)
- `docs/ROADMAP.md` (modificado: S30 ? con S30c)
- `docs/planes/PROGRESO-OPENCODE.md` (este archivo)

## Notas / decisiones
- Promedio "recibido ? listo_para_retirar" calculado desde auditor?a (`estado_cambiado`) como pide el plan; si no hay transici?n a recibido se usa `CreadoEn` de la orden (cubre ?rdenes creadas ya recibidas).
- Atrasada: fecha estimada < hoy (Argentina, UTC-3) y estado activo distinto de `listo_para_retirar`/`devolucion_sin_reparar`.
- "Accesorios si tiene el permiso" interpretado como permiso `accesorios.ver` (claim) para incluir movimientos de no-repuestos en `/control/movimientos`.
- Consumos enlazados a orden por motivo exacto `Orden {n}` (formato existente de `ReservasDeRepuestos`). Costo mostrado porque el endpoint es de gesti?n (`control.ver`), no p?blico.
- No se agregaron dependencias ni se tocaron migraciones existentes (S30c no requiere migraci?n).

## Pr?ximo paso concreto
Esperar revisi?n/prueba manual del due?o. No commitear. No avanzar a F11 sin confirmaci?n.

---

## R2 ? Redise?o visual Control del taller (17 dic 2026)

- [x] Le?dos `docs/planes/R2-control-del-taller-diseno.md` y `docs/planes/F10-prompt-opencode.md`.
- [x] `frontend/src/features/control/api.ts`: corregida codificaci?n (UTF-8 sin BOM, sin mojibake). Agregados helpers `COLOR_ESTADO`, `ORDEN_ESTADOS`, `nombreTipoMovimiento`, `esMovimientoSuma`, `nombreTipoProducto`.
- [x] `frontend/src/features/control/control-page.tsx`: redise?o completo seg?n R2.
  - Header tipo consola (`panel-head` + marca + `SessionBar`), `BackLink`, `h1.page-title`, `hero-lead`, resumen con LEDs (activas/atrasadas) y `tabular-nums`.
  - Tabs accesibles (`role=tablist/tab/tabpanel`, `aria-selected/controls`, flechas izq/der, foco visible).
  - Tablero: grilla de tarjetas por t?cnico (nombre, activas, atrasadas en rojo, barra por estado `role=img` + `aria-label` textual, leyenda con puntos de color, promedio 30/90 d?as o "sin datos"; "Sin t?cnico" al final, atenuada/borde punteado). Vac?o con texto del plan.
  - Consumos: filtros Desde/Hasta (toolbar) que se aplican solos al cambiar; resumen por t?cnico (unidades/total) sobre la p?gina cargada con aclaraci?n "en esta p?gina" cuando hay m?s de una; filas tipo `orden-row` con enlace `Orden N` a `/reparaciones/{ordenId}`, detalle producto/variante/SKU, t?cnico/fecha, `cantidad ? costo` y total.
  - Historial: filtros Tipo/Desde/Hasta que se aplican solos; filas con fecha tabular, producto/variante/SKU + chip tipo producto (Repuesto/Accesorio), chip tipo movimiento (suma verde/resta roja), cantidad con signo (+/?) coloreada, "queda N", motivo y usuario.
  - Paginaci?n `pager` (20 por p?gina, "P?gina X de Y") en consumos e historial.
  - Carga: esqueletos (3 tarjetas / 5 filas). Error: `.form-error` con bot?n "Reintentar". Las pesta?as no recargan si ya tienen datos para los mismos filtros (clave por tab+filtros+page).
- [x] `frontend/src/features/control/control-page.test.tsx`: ampliado (4 tests): tablero con tarjetas/barra/aria-label/tabs; navegaci?n por flechas + consumos con enlace a orden + resumen + paginaci?n; filtros de consumos se aplican solos (sin bot?n Filtrar); historial con chips/signo/queda y filtro tipo autoaplicado.
- [x] `frontend/src/app/consola.css`: agregado bloque `/* R2 Control */` al final (tabs segmentadas, tarjetas, barra, leyenda, chips, resumen, skeleton, responsive 390px, `prefers-reduced-motion` y `html[data-animaciones="off"]`).

## Verificaci?n R2 (real)
- `npx vitest run` (frontend): **821/823 OK, 2 fallos preexistentes/no relacionados** (timeouts 5000ms): `src/features/compras/nueva-compra-page.test.tsx` ("busca en repuestos y accesorios...") y `src/features/reparaciones/repuestos-del-presupuesto.test.tsx` ("busca un repuesto del stock..."). `src/features/control/control-page.test.tsx` => **4/4 OK**.
- `npm run lint` (frontend): OK.
- `npx tsc --noEmit` (frontend): OK (sin salida, exit 0).
- `npm run build` (frontend): OK (exit 0; build completo, rutas est?ticas generadas).

## Falta (R2)
- [ ] Prueba manual del due?o en `/control` (desktop y 390px). No commitear.
