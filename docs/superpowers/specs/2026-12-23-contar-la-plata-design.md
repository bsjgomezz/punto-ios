# Contar la plata (reemplaza abrir y cerrar la caja)

Aprobado por el usuario el 23/12/2026: cobra una sola persona, no hay turnos. No hay datos reales cargados (solo usuarios), así que no se
conservan las cajas viejas.

## Reglas

- No hay nada que abrir ni cerrar. **Lo que tiene que haber** en el cajón es siempre el saldo de la cuenta de efectivo en el libro.
- **Contar** es escribir cuánta plata hay. Queda guardado: cuánto tenía que haber, cuánto había, la diferencia, quién, cuándo y una
  nota opcional (hasta 300). La nota nunca es obligatoria.
- Con diferencia se anota un ajuste en el libro (sobró = ingreso, faltó = egreso, categoría "Ajuste de caja") y el saldo queda igual a lo
  contado. La próxima cuenta arranca desde ahí. El ajuste no cambia lo que quedó de ganancia: va aparte, como hoy (ADR-0002).
- **La primera cuenta** es el punto de partida: la app no sabía cuánta plata había, así que no sobra ni falta. Su ajuste lleva otro
  origen (`efectivo_inicial`, categoría "Efectivo inicial") y no entra en `ajustesDeCaja`.
- **Cobros mientras se cuenta:** quien cuenta manda lo que la pantalla le mostró. Si cambió, no se guarda y se le muestra lo nuevo para
  que revise. Un cobro en curso y una cuenta no se cruzan: la cuenta bloquea la fila de la cuenta de efectivo y los movimientos la
  comparten (orden del proyecto: la caja siempre al final).
- Una cuenta guardada no se edita ni se borra: si estuvo mal, se cuenta otra vez.
- Permiso `caja.operar`, sin cambio de quién lo tiene. Texto nuevo: "Ver el efectivo del local y contar la plata".

## Datos (migración)

Tabla nueva `conteos_de_efectivo` (local, cuenta, esperado, contado, diferencia, es_inicial, nota, usuario, fecha). Se van `cajas_diarias` y
`movimientos_dinero.caja_id`. Los movimientos ya escritos no se tocan. El Down recrea la estructura vacía.

## API (reemplaza `/finanzas/caja`)

- `GET /finanzas/efectivo` → `{ tieneQueHaber, ultimoConteo: Conteo | null, entro, salio, movimientos: [...], cantidadDeMovimientos }`.
  `entro`, `salio` y `movimientos` (el más nuevo primero, hasta 200; mismo formato que hoy) son los de después del último conteo, sin su
  ajuste; sin conteo, todos. Siempre `ultimoConteo.contado + entro − salio = tieneQueHaber`.
- `POST /finanzas/efectivo/conteos` `{ contado, esperado, nota? }` → 201 `Conteo`. 400 `efectivo_contado_invalido`, `nota_invalida`; 409
  `cambio_el_efectivo` con `tieneQueHaber`; 409 `cuenta_efectivo_inexistente`. Doble envío igual y simultáneo: queda uno solo.
- `GET /finanzas/efectivo/conteos?page=&pageSize=` → página de `Conteo`, el más nuevo primero.
- `Conteo` = `{ id, fecha, esperado, contado, diferencia, esInicial, nota, usuarioId, usuarioNombre }`.
- `GET /panel/pendientes` deja de mandar `caja_sin_cerrar`.

## Pantalla `/caja` (pestaña Caja)

1. **"En el cajón tiene que haber"** y el monto grande. Debajo, de dónde sale: "Contaste $A el lunes a las 20:10. Desde ahí entraron $B y
   salieron $C." Botón **Contar la plata**.
2. **Contar:** un solo campo, "¿Cuánta plata hay?", y la nota. Mientras escribe se ve el resultado: **Está justo**, **Sobran $X** o
   **Faltan $X**. Botón Guardar. Con diferencia, sugerencia corta, sin bloquear: "Fijate si falta cargar algún gasto o un cobro", con
   enlace a Gastos si puede. Si cambió lo que tiene que haber, lo dice y recalcula sin borrar lo escrito.
3. Después de guardar, el resultado queda dicho en la pantalla y anunciado al lector.
4. **Nunca se contó:** "Contá la plata que hay ahora para empezar. Desde ahí la app lleva la cuenta sola." No dice sobra ni falta.
5. **Lo que entró y salió** desde la última cuenta (hora y, si no es de hoy, el día).
6. **Cuentas anteriores:** fecha, quién, cuánto había y si estuvo justo, sobró o faltó. Sin solapas: abajo, plegado.

- No aparecen en la app: abrir caja, cerrar caja, arqueo, esperado, ingreso ni egreso como título.
- En "Más detalle" de Cuánto quedó, "Ajustes de caja" pasa a "Al contar la plata", con "sobró" o "faltó".
- Sin conexión no se puede guardar (como hoy). Se quita el aviso de caja sin cerrar de "Para hacer hoy".
