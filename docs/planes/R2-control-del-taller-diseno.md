# R2 — Rediseño de Control del taller (/control)

Estado: diseño aprobado por el dueño (17 dic 2026). Solo frontend; el backend de S30c no cambia.

## Por qué
La pantalla funciona pero no se lee de un vistazo: tablas planas, clases CSS que no existen en el proyecto
(`button`, `secondary`, `surface`, `data-table`, `table-wrap`, `eyebrow`, `input`, `field-label`), textos con
codificación rota en `features/control/api.ts` ("RecepciÃ³n", "â€”"), 50 filas fijas sin páginas y el título
metido dentro del `panel-head`. El dueño quiere ver de un vistazo cómo viene cada técnico y adónde va el stock.

## Diseño
- **Encabezado** como las demás páginas del personal (ver `features/compras/compras-page.tsx`): `panel-head`
  con marca + `SessionBar`; debajo `BackLink` "Volver al panel", `h1.page-title` "Control del taller",
  `p.hero-lead` corto, y una línea de estado: "● 14 activas  ● 3 atrasadas" (LED violeta y LED rojo,
  números con `tabular-nums`).
- **Pestañas** `role="tablist"` con tres `role="tab"` (Tablero, Uso de repuestos, Historial de stock),
  `aria-selected`, flechas izquierda/derecha para moverse; estilo de control segmentado (fondo `--surface`,
  la activa con borde `--violet` y brillo `--glow`). Cada panel `role="tabpanel"`.
- **Tablero**: grilla de tarjetas (`repeat(auto-fill, minmax(min(100%, 19rem), 1fr))`), una por técnico, con el
  mismo panel con borde iluminado de `consola.css` (`--panel-fondo`/`--panel-borde`):
  - nombre del técnico (Bricolage), a la derecha "N activas" grande y tabular;
  - si atrasadas > 0: "● N atrasadas" en rojo (`--bad`);
  - **barra por estado**: una barra de 10px de alto, redondeada, partida en segmentos proporcionales a cada
    estado, cada segmento con el color del estado (mismos colores que `.estado-chip[data-estado=…]` en
    `globals.css`: diagnosticando #22c3d6, esperando_aprobacion #e8b04a, aprobado var(--violet), recibido
    #b4aec2, esperando_recepcion #9b95a8, listo_para_retirar #3ccf7a, devolucion_sin_reparar #f0646e). La barra
    tiene `role="img"` y `aria-label` con el detalle en texto;
  - debajo, la leyenda en texto: "Diagnosticando 2 · Aprobado 3" con un punto de color por estado;
  - pie: "Promedio de reparación: 4,2 días (30 días, 5 órdenes) · 5,1 días (90 días)"; "Sin datos" si no hay.
  - La tarjeta "Sin técnico" va última y atenuada (opacidad .75, borde punteado).
  - Vacío: "No hay órdenes activas ni reparaciones terminadas en los últimos 90 días."
- **Uso de repuestos**:
  - filtros en una línea (`toolbar`): Desde, Hasta (input date); se aplican solos al cambiar (sin botón).
  - resumen por técnico arriba: fila de tarjetas chicas "Tomás · 7 unidades · $ 84.000" (agrupado en el
    frontend sobre la página cargada; aclarar "en esta página" si hay más de una página).
  - lista con filas tipo `orden-row`: columna izquierda "Orden 1040" como enlace a `/reparaciones/{ordenId}`,
    cuerpo "Pantalla iPhone 13 · Negro (SKU)" + "Tomás · 12/12 15:30", derecha "2 × $ 30.000" y el total
    en negrita, tabular.
- **Historial de stock**:
  - filtros: Tipo (select con los nombres en español), Desde, Hasta; se aplican solos.
  - filas: fecha y hora a la izquierda (tabular), producto · variante (SKU) + chip chico del tipo de producto
    (Repuesto/Accesorio), chip del tipo de movimiento con color (suma = verde #3ccf7a: ingreso, compra,
    ajuste_positivo, devolucion; resta = rojo #f0646e: venta, ajuste_negativo, anulacion_compra,
    consumo_reparacion), cantidad con signo (+3 verde / −2 rojo), "queda 14", motivo y usuario en `client-meta`.
- **Paginación** en Uso de repuestos e Historial: `pager` existente, 20 por página, con "Página X de Y".
- **Estados de carga/error**: esqueletos suaves (3 tarjetas o 5 filas) mientras carga; error en `.form-error`
  con botón "Reintentar". Las pestañas no recargan si ya tienen datos para los mismos filtros.
- **Textos**: sentence case, nada en mayúsculas sostenidas, sin eyebrows; corregir la codificación de `api.ts`
  (guardar en UTF-8 sin BOM).
- **Celular (390px)**: tarjetas en una columna, pestañas deslizables sin desbordar la página, filas apiladas.
- **Movimiento**: solo transiciones de hover/foco, apagadas con `html[data-animaciones="off"]` y
  `prefers-reduced-motion`.

## Fuera de alcance
Backend, endpoints, permisos, otras pantallas.
