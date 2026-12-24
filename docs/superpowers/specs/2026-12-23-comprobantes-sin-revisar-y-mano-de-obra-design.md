# Comprobantes sin revisar y permiso de la mano de obra

Pedido del dueño (23/12/2026): "Me gusta tu idea de los avisos, implementala" (repetir el aviso a las 24 h y volver a poner el
iPhone en venta a las 72 h, con el pedido "a revisar") y "La mano de obra se debe poder cambiar por el técnico, pero el
Administrador puede habilitar o deshabilitar el permiso". El técnico no cambia el multiplicador (ya está así).

## A. Comprobantes que nadie revisa

Hoy un pago `informado` no vence nunca: el iPhone queda apartado para siempre.

1. **Recordatorio a las 24 h** de subido el último comprobante, si el pago sigue `informado` (pedido pendiente o preparado, lleve
   iPhone o no). Un aviso por comprobante a quienes tienen `pedidos.gestionar`, con enlace al pedido. Si el pedido está pendiente y
   lleva iPhone dice además desde cuándo vuelve a la venta (día y hora de Argentina).
2. **Liberación a las 72 h**: 48 h DESPUÉS DE ENVIADO EL RECORDATORIO, no 72 h de reloj. Así, si la compu estuvo apagada o el
   comprobante es anterior a esta versión, nunca se libera sin haber avisado dos días antes. Solo pedidos PENDIENTES con iPhone y pago
   `informado`. Un preparado no se toca (alguien ya lo separó). Los accesorios siguen apartados.
   - Cada iPhone que el pedido tenga reservado vuelve a `disponible` (a la tienda, como en un vencimiento).
   - El pedido NO se cancela: sigue pendiente, pago `informado`, con la fecha de liberación guardada. En el panel se ve
     "A revisar: el iPhone volvió a la venta". El comprobante se sigue pudiendo confirmar o rechazar.
   - Segundo aviso al local. Auditoría en el pedido y en el celular, sin usuario.
3. **Confirmar después de liberado** (el cliente pagó de verdad): en la misma transacción se intenta apartar de nuevo cada iPhone
   liberado, si sigue `disponible`. Si ya no está, el pago se confirma igual (la plata entró) y el pedido queda pagado con un iPhone que
   falta: el panel lo dice claro, "Ese iPhone ya no está disponible. Ofrecele otro o cancelá el pedido y devolvele la plata", y no ofrece
   preparar ni entregar. Cancelarlo lo deja "a devolver", como hoy.
4. **Rechazar después de liberado**: también se intenta apartar de nuevo (tiene sus 2 h para subir otro). Si ya no está, el cliente
   NO puede subir otro comprobante (no hay que cobrarle algo que no existe) y el pedido vence solo como hoy.
5. Si el precio de la ficha cambió mientras estuvo a la venta, vale el del pedido.
6. **El cliente** ve en Mis compras, con el iPhone liberado: "Estamos demorando en revisar tu comprobante y el iPhone dejó de estar
   apartado. Escribinos por WhatsApp y lo resolvemos." Si ya no está: "Ese iPhone ya no está disponible. Escribinos…" y, si pagó, que
   el local lo contacta por otro equipo o la devolución. Nunca se le dice que perdió la plata.
7. El tope de iPhones sin pagar por cuenta no cuenta los liberados. El propio cliente (u otro) puede volver a comprarlo.
8. Subir otro comprobante reinicia los plazos y borra las marcas. Plazos configurables en `Pedidos:` (24 y 48 h por defecto).
9. Orden de bloqueos de siempre: pedido → celulares por id → variantes. Se vuelve a mirar todo ya bloqueado. Dos corridas a la vez, o una
   corrida y un empleado confirmando, no duplican avisos ni liberan algo confirmado.
10. Entregar o deshacer entregas, vencer, cancelar y reservar la seña del mismo equipo siguen funcionando: un pedido solo libera o vende un
    celular que está reservado POR ESE pedido.

## B. Permiso de la mano de obra

- Permiso nuevo `presupuestos.mano_de_obra`, "Cambiar la mano de obra del presupuesto", grupo Presupuestos. La migración se lo da a todo
  rol que hoy tenga `presupuestos.gestionar` (también los creados a mano) y a los de administración; la semilla, a los mismos. El
  Administrador lo prende y lo apaga por rol.
- **Con el permiso** la mano de obra de cada presupuesto se escribe libre, aunque esté prendido "Regular yo los montos".
- **Sin el permiso**: vale la mano de obra base; en 0 o vacía se completa con la base; se acepta también el mismo monto que ya tenía la
  versión vigente (lo puso alguien que podía). Otro monto: 409 `monto_regulado`, como hoy.
- "Regular yo los montos" (`bloqueado`) pasa a regular solo el precio de los repuestos y los ajustes del local (quien no puede bloquear no
  cambia el multiplicador ni la base). Cambiar el texto para que lo diga.
- La mano de obra BASE (ajustes) la cambia quien tiene `presupuestos.ajustes` y además `presupuestos.mano_de_obra`; quien puede
  bloquear, siempre. Reenviar la misma base no es cambiarla.
- `AjustesDePresupuestoDto` suma `puedeCambiarManoDeObra` para el usuario actual (en presupuestos) y `puedeCambiar` sigue siendo el de los ajustes.
- **Dónde se prende y se apaga**: en "Precio del presupuesto", para quien puede editar roles, un bloque "Quién puede cambiar la mano de
  obra" con una casilla por rol que arma presupuestos (sin Administrador, que siempre puede). Usa la API de roles que ya existe y releé el rol
  justo antes de guardar para no pisar otros permisos. También aparece en Roles, como cualquier permiso. El cambio vale sin volver a ingresar
  (verificar la caché de permisos del servidor y la de sesión de 2 minutos de la pantalla, y decir cuánto tarda).
- Sin permiso, en la orden la mano de obra se ve como texto, con "La mano de obra la fija el Administrador".
