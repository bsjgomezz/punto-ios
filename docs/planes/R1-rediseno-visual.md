# R1 — Rediseño visual: "Consola del taller"

Estado: terminado (diciembre 2026). Si aparece una pantalla que desentona, usar las mismas clases y tokens de `src/app/consola.css`.
Alcance: **solo estética**. No cambia lógica, endpoints, textos funcionales ni tests de comportamiento.

## Idea

La parte pública ya tiene su mundo: la grilla digital 3D violeta (`components/fondo-digital`). El panel del personal
hoy es una columna de texto sobre fondo liso. El rediseño lleva el mismo ADN al panel, pero en versión "banco de
trabajo": quieto, legible, para usar ocho horas por día.

- **Fondo del panel**: grilla de puntos fina, como una alfombra de corte o una placa de circuito, con un resplandor
  violeta arriba. Sin animación (es pantalla de trabajo).
- **Superficies**: paneles oscuros con un borde de 1px que es un degradé (más claro arriba) y un brillo interior suave.
  Jerarquía por profundidad, no por color: fondo → superficie → superficie elevada.
- **Indicadores tipo LED**: los estados (chips de orden, reservas, stock) llevan un punto luminoso del color del
  estado. Es el único lugar donde se usa brillo de color.
- **Números**: códigos de orden, montos, IMEI y fechas con `font-variant-numeric: tabular-nums`.
- **Tipografía**: se mantienen Bricolage Grotesque (títulos) y Figtree (texto). Nada de mayúsculas sostenidas en
  etiquetas, nada de flechas "→" agregadas a botones.

## Tokens (en `src/app/globals.css`, `:root`)

| Token | Valor | Uso |
|---|---|---|
| `--bg` | `#0c0a14` | fondo general |
| `--surface` | `#171324` | tarjetas, tablas, formularios |
| `--surface-2` | `#201a31` | elevado: hover, diálogos, campos |
| `--line` | `#2f2742` | bordes |
| `--line-hi` | `#4a3d6b` | borde superior iluminado |
| `--text` | `#efeaf8` | texto |
| `--muted` | `#a59cbd` | texto secundario |
| `--violet` / `--violet-strong` | `#a07bff` / `#7c4dff` | acento |
| `--ok` `--bad` `--warn` | se mantienen | estados |
| `--glow` | `0 0 0 1px rgb(160 123 255 / .35), 0 8px 30px -8px rgb(124 77 255 / .55)` | foco y botón principal |
| `--radius` / `--radius-sm` | `14px` / `9px` | tarjetas / controles |

## Etapas

1. **Plan y prompt para OpenCode** (este archivo y `R1-prompt-opencode.md`). ✅
2. ✅ **Base global** (en `src/app/consola.css`, importado después de globals.css): tokens nuevos, fondo de grilla de puntos para todo lo que no sea `.cat-pagina`, botones
   (`.btn`, `.btn-quiet`, `.link-button`), campos (`.field input/select/textarea`, `.search`), `.board`,
   listas (`.client-row`, `.orden-row`, `.pedido-row`), `.estado-chip` con LED, `.pager`, `.toolbar`, diálogos.
   Solo CSS.
3. ✅ **Inicio del panel** (`src/app/panel/page.tsx` + `Link*` de cada sección): la columna de enlaces pasa a una grilla
   de "módulos" con ícono SVG propio por sección (2–3 columnas en escritorio, 1 en celular), saludo y fecha arriba.
   Los `Link*` condicionales por permiso deben seguir funcionando igual (mismo `href`, mismo texto).
4. ✅ **Encabezado del personal**: `.panel-head` como barra fija translúcida (backdrop-filter) con la marca, un enlace
   "Panel" y `SessionBar`. Cada página del personal ya la usa: solo CSS + ajustar márgenes.
5. ✅ **Listados** (filas como tarjetas, colores de estado de celulares, accesorios y pedidos, filtros alineados): Reparaciones, Clientes, Celulares, Accesorios, Pedidos, Reservas, Usuarios, Roles,
   Notificaciones. Filas como tarjetas finas con hover elevado, columnas alineadas, números tabulares.
6. ✅ **Fichas y formularios**: cada `section.history`, cada `.client-form` y cada `.detail-list` suelta es un panel con título marcado; en el celular los datos se apilan. Revisadas con capturas: orden, cliente, celular, accesorio, pedido, usuarios, roles, reservas. También revisados: recibir equipo, presupuesto con ítems y el informe de "No realizarlo". Los controles sin clase propia toman el estilo de los campos (`:where(main) :where(select, textarea, input…)`), y las tablas anchas tienen fundido en el borde en el celular.
   cliente, celular, accesorio, pedido. Formularios en paneles con secciones.
7. ✅ **Parte pública** (inicio, tienda, Solicitá tu reparación y Seguimiento revisados con datos reales: sin cambios necesarios): revisar que siga coherente con los tokens nuevos (no rehacerla: ya fue pulida).
8. ✅ **Verificación**: `npx vitest run`, `npm run lint`, `npx tsc --noEmit`, `npm run build`, capturas a 1440 y 390 px.

## Reglas para quien siga

- No cambiar textos que los tests buscan (`getByRole`, `getByText`). Si un test se rompe por estructura, arreglar el
  markup, no el test, salvo que el test dependa de una clase CSS.
- Respetar `html[data-animaciones="off"]` y `prefers-reduced-motion`: ninguna transición nueva sin cubrirlas.
- Contraste AA mínimo en texto. Foco visible en todo control.
- No commitear: el usuario hace los commits.
