# Session state (auto-saved — last known reality)

_Updated: 2026-12-19 22:41:07_  ·  branch: `main`

## Uncommitted changes
```
 M .anchor/session-state.md
 M frontend/next.config.ts
 M frontend/public/sw.js
 M frontend/src/features/auth/auth-errors.ts
 M frontend/src/features/auth/auth-provider.test.tsx
 M frontend/src/features/auth/auth-provider.tsx
 M frontend/src/features/auth/login-form.test.tsx
 M frontend/src/features/auth/login-form.tsx
 M frontend/src/lib/firebase/client.ts
 M graphify-out/.graphify_build_state.json
 M graphify-out/.graphify_labels.json.sig
 M graphify-out/.graphify_labels.pending.json
 M graphify-out/GRAPH_REPORT.md
 M graphify-out/graph.html
 M graphify-out/graph.json
 M graphify-out/manifest.json
?? frontend/src/features/auth/ingreso-google.ts
?? frontend/src/features/pwa/sw.test.ts
?? frontend/src/lib/firebase/client.test.ts
```

Diff stat:
```
 .anchor/session-state.md                          | 119 +--
 frontend/next.config.ts                           |  10 +
 frontend/public/sw.js                             |   8 +
 frontend/src/features/auth/auth-errors.ts         |   1 +
 frontend/src/features/auth/auth-provider.test.tsx | 257 ++++++-
 frontend/src/features/auth/auth-provider.tsx      |  90 ++-
 frontend/src/features/auth/login-form.test.tsx    | 123 +++-
 frontend/src/features/auth/login-form.tsx         | 126 +++-
 frontend/src/lib/firebase/client.ts               |  34 +-
 graphify-out/.graphify_build_state.json           |   2 +-
 graphify-out/.graphify_labels.json.sig            |   2 +-
 graphify-out/.graphify_labels.pending.json        | 125 ++--
 graphify-out/GRAPH_REPORT.md                      | 841 ++++++++++++----------
 graphify-out/graph.html                           |   8 +-
 graphify-out/graph.json                           |   2 +-
 graphify-out/manifest.json                        | 540 +++++++++-----
 16 files changed, 1537 insertions(+), 751 deletions(-)
```

## Recent commits
```
0770c51 F12: app instalable, botón Instalar app, indicador de conexión, stock sin internet y fondo de cintas en el catálogo
99abbc6 F12: plan de app instalable, íconos y logo de Punto iOS
d816f07 F11 Finanzas: cuentas, caja diaria, gastos, retiros, transferencias, resumen de ganancias y CSV
07d2a1b Rediseño de Control del taller: tarjetas por técnico, barra por estado, historial con signo y páginas
feecc74 F10 S30c: Control del taller (tablero por técnico, uso de repuestos e historial de stock)
b87cd0c F10 S30b: venta de mostrador (backend, pantalla y pruebas)
07a6851 Permiso de stock mínimo: solo Administrador, Admin2 y Gestión lo ven y lo cambian
9c3aef1 S30a: frontend del presupuesto con repuestos del stock y arreglo de la bandeja de notificaciones
```

## Resume
Read `memory/HANDOFF.md` for intent/next-step, then reconcile against the diff above. If HANDOFF.md is older than this checkpoint, trust the diff.
