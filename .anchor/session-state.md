# Session state (auto-saved — last known reality)

_Updated: 2026-12-21 20:02:59_  ·  branch: `main`

## Uncommitted changes
```
 M .anchor/session-state.md
 M graphify-out/.graphify_build_state.json
 M graphify-out/.graphify_labels.json.sig
 M graphify-out/.graphify_labels.pending.json
 M graphify-out/GRAPH_REPORT.md
 M graphify-out/graph.html
 M graphify-out/graph.json
 M graphify-out/manifest.json
```

Diff stat:
```
 .anchor/session-state.md                   |  47 +-
 graphify-out/.graphify_build_state.json    |   2 +-
 graphify-out/.graphify_labels.json.sig     |   2 +-
 graphify-out/.graphify_labels.pending.json | 127 ++---
 graphify-out/GRAPH_REPORT.md               | 823 ++++++++++++++---------------
 graphify-out/graph.html                    |   8 +-
 graphify-out/graph.json                    |   2 +-
 graphify-out/manifest.json                 |  72 ++-
 8 files changed, 505 insertions(+), 578 deletions(-)
```

## Recent commits
```
0649e53 Login en iPhone: Google por redirección, dominio propio de Firebase Auth y formulario sin trabarse
0770c51 F12: app instalable, botón Instalar app, indicador de conexión, stock sin internet y fondo de cintas en el catálogo
99abbc6 F12: plan de app instalable, íconos y logo de Punto iOS
d816f07 F11 Finanzas: cuentas, caja diaria, gastos, retiros, transferencias, resumen de ganancias y CSV
07d2a1b Rediseño de Control del taller: tarjetas por técnico, barra por estado, historial con signo y páginas
feecc74 F10 S30c: Control del taller (tablero por técnico, uso de repuestos e historial de stock)
b87cd0c F10 S30b: venta de mostrador (backend, pantalla y pruebas)
07a6851 Permiso de stock mínimo: solo Administrador, Admin2 y Gestión lo ven y lo cambian
```

## Resume
Read `memory/HANDOFF.md` for intent/next-step, then reconcile against the diff above. If HANDOFF.md is older than this checkpoint, trust the diff.
