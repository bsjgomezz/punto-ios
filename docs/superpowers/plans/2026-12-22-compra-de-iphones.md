# Compra de iPhones en la tienda — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Que un cliente compre un iPhone desde la app igual que un accesorio (mismo carrito, mismo pedido, mismo pago), que el equipo quede reservado por el pedido y se venda al entregarlo contando la plata una sola vez, y que un pago confirmado o un canje aceptado muestren un botón destacado para coordinar por WhatsApp.

**Architecture:** El pedido suma una lista aparte de celulares (`PedidoDeTienda.Celulares`, columna JSON nueva) y deja intactos sus ítems de accesorios. La reserva vive en la ficha: `CelularEnVenta.ReservadoPorPedidoId`, una sola por fila. El carrito de la cuenta suma una tabla propia (`celulares_carrito`) y el del navegador, una clave propia de `localStorage`. Al entregar se crea la `VentaDeCelular` con `PedidoId`: el ingreso sigue siendo el único `pedido_web` del pedido y el resumen cuenta esas ventas solo dentro del pedido.

**Tech Stack:** ASP.NET Core 10, EF Core 10 + Npgsql (PostgreSQL 16), xUnit + Testcontainers; Next.js 16.4.5, React 19.3, Vitest + Testing Library.

**Spec:** `docs/superpowers/specs/2026-12-22-compra-de-iphones-design.md` (partes B y C). La parte A va aparte: este plan arranca con A ya commiteada.

## Global Constraints

- Sin dependencias nuevas (ni NuGet ni npm), sin permisos nuevos, sin tipos de notificación nuevos.
- Código, nombres, códigos de error, textos y commits en español; UI en sentence case y voseo.
- **De la parte A se consume:** una reserva caída deja el celular `oculto`, y `CelularDto.VentaCaida` / `ICelularRepositorio.ObtenerConVentaCaidaAsync` se calculan con la auditoría del celular (última acción `reserva_cancelada` o `reserva_vencida`). Por eso el pedido audita en el celular con esos mismos códigos. Confirmarlo al empezar la Tarea 4; si A cambió, se adapta la auditoría del pedido, no A.
- **Modelo de datos:** los ítems de accesorios (`pedidos_tienda.items`, `items_carrito`) no cambian de forma y `VarianteId` sigue obligatorio. Los iPhones van en estructuras nuevas; toda la migración es aditiva.
- **Orden único de bloqueos** (`SELECT … FOR UPDATE`): cuenta de cliente → pedido → celulares (por id) → reserva de celular → variantes (por id) → caja. Ningún caso de uso toma un celular con una variante ya bloqueada, ni un pedido con un celular ya bloqueado (los flujos manuales leen el número del pedido sin bloquearlo). El celular se lee siempre después de bloquearlo.
- Un celular se vende en la tienda solo si está `disponible` y tiene precio. Cantidad 1. Un pedido lleva de 1 a 20 líneas sumando accesorios e iPhones.
- Tope `PedidoDeTienda.MaximoCelularesSinPagarPorCuenta = 2`: cuenta los iPhones reservados por pedidos activos cuyo pago no está `pagado` (también `informado`: subir cualquier archivo no saltea el tope) más los del carrito.
- Destino al caerse el pedido: cliente o vencimiento → `disponible`; local → `oculto`. Se libera solo si `ReservadoPorPedidoId` es ese pedido.
- **Dinero:** entregar escribe un solo movimiento (`pedido_web`, por el monto cobrado); la venta de un celular con `PedidoId` nunca escribe en el libro. En el resumen, venta y costo de esos iPhones entran en `pedidosWeb` y no en `celulares`. El precio de la venta es el congelado en el pedido; una diferencia con el monto cobrado queda en el pedido.
- **Costo:** se copia al entregar con la misma regla que la venta manual (compra + gastos; null si no hay costo de compra), solo en `ventas_celular`. No se guarda en el pedido. Lo ve solo `celulares.ver_costos`. El costo y los gastos de un reservado por pedido se pueden seguir cargando, como en una reserva con seña.
- **IMEI, número de serie, costo, gastos y ganancia** no están en ningún DTO de pedidos, de carrito ni público, ni en el JSON del pedido.
- Entregar un pedido con iPhones pide solo `pedidos.gestionar`, como hoy.
- **Clientes viejos** (página abierta de antes): un `PUT` o fusión del carrito sin `celulares` no toca los iPhones guardados; crear un pedido con iPhones en el carrito sin mandar `celularesVistos` responde 409 `carrito_desactualizado`; entregar sin `garantias` responde 409 `garantia_requerida`. Los tres textos dicen qué hacer, porque las pantallas viejas muestran el `title`.
- La clave `puntoios.carrito.v1` conserva nombre y formato.
- Dinero `decimal`/`numeric(12,2)`; errores ProblemDetails con `codigo`; un 409 no cambia nada.
- Migración con `dotnet ef migrations add CompraDeIphones -p src/PuntoIOS.Infrastructure -s src/PuntoIOS.Api -o Persistence/Migrations` desde `backend/`; no se aplica a mano. Es la única del plan.
- Estilo: reutilizar `car-*`/`cat-*`/`tie-*` (tienda), `cuenta-*` (Mi cuenta), `cj-destino`/`cj-acciones` (bloque destacado del canje), `client-form`/`detail-list`/`dup-warning`/`tabla-variantes` (panel). CSS nuevo: solo las dos reglas de la Tarea 8.
- Frontend: botones que guardan en el panel con `usePuedeGuardar`; nombres con `nombreDelEquipo`, `detalleCorto` y `nombreCompleto` de `features/catalogo/equipo.ts`.
- Entorno de este repo en la nube: `export PATH=/opt/dotnet10:$PATH DOTNET_ROOT=/opt/dotnet10`; integración necesita Docker (`nohup dockerd > /tmp/dockerd.log 2>&1 &`; si no levanta, escribí las pruebas, corré las demás e informalo).
- Si `graphify` está instalado, `graphify update .` al cerrar cada tarea.
- Commits chicos al cerrar cada tarea, solo con sus archivos (`git add -- <rutas>`).

## Review Focus

1. **Doble venta y trabas:** dos clientes confirman el mismo iPhone, carritos cruzados (A,B / B,A), o un cliente contra una reserva o venta a mano. Gana uno, el otro recibe 409, nunca un 500 ni un pedido a medias. → Tarea 4 (`Dos_clientes_a_la_vez…`, `Carritos_cruzados…`), Tarea 6 (`Un_cliente_contra_una_accion_a_mano…`).
2. **Plata contada dos veces:** el pedido escribe `pedido_web` y la venta, `venta_celular`; o el resumen suma el precio del iPhone en las dos fuentes. → Tarea 5 (`Un_pedido_con_iphone_cuenta_una_sola_vez…`).
3. **Vencimiento cruzado con el comprobante, o liberar un iPhone ajeno:** nunca queda el pago informado con el iPhone en la tienda, ni un pedido viejo libera el que ya reservó otro. → Tarea 1 (`Liberar_solo_si_lo_reservo_ese_pedido`), Tarea 4 (`La_subida_a_la_vez_que_el_vigilante…`).
4. **IMEI o costo en una respuesta del cliente o pública**, o costo visible para quien no tiene el permiso. → Tarea 4 (`El_imei_y_los_costos_no_viajan…`), Tarea 5 (`Sin_ver_costos…`).
5. **Carritos ya guardados y páginas viejas:** un carrito `v1` se pierde, un `PUT` viejo borra los iPhones de la cuenta, o un pedido viejo compra algo que la pantalla no mostró. → Tarea 3 (`Un_put_sin_celulares…`), Tarea 4 (`Un_cliente_viejo…`), Tarea 7 (`un carrito v1 guardado…`).

---

### Task 1: Dominio — iPhones en el pedido, reserva por pedido y venta por pedido

**Tier:** careful · **Depende de:** parte A

**Files:**
- Create: `backend/src/PuntoIOS.Domain/Pedidos/CelularDePedido.cs`, `backend/src/PuntoIOS.Domain/Pedidos/CelularDeCarrito.cs`
- Modify: `backend/src/PuntoIOS.Domain/Pedidos/PedidoDeTienda.cs`, `backend/src/PuntoIOS.Domain/Celulares/CelularEnVenta.cs`, `VentaDeCelular.cs`, `CatalogosDeCelular.cs` (solo comentarios)
- Test: `backend/tests/PuntoIOS.UnitTests/Pedidos/PedidoConCelularesTests.cs`, `backend/tests/PuntoIOS.UnitTests/Celulares/CelularReservadoPorPedidoTests.cs`

