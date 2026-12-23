# Seguridad (Fase 13): contratos para la pantalla y configuración

Cambios del backend del 23/12/2026 que la pantalla tiene que acompañar. Los errores son ProblemDetails con `codigo` y un
`title` en castellano que se puede mostrar tal cual.

## 1. Presupuesto y costos (hay que cambiar la pantalla)

Sin `repuestos.ver_costos` (de fábrica: Recepción/Ventas y Técnico) los costos llegan vacíos. Con el permiso, todo igual que
antes.

**`GET /api/v1/reparaciones/presupuesto/ajustes`**

```ts
{
  multiplicadorRepuesto: number | null; // null = no lo puede ver. NO es "sin cargar"
  manoDeObraBase: number;               // siempre viene
  bloqueado: boolean;                   // siempre viene
  actualizadoPor: string | null; actualizadoEn: string | null;
  puedeCambiar: boolean; puedeBloquear: boolean;
}
```

- `orden-detalle.tsx` hoy solo usa la respuesta si `multiplicadorRepuesto` es un número. Con null se queda con los valores
  iniciales y **pierde `manoDeObraBase` y `bloqueado`**: a Recepción y Técnico les rechazaría presupuestos con los montos
  regulados (409 `monto_regulado`). Hay que aceptar null.
- Con null no se puede calcular el precio sugerido ni mostrar la regla "× 2": decir que el precio lo pone el sistema al guardar.

**`PUT /api/v1/reparaciones/presupuesto/ajustes`**

- `multiplicadorRepuesto` pasa a ser opcional: null o sin mandar = no se cambia.
- Sin `repuestos.ver_costos`, mandar cualquier número responde 403 `sin_permiso_costos`. El formulario de ajustes del Técnico
  tiene que ocultar ese campo y no mandarlo; sigue pudiendo cambiar la mano de obra.

**Ítems del presupuesto** (`presupuestoVigente.items`, `GET /reparaciones/{id}/presupuestos`)

```ts
costoUnitario: number | null; // null también si no lo puede ver
tieneCosto: boolean;          // nuevo: hay un costo guardado, se vea o no
```

**`POST /api/v1/reparaciones/{id}/presupuestos`** al editar sin ver costos:

- Mandar el ítem sin `costoUnitario`: el servidor conserva el guardado. Lo reconoce por descripción, marca, calidad y
  proveedor; si cambió algo, por la descripción, o por marca, proveedor y precio. Un repuesto que no reconoce queda sin costo.
- Si quien arma el presupuesto sabe el costo de un repuesto a comprar, lo puede mandar: se guarda y no vuelve a verse.
- Un repuesto del stock siempre toma el costo del inventario, como antes.
- Quien **sí** ve costos y lo manda vacío, lo borra (igual que antes).
- `monto: 0` en un repuesto a comprar con costo conocido se completa con el precio (costo × cantidad × multiplicador), ahora
  también con los montos regulados. Con `bloqueado` y sin ver costos hay que mandar `monto: 0` en todos los repuestos.
- Con `bloqueado`, pedir el costo solo si `tieneCosto` es false. Sin costo guardado ni enviado: 409 `repuesto_sin_costo`.

## 2. Control del taller

`GET /control/consumos`: `costoUnitario` y `costoTotal` en null sin `repuestos.ver_costos`. `GET /control/movimientos`:
`costoUnitario` en null sin el permiso de ese tipo de producto (`repuestos.ver_costos` o `accesorios.ver_costos`). La lista ya
muestra "—" en ese caso; el resumen por técnico de Uso de repuestos no: suma los null como cero y muestra "$ 0,00". Ahí hay que
ocultar el total.

## 3. Usuarios y roles

| Estado | `codigo` | Cuándo |
|---|---|---|
| 403 | `solo_administrador` | Quien no es Administrador da ese rol, o cambia, activa, desactiva o elimina a uno |
| 403 | `rol_con_mas_permisos` | El rol que se da tiene permisos que quien lo da no tiene |
| 403 | `permiso_que_no_tenes` | Crear o editar un rol agregando un permiso que no se tiene (`permiso`: cuál) |
| 409 | `no_podes_cambiarte` | Cambiarse el propio rol o desactivarse |
| 409 | `administrador_protegido` | Lo mismo, siendo Administrador (como antes) |
| 409 | `ultimo_administrador` | Quedaría el sistema sin un Administrador activo (como antes) |
| 409 | `email_sin_verificar` | Pasar a personal una cuenta con el email sin verificar |

