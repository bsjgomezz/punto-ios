# Plata: una sola cuenta (panel simple, parte 3)

El usuario pidió seguir sin consultarle (22/12/2026). Lo ve antes de subirlo. Partes 1 y 2: `2026-12-22-panel-simple-design.md`,
`2026-12-22-vender-design.md`.

## Para qué

Ventas y Finanzas muestran dos ganancias distintas del mismo día, con palabras de contador. El equipo no sabe de finanzas. Tiene que
abrir una pantalla y leer: **vendiste, te costó, gastaste, te quedó.**

## Regla de ganancia, una sola para todo

- La unidad es el **renglón** (cada accesorio, cada celular), no la venta entera. Un renglón sin costo cargado cuenta como vendido
  y queda **aparte** ("sin costo cargado"): ni suma ni resta a lo que quedó. El resto de la venta sí da ganancia.
- `Te quedó = Vendido − Sin costo cargado − Costo − Gastos`. En Ventas (sin gastos): `Ganancia = Vendido − SinCosto − Costo`.
- **Monto sin costo de una venta:** si a todos sus renglones les falta, la venta entera. Si no, la suma de los renglones a los que
  les falta, con tope en lo cobrado. La diferencia entre lo cobrado y la suma de los renglones queda del lado de la ganancia.
- **Reparaciones:** el cobro no se reparte por repuesto. Si a algún repuesto usado le falta el costo, el cobro entero va aparte.
  Una reparación sin repuestos del stock no tiene costo y cuenta completa, como hoy.
- Anuladas, señas, compras, retiros, ajustes y días: igual que hoy (ADR-0002). Cambia solo la regla 9 (y la nota de "Sección Ventas").
- Cambia cómo se ven períodos pasados, no los datos: no hay migración.

## API (todo aditivo salvo la regla nueva)

- `GET /finanzas/resumen`: suma `sinCosto: { cantidad, monto }` (renglones) y `sinCostoPorFuente` (como `ventas`).
  `gananciaBruta`, `gananciaNeta` y la ganancia de la serie usan la regla nueva. `advertencias` sigue, con el texto corregido.
- `GET /finanzas/ventas`: `sinCosto.cantidad` = ventas con algún renglón sin costo; `sinCosto.monto` = la regla nueva.
  Siempre `vendido − sinCosto.monto − costo = ganancia`.
- `GET /finanzas/ventas/dia`: con `costoFaltante`, `costo` y `ganancia` llevan la parte conocida, y `montoSinCosto` lo que quedó
  aparte; si no se conoce nada, `costo` y `ganancia` siguen null. El acumulado suma la parte conocida.
- **Las dos cuentas tienen que coincidir al centavo:** resumen.ventas − reparaciones = ventas.vendido, y lo mismo costo y sin costo.

## Pantallas

La sección **Plata** queda en tres pestañas: **Caja** `/caja`, **Cuánto quedó** `/finanzas`, **Gastos** `/finanzas/gastos`. `/ventas`
lleva a `/finanzas` (enlaces guardados). Mismos permisos.

**Cuánto quedó**, de arriba a abajo:
1. **Período** en botones: Hoy, 7 días, Este mes, Mes pasado, Elegir fechas. Uno solo para toda la pantalla.
2. **La cuenta**, como un ticket de caja que se suma de arriba a abajo: Vendiste; − Te costó; − Gastaste; y, solo si hay, − Sin costo
   cargado; línea; **Te quedó**, grande. Si es negativo: "Te faltó", con el monto. Una línea corta explica cada renglón ("Lo que
   pagaste por lo que vendiste", "Alquiler, luz y otros gastos"). "Gastaste" abre Gastos.
3. Si hay sin costo: qué son y cómo se arregla, en palabras simples. Los celulares tienen "Cargar costo" (como hoy en Ventas). De los
   accesorios se dice que conviene cargarles el costo para las próximas ventas.
4. **De dónde salió:** Reparaciones, En el local, Por la web; cada una con vendido y lo que dejó. En el local = celulares +
   mostrador. Suman exactamente la cuenta antes de los gastos.
5. **Venta por venta:** el gráfico interactivo y la lista del día que hoy están en Ventas, con el filtro Todas / En el local / Por la
   web. Aclara que las reparaciones no están en esta lista. Conserva "cuánto se había ganado antes de esa venta". Un renglón sin costo
   se dice en su venta, sin tapar la ganancia del resto.
6. **Más detalle**, cerrado al entrar: dónde está la plata (saldo de cada cuenta), gastos por categoría, retiros y ajustes de caja, ventas
   anuladas, descargar la planilla.

- Palabras prohibidas en la pantalla: ganancia neta, bruta, operativos, flujo, fuente, costo de lo vendido, CSV.
- El gráfico "ventas y gastos por día" de Finanzas desaparece: queda uno solo, el interactivo.
- Cambiar de período o de filtro nunca mezcla números de dos pedidos. Con error en una parte, la otra se ve igual.
- Servidor anterior (sin `sinCosto`): se toma como cero; no se rompe.

## Fuera de alcance

Completar el costo de accesorios ya vendidos, presupuestos o metas, comparar períodos.