**Interfaces:**
- Consumes: `CelularEnVenta`, `VentaDeCelular`, `OpcionesDeGarantia`, `MetodosDePago`.
- Produces:
  - `CelularEnVenta`: `Guid? ReservadoPorPedidoId`; `string NombreComercial` (misma regla que `nombreCompleto` del frontend: omite "Apple" y la marca repetida; "iPhone 13 128 GB Azul"); `void ReservarParaPedido(Guid pedidoId)` (disponible con precio → reservado; si no, `InvalidOperationException`); `bool LiberarDePedido(Guid pedidoId, bool volverALaTienda)` (reservado por **ese** pedido → `disponible` u `oculto` y `true`; en cualquier otro caso no toca nada y devuelve `false`). `MarcarVendido` limpia `ReservadoPorPedidoId`.
  - `sealed record CelularDePedido(Guid CelularId, string Marca, string Modelo, string Almacenamiento, string? Color, Guid? FotoId, decimal Precio)` con `static CelularDePedido Desde(CelularEnVenta celular, Guid? fotoId)` (`ArgumentException` sin precio). Sin IMEI ni costo a propósito: documentarlo.
  - `sealed class CelularDeCarrito { Guid Id; Guid CuentaClienteId; Guid CelularId; DateTimeOffset AgregadoEn; static CelularDeCarrito Crear(Guid cuentaClienteId, Guid celularId, DateTimeOffset ahora) }`.
  - `PedidoDeTienda`: `MaximoCelularesSinPagarPorCuenta = 2`; `List<CelularDePedido> Celulares`; `Crear(…, string formaDePago = FormasDePago.Whatsapp, IReadOnlyList<CelularDePedido>? celulares = null)`; `Total` y `CantidadDeUnidades` suman los iPhones; validación: de 1 a 20 líneas en total (los ítems pueden ser 0 si hay un iPhone), sin repetir celular, precio válido.
  - `VentaDeCelular`: `Guid? PedidoId`; `static VentaDeCelular VenderPorPedido(CelularEnVenta celular, Guid pedidoId, Guid? clienteId, decimal precioFinal, string metodoPago, string garantia, decimal? costoTotal, Guid? usuarioId, DateTimeOffset ahora)`: exige el celular reservado por ese pedido; seña 0, saldo = precio, garantía y ganancia copiadas como en `Vender`; el celular queda vendido. `Vender` no cambia: sin reserva con seña activa, un reservado por pedido ya lanza.

- [ ] **Step 1: Write the failing tests**

```csharp
[Fact] public void Reservar_para_un_pedido_exige_disponible_con_precio_y_lo_deja_a_su_nombre()
{
    var celular = CelularEnVentaTests.EnEstado(EstadosDeCelular.Disponible);
    celular.ReservarParaPedido(Pedido);
    Assert.Equal((EstadosDeCelular.Reservado, (Guid?)Pedido), (celular.Estado, celular.ReservadoPorPedidoId));
    Assert.False(celular.EsEditable);
    Assert.Throws<InvalidOperationException>(() => celular.ReservarParaPedido(OtroPedido));
}
[Fact] public void Liberar_solo_si_lo_reservo_ese_pedido()
{
    var celular = Reservado(Pedido);
    Assert.False(celular.LiberarDePedido(OtroPedido, volverALaTienda: true));
    Assert.Equal((EstadosDeCelular.Reservado, (Guid?)Pedido), (celular.Estado, celular.ReservadoPorPedidoId));
    Assert.True(celular.LiberarDePedido(Pedido, volverALaTienda: false));
    Assert.Equal((EstadosDeCelular.Oculto, (Guid?)null), (celular.Estado, celular.ReservadoPorPedidoId));
}
[Fact] public void Vender_por_pedido_copia_garantia_costo_y_ganancia_y_el_celular_queda_vendido()
{
    var venta = VentaDeCelular.VenderPorPedido(celular, Pedido, null, 850_000m, "efectivo", "30_dias", 620_000m, Gestor, Ahora);
    Assert.Equal((850_000m, 0m, 850_000m, 230_000m), (venta.PrecioFinal, venta.SenaAplicada, venta.Saldo, venta.GananciaSnapshot));
    Assert.Equal(((Guid?)Pedido, (Guid?)null, 30), (venta.PedidoId, venta.ReservaId, venta.GarantiaDias));
    Assert.Equal((EstadosDeCelular.Vendido, (Guid?)null), (celular.Estado, celular.ReservadoPorPedidoId));
}
```
Más: `Liberar_hacia_la_tienda_lo_deja_disponible`; `Vender_por_pedido_falla_si_lo_reservo_otro_pedido`; `Vender_a_mano_un_reservado_por_pedido_falla`; `Nombre_comercial_omite_apple_y_la_marca_repetida` (`"iPhone 13 128 GB Azul"`, `"Samsung Galaxy S23 256 GB"`). En `PedidoConCelularesTests`: `Un_pedido_solo_con_un_iphone_es_valido` (`Items` vacío, `Total == 850_000m`, `CantidadDeUnidades == 1`); `Mezcla_iphone_y_accesorios_y_suma_los_dos`; `Sin_nada_repetido_o_con_mas_de_20_lineas_falla`; `La_copia_no_tiene_imei_ni_costo` (por reflexión: ninguna propiedad de `CelularDePedido` contiene `Imei`, `Serie`, `Costo` ni `Ganancia`).

- [ ] **Step 2: Run tests to verify they fail**

Run: `cd backend && dotnet test tests/PuntoIOS.UnitTests --filter "FullyQualifiedName~PedidoConCelularesTests|FullyQualifiedName~CelularReservadoPorPedidoTests"`
Expected: FAIL de compilación.

- [ ] **Step 3: Implement the domain changes**

`Entregar`, `Cancelar`, `Vencer` y las reglas de pago no cambian: el celular lo mueve el caso de uso en la misma transacción.

- [ ] **Step 4: Run tests to verify they pass**

Run: `cd backend && dotnet test tests/PuntoIOS.UnitTests`
Expected: PASS (los de pedidos y celulares que ya existían, sin tocarlos).

- [ ] **Step 5: Commit**

```bash
git add -- backend/src/PuntoIOS.Domain backend/tests/PuntoIOS.UnitTests/Pedidos/PedidoConCelularesTests.cs backend/tests/PuntoIOS.UnitTests/Celulares/CelularReservadoPorPedidoTests.cs
git commit -m "Compra de iPhones: el pedido reserva y vende celulares (dominio)"
```

---

### Task 2: Persistencia y migración `CompraDeIphones`

**Tier:** careful · **Depende de:** Tarea 1

**Files:**
- Modify: `backend/src/PuntoIOS.Infrastructure/Persistence/PuntoIosDbContext.cs`, `Configurations/PedidosConfiguraciones.cs`, `Configurations/CelularesConfiguraciones.cs`, `PedidoRepositorio.cs`, `CelularRepositorio.cs`
- Modify: `backend/src/PuntoIOS.Application/Features/Pedidos/Puertos/IPedidoRepositorio.cs`, `backend/src/PuntoIOS.Application/Features/Celulares/Puertos/ICelularRepositorio.cs`
- Create: `backend/src/PuntoIOS.Infrastructure/Persistence/Migrations/<timestamp>_CompraDeIphones.cs` (generada)
- Modify: `backend/tests/PuntoIOS.UnitTests/Pedidos/FakesPedidos.cs`, `backend/tests/PuntoIOS.UnitTests/Celulares/FakesCelulares.cs`
- Test: `backend/tests/PuntoIOS.IntegrationTests/MigracionCompraDeIphonesTests.cs`

**Interfaces:**
- Consumes: Tarea 1.
- Produces:
  - Esquema (todo aditivo):

    | Tabla | Cambio |
    |---|---|
    | `pedidos_tienda` | `celulares jsonb` null (`OwnsMany(p => p.Celulares, c => c.ToJson("celulares"))`); `items` sin cambios |
    | `celulares_en_venta` | `reservado_por_pedido_id uuid` null, FK a `pedidos_tienda` (restrict), índice; check `CK_celulares_en_venta_reservado_por_pedido`: `reservado_por_pedido_id IS NULL OR estado = 'reservado'` |
    | `ventas_celular` | `pedido_id uuid` null, FK a `pedidos_tienda` (restrict), índice; check `CK_ventas_celular_un_origen`: `pedido_id IS NULL OR reserva_id IS NULL` |
    | `celulares_carrito` (nueva) | `id`, `cuenta_cliente_id` (FK cascade), `celular_id` (FK restrict), `agregado_en`; único `(cuenta_cliente_id, celular_id)`; sin filtro por local, como `items_carrito` |

  - `sealed record CelularEnTienda(CelularEnVenta Celular, Guid? PortadaFotoId)` con `bool SeVende` (disponible y con precio) y `bool SePuedeNombrar` (ni borrador ni archivado).
  - `IPedidoRepositorio`: `Task<IReadOnlyList<CelularDeCarrito>> ListarCelularesDelCarritoAsync(Guid cuentaClienteId, CancellationToken ct)`; `void AgregarAlCarrito(CelularDeCarrito celular)`; `void QuitarDelCarrito(CelularDeCarrito celular)`; `Task BloquearCelularesAsync(IEnumerable<Guid> celularIds, CancellationToken ct)` (de a uno, siempre por id); `Task<IReadOnlyDictionary<Guid, CelularEnTienda>> ObtenerCelularesAsync(IEnumerable<Guid> celularIds, CancellationToken ct)` (seguidos); `Task<int> ContarCelularesSinPagarAsync(Guid cuentaClienteId, CancellationToken ct)`; `Task<FotoCelular?> ObtenerFotoDeCelularAsync(Guid celularId, Guid fotoId, CancellationToken ct)` (también si ya la quitaron de la ficha: el archivo no se borra).
  - `ICelularRepositorio`: `Task<IReadOnlyDictionary<Guid, string>> ObtenerNumerosDePedidoAsync(IEnumerable<Guid> pedidoIds, CancellationToken ct)`.
  - `PedidoRepoEnMemoria` recibe opcionalmente el `CelularRepoEnMemoria` del test (los mismos celulares en los dos), guarda `CelularesDelCarrito` y registra el orden de los bloqueos en `List<string> Bloqueos` (`"cuenta"`, `"pedido"`, `"celulares"`, `"variantes"`).

- [ ] **Step 1: Write the failing integration tests**

