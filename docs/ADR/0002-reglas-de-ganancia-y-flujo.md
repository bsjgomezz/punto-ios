# ADR-0002 — Ventas, ganancias y flujo de caja sin doble conteo (F11, S33)

**Fecha:** 2026-12-19 · **Estado:** Aceptada (reglas tomadas de `docs/planes/F11-finanzas.md` y SDD §9; queda abierto lo marcado como pendiente)

## Contexto
El libro `movimientos_dinero` (S31/S32) registra toda la plata que entra y sale de cada cuenta: cobros, señas, compras,
gastos, retiros, transferencias, ajustes de caja y sus contraasientos. Si el resumen sumara "ingresos = ventas" y
"egresos = gastos", contaría dos veces la seña (al cobrarla y al vender el celular), tomaría la compra de mercadería como
gasto (y además su costo al venderla) y restaría los retiros personales de la ganancia.

## Decisión
1. **Dos fuentes separadas.** Las **ventas** y el **costo de lo vendido** se leen de los orígenes (orden, venta de
   celular, venta de mostrador, pedido web), nunca del libro. El **libro** da los gastos operativos, los retiros, los
   ajustes de caja y el flujo por cuenta. Así ningún monto pasa por las dos fuentes.
2. **La seña no es venta.** Es ingreso de dinero al cobrarse (aparece en el flujo de la cuenta); la venta se reconoce al
   venderse el celular por su **precio final**, que ya incluye la seña aplicada (una sola vez). La devolución de una seña
   es egreso de dinero, **no gasto**.
3. **Una compra de mercadería no es gasto operativo.** Es costo del inventario: su egreso (si se pagó) aparece en el flujo
   de la cuenta, y el costo entra a la ganancia **solo como costo de lo vendido** cuando la unidad se vende o se consume.
4. **Los retiros personales no reducen la ganancia.** Se informan aparte (`retiros`) y restan del flujo de la cuenta.
5. **Transferencias y ajustes de caja no son ventas ni gastos.** Las transferencias solo mueven plata entre cuentas; los
   ajustes al contar la plata (sobró = ingreso, faltó = egreso, origen `cierre`) se informan aparte, netos (`ajustesDeCaja`).
   El del **primer conteo** (origen `efectivo_inicial`, desde el 23 dic 2026) es el punto de partida: la app no sabía cuánta
   plata había, así que no sobró ni faltó y no entra en `ajustesDeCaja`. Sí aparece en el flujo de la cuenta.
6. **Las ventas anuladas se restan.** Una venta de mostrador anulada no cuenta como venta ni como costo, aunque se haya
   anulado después del período (el resumen de un período pasado puede cambiar al anular); se informa aparte
   (`ventasAnuladas`: cantidad y monto).
7. **Los gastos anulados se excluyen.** Un gasto (o retiro) con contraasiento no se cuenta, aunque la anulación caiga
   fuera del período. El contraasiento sí aparece en el flujo de la cuenta (es un movimiento real del libro).
8. **Fórmulas.** Ganancia bruta = ventas − costo de lo vendido. Ganancia neta = bruta − gastos operativos (origen `gasto`,
   sin anulados). Flujo por cuenta = ingresos y egresos reales del libro en el período; saldo actual = todo el historial.
9. **No se inventan costos: la ganancia se calcula por renglón** (cambiada el 22 dic 2026; antes el monto sin costo quedaba
   dentro de la ganancia y la inflaba). Un renglón (cada accesorio, cada celular) sin costo cargado cuenta como vendido y
   queda **aparte** (`sinCosto`): no suma ni resta en la ganancia; el resto de la venta sí. En las fórmulas de la regla 8,
   ganancia bruta = ventas − sin costo − costo de lo vendido. Costo cero es un costo, no un faltante.
   - **Monto sin costo de una venta:** si les falta a todos sus renglones, lo cobrado entero. Si no, la suma de los importes
     de los renglones a los que les falta, con tope en lo cobrado. La diferencia entre lo cobrado y la suma de los renglones
     (un descuento o un extra) queda del lado de la ganancia.
   - **Reparaciones:** el cobro no se reparte por repuesto. Si a algún repuesto usado le falta el costo, el cobro entero va
     aparte y los costos que sí tiene tampoco cuentan (si no, daría una pérdida que no existe). Sin repuestos del stock no
     tiene costo y cuenta completa.
   - Hay una sola cuenta (`CuentaDeVenta`) para el resumen y para Ventas. Sigue la advertencia `costo_faltante` por fuente
     con la cantidad de renglones. Cambia cómo se ven los períodos pasados, no los datos: no hay migración.
   - A la venta de un celular se le puede completar el costo después, **una sola vez** (ver Consecuencias).
10. **Días de Argentina** (UTC−03:00, sin horario de verano): el período es de `desde` a `hasta` inclusive, hasta 366 días.
    Cada venta cae en el día de su fecha de reconocimiento; cada gasto, en el día de su fecha.

11. **Lo que se paga por un equipo o su arreglo no es gasto** (23 dic 2026). Su egreso (orígenes `compra_celular` y
    `arreglo_celular`) aparece en el flujo de la cuenta y aparte, neto, en `pusisteEnEquipos`; el costo entra a la ganancia solo al
    vender el equipo, como la compra de mercadería (regla 3). Cuánta plata se puso no cambia el costo: en un canje puede ser menos.
12. **Una entrega deshecha no es venta** (23 dic 2026). Lo cobrado vuelve con un contraasiento de hoy y la venta deja de contar, también
    en un período pasado (como en la regla 6). Si se entrega de nuevo cuenta esa, con su fecha y su monto, una sola vez.

