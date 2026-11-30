# Progreso OpenCode — Fase 8c
Última actualización: 2026-11-30 00:44
Etapa actual: B (FINALIZADA — frenar antes de C/D/E)
## Hecho
- [x] Etapa A (S23.6) completa: backend y frontend, migración `CuentasDeCliente`, sesión, cuentas de cliente, promoción a personal, guardias y pruebas. Verificada: backend 889/889; frontend 447/447; lint y tsc exit 0.
- [x] Etapa B (S23.7) completa: `roles.gestionar`, grupos de permisos, dominio `Rol`, migración `GestionDeRoles` (nombre normalizado + `xmin`), endpoints y auditoría, protecciones y conflictos, pantalla `/roles` con editor, solo lectura, bloqueo de Administrador, eliminación y conflictos; Reparaciones ya no depende del nombre del rol. Verificada: backend 905/905; frontend 462/462; lint y tsc exit 0.
- [x] Documentación al día: `docs/ROADMAP.md`, `docs/SDD.md` (§3 y §3bis), `docs/planes/PROGRESO-OPENCODE.md`, reporte final `docs/planes/F8c-AB-reporte.md`; `graphify update .` ejecutado tras cada etapa.
- [x] Sin commit/push; sin tocar `.env`, `.env.local`, `antes-flujo.dump` ni PNG (verificado en `git status`).
## Falta
- [ ] Nada de este encargo. No iniciar C, D ni E: Claude las planifica tras revisar el reporte.
## Estado de pruebas
backend: `dotnet test -c Release --nologo -v:q` 905/905 (690 unitarias, 3 arquitectura, 212 integración; 3 avisos MSB3277 preexistentes); frontend: `npx vitest run --reporter=dot` 462/462 (43 archivos), `npm run lint` exit 0, `npx tsc --noEmit` exit 0. Todas ejecutadas por OpenCode el 2026-11-30.
## Problemas / decisiones que tomé / preguntas para Claude
- Detalle completo de desvíos, decisiones y preguntas en `docs/planes/F8c-AB-reporte.md`.
- Principales preguntas: cuenta sin email (422 al promover), `roles.gestionar` no concedido a Admin2, unificación de rótulos de permisos, fallback a `/panel` si falla `/sesion` tras el ingreso.
- `graphify update .` avisó que los cambios semánticos de docs necesitarían `/graphify --update` (no ejecutado).