`MigracionCompraDeIphonesTests` (patrón de `MigracionPagoPorTransferenciaTests`; `MigracionAnterior` = la última antes de esta, hoy `"20261221231948_PagoPorTransferencia"`):
```csharp
[Fact] public async Task Lo_que_ya_existia_sigue_igual_despues_de_migrar()
{
    // migra hasta MigracionAnterior; por SQL: un pedido pendiente con dos ítems, un carrito con una variante, un celular
    // reservado con seña y otro vendido con su venta; migra y lee con el DbContext
    Assert.Equal(2, pedido.Items.Count);
    Assert.All(pedido.Items, i => Assert.NotEqual(Guid.Empty, i.VarianteId));
    Assert.Empty(pedido.Celulares);
    Assert.Equal((EstadosDeCelular.Reservado, (Guid?)null), (conSena.Estado, conSena.ReservadoPorPedidoId));
    Assert.Null(venta.PedidoId);
    Assert.Single(await db.ItemsCarrito.ToListAsync());
}
[Fact] public async Task El_pedido_y_la_reserva_del_celular_se_guardan_juntos_y_se_releen()
{
    // Agregar(pedido con un iPhone) + ReservarParaPedido(pedido.Id) en un solo SaveChanges
    Assert.Equal(850_000m, Assert.Single(leido.Celulares).Precio);
    Assert.Equal(leido.Id, celular.ReservadoPorPedidoId);
}
```
Más: `La_base_no_admite_un_disponible_con_pedido_ni_una_venta_con_reserva_y_pedido` (`DbUpdateException` por cada check); `Un_celular_no_se_repite_en_el_carrito_de_una_cuenta`; `Cuenta_sin_pagar_solo_los_de_pedidos_sin_el_pago_confirmado` (uno `sin_pagar`, uno `informado`, uno `pagado`, uno de otra cuenta → 2).

- [ ] **Step 2: Run tests to verify they fail**

Run: `cd backend && dotnet test tests/PuntoIOS.IntegrationTests --filter "FullyQualifiedName~MigracionCompraDeIphonesTests"`
Expected: FAIL de compilación.

- [ ] **Step 3: Implement configuration, repository and migration**

Generar la migración y agregar al final de `Up`: `UPDATE pedidos_tienda SET celulares = '[]' WHERE celulares IS NULL;` (como `comprobantes`; una fila en null también se lee como lista vacía). Revisar que `Up` no altere `items` ni `items_carrito`.

- [ ] **Step 4: Run tests to verify they pass**

Run: `cd backend && dotnet build && dotnet ef migrations has-pending-model-changes -p src/PuntoIOS.Infrastructure -s src/PuntoIOS.Api && dotnet test tests/PuntoIOS.IntegrationTests --filter "FullyQualifiedName~MigracionCompraDeIphonesTests|FullyQualifiedName~PedidosEndpointTests|FullyQualifiedName~ReservasYVentasCelularesEndpointTests" && dotnet test tests/PuntoIOS.UnitTests`
Expected: PASS, sin cambios pendientes en el modelo.

- [ ] **Step 5: Commit**

```bash
git add -- backend/src backend/tests/PuntoIOS.IntegrationTests/MigracionCompraDeIphonesTests.cs backend/tests/PuntoIOS.UnitTests/Pedidos/FakesPedidos.cs backend/tests/PuntoIOS.UnitTests/Celulares/FakesCelulares.cs
git commit -m "Compra de iPhones: columnas, carrito de celulares y migración"
```

---

### Task 3: Carrito con iPhones (backend)

**Tier:** medium · **Depende de:** Tarea 2

**Files:**
- Modify: `backend/src/PuntoIOS.Application/Features/Pedidos/Carrito/CarritoHandlers.cs`, `PedidoDtos.cs`; `backend/src/PuntoIOS.Api/Controllers/MiCuentaPedidosController.cs`, `TiendaPublicaController.cs`
- Test: `backend/tests/PuntoIOS.UnitTests/Pedidos/CarritoConCelularesTests.cs`, `backend/tests/PuntoIOS.IntegrationTests/CompraDeIphonesEndpointTests.cs`

**Interfaces:**
- Consumes: Tarea 2.
- Produces:
  - `sealed record CelularDeCarritoDto(Guid CelularId, string Marca, string Modelo, string Almacenamiento, string? Color, Guid? FotoId, decimal Precio, string? Problema)`; `Problema`: null o `no_disponible` (reservado, vendido, oculto, sin precio): precio 0 y no suma al total. `FotoId` solo si la foto pública se puede ver (disponible o reservado). Borrador, archivado o inexistente: textos vacíos.
  - `CarritoDto(IReadOnlyList<ItemDeCarritoDto> Items, decimal Total, bool HayProblemas, IReadOnlyList<CelularDeCarritoDto> Celulares)`: total y problemas de los dos.
  - `CarritoRequest(List<ItemDeCarritoRequest>? Items, List<Guid>? Celulares = null)`.
  - `HandleAsync(…, IReadOnlyList<ItemDeCarritoPedido>? items, IReadOnlyList<Guid>? celulares, CancellationToken ct)` en los handlers de consultar, reemplazar y fusionar.
  - Reglas: ids repetidos o vacíos se descartan; hasta 20 líneas en total (primero las variantes que ya entraban). `POST /publico/accesorios/carrito`: solo consulta. `PUT /mi-cuenta/carrito`: `celulares` null = **no los toca**; `[]` = los quita; se agregan solo los que se pueden nombrar. `POST /mi-cuenta/carrito/fusionar`: unión. Todo con la cuenta bloqueada.

- [ ] **Step 1: Write the failing tests**

```csharp
[Fact] public async Task Un_put_sin_celulares_de_una_pagina_vieja_no_borra_los_iphones()
{
    await Fusionar().HandleAsync(Uid, null, [iphone.Id], ct);
    var r = await Reemplazar().HandleAsync(Uid, [new(funda.Id, 1)], celulares: null, ct);
    Assert.Equal(iphone.Id, Assert.Single(r.Valor!.Celulares).CelularId);
    Assert.Empty((await Reemplazar().HandleAsync(Uid, [new(funda.Id, 1)], [], ct)).Valor!.Celulares);
}
[Fact] public async Task El_carrito_mezcla_y_un_iphone_reservado_queda_no_disponible_sin_sumar()
{
    Assert.Equal((875_000m, false), (antes.Total, antes.HayProblemas));
    Assert.Equal((25_000m, true), (despues.Total, despues.HayProblemas));
    Assert.Equal(("iPhone 13", 0m, "no_disponible"), (despues.Celulares[0].Modelo, despues.Celulares[0].Precio, despues.Celulares[0].Problema));
}
```
Más: `Un_borrador_o_un_id_inventado_no_revela_datos_ni_se_guarda`; `Fusionar_dos_veces_el_mismo_iphone_lo_deja_una_vez`; `Con_20_lineas_no_entra_otro_iphone`. Integración: `El_cuerpo_de_siempre_sigue_funcionando` (`{ "items": [...] }` en los tres endpoints → 200 con `celulares: []`) y `Un_iphone_entra_por_el_navegador_y_se_fusiona_al_ingresar`.

- [ ] **Step 2: Run tests to verify they fail**

Run: `cd backend && dotnet test tests/PuntoIOS.UnitTests --filter "FullyQualifiedName~CarritoConCelularesTests"`
Expected: FAIL de compilación.

- [ ] **Step 3: Implement**

Como arriba; el orden de los iPhones es el de `AgregadoEn`, con un microsegundo por línea como las variantes.

- [ ] **Step 4: Run tests to verify they pass**

