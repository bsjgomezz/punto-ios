# Sección Ventas — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Que el dueño vea en `/ventas` qué se vendió en el local y por la web, cuánto ganó por período y por día, y cuánto llevaba ganado antes y después de cada venta.

**Architecture:** Dos lecturas nuevas bajo `/finanzas/ventas` que reutilizan las consultas del resumen financiero (una sola definición de qué es una venta y su costo). El período devuelve totales y una serie por día; el día devuelve sus ventas en orden con el acumulado, calculado en el servidor. Sin tablas ni migraciones. La pantalla es una página propia con un gráfico SVG de barras apiladas.

**Tech Stack:** ASP.NET Core 10, EF Core/Npgsql, xUnit + Testcontainers; Next.js 16.4.5, React 19.3, Vitest + Testing Library.

**Spec:** `docs/superpowers/specs/2026-12-22-seccion-ventas-design.md`

## Global Constraints

- Sin dependencias, migraciones ni permisos nuevos. Permiso: `finanzas.ver` (403 sin él; la pantalla y el acceso del panel no aparecen).
- **Una sola definición de venta y costo:** la del ADR-0002 y `ResumenFinancieroRepositorio`. No se copian consultas: se comparten. `GET /finanzas/resumen` no cambia ni un número.
- **Canales:** `locales` = fuentes `mostrador` + `venta_celular`; `web` = `pedido_web`; `todas` = las tres. Reparaciones afuera.
- **Venta con costo completo:** todas sus líneas de costo tienen costo. **Ganancia de la venta** = monto − suma de costos. Si a una línea le falta: `costo` y `ganancia` null, `costoFaltante` true; suma a Vendido, no suma a Costo ni a Ganancia.
- Período: `Vendido` = todas las no anuladas; `Costo` = costo de las ventas con costo completo; `Ganancia` = ganancia de esas mismas ventas; `sinCosto` = { cantidad, monto } de las otras. Siempre `Vendido − SinCosto.Monto − Costo = Ganancia`.
- Anuladas: no aparecen en totales, serie, lista ni acumulado.
- Días de Argentina con `RangoDelReporte` (mismos 400; hasta 366 días).
- Orden del día: por hora y, a igual hora, por fuente e id (estable). El acumulado respeta el canal pedido.
- Los DTO no llevan IMEI, número de serie ni datos del cliente.
- La ganancia puede ser negativa: se muestra con signo y nunca rompe el gráfico.
- Código, textos y commits en español; UI en voseo y sentence case. Dinero con `formatearMonto`.
- Contrato JSON en camelCase, como el resto de la API.

## Review Focus

1. **Números que no coinciden con Finanzas** (mismo período y fuentes) → Tarea 1, `Los_totales_coinciden_con_el_resumen`.
2. **Un iPhone vendido por la web contado dos veces** (como celular y como pedido) → Tarea 1.
3. **Venta sin costo mostrada como ganancia total**, o acumulado que salta por ella → Tareas 1 y 2.
4. **Venta de las 23:30 o 00:10 en el día equivocado** (UTC−3) → Tarea 1.
5. **Cambiar rápido de período, canal o día y ver la respuesta vieja**, o quedar elegido un día que ya no está en el período → Tarea 2.

---

### Task 1: Backend — ventas del período y del día

**Tier:** careful

**Files:**
- Create: `backend/src/PuntoIOS.Application/Features/Finanzas/Ventas/VentasDelNegocio.cs`
- Modify: `IResumenFinancieroRepositorio.cs`, `ResumenFinancieroRepositorio.cs`, `backend/src/PuntoIOS.Api/Controllers/FinanzasController.cs`, `ServiceCollectionExtensions.cs`, `docs/ADR/0002-reglas-de-ganancia-y-flujo.md` (una línea: cómo trata esta sección las ventas sin costo y por qué puede diferir de la ganancia bruta), `docs/SDD.md`
- Test: `backend/tests/PuntoIOS.UnitTests/Finanzas/VentasDelNegocioTests.cs`, `backend/tests/PuntoIOS.IntegrationTests/VentasDelNegocioEndpointTests.cs`

**Interfaces (Produces):**
- `GET /api/v1/finanzas/ventas?desde&hasta&canal` → `VentasDelPeriodoDto { desde, hasta, canal, vendido, costo, ganancia, cantidad, sinCosto: { cantidad, monto }, serieDiaria: [{ fecha, vendidoLocales, vendidoWeb, ganancia, cantidad, sinCosto }] }`. La serie trae todos los días del rango; `sinCosto` del día es la cantidad.
- `GET /api/v1/finanzas/ventas/dia?fecha&canal` → `VentasDelDiaDto { fecha, canal, vendido, ganancia, ventas: [VentaDelDiaDto] }`, `VentaDelDiaDto { id, fuente, canal, numero, descripcion, fecha, monto, costo, ganancia, costoFaltante, gananciaAntes, gananciaDespues, celularId }`. `id` es el de la venta de mostrador, la venta de celular o el pedido; `celularId` solo en `venta_celular`; `numero` "V-000045" / "PED-000012" / null en celulares.
- `descripcion`: celular → `NombreComercial`; mostrador y pedido → los productos, celulares primero, "iPhone 13 128 GB Azul, Funda de silicona × 2".
- `canal` ausente = `todas`; otro valor → 400 `canal_invalido`. Sin fecha → 400 `rango_obligatorio`.
- En una venta sin costo `gananciaDespues == gananciaAntes`.