La pantalla de usuarios ya muestra el `title` al registrar y al cambiar. Faltan `solo_administrador` en
`mensajeDeErrorAlEliminar`, `permiso_que_no_tenes` en `mensajeDeErrorDeRoles` y `email_sin_verificar` en
`mensajeDeErrorAlPasarCuenta`. Conviene además no ofrecer lo que va a dar error: el rol Administrador a quien no lo es, los
controles sobre uno mismo, y "Pasar a personal" con `emailVerificado: false` (ya viene en la lista).

## 4. Tienda y canjes

| Ruta | Estado | `codigo` | Qué decir |
|---|---|---|---|
| `POST /mi-cuenta/pedidos` | 429 | `demasiados_pedidos_de_celulares` | Mostrar el `title` (ofrece WhatsApp), no "esperá unos segundos": `reintentarEnSegundos` puede ser casi un día |
| `POST /mi-cuenta/canjes` | 429 | `demasiadas_solicitudes_hoy` | Igual: 6 por cuenta en 24 horas, contando las canceladas |

Un canje cancelado por el cliente vuelve con `imagenes: []`: sus fotos se borran. El panel tiene que decir que se borraron, no
que faltan.

## 5. Cualquier pantalla

| Estado | `codigo` | Cuándo |
|---|---|---|
| 400 | `texto_invalido` | Caracteres nulos o de control en la dirección, los filtros o un formulario con archivos. En un cuerpo JSON es el 400 de validación de siempre, sin `codigo` |
| 413 | `cuerpo_muy_grande` | Más de 64 KB en una ruta pública o 1 MB en el resto. Las subidas conservan su tope |
| 500 | `error_interno` | Falla nuestra. Trae `traceId` para buscarla en el registro; nunca el detalle |

## 6. Configuración nueva

Nada de esto hace falta en la PC del local: sin tocar nada arranca y funciona igual.

| Clave | Por defecto | Para qué |
|---|---|---|
| `OpenApi:Habilitado` | `false` | Publica `/openapi/v1.json`. Antes estaba siempre en Development, que es como corre la PC |
| `Proxy:ConfiarEnEncabezadosReenviados` | `false` (`true` en Development) | Leer la IP real detrás de un proxy. Apagado en Production, avisa al arrancar |
| `Proxy:ProxiesConfiables` | vacío | IP de proxies de confianza, separadas por coma. La propia máquina siempre lo es |
| `Proxy:RedesConfiables` | vacío | Redes de proxies de confianza en CIDR (`10.0.0.0/8, fd00::/8`). Una inválida o `/0` se ignora con aviso |
| `Pedidos:PedidosConCelularPorDiaPorIp` | `15` | Pedidos con iPhone por conexión en 24 horas (en memoria: se olvida al reiniciar) |
| `Pedidos:PedidosConCelularPorDiaPorTelefono` | `5` | Pedidos con iPhone por teléfono en 24 horas, también los cancelados |
| `Cifrado:CarpetaDeClaves`, `Cifrado:CertificadoRuta`, `Cifrado:CertificadoClave` | vacío | Ver [MUDANZA-CLAVES-DE-CIFRADO.md](../MUDANZA-CLAVES-DE-CIFRADO.md) |

En una nube con más de un proxy por delante (por ejemplo CDN y balanceador) la IP que se lee es la del último: hay que revisarlo
al elegir el servidor.

## 7. Pendiente de decisión: comprobante sin revisar

Hoy un pedido por transferencia con un comprobante subido no vence nunca: si nadie lo revisa, el iPhone queda apartado para
siempre, y cualquier imagen sirve de comprobante. **No se cambió.** Propuesta:

1. Si pasan 24 horas sin revisar, repetir el aviso a quien gestiona pedidos (en "Para hacer hoy" ya figura desde el principio).
2. A las 72 horas, no cancelar el pedido: soltar solo el iPhone para que se pueda vender y dejar el pedido "a revisar". Si la
   plata había entrado y el equipo ya se vendió, queda como devolución pendiente, que el sistema ya sabe manejar.
3. Mientras tanto, contar contra el tope de la cuenta los iPhones apartados con comprobante sin revisar (ya se hace).

La decisión del dueño es el plazo del punto 2, y si prefiere que se suelte solo o con un botón.