Run: `cd backend && dotnet test tests/PuntoIOS.UnitTests --filter "FullyQualifiedName~Pedidos" && dotnet test tests/PuntoIOS.IntegrationTests --filter "FullyQualifiedName~CompraDeIphonesEndpointTests|FullyQualifiedName~PedidosEndpointTests|FullyQualifiedName~TiendaPublica"`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add -- backend/src backend/tests/PuntoIOS.UnitTests/Pedidos backend/tests/PuntoIOS.IntegrationTests/CompraDeIphonesEndpointTests.cs
git commit -m "Compra de iPhones: el carrito mezcla celulares y accesorios"
```

---

### Task 4: Crear, cancelar y vencer pedidos con iPhones

**Tier:** heavy · **Depende de:** Tarea 3

**Files:**
- Create: `backend/src/PuntoIOS.Application/Features/Pedidos/FotosDeCelularDePedidoHandlers.cs`
- Modify: `backend/src/PuntoIOS.Application/Features/Pedidos/CrearPedido/CrearPedidoHandler.cs`, `ReservasDePedido.cs`, `PedidoDtos.cs`, `PedidosErrores.cs`; `backend/src/PuntoIOS.Api/Controllers/MiCuentaPedidosController.cs`, `PedidosController.cs`, `backend/src/PuntoIOS.Api/Extensions/ServiceCollectionExtensions.cs`
- Test: `backend/tests/PuntoIOS.UnitTests/Pedidos/PedidosConCelularesHandlersTests.cs`, `backend/tests/PuntoIOS.IntegrationTests/CompraDeIphonesEndpointTests.cs`

**Interfaces:**
- Consumes: Tareas 1–3; `AccionesAuditadas.Reservado`, `ReservaCancelada`, `ReservaVencida`.
- Produces:
  - `CrearPedidoCommand` y `CrearPedidoRequest` suman al final `CelularesVistos` (`IReadOnlyList<Guid>?` / `List<Guid>?`, null por defecto): los iPhones que mostraba la pantalla al confirmar.
  - `sealed record CelularDePedidoDto(Guid CelularId, string Marca, string Modelo, string Almacenamiento, string? Color, bool TieneFoto, decimal Precio)`; `PedidoResumenDto`, `PedidoDto`, `PedidoPanelResumenDto` y `PedidoPanelDto` suman al final `IReadOnlyList<CelularDePedidoDto> Celulares`.
  - Errores 409 nuevos, en este orden después de `demasiados_pedidos` y antes de `sin_stock_suficiente`:
    - `carrito_desactualizado` (los iPhones del carrito no son exactamente los vistos): "Tu carrito cambió. Actualizá la página, revisalo y confirmá de nuevo."
    - `demasiados_celulares` (con `maximo`): "Podés tener hasta 2 iPhones reservados sin pagar. Sacá uno del carrito, o esperá a que confirmemos el pago del que ya pediste."
    - `celulares_no_disponibles` (con `celulares: [{ celularId, nombre }]`): "El iPhone 13 128 GB Azul ya no está disponible. Sacalo del carrito para seguir." / con varios: "Ya no están disponibles: iPhone 13 128 GB Azul y iPhone 14 256 GB. Sacalos del carrito para seguir."
  - `ReservasDePedido.CancelarAsync` (misma firma): bloquea los celulares y después las variantes; `LiberarDePedido(pedido.Id, volverALaTienda: origen != OrigenesDeCancelacion.Local)`; audita cada celular liberado.
  - Foto (también con el celular vendido u oculto): `GET /api/v1/mi-cuenta/pedidos/{id:guid}/celulares/{celularId:guid}/foto` (solo la cuenta dueña) y `GET /api/v1/pedidos/{id:guid}/celulares/{celularId:guid}/foto` (`pedidos.ver`) → archivo con `nosniff` y `Cache-Control: private, max-age=3600` / 404 `foto_inexistente` uniforme. Handlers `ObtenerFotoDeMiCelularHandler.HandleAsync(string uid, Guid pedidoId, Guid celularId, CancellationToken)` y `ObtenerFotoDeCelularDePedidoHandler.HandleAsync(Guid pedidoId, Guid celularId, CancellationToken)` → `Resultado<ArchivoDeFotoCelular>`.
  - Auditoría en la entidad `celular`: `reservado` (`pedido` = número, `precio_acordado`, `estado`), `reserva_cancelada` y `reserva_vencida` (`pedido`, `estado`).

- [ ] **Step 1: Write the failing tests**

Unitarias:
```csharp
[Fact] public async Task Crear_reserva_el_iphone_por_el_pedido_congela_el_precio_y_bloquea_en_orden()
{
    var r = await CrearAsync(totalVisto: 875_000m, vistos: [iphone.Id]); // iPhone 850.000 + funda 25.000
    Assert.Equal((875_000m, 2, Ahora.AddHours(12)), (r.Valor!.Total, r.Valor.CantidadDeUnidades, r.Valor.VenceEn));
    Assert.Equal((EstadosDeCelular.Reservado, (Guid?)r.Valor.Id), (iphone.Estado, iphone.ReservadoPorPedidoId));
    Assert.Equal(["cuenta", "celulares", "variantes"], _pedidos.Bloqueos);
    Assert.Empty(_pedidos.CelularesDelCarrito);
    Assert.Empty(_celulares.Reservas); // no es una reserva con seña
}
[Fact] public async Task Un_cliente_viejo_con_un_iphone_en_la_cuenta_recibe_carrito_desactualizado()
{
    var r = await CrearAsync(totalVisto: 875_000m, vistos: null);
    AssertError(r, TipoError.Conflicto, "carrito_desactualizado");
    Assert.Equal((EstadosDeCelular.Disponible, 0), (iphone.Estado, _pedidos.Pedidos.Count));
}
[Theory] [InlineData("cliente", "disponible")] [InlineData("vencimiento", "disponible")] [InlineData("local", "oculto")]
public async Task Al_caerse_el_pedido_el_iphone_va_a_donde_corresponde(string origen, string estado) { /* y se audita con pedido y estado */ }
```
Más: `Un_iphone_reservado_responde_celulares_no_disponibles_con_su_nombre_y_no_reserva_la_funda`; `Un_cambio_de_precio_del_iphone_responde_precios_cambiaron`; `Con_dos_iphones_sin_pagar_el_tercero_responde_demasiados_celulares`; `Un_pago_informado_todavia_cuenta_para_el_tope_y_uno_pagado_no`; `Cancelar_no_libera_un_iphone_que_ya_es_de_otro_pedido`; `Rechazar_un_comprobante_cerca_del_vencimiento_mantiene_el_iphone_reservado_2_horas`; `Un_pedido_solo_de_accesorios_sin_celulares_vistos_se_crea_como_siempre`.

Integración (`CompraDeIphonesEndpointTests`; `ConElCelularBloqueadoAsync`, igual que `ConElPedidoBloqueadoAsync` pero sobre `celulares_en_venta`):
- `Dos_clientes_a_la_vez_por_el_mismo_iphone_uno_201_y_otro_409` (los dos esperan la fila: un `Created`, un `celulares_no_disponibles`; un solo pedido; el celular es del ganador; la funda del perdedor sin reservar).
- `Carritos_cruzados_de_dos_iphones_no_se_traban` (5 rondas; un cliente agrega A y B, el otro B y A: un 201, un 409, ningún 500).
- `La_subida_a_la_vez_que_el_vigilante_deja_el_pago_y_el_iphone_coherentes` (`[Theory]` `primeroLaSubida`): informado + reservado por ese pedido, o cancelado + disponible sin pedido.
- `El_imei_y_los_costos_no_viajan_al_cliente_ni_a_la_api_publica`: con IMEI, costo y gasto cargados, el texto JSON de catálogo, ficha pública, carrito público y de la cuenta, crear, listar y ver el pedido, ficha y lista del panel, y la columna `celulares` no contiene el IMEI, y ninguna propiedad se llama `imei…`, `costo…`, `gasto…` ni `ganancia…`.
- `La_foto_la_ven_el_dueno_y_el_panel_tambien_despues_de_ocultarlo` (otro cliente 404; Técnico 403).
- `Al_cancelarlo_el_local_la_ficha_queda_oculta_con_venta_caida` (`ventaCaida == true`; cancelado por el cliente vuelve al catálogo público).

- [ ] **Step 2: Run tests to verify they fail**

Run: `cd backend && dotnet test tests/PuntoIOS.UnitTests --filter "FullyQualifiedName~PedidosConCelularesHandlersTests"`
Expected: FAIL de compilación.

- [ ] **Step 3: Implement**

`carrito_vacio` solo sin accesorios ni iPhones. `CrearAsync`, después de contar los activos: comparar los conjuntos del carrito y de `CelularesVistos ?? []`; tope con `ContarCelularesSinPagarAsync` + los del carrito; `BloquearCelularesAsync` → `ObtenerCelularesAsync` → `SeVende`; recién ahí las variantes. El total compara contra `TotalVisto` con los precios leídos bajo bloqueo. `PedidoDeTienda.Crear` va antes de `ReservarParaPedido(pedido.Id)`; todo en un solo `GuardarCambiosAsync`.

- [ ] **Step 4: Run tests to verify they pass**

Run: `cd backend && dotnet test tests/PuntoIOS.UnitTests && dotnet test tests/PuntoIOS.IntegrationTests --filter "FullyQualifiedName~CompraDeIphones|FullyQualifiedName~Pedido|FullyQualifiedName~PagoPorTransferencia|FullyQualifiedName~CatalogoPublico"`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add -- backend/src backend/tests/PuntoIOS.UnitTests/Pedidos backend/tests/PuntoIOS.IntegrationTests/CompraDeIphonesEndpointTests.cs
git commit -m "Compra de iPhones: el pedido reserva el equipo y lo libera si se cae"
```

---

### Task 5: Entregar — garantía, venta del celular y plata una sola vez

**Tier:** careful · **Depende de:** Tarea 4

**Files:**
- Create: `backend/src/PuntoIOS.Application/Features/Celulares/Ventas/CostoDeVenta.cs`
- Modify: `backend/src/PuntoIOS.Application/Features/Celulares/Ventas/VentasHandlers.cs` (usa `CostoDeVenta`), `backend/src/PuntoIOS.Application/Features/Pedidos/Panel/PedidosPanelHandlers.cs`, `PedidosErrores.cs`; `backend/src/PuntoIOS.Infrastructure/Persistence/ResumenFinancieroRepositorio.cs`; `backend/src/PuntoIOS.Api/Controllers/PedidosController.cs`; `docs/ADR/0002-reglas-de-ganancia-y-flujo.md`
- Test: `backend/tests/PuntoIOS.UnitTests/Pedidos/EntregarCelularesTests.cs`, `backend/tests/PuntoIOS.IntegrationTests/CompraDeIphonesEndpointTests.cs`

**Interfaces:**
- Consumes: `VentaDeCelular.VenderPorPedido`, `IPedidoRepositorio.BloquearCelularesAsync/ObtenerCelularesAsync`, `ICelularRepositorio.ListarGastosAsync/AgregarVenta`, `RegistradorDeMovimientosDeDinero`.
- Produces:
  - `internal static class CostoDeVenta { static Task<decimal?> CalcularAsync(ICelularRepositorio celulares, CelularEnVenta celular, CancellationToken ct); }`: extraído de `VenderCelularHandler`; única regla del costo copiado.
  - `sealed record GarantiaDeCelular(Guid CelularId, string? Garantia)`; `CambiarEstadoPedidoCommand` suma `IReadOnlyList<GarantiaDeCelular>? Garantias = null`; `CambiarEstadoPedidoRequest` suma `List<GarantiaDeCelularRequest>? Garantias = null` (`GarantiaDeCelularRequest(Guid? CelularId, string? Garantia)`); `CambiarEstadoPedidoHandler` recibe `ICelularRepositorio`.
  - Errores al entregar, con el pedido ya bloqueado y después de `pago_por_revisar`: 409 `garantia_requerida` (falta la de algún iPhone; `celulares: [ids]`; "Elegí la garantía de cada iPhone para entregar el pedido. Si no ves la opción, actualizá la página."); 400 `garantia_invalida` (el texto de la venta manual); 409 `celular_no_reservado` ("El iPhone 13 128 GB Azul ya no está reservado para este pedido. Revisá su ficha."). Garantías de celulares que no son del pedido se ignoran.
  - Orden al entregar: celulares bloqueados → variantes bloqueadas → validar todo → movimientos de stock → una `VentaDeCelular` por iPhone → **un** ingreso `pedido_web` → `pedido.Entregar(…)`. Cliente de la venta: el vínculo actual de la cuenta o, si no hay, `pedido.ClienteId`. Auditoría `vendido` en el celular (`venta`, `pedido`, `precio_final`, `garantia`, `estado`), sin costos.
  - Resumen: `CelularesVendidosAsync` filtra `PedidoId == null`; `PedidosWebEntregadosAsync` suma a cada pedido una `LineaDeCosto(1, CostoTotalSnapshot)` por venta con ese `PedidoId`. El contrato de `GET /finanzas/resumen` no cambia.