## Cada fuente y su costo (modelo real al 19 dic 2026, con el costo en las líneas de mostrador y pedidos web)
| Fuente (`fuente`) | Se reconoce | Venta | Costo de lo vendido |
|---|---|---|---|
| Reparación (`reparacion`) | al entregar (`ordenes_reparacion.entregado_en`) | `monto_cobrado` (0 si no se cobró) | repuestos del stock consumidos al terminar: movimientos de stock `consumo_reparacion` con motivo "Orden N", cantidad × `costo_unitario` del movimiento (el costo promedio de la variante en ese momento). Sin costo en el movimiento → ítem sin costo |
| Venta de celular (`venta_celular`) | al vender (`ventas_celular.vendida_en`), sin las que salieron de un pedido (`pedido_id`) | `precio_final` (incluye la seña aplicada) | `costo_total_snapshot` (compra + gastos de reacondicionamiento, copiado al vender o completado después, una sola vez). Null → ítem sin costo |
| Mostrador (`mostrador`) | al registrar (`ventas_mostrador.registrada_en`), sin las anuladas | `total` | cantidad × `CostoUnitario` de cada línea (copia del costo de la variante —el costo promedio del inventario, S29b— al registrar la venta). Línea sin costo (null) → ítem sin costo |
| Pedido web (`pedido_web`) | al entregar (`pedidos_tienda.entregado_en`, estado entregado) | monto cobrado al entregar (ingreso `pedido_web` del libro); si se entregó antes de S31 y no tiene cobro, el `total` del pedido | cantidad × `CostoUnitario` de cada línea (copia del costo de la variante al **entregar**, que es cuando se descuenta el stock; un pedido pendiente o preparado no tiene costo), más el `costo_total_snapshot` de cada celular del pedido. Línea o celular sin costo (null) → ítem sin costo |

Lo que **no** es venta ni costo: señas (cobradas, devueltas o retenidas), compras de mercadería, gastos de
reacondicionamiento de celulares (entran al costo del celular al venderlo), transferencias, ajustes de caja, efectivo inicial,
retiros.

## Consecuencias
- El resumen nunca contradice al libro: el libro es la verdad del dinero; las ventas y costos, la de los orígenes.
- **Celulares vendidos por un pedido web (22 dic 2026).** Su venta y su costo cuentan en `pedido_web` y no en
  `venta_celular`, porque la fuente es la del ingreso del libro: al entregar se escribe un solo `pedido_web` por lo cobrado,
  que ya incluye el equipo. Sumar además su `precio_final` contaría la misma plata dos veces.
- **Costo en las líneas (migración `CostoEnLineasDeVenta`, 19 dic 2026).** Cada línea de venta de mostrador y de pedido
  web guarda `CostoUnitario` (nullable, dentro del JSON `items`): la copia del costo de la variante (`VarianteDeProducto.Costo`,
  el costo promedio ponderado que mantienen las compras, el mismo que usa el inventario y el consumo de repuestos de S30)
  en el momento de vender (mostrador) o de entregar (pedido web), con la variante bloqueada. Es un snapshot: una compra
  posterior que cambia el promedio no cambia ventas pasadas. Si la variante no tiene costo la línea queda en null y sigue
  la regla 9 (`costo_faltante`). El costo es interno: no viaja en los DTOs de la venta ni del pedido.
- **Histórico aproximado.** La migración rellenó las ventas de mostrador y los pedidos web **entregados** anteriores con
  el costo promedio **actual** de la variante (el del día de la migración, no el del día de la venta), solo donde la
  variante tenía costo; el resto quedó en null y el resumen lo sigue advirtiendo. La ganancia de períodos anteriores a la
  migración es, por eso, una aproximación. Un ítem que ya tenía costo no se toca (la migración puede repetirse).
- **Pendiente:** los repuestos "a comprar" de un presupuesto (sin variante del stock) no entran al costo de lo vendido; si
  se pagan como gasto (p. ej. "Insumos") ya restan en la neta. **Pendiente:** la seña retenida (el cliente no compró) queda
  como ingreso de dinero y no como venta.
- **Sección Ventas (22 dic 2026).** Usa estas mismas ventas, costos y cuenta por renglón (regla 9), sin reparaciones. Las dos
  cuentas coinciden al centavo, por día y por período: lo vendido, el costo y lo que queda sin costo en Ventas son los del
  resumen menos los de reparaciones. Solo cambia qué cuenta la cantidad de `sinCosto`: ventas en Ventas, renglones en el
  resumen.
- **Costo de un celular ya vendido (22 dic 2026).** Un celular vendido sin costo admite cargar su costo de compra y sus
  gastos, y "Recalcular ganancia" los copia en su venta (a mano o de un pedido web) con la regla de siempre: compra +
  gastos, null sin costo de compra. Se completa una sola vez: una venta que ya tiene costo, aunque sea cero, no cambia por
  ningún camino, y sus costos quedan cerrados. Cargar el costo sin recalcular no cambia ningún número. El costo cuenta en el
  día en que se vendió, así que el resumen de un período pasado puede cambiar, como al anular (regla 6). No escribe en el
  libro ni toca la caja: la plata ya había entrado. Queda en la auditoría del celular (`ganancia_recalculada`) con el costo y
  la ganancia, que se ven solo con `celulares.ver_costos`. Los accesorios vendidos sin costo quedan afuera.
- Contrato del endpoint: SDD §9 ("Resumen y exportación").