- [ ] Pruebas unitarias del cálculo (primero, fallando): totales y `sinCosto`; invariante de Global Constraints; acumulado por canal; sin costo no mueve el acumulado; ganancia negativa; orden estable a igual hora; día sin ventas.
- [ ] Integración: `Los_totales_coinciden_con_el_resumen` (con todo el costo cargado, vendido y costo por canal = suma de esas fuentes en `/finanzas/resumen`, con mostrador, celular a mano con seña, pedido con iPhone y accesorio cobrado con descuento, una anulada y una reparación); iPhone web una sola vez y en Web; 23:30 y 00:10 de Argentina; anulada ausente; suma de los días = período; 403 sin permiso; sin IMEI ni cliente; canal y rango inválidos.
- [ ] Implementar; la lista del día describe en una consulta por fuente, no una por venta.
- [ ] Suites completas y commit: "Ventas: totales por periodo y ventas del dia con su acumulado".

### Task 2: Frontend — página Ventas

**Tier:** heavy · **Depende de:** contrato de la Tarea 1

**Files:**
- Create: `frontend/src/app/ventas/page.tsx`, `frontend/src/features/ventas/{api.ts,ventas-page.tsx,grafico-ventas.tsx,ventas-del-dia.tsx,link-ventas.tsx}` y sus pruebas
- Modify: `frontend/src/app/panel/page.tsx` (acceso antes de Finanzas), `frontend/src/components/icono-modulo.tsx` (`ventas`), `frontend/src/app/consola.css` (prefijo `ven-`)

**Pantalla (de arriba abajo):**
```
Ventas
Qué vendiste y cuánto te dejó.
( Todas )( Locales )( Web )      ( Hoy )( 7 días )( Este mes )( Elegir fechas )
┌ Ganancia neta ─────────────────────────────┐
│ $ 585.500         Del 1 al 22 de dic        │
│ Vendido $ 2.080.000   Costo $ 1.494.500     │
│ No descuenta alquiler ni otros gastos.      │
└─────────────────────────────────────────────┘
⚠ 2 ventas por $ 40.000 sin costo cargado: no suman a la ganancia.
┌ Ventas por día ─ ■ Locales ■ Web ──────────┐
│  barras apiladas, el día elegido resaltado  │
└─────────────────────────────────────────────┘
┌ Vie 5 de dic ───────────── ‹ anterior · siguiente › ┐
│ 3 ventas · Vendido $ … · Ganancia $ …               │
│ 10:12 Funda × 2          Local   $ 30.000  + $ 9.000 │
│ 16:40 iPhone 13 128 GB   Web    $ 850.000 + $ 230.000│
│   ▾ Antes de esta venta llevabas $ 9.000 (en Todas)  │
│     Esta venta dejó $ 230.000                        │
│     Quedaste en $ 239.000          Ver pedido PED-12 │
└──────────────────────────────────────────────────────┘
```
- Arranca en Este mes, Todas y el último día con ventas elegido. Con Hoy no hay gráfico (es un solo día): directo la lista.
- Canal y período son grupos de botones con `aria-pressed`, de 44 px de alto; en 390 px no se cortan ni generan scroll horizontal.
- Gráfico: SVG propio de barras apiladas (locales y web, dos colores que se distingan entre sí y contra el fondo; leyenda y borde o separación para no depender solo del color). Pasar el dedo o el mouse muestra día, vendido y ganado; tocar elige el día. Con muchos días las barras no bajan de 3 px y la zona tocable es toda la columna. Flechas mueven, Enter elige. Tabla equivalente para lector de pantalla, como `grafico-serie-diaria.tsx`; se reutilizan `escalaDelEje`, `diaCorto` y `diaLargo`.
- Los botones "Día anterior" y "Día siguiente" saltan al día con ventas más cercano.
- Venta: botón que despliega (`aria-expanded`). Sin costo: "Sin costo cargado" en lugar de la ganancia y, al abrir, "No suma a la ganancia porque no tiene costo cargado." Enlaces según permiso: `/pedidos/{id}` (`pedidos.ver`), `/celulares/{celularId}` (`celulares.ver`), `/mostrador?venta={id}` (`ventas_mostrador.registrar`, Tarea 3).
- Vacío: "No hubo ventas en este período." y, por canal, "No hubo ventas web en este período.". Error con Reintentar; sin conexión, el aviso que ya usa el panel.
- Cambiar canal conserva período y día; cambiar período elige el último día con ventas del nuevo. Una respuesta vieja nunca pisa a la nueva.

- [ ] Pruebas de cada punto de arriba (primero, fallando), implementación, suites completas, y revisión a 390 y 1280 px con datos: mes normal, 366 días, un solo día, sin ventas, ganancia negativa, sin costo, montos de 8 cifras.
- [ ] Commit: "Ventas: pagina con grafico por dia y ganancia antes de cada venta".

### Task 3: Ver la venta de mostrador desde Ventas

**Tier:** medium · **Depende de:** Tarea 2

**Files:** `frontend/src/features/mostrador/mostrador-page.tsx` y su prueba

- `/mostrador?venta={id}` muestra esa venta (con los datos y acciones que ya tiene en la lista) aunque no esté en la primera página; id inexistente: "No encontramos esa venta." y la pantalla sigue usable. Sin el parámetro, todo igual que hoy.
- [ ] TDD y commit: "Mostrador: abrir una venta desde la seccion Ventas".

### Task 4: Verificación completa

**Tier:** medium · **Depende de:** todas

- [ ] Suites completas de backend y frontend, recorrido con API y base reales comparando Ventas con Finanzas al peso, `docs/ROADMAP.md`, y commit "Ventas: documentacion y verificacion".