- [ ] **Step 1: Write the failing tests**

Unitarias:
```csharp
[Fact] public async Task Entregar_crea_la_venta_con_costo_copiado_y_anota_un_solo_ingreso()
{
    // iPhone 850.000 (compra 600.000 + gasto 20.000) + funda 25.000
    var r = await EntregarAsync(875_000m, "transferencia_bancaria", garantias: [new(iphone.Id, "30_dias")]);
    var venta = Assert.Single(_celulares.Ventas);
    Assert.Equal((850_000m, 620_000m, 230_000m), (venta.PrecioFinal, venta.CostoTotalSnapshot, venta.GananciaSnapshot));
    Assert.Equal((EstadosDeCelular.Vendido, (Guid?)r.Valor!.Id), (iphone.Estado, venta.PedidoId));
    var ingreso = Assert.Single(_finanzas.Movimientos);
    Assert.Equal((OrigenesDeMovimientoDeDinero.PedidoWeb, 875_000m), (ingreso.Origen, ingreso.Monto));
}
[Fact] public async Task Sin_la_garantia_de_cada_iphone_no_entrega_nada()
{
    AssertError(await EntregarAsync(875_000m, "efectivo", garantias: null), TipoError.Conflicto, "garantia_requerida");
    Assert.Equal((EstadosDeCelular.Reservado, 0, 0), (iphone.Estado, _celulares.Ventas.Count, _finanzas.Movimientos.Count));
}
```
Más: `Una_garantia_que_no_existe_responde_garantia_invalida`; `Si_falta_stock_de_la_funda_el_iphone_no_se_vende`; `Sin_costo_de_compra_la_venta_queda_sin_costo_ni_ganancia`; `El_costo_cargado_mientras_estaba_reservado_entra_en_la_copia`; `Un_pedido_sin_iphones_se_entrega_sin_garantias`.

Integración:
```csharp
[Fact] public async Task Un_pedido_con_iphone_cuenta_una_sola_vez_en_el_libro_y_en_el_resumen()
{
    // el mismo pedido, con la funda a costo 9.000; antes, un celular vendido a mano en 900.000 (costo 500.000)
    Assert.Equal([("pedido_web", 875_000m)], await MovimientosDeAsync(pedido.Id, venta.Id));
    Assert.Equal((900_000m, 875_000m, 1_775_000m), (resumen.Ventas.Celulares, resumen.Ventas.PedidosWeb, resumen.Ventas.Total));
    Assert.Equal((500_000m, 629_000m), (resumen.CostoDeLoVendido.Celulares, resumen.CostoDeLoVendido.PedidosWeb));
    Assert.Equal(646_000m, resumen.GananciaBruta);
    Assert.Equal(1_775_000m, resumen.Cuentas.Sum(c => c.Ingresos));
}
```
Más: `Un_iphone_sin_costo_lo_advierte_en_pedido_web` (`costo_faltante`, cantidad 1); `Cobrar_en_efectivo_con_la_caja_abierta_suma_una_vez_a_lo_esperado`; `Dos_entregas_simultaneas_dejan_una_venta_y_un_ingreso`; `Sin_ver_costos_la_venta_del_pedido_llega_sin_costo_ni_ganancia` (Recepción en `GET /celulares/ventas` y en la ficha; Administrador los ve).

- [ ] **Step 2: Run tests to verify they fail**

Run: `cd backend && dotnet test tests/PuntoIOS.UnitTests --filter "FullyQualifiedName~EntregarCelularesTests"`
Expected: FAIL de compilación.

- [ ] **Step 3: Implement**

Como arriba. ADR-0002: en la tabla, fila "Venta de celular" → "sin las que salieron de un pedido (`pedido_id`)"; fila "Pedido web" → "más el `costo_total_snapshot` de cada celular del pedido"; una línea en Consecuencias con el porqué: la fuente es la del ingreso del libro.

- [ ] **Step 4: Run tests to verify they pass**

Run: `cd backend && dotnet test tests/PuntoIOS.UnitTests && dotnet test tests/PuntoIOS.IntegrationTests --filter "FullyQualifiedName~CompraDeIphones|FullyQualifiedName~Pedido|FullyQualifiedName~Finan|FullyQualifiedName~Caja|FullyQualifiedName~ReservasYVentas"`
Expected: PASS (las cifras de `El_resumen_da_las_cifras_exactas_sin_doble_conteo` no cambian).

- [ ] **Step 5: Commit**

```bash
git add -- backend/src backend/tests/PuntoIOS.UnitTests/Pedidos/EntregarCelularesTests.cs backend/tests/PuntoIOS.IntegrationTests/CompraDeIphonesEndpointTests.cs docs/ADR/0002-reglas-de-ganancia-y-flujo.md
git commit -m "Compra de iPhones: al entregar se vende el equipo y el ingreso entra una vez"
```

---

### Task 6: Convivencia con la reserva y la venta a mano (backend)

**Tier:** careful · **Depende de:** Tarea 5

**Files:**
- Create: `backend/src/PuntoIOS.Application/Features/Celulares/ReservadoPorPedido.cs`
- Modify: `backend/src/PuntoIOS.Application/Features/Celulares/Reservas/ReservasHandlers.cs` (solo `ReservarCelularHandler`), `Ventas/VentasHandlers.cs`, `CambiarEstado/CambiarEstadoCelularHandler.cs`, `ActualizarCelular/ActualizarCelularHandler.cs`, `CelularDtos.cs`, `ReservasYVentasDtos.cs`, `ReservasYVentasErrores.cs`
- Test: `backend/tests/PuntoIOS.UnitTests/Celulares/CelularReservadoPorPedidoHandlersTests.cs`, `backend/tests/PuntoIOS.IntegrationTests/CompraDeIphonesEndpointTests.cs`

**Interfaces:**
- Consumes: `CelularEnVenta.ReservadoPorPedidoId`, `VentaDeCelular.PedidoId`, `ICelularRepositorio.ObtenerNumerosDePedidoAsync`.
- Produces:
  - `internal static class ReservadoPorPedido { static Task<Error?> ErrorAsync(ICelularRepositorio celulares, CelularEnVenta celular, CancellationToken ct); }`: null si no lo reservó un pedido; si no, 409 `reservado_por_pedido` (con `pedidoId` y `pedidoNumero`), "Está reservado por el pedido PED-000012: entregalo o cancelalo desde ese pedido." Reservar, vender, cambiar el estado y editar lo miran justo después de `celular_inexistente`, con el celular bloqueado. Las fotos siguen con 409 `celular_no_editable`; costo y gastos se pueden cargar.
  - `sealed record PedidoDelCelularDto(Guid Id, string Numero)`; `CelularDto` suma al final `PedidoDelCelularDto? ReservadoPorPedido`; `VentaDto` y `VentaResumenDto` suman `PedidoDelCelularDto? Pedido` (null en las ventas a mano).

- [ ] **Step 1: Write the failing tests**

```csharp
[Theory] [InlineData("reservar")] [InlineData("vender")] [InlineData("ocultar")] [InlineData("editar")]
public async Task Un_reservado_por_pedido_no_se_toca_a_mano(string accion)
{
    var error = await IntentarAsync(accion, celular.Id);
    Assert.Equal((TipoError.Conflicto, "reservado_por_pedido"), (error!.Tipo, error.Codigo));
    Assert.Equal("PED-000012", error.Datos!["pedidoNumero"]);
    Assert.Equal((EstadosDeCelular.Reservado, 0), (celular.Estado, _celulares.Guardados));
}
```
Más: `La_ficha_dice_que_pedido_lo_reservo_y_la_venta_de_que_pedido_salio`; `Una_reserva_con_sena_no_trae_pedido`; `Se_le_puede_cargar_el_costo`. Integración: `Un_cliente_contra_una_accion_a_mano_gana_uno_solo` (`[Theory]` `accion` = `reservar` | `vender`, `primeroElCliente`; con `ConElCelularBloqueadoAsync`): si gana el cliente, la acción a mano recibe `reservado_por_pedido` y no hay seña ni venta ni movimiento; si gana el local, el cliente recibe `celulares_no_disponibles` y no hay pedido.

- [ ] **Step 2: Run tests to verify they fail**

Run: `cd backend && dotnet test tests/PuntoIOS.UnitTests --filter "FullyQualifiedName~CelularReservadoPorPedidoHandlersTests"`
Expected: FAIL.

- [ ] **Step 3: Implement**

`FichaDeCelular.ArmarAsync` y `ListarVentasHandler` piden los números en una sola consulta por página.

- [ ] **Step 4: Run tests to verify they pass**

Run: `cd backend && dotnet test`
Expected: PASS toda la suite.

- [ ] **Step 5: Commit**

```bash
git add -- backend/src/PuntoIOS.Application/Features/Celulares backend/tests/PuntoIOS.UnitTests/Celulares backend/tests/PuntoIOS.IntegrationTests/CompraDeIphonesEndpointTests.cs
git commit -m "Compra de iPhones: un equipo reservado por un pedido no se toca a mano"
```

---

### Task 7: Frontend — carrito del navegador, API y proveedor con iPhones

**Tier:** careful · **Depende de:** el contrato de las Tareas 3 y 4

**Files:**
- Modify: `frontend/src/features/tienda/carrito/almacen-local.ts`, `api.ts`, `carrito-provider.tsx`, `ejemplos-carrito.test-utils.ts`
- Test: `frontend/src/features/tienda/carrito/almacen-local.test.ts`, `carrito-provider.test.tsx`

**Interfaces:**
- Consumes: DTOs y endpoints de las Tareas 3 y 4.
- Produces:
  - `api.ts`: `CelularDeCarritoDto = { celularId; marca; modelo; almacenamiento; color: string | null; fotoId: string | null; precio: number; problema: "no_disponible" | null }`; `CarritoDto` suma `celulares`; `CelularDePedidoDto = { celularId; marca; modelo; almacenamiento; color: string | null; tieneFoto: boolean; precio: number }`; `PedidoResumenDto` suma `celulares`; `DatosDelPedido` suma `celularesVistos: string[]`; `consultarCarritoPublico(lineas, celulares, signal?)`, `reemplazarCarrito(token, lineas, celulares)`, `fusionarCarrito(token, lineas, celulares)`; `obtenerFotoDeMiCelular(token, pedidoId, celularId, signal?): Promise<Blob>`. Todo lo que devuelve un carrito o un pedido pasa `celulares ?? []`: una API todavía sin actualizar no rompe la página.
  - `almacen-local.ts`: `CLAVE_CELULARES = "puntoios.carrito.celulares.v1"` (lista de ids); `leerCelulares()`, `leerCelularesEnServidor()`, `agregarCelular(id): ResultadoAgregar`, `quitarCelular(id)`, `descontarCelulares(ids)`, `normalizarCelulares(valor: unknown): string[]`. `MAX_LINEAS = 20` cuenta los dos; el aviso entre pestañas escucha las dos claves. `CLAVE_CARRITO` y su formato no cambian: una pestaña vieja que reescribe `v1` no toca los iPhones.
  - `ValorCarrito` suma `agregarCelular(celularId: string): Promise<ResultadoAgregarAlCarrito>`, `quitarCelular(celularId: string): Promise<void>` y `tieneCelular(celularId: string): boolean`; `unidades` y `useUnidadesLocales()` suman los iPhones.
  - Mensaje: `MENSAJE_IPHONE_NO_DISPONIBLE = "Este iPhone ya no está disponible: se vendió o se reservó recién."` si la respuesta de la cuenta lo trae con problema o no lo trae.

- [ ] **Step 1: Write the failing tests**

```ts
it("un carrito v1 guardado se lee igual y sumar un iPhone no lo cambia", () => {
  localStorage.setItem("puntoios.carrito.v1", '[{"varianteId":"v2","cantidad":2}]');
  agregarCelular("c1");
  expect(leerLineas()).toEqual([{ varianteId: "v2", cantidad: 2 }]);
  expect(localStorage.getItem("puntoios.carrito.v1")).toBe('[{"varianteId":"v2","cantidad":2}]');
  expect(leerCelulares()).toEqual(["c1"]);
});
```
Más: `normalizarCelulares` descarta lo que no es texto, repetidos y basura (`"{roto"` → `[]`); `agregar dos veces el mismo iPhone lo deja una vez`; `con 20 líneas no entra un iPhone`. Proveedor: `al ingresar fusiona accesorios e iPhones una sola vez y vacía las dos claves`; `cambiar una cantidad manda también los iPhones en el PUT`; `quitar un iPhone lo saca enseguida y manda la lista sin él`; `si la fusión falla, el iPhone sigue en el navegador`; `una respuesta sin celulares no rompe`; `agregar un iPhone que se acaba de vender avisa`.

- [ ] **Step 2: Run tests to verify they fail**

Run: `cd frontend && npx vitest run src/features/tienda/carrito/almacen-local.test.ts src/features/tienda/carrito/carrito-provider.test.tsx`
Expected: FAIL.

- [ ] **Step 3: Implement**

`lineasDeseadas` pasa a `{ lineas, celulares }` y todo `PUT` manda los dos (`items` faltante vaciaría los accesorios). `claveLocal` y `proyectarCarrito(carrito, lineas, celulares)` miran los dos.

- [ ] **Step 4: Run tests to verify they pass**

Run: `cd frontend && npx vitest run src/features/tienda src/features/catalogo && npm run lint && npm run typecheck`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add -- frontend/src/features/tienda/carrito
git commit -m "Compra de iPhones: el carrito del navegador y de la cuenta llevan celulares"
```

---

### Task 8: Frontend — "Agregar al carrito" en los iPhones y página del carrito

**Tier:** heavy · **Depende de:** Tarea 7

**Files:**
- Create: `frontend/src/features/catalogo/agregar-equipo.tsx`
- Modify: `frontend/src/app/page.tsx`, `frontend/src/app/equipos/[id]/page.tsx`, `frontend/src/features/catalogo/tarjeta-equipo.tsx`, `detalle-equipo-publico.tsx`, `catalogo.css`, `frontend/src/features/canjes/canje.css`, `frontend/src/features/tienda/carrito/pagina-carrito.tsx`
- Test: `frontend/src/features/catalogo/agregar-equipo.test.tsx`, `tarjeta-equipo.test.tsx`, `detalle-equipo-publico.test.tsx`, `frontend/src/features/tienda/carrito/pagina-carrito.test.tsx`

**Interfaces:**
- Consumes: `useCarritoOpcional()`, `ValorCarrito.agregarCelular/quitarCelular/tieneCelular`, `urlDeFoto`, `nombreDelEquipo`, `detalleCorto`, `nombreCompleto`.
- Produces: `useAgregarEquipo(equipo: EquipoPublico): { visible: boolean; enElCarrito: boolean; agregando: boolean; aviso: "agregado" | { error: string } | null; agregar: () => Promise<void> }` (`visible` solo con proveedor, `disponible` y con precio); `BotonAgregarEquipo({ equipo, estado, grande? })`; `AvisoDeAgregado({ estado })`. En `errorDelPedido`: suma `sacar?: string[]`.

Estructura y copy:
- `CarritoProvider` envuelve `/` y `/equipos/[id]`, así el encabezado muestra las unidades también ahí.
- Botón (`btn tie-agregar`): "Agregar al carrito" → "Agregando…" (desactivado). Ya en el carrito: enlace `btn btn-quiet tie-agregar` "Ver carrito" a `/tienda/carrito`; si se acaba de agregar, el foco pasa a ese enlace. `aria-label`: "Agregar al carrito: iPhone 13 128 GB Azul" / "Ver carrito: iPhone 13 128 GB Azul ya está agregado".
- Aviso (`tie-aviso-carrito`, `role="status"`, siempre montado): "Agregado al carrito." / "Ya está en tu carrito." (solo en la ficha) / el error en `form-error`.
- Tarjeta: el botón va en `cat-tarjeta-pie` antes de "Consultar"; el aviso, debajo. Reservado o sin precio: sin botón, como hoy.
- Ficha: `cat-detalle-cta tie-cta` con Agregar (grande), "Consultar por WhatsApp" y "Entregá tu iPhone como parte de pago". Barra del celular: precio + `tie-barra-acciones` con Agregar y WhatsApp solo ícono (`tie-barra-whatsapp`), igual que la ficha de un accesorio.
- CSS (dos reglas): `catalogo.css`, `.cat-tarjeta .tie-agregar` con `position: relative; z-index: 2` (queda sobre el enlace estirado) y las medidas de `.cat-tarjeta .cat-whatsapp`; `canje.css`, sumar `.tie-agregar` a la regla que en el celular oculta `.cat-whatsapp` dentro de `.cat-detalle-cta` (ya está en la barra).
- Carrito: los iPhones van primero, en la misma lista (`car-item`): foto con `urlDeFoto`, nombre con enlace a `/equipos/{id}`, "128 GB · Azul", precio como subtotal y "Quitar" (`aria-label="Quitar iPhone 13 128 GB Azul"`); sin selector. No disponible: `data-problema="no_disponible"`, sin enlace ni precio, "Ya no está disponible: se vendió o se reservó"; sin nombre, "iPhone no disponible". El carrito está vacío solo sin accesorios ni iPhones. Bloquea igual que hoy: "Quitá los productos que no están disponibles para seguir."
- Al confirmar manda `celularesVistos`. Errores: `celulares_no_disponibles` → el `title`, botón `btn btn-quiet cj-boton` "Sacar del carrito" (saca los de `celulares` y borra el error) y relee el carrito; `demasiados_celulares` → el `title` y enlace "Ver mis compras"; `carrito_desactualizado` → "Tu carrito cambió en otro dispositivo. Revisalo y confirmá de nuevo." y lo relee.

- [ ] **Step 1: Write the failing tests**

```tsx
it("si otro lo compró dice cuál es y ofrece sacarlo del carrito", async () => {
  // POST pedidos → 409 celulares_no_disponibles { celulares: [{ celularId: "c1", nombre: "iPhone 13 128 GB Azul" }] }
  fireEvent.click(await screen.findByRole("button", { name: "Confirmar pedido" }));
  expect(await screen.findByRole("alert")).toHaveTextContent("El iPhone 13 128 GB Azul ya no está disponible.");
  fireEvent.click(screen.getByRole("button", { name: "Sacar del carrito" }));
  await waitFor(() => expect(cuerpo("PUT /api/v1/mi-cuenta/carrito")).toEqual({ items: [{ varianteId: "v2", cantidad: 2 }], celulares: [] }));
});
```
Más: `manda celularesVistos con los iPhones que se ven`; `un iPhone no tiene selector de cantidad`; `un carrito solo con un iPhone no está vacío`; `no disponible bloquea la confirmación`; `demasiados_celulares enlaza a Mis compras`. Tarjeta y ficha: `un disponible con precio tiene "Agregar al carrito" fuera del enlace de la tarjeta`; `reservado o sin precio no lo tiene`; `tocarlo dos veces agrega uno`; `ya agregado ofrece "Ver carrito"`; `siguen el canje y WhatsApp`; `sin proveedor no aparece`.

- [ ] **Step 2: Run tests to verify they fail**

Run: `cd frontend && npx vitest run src/features/catalogo src/features/tienda/carrito/pagina-carrito.test.tsx`
Expected: FAIL.

- [ ] **Step 3: Implement**

`agregar-equipo.tsx` importa `tienda.css` después de `catalogo.css` (como `pago-por-transferencia.tsx`).

- [ ] **Step 4: Run tests to verify they pass**

Run: `cd frontend && npx vitest run src/features/catalogo src/features/tienda src/features/canjes && npm run lint && npm run typecheck && npm run build`
Expected: PASS. Mirar `/`, `/equipos/{id}` y `/tienda/carrito` a 390 px y 1280 px: ningún botón repetido ni cortado.

- [ ] **Step 5: Commit**

```bash
git add -- frontend/src/app/page.tsx "frontend/src/app/equipos/[id]/page.tsx" frontend/src/features/catalogo frontend/src/features/canjes/canje.css frontend/src/features/tienda/carrito
git commit -m "Compra de iPhones: agregar al carrito desde el catálogo y la ficha"
```

---

### Task 9: Frontend — Mis compras con iPhones y "Coordinar la entrega por WhatsApp"

**Tier:** medium · **Depende de:** Tarea 7 y el contrato de la Tarea 4

**Files:**
- Create: `frontend/src/features/tienda/carrito/celular-de-pedido.tsx`, `coordinar-entrega.tsx`
- Modify: `frontend/src/features/cuenta/pestana-compras.tsx`, `frontend/src/features/tienda/carrito/pagina-carrito.tsx` (`ConfirmacionDePedido`)
- Test: `frontend/src/features/tienda/carrito/coordinar-entrega.test.tsx`, `pagina-carrito.test.tsx`, `frontend/src/features/cuenta/pestana-compras.test.tsx`

**Interfaces:**
- Consumes: `CelularDePedidoDto`, `obtenerFotoDeMiCelular`, `ImagenPrivada`, `BotonWhatsApp`, `linkDeWhatsApp`.
- Produces:
  - `CelularDePedido({ celular, cargarFoto, ampliable? }: { celular: CelularDePedidoDto; cargarFoto: (celularId: string, signal: AbortSignal) => Promise<Blob>; ampliable?: boolean })`: foto (`foto-miniatura`, 2,75 rem de ancho con `style`; sin foto, el recuadro vacío `aria-hidden`), nombre y "128 GB · Azul". `cargarFoto` estable (`useCallback`).
  - `debeCoordinarEntrega(pedido: Pick<PedidoResumenDto, "estado" | "estadoDePago">): boolean` (`pagado` y `pendiente` o `preparado`); `mensajeDeEntrega(pedido: Pick<PedidoResumenDto, "numero" | "entrega">): string`; `CoordinarEntrega({ pedido })`.

Estructura y copy:
- Lista: la fila de un pedido con iPhones suma un renglón (a todo el ancho, `cuenta-compra-entrega`) con `CelularDePedido` por cada uno, sin enlace adentro (la fila es un botón).
- Detalle: los iPhones van primero en `cuenta-compra-items`, con la foto ampliable, "1 × {precio}" y subtotal.
- `CoordinarEntrega` (`div.cj-destino`), para todos los pedidos pagados sin entregar: título `cj-destino-titulo` "Tu pago está confirmado", texto "Escribinos para coordinar la entrega." y `BotonWhatsApp` grande "Coordinar la entrega por WhatsApp" (`aria-label="Coordinar la entrega por WhatsApp del pedido PED-000012"`). Mensaje: "Hola, ya está confirmado el pago de mi pedido PED-000012. Quiero coordinar el retiro." / con envío, "Quiero coordinar el envío." Sin número configurado: "Te escribimos para coordinar la entrega.", sin botón.
- Va arriba, debajo del estado, en el detalle y en la confirmación (`?pedido=`); mientras se ve, no se repite "Escribinos por WhatsApp" abajo. Con el pago sin confirmar, el pedido entregado o cancelado no aparece.

- [ ] **Step 1: Write the failing tests**

```ts
expect(mensajeDeEntrega({ numero: "PED-000012", entrega: "retiro" })).toBe(
  "Hola, ya está confirmado el pago de mi pedido PED-000012. Quiero coordinar el retiro.");
expect(debeCoordinarEntrega({ estado: "pendiente", estadoDePago: "informado" })).toBe(false);
expect(debeCoordinarEntrega({ estado: "preparado", estadoDePago: "pagado" })).toBe(true);
expect(debeCoordinarEntrega({ estado: "entregado", estadoDePago: "pagado" })).toBe(false);
```
Más: `un pedido pagado solo con accesorios también ofrece coordinar la entrega`; `no repite el botón de WhatsApp`; `sin número de WhatsApp lo explica sin botón`; `la fila y el detalle muestran el iPhone con almacenamiento, color y foto`; `un iPhone sin foto no la pide`; en `pagina-carrito.test.tsx`: `al volver a un pedido ya pagado ofrece coordinar la entrega`.

- [ ] **Step 2: Run tests to verify they fail**

Run: `cd frontend && npx vitest run src/features/cuenta/pestana-compras.test.tsx src/features/tienda/carrito`
Expected: FAIL.

- [ ] **Step 3: Implement**

Como arriba; `coordinar-entrega.tsx` importa `canje.css`.

- [ ] **Step 4: Run tests to verify they pass**

Run: `cd frontend && npx vitest run src/features/cuenta src/features/tienda && npm run lint && npm run typecheck`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add -- frontend/src/features/cuenta/pestana-compras.tsx frontend/src/features/cuenta/pestana-compras.test.tsx frontend/src/features/tienda/carrito
git commit -m "Compra de iPhones: Mis compras muestra el equipo y coordina la entrega"
```

---

### Task 10: Frontend — Pedidos del panel con iPhones y garantía al entregar

**Tier:** heavy · **Depende de:** Tarea 9 y el contrato de la Tarea 5

**Files:**
- Modify: `frontend/src/features/pedidos/api.ts`, `pedidos-page.tsx`, `pedido-detalle.tsx`
- Test: `frontend/src/features/pedidos/api.test.ts`, `pedidos-page.test.tsx`, `pedido-detalle.test.tsx`

**Interfaces:**
- Consumes: `CelularDePedido`, `CelularDePedidoDto` (Tareas 7 y 9), `OPCIONES_DE_GARANTIA`, `DialogoConfirmacion`.
- Produces (`features/pedidos/api.ts`): `PedidoPanelResumen` suma `celulares: CelularDePedidoDto[]`; `DatosDeCambio` suma `garantias?: { celularId: string; garantia: string }[]`; `obtenerFotoDeCelularDePedido(token, id, celularId, signal?): Promise<Blob>`.

Cambios:
- Lista: la fila de un pedido con iPhones suma `CelularDePedido` (sin ampliar) dentro de `orden-row-cuerpo`.
- Ficha, "Ítems": los iPhones primero, con foto, nombre (enlace a `/celulares/{celularId}` con `celulares.ver`; si no, texto), "128 GB · Azul", precio, 1 y subtotal.
- Diálogo "Cobrar y entregar": por cada iPhone un `field` con `select` "Garantía de iPhone 13 128 GB Azul", primera opción "Elegí la garantía" y las de `OPCIONES_DE_GARANTIA`; arranca sin elegir. Si falta: "Elegí la garantía de cada iPhone." El texto del diálogo pasa a "Registra la venta, descuenta el stock, marca vendidos los iPhones y anota el cobro en la caja." solo si hay iPhones.
- Diálogo de cancelar con iPhones suma: "El iPhone queda oculto, fuera de la tienda, hasta que lo vuelvas a publicar desde su ficha." (varios: "Los iPhones quedan ocultos, fuera de la tienda, hasta que los vuelvas a publicar desde sus fichas.").
- Errores: `garantia_requerida` y `garantia_invalida` se corrigen en el diálogo abierto; `celular_no_reservado` cierra, muestra su `title` y relee la ficha.

- [ ] **Step 1: Write the failing tests**

```tsx
it("entregar un pedido con un iPhone pide su garantía y la manda", async () => {
  fireEvent.click(await screen.findByRole("button", { name: "Marcar entregado" }));
  fireEvent.click(screen.getByLabelText("Efectivo"));
  fireEvent.click(screen.getByRole("button", { name: "Cobrar y entregar" }));
  expect(screen.getByRole("alert")).toHaveTextContent("Elegí la garantía de cada iPhone.");
  fireEvent.change(screen.getByLabelText("Garantía de iPhone 13 128 GB Azul"), { target: { value: "30_dias" } });
  fireEvent.click(screen.getByRole("button", { name: "Cobrar y entregar" }));
  await waitFor(() => expect(cuerpoDeEstado()).toEqual({ estado: "entregado", montoCobrado: 875000, metodoPago: "efectivo",
    garantias: [{ celularId: "c1", garantia: "30_dias" }] }));
});
```
Más: `un pedido sin iPhones no pide garantía ni la manda`; `cancelar avisa que el iPhone queda oculto`; `garantia_requerida no cierra el diálogo`; `celular_no_reservado relee la ficha`; `sin celulares.ver el iPhone no es un enlace`; en la lista, `la fila muestra el iPhone con almacenamiento, color y foto`.

- [ ] **Step 2: Run tests to verify they fail**

Run: `cd frontend && npx vitest run src/features/pedidos`
Expected: FAIL.

- [ ] **Step 3: Implement**

Como arriba; al abrir el diálogo se limpian las garantías elegidas antes.

- [ ] **Step 4: Run tests to verify they pass**

Run: `cd frontend && npx vitest run src/features/pedidos && npm run lint && npm run typecheck`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add -- frontend/src/features/pedidos
git commit -m "Compra de iPhones: el panel entrega el equipo con su garantía"
```

---

### Task 11: Frontend — ficha y ventas de celulares con el pedido

**Tier:** medium · **Depende de:** el contrato de la Tarea 6 y el frontend de la parte A

**Files:**
- Modify: `frontend/src/features/celulares/api.ts`, `reservas-api.ts`, `reserva-y-venta.tsx`, `reservas-page.tsx`, `celular-detalle.tsx` (solo pasar `puedeVerPedidos`)
- Test: `frontend/src/features/celulares/reserva-y-venta.test.tsx`, `reservas-api.test.ts`, `reservas-page.test.tsx`

**Interfaces:**
- Consumes: `CelularDto.reservadoPorPedido`, `VentaDto.pedido`, `VentaResumenDto.pedido`.
- Produces: `PedidoDelCelular = { id: string; numero: string }`; `Celular` suma `reservadoPorPedido?: PedidoDelCelular | null`; `Venta` suma `pedido?: PedidoDelCelular | null`; `ReservaYVenta` recibe `puedeVerPedidos: boolean` (`pedidos.ver`).

Cambios:
- Reservado por un pedido: en vez de la reserva con seña, `div.dup-warning` "Reservado por el pedido PED-000012." + "Se entrega o se cancela desde ese pedido." El número es enlace a `/pedidos/{id}` con `pedidos.ver`; si no, texto. Sin Vender, Extender ni Cancelar.
- Vendido por un pedido: "Cliente" sin ficha dice "Compra en la tienda"; fila "Pedido" con el enlace; no se muestran "Seña aplicada" ni "Saldo cobrado" (se cobró en el pedido). Costo y ganancia, como hoy, con `celulares.ver_costos`.
- Lista de ventas: sin cliente y con pedido, "Pedido PED-000012" en lugar de "Consumidor final".
- `reservado_por_pedido` en `MENSAJES`: "Un cliente lo compró desde la tienda: está reservado por un pedido. Actualizamos la ficha.", con `recargar: true`; `celular-detalle.tsx` ya muestra el `title` si el choque es al ocultar o editar.

- [ ] **Step 1: Write the failing tests**

`un celular reservado por un pedido lo dice con enlace y sin acciones` (`link` "PED-000012" → `/pedidos/p12`; no hay botones "Vender", "Extender" ni "Cancelar reserva", ni "No se pudo leer la reserva activa"); `sin pedidos.ver el número no es un enlace`; `una reserva con seña sigue igual`; `una venta por pedido muestra el pedido y no el saldo`; `reservar uno que se acaba de comprar avisa y relee la ficha`; `la lista de ventas dice de qué pedido salió`.

- [ ] **Step 2: Run tests to verify they fail**

Run: `cd frontend && npx vitest run src/features/celulares`
Expected: FAIL.

- [ ] **Step 3: Implement**

Como arriba.

- [ ] **Step 4: Run tests to verify they pass**

Run: `cd frontend && npx vitest run src/features/celulares && npm run lint && npm run typecheck`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add -- frontend/src/features/celulares
git commit -m "Compra de iPhones: la ficha del celular dice qué pedido lo reservó"
```

---

### Task 12: Canje aceptado — "Coordinar por WhatsApp" (parte C)

**Tier:** light · **Depende de:** nada

**Files:**
- Modify: `frontend/src/features/canjes/textos.ts`, `frontend/src/features/cuenta/pestana-canjes.tsx`
- Test: `frontend/src/features/canjes/textos.test.ts`, `frontend/src/features/cuenta/pestana-canjes.test.tsx`

**Interfaces:**
- Consumes: `Canje`, `formatearMonto`, `BotonWhatsApp`, `linkDeWhatsApp`, clases `cj-destino` y `cj-acciones`. Sin cambios de backend: con la oferta aceptada, `ofertaVigente` es la aceptada.
- Produces: `mensajeDeCanjeAceptado(canje: Pick<Canje, "numero" | "modeloNombre" | "almacenamiento" | "ofertaVigente">): string` → "Hola, acepté la oferta de $ 450.000,00 por mi iPhone 13 128 GB (solicitud CAN-000004). Quiero coordinar la entrega."

Estructura: en el detalle, con `estado === "aceptada"`, debajo de la descripción va `div.cj-destino`: título "Coordiná tu canje", texto "Aceptaste $ 450.000,00 por tu iPhone 13 128 GB. Solicitud CAN-000004." y `BotonWhatsApp` grande "Coordinar por WhatsApp" (`aria-label="Coordinar por WhatsApp la solicitud CAN-000004"`). Aparece también apenas se acepta, sin recargar. Mientras se ve, no se repite "Escribinos por WhatsApp" abajo. Sin número configurado: el título y el texto, sin botón. En los demás estados nada cambia.

- [ ] **Step 1: Write the failing tests**

`mensajeDeCanjeAceptado` con el texto exacto (normalizando el espacio de `formatearMonto`); `con la oferta aceptada muestra destacado "Coordinar por WhatsApp" con número, equipo y monto`; `al aceptar la oferta el botón aparece sin recargar`; `una cotizada sigue con "Escribinos por WhatsApp" y sin el destacado`; `sin número de WhatsApp no hay botón`.

- [ ] **Step 2: Run tests to verify they fail**

Run: `cd frontend && npx vitest run src/features/canjes/textos.test.ts src/features/cuenta/pestana-canjes.test.tsx`
Expected: FAIL.

- [ ] **Step 3: Implement**

Como arriba; `pestana-canjes.tsx` importa `canje.css`.

- [ ] **Step 4: Run tests to verify they pass**

Run: `cd frontend && npx vitest run src/features/canjes src/features/cuenta && npm run lint && npm run typecheck`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add -- frontend/src/features/canjes/textos.ts frontend/src/features/canjes/textos.test.ts frontend/src/features/cuenta/pestana-canjes.tsx frontend/src/features/cuenta/pestana-canjes.test.tsx
git commit -m "Canje aceptado: botón destacado para coordinar por WhatsApp"
```

---

### Task 13: Verificación completa y documentación

**Tier:** medium · **Depende de:** Tareas 1–12

**Files:**
- Modify: `docs/SDD.md` (párrafo nuevo "Compra de iPhones" después de "Pago por transferencia": modelo, orden de bloqueos, tope, destinos, endpoints y códigos; ajustar "Reservas y ventas" y "Resumen"), `docs/ROADMAP.md` (ítem nuevo con los resultados reales), `docs/planes/S23.10-carrito-y-pedidos.md` y `docs/planes/F9-reservas-y-venta-de-celulares.md` (nota al pie con enlace a este plan)

- [ ] **Step 1: Run the whole backend suite**

Run: `cd backend && dotnet build && dotnet ef migrations has-pending-model-changes -p src/PuntoIOS.Infrastructure -s src/PuntoIOS.Api && dotnet test`
Expected: build sin advertencias nuevas; modelo sin cambios pendientes; todo PASS (si Docker no corre, anotar que las de integración quedaron sin correr).

- [ ] **Step 2: Run the whole frontend suite**

Run: `cd frontend && npx vitest run && npm run lint && npm run typecheck && npm run build && npx playwright test`
Expected: todo PASS, build sin errores (anotar aparte `stock-sin-conexion`, que depende del entorno: ver ROADMAP).

- [ ] **Step 3: Walk the full flow against a local backend**

Con una base vacía migrada: publicar dos iPhones y una funda → agregar uno y la funda sin sesión → ingresar y ver el carrito fusionado → pedir por transferencia → subir el comprobante → confirmarlo en el panel → ver "Coordinar la entrega por WhatsApp" → entregar con garantía de 30 días → comprobar un solo ingreso en Finanzas, la venta en Celulares y el resumen. Con el otro iPhone: cancelar desde el cliente (vuelve a la tienda) y, en otro pedido, desde el local (queda oculto y ofrece "Volver a publicar"). Repetir la compra en 390 px.

- [ ] **Step 4: Update docs with the real numbers**

Conteos reales de cada comando (no inventar), la migración `CompraDeIphones` y los pasos del dueño, en este orden: migración, backend, frontend. Advertir que, con pedidos de iPhones abiertos, no se vuelve a una versión anterior del backend: cancelaría esos pedidos sin liberar el equipo.

- [ ] **Step 5: Commit**

```bash
git add -- docs/SDD.md docs/ROADMAP.md docs/planes/S23.10-carrito-y-pedidos.md docs/planes/F9-reservas-y-venta-de-celulares.md
git commit -m "Compra de iPhones: documentación y verificación"
```
