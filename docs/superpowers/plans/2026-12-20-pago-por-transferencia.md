# Pago por transferencia — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Que el cliente pague un pedido de la tienda por transferencia bancaria (ve alias, CBU, titular y monto exacto, sube el comprobante) y que el local confirme o rechace ese pago desde el panel, con la reserva de stock de los pedidos sin pagar bajada de 48 a 12 horas.

**Architecture:** Se extiende el módulo Pedidos (S23.10) sin tocar su máquina de estados: `PedidoDeTienda` suma forma de pago, **estado de pago** separado del de preparación y un historial de comprobantes (JSON); el local guarda sus datos bancarios en `Local` (como los ajustes de reservas de celulares) y los edita una pantalla nueva con el permiso `tienda.configurar`. Los comprobantes van al almacén existente (`IAlmacenDeArchivos`). El vigilante de vencidos deja de cancelar pedidos con pago informado o pagado.

**Tech Stack:** ASP.NET Core 10, EF Core 10 + Npgsql (PostgreSQL 16), xUnit + Testcontainers; Next.js 16.4.5, React 19.3, Vitest + Testing Library.

**Spec:** `docs/superpowers/specs/2026-12-19-compra-online-y-plan-canje-design.md` (sección "Pago por transferencia — reglas").

## Global Constraints

- Sin dependencias nuevas (ni NuGet ni npm); nada de Mercado Pago ni pasarelas; sin verificación automática de transferencias.
- Código, nombres, códigos de error, textos y commits en español; UI en sentence case y voseo.
- Datos bancarios nunca en el código ni en `.env`: los carga el dueño desde el panel (columnas de `locales`). Sin datos cargados, "Pagar por transferencia" no aparece.
- `Pedidos:HorasDeReserva` pasa a **12** por defecto (`PedidoDeTienda.HorasDeReservaPorDefecto = 12`) para todos los pedidos; el plazo no se renueva al rechazar un comprobante.
- Estado de pago (`sin_pagar` → `informado` → `pagado` | `rechazado` → `informado`…; `pagado` → `a_devolver` → `devuelto` al cancelar un pagado) separado del estado del pedido (`pendiente`/`preparado`/`entregado`/`cancelado`, sin cambios). Medio: `transferencia` | `efectivo` | `otro`.
- Vence solo un pedido `pendiente` con pago `sin_pagar` o `rechazado`. Nada queda `pagado` sin que alguien del local lo confirme (confirmar el comprobante, registrar el pago a mano o entregar con cobro).
- Comprobante: JPG/PNG/WebP (por contenido, `FormatoDeImagen`) o PDF (`%PDF-`), hasta 10 MB, hasta 10 por pedido, en `IAlmacenDeArchivos` bajo `pedidos/{pedidoId}/comprobantes/{id}.{ext}`; se guardan todos (el rechazado no se pisa); los ven el cliente dueño y el personal con `pedidos.ver`.
- Finanzas (S31) sin cambios: confirmar, registrar o devolver un pago **no** escribe en el libro de dinero; el ingreso se sigue anotando al entregar (el panel precarga el método del cobro según el medio del pago) y un pedido cancelado nunca tuvo ingreso, así que la devolución tampoco escribe.
- Dinero `decimal`/`numeric(12,2)`; el monto a transferir es `pedido.Total` y se muestra con `formatearMonto` (con centavos).
- Errores ProblemDetails con `codigo` (y `campos` cuando corresponde); los 409 nuevos no cambian nada.
- Migración con `dotnet ef migrations add PagoPorTransferencia -p src/PuntoIOS.Infrastructure -s src/PuntoIOS.Api -o Persistence/Migrations` desde `backend/`; solo se agrega a mano el `UPDATE` de datos de la Tarea 3; no se aplica a mano.
- Frontend: botones que guardan con `usePuedeGuardar` (`disabled` + `title={tituloSinConexion(...)}`); lo que lee `params`/`searchParams` dentro de `<Suspense>`.
- Estilo: reutilizar `car-*`/`cat-*` (tienda), `cuenta-*` (Mi cuenta), `shell`/`client-form`/`estado-chip`/`toolbar`/`field` (panel); sin CSS nuevo salvo los colores de `estado-chip pago-estado` en `frontend/src/app/globals.css`, con los valores que ya usan los chips de pedidos (violeta oscuro de marca; Bricolage Grotesque y Figtree ya globales).
- Copy verbatim de la pantalla de pago: `Subí el comprobante antes de [fecha y hora], si no el pedido se cancela y los productos se liberan.`, con la fecha y hora de Argentina en formato `Intl.DateTimeFormat("es-AR", { dateStyle: "medium", timeStyle: "short", hourCycle: "h23", timeZone: "America/Argentina/Buenos_Aires" })` (p. ej. "20 de dic de 2026, 15:30").
- Entorno de este repo en la nube: `dotnet` en `/opt/dotnet10` (`export PATH=/opt/dotnet10:$PATH DOTNET_ROOT=/opt/dotnet10`); integración con Testcontainers necesita Docker (si no corre: `nohup dockerd > /tmp/dockerd.log 2>&1 &`; si no levanta, escribí las pruebas, corré las demás e informalo).
- Si `graphify` está instalado, `graphify update .` al cerrar cada tarea.
- Comparte archivos de catálogo con `2026-12-20-plan-canje.md` (`Permisos.cs`, `IdentidadConfiguraciones.cs`, `TiposDeNotificacion`, `AccionesAuditadas`, `permisos.ts`, `app/panel/page.tsx`, snapshot de migraciones): no se ejecutan en paralelo en ramas distintas. Orden sugerido por el spec: primero el canje.
- Commits chicos al cerrar cada tarea, solo con sus archivos (`git add -- <rutas>`).

## Review Focus

1. **Comprobante subido justo después de `VenceEn` (antes de que pase el vigilante) o a la vez que el vigilante**: 409 `pedido_vencido` y el pedido se cancela igual; con el pedido bloqueado, el vigilante nunca cancela uno que quedó `informado`. → Tarea 2 (dominio), Tarea 5 (handler), Tarea 6 (vigilante).
2. **CBU pegado con espacios o con un dígito cambiado, CUIT mal**: se normaliza a dígitos; 400 `datos_para_transferir_invalidos` con `campos`; nunca se guarda un CBU que no pasa los dígitos verificadores; el formulario lo avisa antes de enviar. → Tareas 1, 4, 7.
3. **Cancelar o entregar con un comprobante sin revisar, o cancelar uno pagado**: el cliente recibe 409 `pago_en_curso`; el local 409 `pago_por_revisar`; cancelar un pagado lo deja `a_devolver` y el panel recuerda devolverlo. → Tareas 2, 5, 6, 10.
4. **El dueño quita los datos bancarios con pedidos por transferencia abiertos, o el comprobante es HEIC / pesa más de 10 MB**: el pedido trae `datosParaTransferir: null` y la pantalla dice "Escribinos por WhatsApp para coordinar el pago." (nunca datos vacíos); el archivo se rechaza con su código y el frontend lo frena antes de subir. → Tareas 5, 8.
5. **"Copiar" en un navegador sin `navigator.clipboard` o con el permiso negado, y doble toque en "Subir comprobante"**: no rompe, muestra "No se pudo copiar: mantené apretado el texto para copiarlo."; el botón se desactiva mientras sube y un segundo envío con el pago ya informado da 409 `pago_no_admite_comprobante`. → Tareas 5, 8.

---

### Task 1: Datos para transferir del local (dominio y validadores)

**Tier:** careful · **Depende de:** nada

**Files:**
- Create: `backend/src/PuntoIOS.Domain/Locales/DatosParaTransferir.cs`
- Modify: `backend/src/PuntoIOS.Domain/Locales/Local.cs`
- Test: `backend/tests/PuntoIOS.UnitTests/Pedidos/DatosParaTransferirTests.cs`

**Interfaces:**
- Consumes: `CambioDeCampo`, `Producto.Limpiar`.
- Produces (namespace `PuntoIOS.Domain.Locales`):
  - `sealed record DatosParaTransferir(string Alias, string Cbu, string Titular, string Banco, string? Cuit)` con constantes `LargoMinimoAlias=6`, `LargoMaximoAlias=20`, `LargoCbu=22`, `LargoMinimoTitular=3`, `LargoMaximoTitular=100`, `LargoMinimoBanco=2`, `LargoMaximoBanco=60`, `LargoCuit=11`; estáticos `string? NormalizarDigitos(string?)`, `bool AliasEsValido(string?)`, `bool CbuEsValido(string?)`, `bool CuitEsValido(string?)`, `IReadOnlyList<string> CamposInvalidos(string? alias, string? cbu, string? titular, string? banco, string? cuit)` (códigos `"alias"`, `"cbu"`, `"titular"`, `"banco"`, `"cuit"`, en ese orden; CUIT vacío es válido), `DatosParaTransferir Normalizar(string? alias, string? cbu, string? titular, string? banco, string? cuit)` (`ArgumentException` si algo no vale).
  - `Local`: `string? TransferenciaAlias`, `TransferenciaCbu`, `TransferenciaTitular`, `TransferenciaBanco`, `TransferenciaCuit`; `DatosParaTransferir? DatosParaTransferir` (null si falta alguno de los cuatro obligatorios); `IReadOnlyList<CambioDeCampo> CambiarDatosParaTransferir(DatosParaTransferir? datos)` (null = quitar todo; cambios con campos `transferencia_alias`, `transferencia_cbu`, `transferencia_titular`, `transferencia_banco`, `transferencia_cuit`).

- [ ] **Step 1: Write the failing tests**

```csharp
[Theory]
[InlineData("2850590940090418135201", true)] [InlineData("0170099220000067797370", true)]
[InlineData("285 0590 9400 9041 8135 201", true)] [InlineData("2850590940090418135202", false)]
[InlineData("285059094009041813520", false)] [InlineData("28505909400904181352011", false)]
[InlineData("", false)] [InlineData(null, false)]
public void Cbu_de_22_digitos_con_sus_dos_digitos_verificadores(string? cbu, bool valido) =>
    Assert.Equal(valido, DatosParaTransferir.CbuEsValido(cbu));
[Theory]
[InlineData("20123456786", true)] [InlineData("20-12345678-6", true)] [InlineData("30500010912", true)]
[InlineData("20123456780", false)] [InlineData("2012345678", false)]
public void Cuit_de_11_digitos_con_digito_verificador(string cuit, bool valido) => Assert.Equal(valido, DatosParaTransferir.CuitEsValido(cuit));
[Theory]
[InlineData("punto.ios.mp", true)] [InlineData("PUNTO-IOS", true)] [InlineData("abc12", false)]
[InlineData("alias.demasiado.largo.x", false)] [InlineData("punto ios", false)] [InlineData("puntoñios", false)]
public void Alias_de_6_a_20_letras_numeros_puntos_o_guiones(string alias, bool valido) => Assert.Equal(valido, DatosParaTransferir.AliasEsValido(alias));
[Fact] public void Campos_invalidos_los_nombra_en_orden_y_el_cuit_es_opcional() =>
    Assert.Equal(["cbu", "banco"], DatosParaTransferir.CamposInvalidos("punto.ios", "2850590940090418135202", "Punto iOS SRL", "", null));
[Fact] public void El_local_guarda_quita_y_registra_los_cambios()
{
    var local = new Local(Guid.NewGuid(), "Punto iOS");
    Assert.Null(local.DatosParaTransferir);
    var cambios = local.CambiarDatosParaTransferir(DatosParaTransferir.Normalizar(" punto.ios ", "285 0590 9400 9041 8135 201", "Punto iOS SRL", "Macro", null));
    Assert.Equal("2850590940090418135201", local.DatosParaTransferir!.Cbu);
    Assert.Equal("punto.ios", local.DatosParaTransferir.Alias);
    Assert.Contains(cambios, c => c.Campo == "transferencia_cbu");
    Assert.Empty(local.CambiarDatosParaTransferir(local.DatosParaTransferir));
    local.CambiarDatosParaTransferir(null);
    Assert.Null(local.DatosParaTransferir);
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `cd backend && dotnet test tests/PuntoIOS.UnitTests --filter "FullyQualifiedName~DatosParaTransferirTests"`
Expected: FAIL de compilación.

- [ ] **Step 3: Implement validators and `Local` changes**

Dígitos verificadores del CBU (bloque 1 = 8 dígitos, bloque 2 = 14):
```csharp
static bool BloqueValido(ReadOnlySpan<char> bloque, ReadOnlySpan<int> pesos)
{
    var suma = 0;
    for (var i = 0; i < pesos.Length; i++) suma += (bloque[i] - '0') * pesos[i];
    return (10 - suma % 10) % 10 == bloque[pesos.Length] - '0';
}
// bloque 1: cbu[..8] con pesos 7,1,3,9,7,1,3 · bloque 2: cbu[8..] con pesos 3,9,7,1,3,9,7,1,3,9,7,1,3
```
CUIT: pesos `5,4,3,2,7,6,5,4,3,2` sobre los 10 primeros; `dv = 11 - suma % 11`; 11 → 0; 10 → inválido; tiene que coincidir con el dígito 11. Alias: recortado, regex `^[A-Za-z0-9.\-]{6,20}$` (se guarda tal cual se escribió, sin espacios de los costados). Titular y banco con `Producto.Limpiar` y sus largos. CBU y CUIT se guardan solo con dígitos.

- [ ] **Step 4: Run tests to verify they pass**

Run: `cd backend && dotnet test tests/PuntoIOS.UnitTests --filter "FullyQualifiedName~DatosParaTransferirTests"`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add -- backend/src/PuntoIOS.Domain/Locales backend/tests/PuntoIOS.UnitTests/Pedidos/DatosParaTransferirTests.cs
git commit -m "Pago por transferencia: datos bancarios del local con CBU y CUIT validados"
```

---

### Task 2: Estado de pago del pedido (dominio) y reserva de 12 horas

**Tier:** careful · **Depende de:** nada

**Files:**
- Modify: `backend/src/PuntoIOS.Domain/Pedidos/CatalogosDePedido.cs`, `backend/src/PuntoIOS.Domain/Pedidos/PedidoDeTienda.cs`, `backend/src/PuntoIOS.Application/Features/Pedidos/PedidosOptions.cs` (solo el comentario)
- Test: `backend/tests/PuntoIOS.UnitTests/Pedidos/PedidoDeTiendaTests.cs`

**Interfaces:**
- Consumes: `MetodosDePago` (Domain/Reparaciones/Entrega.cs).
- Produces (namespace `PuntoIOS.Domain.Pedidos`):
  - `static class FormasDePago { Whatsapp="whatsapp", Transferencia="transferencia"; Catalogo { "Coordinar por WhatsApp", "Transferencia" } }`
  - `static class EstadosDePago { SinPagar="sin_pagar", Informado="informado", Pagado="pagado", Rechazado="rechazado", ADevolver="a_devolver", Devuelto="devuelto"; Catalogo { "Sin pagar", "Pago informado", "Pagado", "Comprobante rechazado", "A devolver", "Devuelto" }; bool PuedeVencer(string) /* sin_pagar o rechazado */; string Nombre(string) }`
  - `static class MediosDePago { Transferencia="transferencia", Efectivo="efectivo", Otro="otro"; Catalogo { "Transferencia", "Efectivo", "Otro" }; string DesdeMetodoDeCobro(string metodoPago) /* transferencia_bancaria → transferencia, efectivo → efectivo, el resto → otro */ }`
  - `static class EstadosDeComprobante { Pendiente="pendiente", Aceptado="aceptado", Rechazado="rechazado" }`
  - `sealed record ComprobanteDePago(Guid Id, string Ruta, string TipoContenido, long Tamano, DateTimeOffset SubidoEn, string Estado, string? MotivoRechazo = null, DateTimeOffset? RevisadoEn = null, Guid? RevisadoPorUsuarioId = null)` con `static ComprobanteDePago Registrar(Guid pedidoId, string extension, string tipoContenido, long tamano, DateTimeOffset ahora)` (`Ruta = $"pedidos/{pedidoId}/comprobantes/{id}.{extension}"`, `Estado = pendiente`).
  - `PedidoDeTienda`: `HorasDeReservaPorDefecto = 12`, `TamanoMaximoComprobanteBytes = 10*1024*1024`, `MaximoComprobantes = 10`; propiedades `FormaDePago`, `EstadoDePago`, `MedioDePago?`, `PagadoEn?`, `PagoRegistradoPorUsuarioId?`, `DevueltoEn?`, `DevueltoPorUsuarioId?`, `List<ComprobanteDePago> Comprobantes`; `bool PagoEnCurso` (informado o pagado); `bool ReservaVencida(DateTimeOffset)` (`pendiente && ahora >= VenceEn`); `bool AdmiteComprobante(DateTimeOffset)`.
  - Métodos: `Crear(…, int horasDeReserva, string formaDePago = FormasDePago.Whatsapp)`; `Vencido(ahora)` = `ReservaVencida(ahora) && EstadosDePago.PuedeVencer(EstadoDePago)`; `InformarPago(ComprobanteDePago, DateTimeOffset)`; `ConfirmarPago(Guid? usuarioId, DateTimeOffset)`; `RechazarComprobante(string? motivo, Guid? usuarioId, DateTimeOffset)` (motivo 3–200); `RegistrarPago(string medio, Guid? usuarioId, DateTimeOffset)`; `RegistrarDevolucion(Guid? usuarioId, DateTimeOffset)`; `Entregar(Guid?, DateTimeOffset, IReadOnlyDictionary<Guid, decimal?>? costos = null, string? metodoDeCobro = null)`; `Cancelar` con las reglas de pago. Estado que no corresponde → `InvalidOperationException`; dato inválido → `ArgumentException`.

- [ ] **Step 1: Write the failing tests** (en `PedidoDeTiendaTests`, con `Ahora = 2026-12-20T15:00Z` y un pedido creado con `PedidosOptions` por defecto)

```csharp
[Fact] public void Por_defecto_la_reserva_dura_12_horas()
{
    Assert.Equal(12, PedidoDeTienda.HorasDeReservaPorDefecto);
    Assert.Equal(12, new PedidosOptions().HorasDeReserva);
    Assert.Equal(Ahora.AddHours(12), Pedido(horas: new PedidosOptions().HorasDeReserva).VenceEn);
}
[Fact] public void Con_pago_informado_o_pagado_no_vence_y_rechazado_vence_con_el_plazo_original()
{
    var p = Pedido(forma: FormasDePago.Transferencia);
    p.InformarPago(Comprobante(p), Ahora.AddHours(1));
    Assert.False(p.Vencido(p.VenceEn.AddHours(5)));
    p.RechazarComprobante("No se ve el monto", Gestor, Ahora.AddHours(2));
    Assert.Equal(Ahora.AddHours(12), p.VenceEn);
    Assert.True(p.Vencido(p.VenceEn));
}
[Fact] public void Informar_el_pago_con_la_reserva_vencida_falla()
{
    var p = Pedido(forma: FormasDePago.Transferencia);
    Assert.False(p.AdmiteComprobante(p.VenceEn));
    Assert.Throws<InvalidOperationException>(() => p.InformarPago(Comprobante(p), p.VenceEn));
}
```
Más casos:
- `Informar_desde_whatsapp_pasa_a_transferencia_solo_si_esta_pendiente` (pendiente → `FormaDePago == "transferencia"`, `EstadoDePago == "informado"`; preparado por WhatsApp → lanza; preparado por transferencia → se puede).
- `Rechazar_conserva_el_comprobante_y_otro_vuelve_a_informado` (`Comprobantes.Count == 2`, el primero `Estado == "rechazado"` con `MotivoRechazo`; motivo `"no"` lanza `ArgumentException`).
- `Confirmar_solo_con_pago_informado` (`EstadoDePago == "pagado"`, `MedioDePago == "transferencia"`, el último comprobante `aceptado` con `RevisadoPorUsuarioId`; desde `sin_pagar` lanza).
- `Registrar_pago_a_mano_con_transferencia_efectivo_u_otro` (`"cheque"` lanza `ArgumentException`; con `informado` lanza `InvalidOperationException`; en un cancelado lanza).
- `El_cliente_no_cancela_con_pago_informado_o_pagado` (`Cancelar("cliente", …)` lanza).
- `El_local_no_cancela_con_pago_informado_y_cancelar_un_pagado_lo_deja_a_devolver` (`EstadoDePago == "a_devolver"`; `RegistrarDevolucion` → `"devuelto"` con `DevueltoEn`; devolver sin `a_devolver` lanza).
- `[Theory] Entregar_sin_pagar_queda_pagado_con_el_medio_del_cobro` (`"efectivo"` → `"efectivo"`, `"transferencia_bancaria"` → `"transferencia"`, `"tarjeta_debito"` → `"otro"`); `Entregar_con_pago_informado_falla`; un pagado sigue pagado con su medio.
- `Ya_no_admite_comprobantes_despues_de_10`.

- [ ] **Step 2: Run tests to verify they fail**

Run: `cd backend && dotnet test tests/PuntoIOS.UnitTests --filter "FullyQualifiedName~PedidoDeTiendaTests"`
Expected: FAIL de compilación.

- [ ] **Step 3: Implement the domain changes**

`AdmiteComprobante(ahora)` = estado `pendiente` o `preparado`, pago `sin_pagar` o `rechazado`, `!ReservaVencida(ahora)`, (`FormaDePago == transferencia` o estado `pendiente`) y `Comprobantes.Count < MaximoComprobantes`. `InformarPago` exige `AdmiteComprobante`, agrega el comprobante, pone `FormaDePago = transferencia` y `EstadoDePago = informado`. `ConfirmarPago`/`RechazarComprobante` reemplazan el último comprobante con `with { … }` (como `Entregar` con `Items`). `Cancelar`: cliente o vencimiento con `PagoEnCurso` → lanza; local con `informado` → lanza; local con `pagado` → `EstadoDePago = a_devolver`. `Entregar`: con `informado` lanza; si `metodoDeCobro` viene y el pago no está `pagado`, queda `pagado` con `MediosDePago.DesdeMetodoDeCobro(metodoDeCobro)` y `PagadoEn = ahora`. Actualizar el comentario de `PedidosOptions.HorasDeReserva` ("por defecto, 12").

- [ ] **Step 4: Run tests to verify they pass**

Run: `cd backend && dotnet test tests/PuntoIOS.UnitTests --filter "FullyQualifiedName~Pedido"`
Expected: PASS (incluidos los de `PedidosHandlersTests` que ya existían).

- [ ] **Step 5: Commit**

```bash
git add -- backend/src/PuntoIOS.Domain/Pedidos backend/src/PuntoIOS.Application/Features/Pedidos/PedidosOptions.cs backend/tests/PuntoIOS.UnitTests/Pedidos/PedidoDeTiendaTests.cs
git commit -m "Pago por transferencia: estado de pago del pedido y reserva de 12 horas"
```

---

### Task 3: Persistencia, permiso `tienda.configurar`, aviso y migración

**Tier:** medium · **Depende de:** Tareas 1 y 2

**Files:**
- Modify: `backend/src/PuntoIOS.Infrastructure/Persistence/Configurations/PedidosConfiguraciones.cs`, `backend/src/PuntoIOS.Infrastructure/Persistence/Configurations/ClientesConfiguraciones.cs` (`LocalConfiguration`)
- Modify: `backend/src/PuntoIOS.Application/Features/Pedidos/Puertos/IPedidoRepositorio.cs`, `backend/src/PuntoIOS.Infrastructure/Persistence/PedidoRepositorio.cs`
- Modify: `backend/src/PuntoIOS.Domain/Identidad/Permisos.cs`, `backend/src/PuntoIOS.Infrastructure/Persistence/Configurations/IdentidadConfiguraciones.cs`, `backend/src/PuntoIOS.Domain/Notificaciones/Notificacion.cs`, `backend/src/PuntoIOS.Domain/Auditoria/RegistroAuditoria.cs`
- Create: `backend/src/PuntoIOS.Infrastructure/Persistence/Migrations/<timestamp>_PagoPorTransferencia.cs` (generada)
- Test: `backend/tests/PuntoIOS.IntegrationTests/MigracionPagoPorTransferenciaTests.cs`; Modify: `backend/tests/PuntoIOS.UnitTests/Notificaciones/NotificacionTests.cs` (el conteo de `TiposDeNotificacion.Todos` sube en 1), `backend/tests/PuntoIOS.UnitTests/Pedidos/FakesPedidos.cs` (`Local? Local { get; set; }`, `ObtenerLocalAsync`, `FiltroDePedidos? UltimoFiltro` que guarda el filtro de `ListarAsync`)

**Interfaces:**
- Consumes: Tareas 1 y 2.
- Produces:
  - `Permisos.TiendaConfigurar = "tienda.configurar"` ("Cargar los datos bancarios para cobrar los pedidos por transferencia"), grupo `GrupoPedidos`; solo Administrador y Admin2 (en `IdentidadConfiguraciones`, `gestion` excluye también `TiendaConfigurar`).
  - `TiposDeNotificacion.PagoInformado = "pago_informado"` (en `Todos`).
  - `AccionesAuditadas.PagoInformado = "pago_informado"`, `PagoConfirmado = "pago_confirmado"`, `ComprobanteRechazado = "comprobante_rechazado"`, `PagoRegistrado = "pago_registrado"`, `DevolucionRegistrada = "devolucion_registrada"`.
  - `IPedidoRepositorio.ObtenerLocalAsync(Guid localId, CancellationToken) → Task<Local?>` (seguido, para editarlo); `FiltroDePedidos(IReadOnlyCollection<string>? Estados, string? Texto, IReadOnlyCollection<string>? EstadosDePago = null)`; `ListarVencidosAsync` solo devuelve pendientes con `estado_de_pago` `sin_pagar` o `rechazado`.
  - Columnas `pedidos_tienda`: `forma_de_pago` (default `'whatsapp'`), `estado_de_pago` (default `'sin_pagar'`), `medio_de_pago`, `pagado_en`, `pago_registrado_por_usuario_id`, `devuelto_en`, `devuelto_por_usuario_id`, `comprobantes` (JSON); checks de forma, estado de pago y medio; índice `(local_id, estado_de_pago)`. Columnas `locales`: `transferencia_alias` (20), `transferencia_cbu` (22), `transferencia_titular` (100), `transferencia_banco` (60), `transferencia_cuit` (11).

- [ ] **Step 1: Write the failing integration tests**

`MigracionPagoPorTransferenciaTests` (patrón de `MigracionComprasYPermisosTests`; `MigracionAnterior` = la última antes de `PagoPorTransferencia`, hoy `PlanCanje` si ese plan ya corrió o `"20261219110756_CostoEnLineasDeVenta"` si no):
```csharp
[Fact] public async Task Los_pedidos_existentes_quedan_por_whatsapp_sin_pagar_y_sin_comprobantes()
{
    // migra hasta MigracionAnterior, inserta un pedido pendiente con SQL, migra hasta PagoPorTransferencia y lo lee con el DbContext
    Assert.Equal((FormasDePago.Whatsapp, EstadosDePago.SinPagar), (pedido.FormaDePago, pedido.EstadoDePago));
    Assert.Empty(pedido.Comprobantes);
}
[Fact] public async Task Tienda_configurar_es_solo_de_administrador_y_admin2()
{
    Assert.Contains("tienda.configurar", await PermisosAsync(conexion, RolesDeSistema.AdministradorId));
    Assert.Contains("tienda.configurar", await PermisosAsync(conexion, RolesDeSistema.Admin2Id));
    Assert.DoesNotContain("tienda.configurar", await PermisosAsync(conexion, RolesDeSistema.GestionId));
    Assert.DoesNotContain("tienda.configurar", await PermisosAsync(conexion, RolesDeSistema.RecepcionVentasId));
}
[Fact] public async Task El_repositorio_no_lista_como_vencidos_los_pedidos_con_pago_informado_o_pagado()
{
    // tres pendientes vencidos: sin_pagar, informado, pagado → ListarVencidosAsync devuelve solo el sin_pagar;
    // ListarAsync(new FiltroDePedidos(null, null, [EstadosDePago.Informado]), …) devuelve solo el informado
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `cd backend && dotnet test tests/PuntoIOS.IntegrationTests --filter "FullyQualifiedName~MigracionPagoPorTransferenciaTests"`
Expected: FAIL (compilación: `ObtenerLocalAsync` / columnas inexistentes).

- [ ] **Step 3: Implement configuration, repository and migration**

`OwnsMany(p => p.Comprobantes, c => c.ToJson("comprobantes"))`. Generar `dotnet ef migrations add PagoPorTransferencia -p src/PuntoIOS.Infrastructure -s src/PuntoIOS.Api -o Persistence/Migrations` y agregar al final de `Up` `UPDATE pedidos_tienda SET comprobantes = '[]' WHERE comprobantes IS NULL;` (así un pedido viejo se lee con la lista vacía). La migración inserta `tienda.configurar` para Administrador (`…0001`) y Admin2 (`…0005`) desde `HasData`; sin SQL para roles hechos a mano.

- [ ] **Step 4: Run tests to verify they pass**

Run: `cd backend && dotnet build && dotnet test tests/PuntoIOS.IntegrationTests --filter "FullyQualifiedName~MigracionPagoPorTransferenciaTests|FullyQualifiedName~PedidosEndpointTests" && dotnet test tests/PuntoIOS.UnitTests`
Expected: PASS (los `PedidosEndpointTests` existentes siguen pasando).

- [ ] **Step 5: Commit**

```bash
git add -- backend/src backend/tests/PuntoIOS.IntegrationTests/MigracionPagoPorTransferenciaTests.cs backend/tests/PuntoIOS.UnitTests
git commit -m "Pago por transferencia: columnas, permiso tienda.configurar y migración"
```

---

### Task 4: Configuración de la tienda y opciones de pago (backend)

**Tier:** medium · **Depende de:** Tarea 3

**Files:**
- Create: `backend/src/PuntoIOS.Application/Features/Pedidos/Transferencias/DatosParaTransferirHandlers.cs`
- Create: `backend/src/PuntoIOS.Api/Controllers/ConfiguracionTiendaController.cs`
- Modify: `backend/src/PuntoIOS.Application/Features/Pedidos/PedidoDtos.cs` (`DatosParaTransferirDto`, `OpcionesDePagoDto`), `backend/src/PuntoIOS.Application/Features/Pedidos/PedidosErrores.cs`, `backend/src/PuntoIOS.Api/Controllers/MiCuentaPedidosController.cs`, `backend/src/PuntoIOS.Api/Extensions/ServiceCollectionExtensions.cs`
- Test: `backend/tests/PuntoIOS.UnitTests/Pedidos/DatosParaTransferirHandlersTests.cs`, `backend/tests/PuntoIOS.IntegrationTests/PagoPorTransferenciaEndpointTests.cs`

**Interfaces:**
- Consumes: `Local.CambiarDatosParaTransferir`, `DatosParaTransferir.CamposInvalidos/Normalizar` (Tarea 1), `IPedidoRepositorio.ObtenerLocalAsync` (Tarea 3), `ILocalActual`, `ICurrentUserAccessor`, `IAuditoriaRepositorio`, `PedidosOptions`.
- Produces:
  - `sealed record DatosParaTransferirDto(string? Alias, string? Cbu, string? Titular, string? Banco, string? Cuit)` con `static DatosParaTransferirDto Desde(DatosParaTransferir?)` (todo null si no hay) — también la usa la Tarea 5.
  - `sealed record OpcionesDePagoDto(bool TransferenciaDisponible, int HorasDeReserva)`.
  - `ObtenerDatosParaTransferirHandler.HandleAsync(CancellationToken) → Resultado<DatosParaTransferirDto>`; `sealed record CambiarDatosParaTransferirCommand(string? Alias, string? Cbu, string? Titular, string? Banco, string? Cuit)`; `CambiarDatosParaTransferirHandler.HandleAsync(CambiarDatosParaTransferirCommand, CancellationToken) → Resultado<DatosParaTransferirDto>`; `ObtenerOpcionesDePagoHandler.HandleAsync(CancellationToken) → Resultado<OpcionesDePagoDto>` (`HorasDeReserva = Math.Max(1, opciones.HorasDeReserva)`).
  - `PedidosErrores.DatosParaTransferirInvalidos = "datos_para_transferir_invalidos"` (400, `campos`).
  - Endpoints: `GET /api/v1/tienda/datos-para-transferir` y `PUT /api/v1/tienda/datos-para-transferir` (cuerpo `DatosParaTransferirRequest(string? Alias, string? Cbu, string? Titular, string? Banco, string? Cuit)`; todo vacío = quitar) con `tienda.configurar` → 200 `DatosParaTransferirDto` / 400 `datos_para_transferir_invalidos` / 403. `GET /api/v1/mi-cuenta/opciones-de-pago` (política `sesion-valida`) → 200 `OpcionesDePagoDto`.

- [ ] **Step 1: Write the failing tests**

Unitarias:
```csharp
[Fact] public async Task Guardar_normaliza_audita_y_las_opciones_ofrecen_transferencia()
{
    var r = await Cambiar().HandleAsync(new("punto.ios", "285 0590 9400 9041 8135 201", "Punto iOS SRL", "Macro", "20-12345678-6"), ct);
    Assert.Equal(("2850590940090418135201", "20123456786"), (r.Valor!.Cbu, r.Valor.Cuit));
    Assert.Equal((EntidadesAuditadas.Local, AccionesAuditadas.Editado), (_auditoria.Registros.Single().Entidad, _auditoria.Registros.Single().Accion));
    Assert.Equal(new OpcionesDePagoDto(true, 12), (await Opciones().HandleAsync(ct)).Valor);
}
[Fact] public async Task Datos_invalidos_responden_los_campos_y_no_guardan()
{
    var r = await Cambiar().HandleAsync(new("abc", "2850590940090418135202", "Punto iOS SRL", "Macro", "20123456780"), ct);
    Assert.Equal("datos_para_transferir_invalidos", r.Error!.Codigo);
    Assert.Equal(new[] { "alias", "cbu", "cuit" }, (IEnumerable<string>)r.Error.Datos!["campos"]!);
    Assert.Null(_pedidos.Local!.DatosParaTransferir);
}
```
Más: `Todo_vacio_quita_los_datos_y_las_opciones_ya_no_ofrecen_transferencia` (`OpcionesDePagoDto(false, 12)`).

Integración (`PagoPorTransferenciaEndpointTests`, límites altos como `PedidosEndpointTests`):
- `Solo_administrador_y_admin2_configuran_los_datos` (Admin 200; Gestión 403; Recepción 403; cliente 403; un `PUT` válido y luego `GET` devuelve lo guardado).
- `Las_opciones_de_pago_del_cliente_siguen_a_los_datos_del_local` (sin datos `{ transferenciaDisponible: false, horasDeReserva: 12 }`; con datos `true`).

- [ ] **Step 2: Run tests to verify they fail**

Run: `cd backend && dotnet test tests/PuntoIOS.UnitTests --filter "FullyQualifiedName~DatosParaTransferirHandlersTests"`
Expected: FAIL de compilación.

- [ ] **Step 3: Implement handlers and controllers**

`CambiarDatosParaTransferirHandler`: si los cinco vienen vacíos → `CambiarDatosParaTransferir(null)`; si no, `CamposInvalidos` (400 con `campos`, mensaje "Revisá los datos marcados.") o `Normalizar`; audita `editado` en `local` solo si hubo cambios (como `CambiarAjustesDeReservasHandler`) y guarda con `IPedidoRepositorio.GuardarCambiosAsync`.

- [ ] **Step 4: Run tests to verify they pass**

Run: `cd backend && dotnet test tests/PuntoIOS.UnitTests --filter "FullyQualifiedName~Pedidos" && dotnet test tests/PuntoIOS.IntegrationTests --filter "FullyQualifiedName~PagoPorTransferenciaEndpointTests"`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add -- backend/src backend/tests/PuntoIOS.UnitTests/Pedidos backend/tests/PuntoIOS.IntegrationTests/PagoPorTransferenciaEndpointTests.cs
git commit -m "Pago por transferencia: configuración de la tienda y opciones de pago"
```

---

### Task 5: Cliente — elegir transferencia, subir y ver el comprobante

**Tier:** careful · **Depende de:** Tarea 4

**Files:**
- Create: `backend/src/PuntoIOS.Application/Common/Archivos/FormatoDeComprobante.cs`, `backend/src/PuntoIOS.Application/Features/Pedidos/MisPedidos/PagoDeMiPedidoHandlers.cs`
- Modify: `backend/src/PuntoIOS.Application/Features/Pedidos/PedidoDtos.cs`, `PedidosErrores.cs`, `NotificadorDePedidos.cs`, `CrearPedido/CrearPedidoHandler.cs`, `MisPedidos/MisPedidosHandlers.cs`
- Modify: `backend/src/PuntoIOS.Api/Controllers/MiCuentaPedidosController.cs`, `backend/src/PuntoIOS.Api/Extensions/ServiceCollectionExtensions.cs`
- Test: `backend/tests/PuntoIOS.UnitTests/Pedidos/PagosDePedidoHandlersTests.cs`, `backend/tests/PuntoIOS.IntegrationTests/PagoPorTransferenciaEndpointTests.cs`

**Interfaces:**
- Consumes: Tareas 1–4; `IAlmacenDeArchivos`, `FormatoDeImagen`, `NotificadorDeReparaciones.Pesos`.
- Produces:
  - `static class FormatoDeComprobante { (string TipoContenido, string Extension)? Detectar(ReadOnlySpan<byte> cabecera) }`: lo de `FormatoDeImagen` más `%PDF-` → `("application/pdf", "pdf")`.
  - DTOs: `ComprobanteDto(Guid Id, string TipoContenido, DateTimeOffset SubidoEn, string Estado, string? MotivoRechazo, DateTimeOffset? RevisadoEn)`; `PedidoResumenDto` suma al final `string FormaDePago, string EstadoDePago`; `PedidoDto` suma al final `string FormaDePago, string EstadoDePago, string? MedioDePago, DateTimeOffset? PagadoEn, DateTimeOffset? DevueltoEn, IReadOnlyList<ComprobanteDto> Comprobantes, DatosParaTransferirDto? DatosParaTransferir` con `static PedidoDto Desde(PedidoDeTienda p, DatosParaTransferir? delLocal, DateTimeOffset ahora)` (`DatosParaTransferir` solo si `delLocal` no es null y `p.AdmiteComprobante(ahora)`); `PedidoPanelResumenDto` suma `FormaDePago, EstadoDePago`; `PedidoPanelDto` suma `FormaDePago, EstadoDePago, MedioDePago, PagadoEn, DevueltoEn, Comprobantes`. `sealed record ArchivoDeComprobante(Stream Contenido, string TipoContenido)`.
  - `CrearPedidoCommand` suma `string? FormaDePago = null` (null o vacío = `whatsapp`); `CrearPedidoRequest` suma `string? FormaDePago = null`.
  - `InformarPagoHandler.HandleAsync(string uid, Guid pedidoId, Stream contenido, long tamano, CancellationToken) → Resultado<PedidoDto>`; `ObtenerMiComprobanteHandler.HandleAsync(string uid, Guid pedidoId, Guid comprobanteId, CancellationToken) → Resultado<ArchivoDeComprobante>`.
  - `NotificadorDePedidos.PagoInformadoAsync(PedidoDeTienda, DateTimeOffset, CancellationToken) → Task<int>` (título "Pago informado del pedido {Numero}", texto "{NombreCliente} subió el comprobante de {Pesos(Total)}. Revisalo y confirmá el pago.", enlace `/pedidos/{id}`).
  - Códigos nuevos en `PedidosErrores`: `forma_de_pago_invalida` (400), `transferencia_no_disponible` (409), `pedido_vencido` (409), `pago_no_admite_comprobante` (409), `demasiados_comprobantes` (409), `comprobante_invalido` (400), `comprobante_muy_grande` (400), `comprobante_inexistente` (404), `pago_en_curso` (409).
  - Endpoints en `/api/v1/mi-cuenta`: `POST pedidos` acepta `formaDePago` (`whatsapp` | `transferencia`) → 400 `forma_de_pago_invalida`, 409 `transferencia_no_disponible`; `POST pedidos/{id:guid}/comprobante` (multipart, campo `archivo`, `LimitesDeMiCuenta.Escrituras`, tope del formulario 16 MB + 1 MB como la foto de perfil) → 200 `PedidoDto` / 400 `comprobante_invalido` | `comprobante_muy_grande` / 404 `pedido_inexistente` / 409 `transferencia_no_disponible` | `pedido_vencido` | `demasiados_comprobantes` | `pago_no_admite_comprobante`; `GET pedidos/{id:guid}/comprobantes/{comprobanteId:guid}` → archivo (`nosniff`, `Cache-Control: private, max-age=3600`) / 404 `comprobante_inexistente` (también si el pedido es ajeno); `POST pedidos/{id}/cancelar` → 409 `pago_en_curso` con pago informado o pagado.

- [ ] **Step 1: Write the failing tests**

Unitarias (`PagosDePedidoHandlersTests`, con `PedidoRepoEnMemoria.Local` con datos bancarios):
```csharp
[Fact] public async Task Informar_guarda_el_comprobante_avisa_y_el_pedido_ya_no_vence()
{
    var p = await CrearPedidoAsync(FormasDePago.Transferencia);
    var r = await Informar().HandleAsync(Uid, p.Id, Pdf(), Pdf().Length, ct);
    Assert.Equal(EstadosDePago.Informado, r.Valor!.EstadoDePago);
    Assert.Equal("application/pdf", r.Valor.Comprobantes.Single().TipoContenido);
    Assert.Single(_almacen.Archivos.Keys, k => k.StartsWith($"pedidos/{p.Id}/comprobantes/"));
    Assert.Equal("Pago informado del pedido PED-000001", _notificaciones.Notificaciones.Single(n => n.Tipo == "pago_informado").Titulo);
    Assert.Equal(0, await Vencer(reloj: p.VenceEn.AddHours(1)).HandleAsync(ct));
}
[Fact] public async Task Informar_con_la_reserva_vencida_responde_pedido_vencido_y_no_guarda_el_archivo()
{
    _reloj.Ahora = p.VenceEn.AddMinutes(2);
    var r = await Informar().HandleAsync(Uid, p.Id, Jpeg(), Jpeg().Length, ct);
    Assert.Equal("pedido_vencido", r.Error!.Codigo);
    Assert.Empty(_almacen.Archivos);
}
```
Más: `Crear_con_transferencia_sin_datos_del_local_responde_transferencia_no_disponible`; `Crear_con_forma_desconocida_responde_forma_de_pago_invalida`; `El_pedido_por_transferencia_trae_los_datos_para_transferir_y_sin_datos_del_local_trae_null`; `Un_archivo_heic_o_de_mas_de_10_MB_responde_su_codigo`; `Un_segundo_comprobante_con_el_pago_informado_responde_pago_no_admite_comprobante`; `Con_10_comprobantes_responde_demasiados_comprobantes`; `El_cliente_no_cancela_con_pago_informado` (409 `pago_en_curso`, la reserva no se libera); `El_comprobante_de_un_pedido_ajeno_es_inexistente`.

Integración (`PagoPorTransferenciaEndpointTests`):
- `Flujo_cliente_transferencia_comprobante_y_vista` (admin carga datos → cliente crea con `formaDePago = "transferencia"` → 201 con `datosParaTransferir.cbu == "2850590940090418135201"`, `estadoDePago == "sin_pagar"`, `venceEn - creadoEn == 12 h` → sube un PNG → 200 `informado` → `GET …/comprobantes/{id}` devuelve `image/png`; otro cliente → 404).
- `Un_pedido_por_whatsapp_pasa_a_transferencia_al_subir_el_comprobante` (`formaDePago` pasa a `transferencia`).
- `Cancelar_con_pago_informado_responde_409_pago_en_curso`.

- [ ] **Step 2: Run tests to verify they fail**

Run: `cd backend && dotnet test tests/PuntoIOS.UnitTests --filter "FullyQualifiedName~PagosDePedidoHandlersTests"`
Expected: FAIL de compilación.

- [ ] **Step 3: Implement**

`InformarPagoHandler`: cuenta (404) → leer el archivo entero (tamaño `0 < t ≤ 10 MB`, `FormatoDeComprobante.Detectar`) → transacción con `BloquearPedidoAsync` y `ObtenerDeLaCuentaAsync` → en este orden: sin datos del local → `transferencia_no_disponible`; `ReservaVencida(ahora)` con pago que puede vencer → `pedido_vencido`; `Comprobantes.Count >= 10` → `demasiados_comprobantes`; `!AdmiteComprobante(ahora)` → `pago_no_admite_comprobante` → `ComprobanteDePago.Registrar`, `almacen.GuardarAsync`, `InformarPago`, auditoría `pago_informado` (cambios `estado_de_pago` y `forma_de_pago` si cambió), `PagoInformadoAsync`, guardar. Mensajes: `pedido_vencido` "La reserva de este pedido venció. Hacé el pedido de nuevo."; `pago_no_admite_comprobante` "Este pedido ya no admite comprobantes. Si necesitás algo, escribinos por WhatsApp."; `comprobante_invalido` "El comprobante tiene que ser una imagen (JPG, PNG o WebP) o un PDF."; `comprobante_muy_grande` "El comprobante puede pesar hasta 10 MB."; `pago_en_curso` "Ya nos informaste el pago: para cancelar el pedido escribinos por WhatsApp."; `transferencia_no_disponible` "Por ahora no tomamos transferencias desde la web. Elegí coordinar por WhatsApp." Los handlers que devuelven `PedidoDto` (crear, obtener, cancelar, informar) leen el local con `ObtenerLocalAsync(local.LocalId)` y pasan `reloj.GetUtcNow()`.

- [ ] **Step 4: Run tests to verify they pass**

Run: `cd backend && dotnet test tests/PuntoIOS.UnitTests --filter "FullyQualifiedName~Pedidos" && dotnet test tests/PuntoIOS.IntegrationTests --filter "FullyQualifiedName~PagoPorTransferenciaEndpointTests|FullyQualifiedName~PedidosEndpointTests"`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add -- backend/src backend/tests/PuntoIOS.UnitTests/Pedidos backend/tests/PuntoIOS.IntegrationTests/PagoPorTransferenciaEndpointTests.cs
git commit -m "Pago por transferencia: el cliente elige transferencia y sube el comprobante"
```

---

### Task 6: Panel — revisar pagos, registrar, devolver; entregar y cancelar con pago

**Tier:** careful · **Depende de:** Tarea 5

**Files:**
- Create: `backend/src/PuntoIOS.Application/Features/Pedidos/Panel/PagosDePedidoHandlers.cs`
- Modify: `backend/src/PuntoIOS.Application/Features/Pedidos/Panel/PedidosPanelHandlers.cs`, `backend/src/PuntoIOS.Application/Features/Pedidos/ReservasDePedido.cs`, `PedidosErrores.cs`
- Modify: `backend/src/PuntoIOS.Api/Controllers/PedidosController.cs`, `backend/src/PuntoIOS.Api/Extensions/ServiceCollectionExtensions.cs`
- Test: `backend/tests/PuntoIOS.UnitTests/Pedidos/PagosDePedidoHandlersTests.cs`, `backend/tests/PuntoIOS.UnitTests/Pedidos/PedidosHandlersTests.cs`, `backend/tests/PuntoIOS.IntegrationTests/PagoPorTransferenciaEndpointTests.cs`

**Interfaces:**
- Consumes: Tareas 2–5.
- Produces:
  - `ConfirmarPagoHandler.HandleAsync(Guid pedidoId, Guid? comprobanteId, CancellationToken) → Resultado<PedidoPanelDto>`; `RechazarComprobanteHandler.HandleAsync(Guid pedidoId, Guid? comprobanteId, string? motivo, CancellationToken)`; `RegistrarPagoHandler.HandleAsync(Guid pedidoId, string? medio, CancellationToken)`; `RegistrarDevolucionHandler.HandleAsync(Guid pedidoId, CancellationToken)`; `ObtenerComprobanteDePedidoHandler.HandleAsync(Guid pedidoId, Guid comprobanteId, CancellationToken) → Resultado<ArchivoDeComprobante>`.
  - `ListarPedidosQuery` suma `string? Pago = null`: vacío = todos; `sin_pagar`, `informado`, `pagado`, `rechazado`, `a_devolver`, `devuelto`; otro → 400 `pago_invalido`.
  - `CambiarEstadoPedidoHandler`: entregar o cancelar (local) con pago `informado` → 409 `pago_por_revisar` ("Revisá el comprobante antes: confirmá o rechazá el pago."); entregar pasa el método del cobro a `Entregar`; cancelar un `pagado` lo deja `a_devolver`. `ReservasDePedido.Auditar` suma el cambio `estado_de_pago` cuando cambió.
  - Códigos nuevos: `comprobante_requerido` (400, "Falta indicar qué comprobante revisaste."), `comprobante_desactualizado` (409, "El cliente subió otro comprobante. Revisalo antes de seguir."), `pago_no_informado` (409), `pago_ya_registrado` (409), `medio_invalido` (400), `sin_devolucion_pendiente` (409), `pago_por_revisar` (409), `pago_invalido` (400); `motivo_requerido`/`motivo_invalido` se reusan para el rechazo.
  - Endpoints en `/api/v1/pedidos` (`pedidos.gestionar` salvo indicación): `GET ?estado=&pago=&q=&page=` (`pedidos.ver`); `POST {id:guid}/pago/confirmar` cuerpo `{ comprobanteId }` (el comprobante que revisó el empleado) → 200 `PedidoPanelDto` / 404 `pedido_inexistente` / 400 `comprobante_requerido` (falta o mal formado) / 409 `pago_no_informado` | `comprobante_desactualizado` (no es el último del pedido; no cambia nada), en ese orden; `POST {id:guid}/pago/rechazar` cuerpo `{ comprobanteId, motivo }` → 404 `pedido_inexistente` / 400 `comprobante_requerido` | `motivo_requerido` | `motivo_invalido` / 409 `pago_no_informado` | `comprobante_desactualizado`, en ese orden; `POST {id:guid}/pago/registrar` cuerpo `RegistrarPagoRequest(string? Medio)` → 400 `medio_invalido` / 409 `pago_ya_registrado` (pagado, a devolver, devuelto) | `pago_por_revisar` (informado) | `transicion_invalida` (cancelado); `POST {id:guid}/pago/devolucion` → 409 `sin_devolucion_pendiente`; `GET {id:guid}/comprobantes/{comprobanteId:guid}` (`pedidos.ver`) → archivo / 404 `comprobante_inexistente`.

- [ ] **Step 1: Write the failing tests**

Unitarias:
```csharp
[Fact] public async Task Confirmar_deja_pagado_por_transferencia_y_audita()
{
    var r = await Confirmar().HandleAsync(pedidoInformado.Id, ct);
    Assert.Equal((EstadosDePago.Pagado, MediosDePago.Transferencia), (r.Valor!.EstadoDePago, r.Valor.MedioDePago));
    Assert.Equal(AccionesAuditadas.PagoConfirmado, _auditoria.Registros.Last().Accion);
    Assert.Empty(_finanzas.Movimientos); // el libro de dinero no se toca hasta entregar
}
[Fact] public async Task Entregar_o_cancelar_con_pago_informado_responde_pago_por_revisar_y_no_cambia_nada()
{
    var r = await CambiarEstado().HandleAsync(new(pedidoInformado.Id, "entregado", null, 25_000m, "transferencia_bancaria"), ct);
    Assert.Equal((TipoError.Conflicto, "pago_por_revisar"), (r.Error!.Tipo, r.Error.Codigo));
    Assert.Equal(EstadosDePedido.Pendiente, pedidoInformado.Estado);
}
```
Más: `Rechazar_exige_motivo_y_deja_rechazado_con_el_plazo_original`; `Registrar_pago_a_mano_acepta_transferencia_efectivo_u_otro` y `"cheque"` → `medio_invalido`; `Registrar_sobre_un_pagado_responde_pago_ya_registrado`; `Cancelar_un_pagado_lo_deja_a_devolver_y_audita_el_estado_de_pago`; `La_devolucion_solo_desde_a_devolver`; `Entregar_sin_pagar_con_efectivo_queda_pagado_en_efectivo_y_anota_el_cobro_como_hoy`; `[Theory] Listar_filtra_por_pago` (`"informado"` → `UltimoFiltro.EstadosDePago == ["informado"]`; `"x"` → 400 `pago_invalido`). En `PedidosHandlersTests`: `El_vigilante_no_vence_pedidos_con_pago_informado_o_pagado` (y sí uno `rechazado` vencido).

Integración: `Flujo_panel_confirma_rechaza_y_devuelve` (filtro `?pago=informado` lo lista → rechazar con motivo → el cliente sube otro → confirmar → cancelar con motivo → `estadoDePago == "a_devolver"` → devolución → `"devuelto"`); `Gestion_ve_y_maneja_pagos_y_tecnico_no` (Gestión 200; Técnico 403 en `pago/confirmar` y en el comprobante).

- [ ] **Step 2: Run tests to verify they fail**

Run: `cd backend && dotnet test tests/PuntoIOS.UnitTests --filter "FullyQualifiedName~Pagos|FullyQualifiedName~PedidosHandlersTests"`
Expected: FAIL.

- [ ] **Step 3: Implement**

Cada handler en `EjecutarEnTransaccionAsync` con `BloquearPedidoAsync`, valida el estado de pago antes de llamar al dominio, audita (`pago_confirmado`, `comprobante_rechazado` con `motivo`, `pago_registrado` con `medio`, `devolucion_registrada`) y devuelve `PedidoPanelDto` con el email de la cuenta como `ObtenerPedidoHandler`. Mensajes: `pago_no_informado` "No hay un comprobante para revisar."; `pago_ya_registrado` "El pago de este pedido ya está registrado."; `sin_devolucion_pendiente` "Este pedido no tiene una devolución pendiente."; `medio_invalido` "Elegí el medio: transferencia, efectivo u otro."

- [ ] **Step 4: Run tests to verify they pass**

Run: `cd backend && dotnet test tests/PuntoIOS.UnitTests && dotnet test tests/PuntoIOS.IntegrationTests --filter "FullyQualifiedName~Pedido|FullyQualifiedName~PagoPorTransferencia"`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add -- backend/src backend/tests/PuntoIOS.UnitTests/Pedidos backend/tests/PuntoIOS.IntegrationTests/PagoPorTransferenciaEndpointTests.cs
git commit -m "Pago por transferencia: revisión de pagos y devoluciones en el panel"
```

---

### Task 7: Frontend — Configuración de la tienda

**Tier:** medium · **Depende de:** el contrato de la Tarea 4

**Files:**
- Create: `frontend/src/app/configuracion-tienda/page.tsx`
- Create: `frontend/src/features/configuracion-tienda/api.ts`, `validaciones.ts`, `datos-para-transferir-page.tsx`, `link-configuracion-tienda.tsx`
- Modify: `frontend/src/app/panel/page.tsx` (`<LinkConfiguracionTienda />` antes de `<LinkUsuarios />`), `frontend/src/features/auth/permisos.ts` (`"tienda.configurar": "Cargar los datos bancarios para cobrar los pedidos por transferencia"`)
- Test: `frontend/src/features/configuracion-tienda/validaciones.test.ts`, `datos-para-transferir-page.test.tsx`, `link-configuracion-tienda.test.tsx`

**Interfaces:**
- Consumes: `GET`/`PUT /api/v1/tienda/datos-para-transferir`; `RequirePersonal`, `useAuth`, `useMe`, `SessionBar`, `Marca`, `BackLink`, `DialogoConfirmacion`, `usePuedeGuardar`, `IconoModulo`.
- Produces: `type DatosParaTransferir = { alias: string | null; cbu: string | null; titular: string | null; banco: string | null; cuit: string | null }`; `obtenerDatosParaTransferir(token, signal?)`, `guardarDatosParaTransferir(token, datos)`; `normalizarDigitos(texto)`, `cbuEsValido(texto)`, `aliasEsValido(texto)`, `cuitEsValido(texto)` (mismos algoritmos que la Tarea 1), `erroresDeDatos(datos): Partial<Record<"alias" | "cbu" | "titular" | "banco" | "cuit", string>>`; `DatosParaTransferirPage()`; `LinkConfiguracionTienda()` (solo con `tienda.configurar`; `IconoModulo nombre="finanzas"`, "Configuración de la tienda", hint "Datos para cobrar por transferencia").

Estructura: `shell shell-wide`, `panel-head`, `BackLink` "Volver al panel", título "Configuración de la tienda", `section.client-form` "Datos para cobrar por transferencia" con la bajada "Los ve el cliente que elige pagar su pedido por transferencia. Sin estos datos, la opción no aparece en la tienda."; campos `field`: "Alias", "CBU" (hint "22 números"), "Titular de la cuenta", "Banco", "CUIT (opcional)"; botones "Guardar"/"Guardando…" y, si hay datos, "Quitar datos" (`DialogoConfirmacion` "¿Quitar los datos bancarios?", "Los clientes ya no van a poder elegir pagar por transferencia.", confirmar "Sí, quitar"). Estados: "Cargando…", "Tu rol no permite configurar la tienda." (403), "No se pudo cargar la configuración. Intentá de nuevo." + "Reintentar". Mensajes: "Datos guardados." / "Datos quitados: la tienda ya no ofrece pagar por transferencia."; errores por campo: alias "El alias tiene de 6 a 20 letras, números, puntos o guiones.", cbu "El CBU tiene 22 números y no coincide con sus dígitos verificadores. Revisalo.", titular "Escribí el titular (3 a 100 caracteres).", banco "Escribí el banco.", cuit "El CUIT tiene 11 números y no coincide con su dígito verificador."; un 400 `datos_para_transferir_invalidos` marca los `campos` del backend con esos mismos textos.

- [ ] **Step 1: Write the failing tests**

```ts
expect(cbuEsValido("285 0590 9400 9041 8135 201")).toBe(true);
expect(cbuEsValido("2850590940090418135202")).toBe(false);
expect(cuitEsValido("20-12345678-6")).toBe(true);
expect(cuitEsValido("20123456780")).toBe(false);
expect(aliasEsValido("punto.ios")).toBe(true);
expect(aliasEsValido("abc12")).toBe(false);
```
Página: `un CBU con un dígito mal no se envía y lo marca`; `guarda y manda el CBU solo con dígitos` (cuerpo `{ alias: "punto.ios", cbu: "2850590940090418135201", titular: "Punto iOS SRL", banco: "Macro", cuit: null }`); `quitar pide confirmación y manda todo null`; `un 403 muestra "Tu rol no permite configurar la tienda."`; `sin conexión "Guardar" está desactivado`. Link: `aparece solo con tienda.configurar`.

- [ ] **Step 2: Run tests to verify they fail**

Run: `cd frontend && npx vitest run src/features/configuracion-tienda`
Expected: FAIL.

- [ ] **Step 3: Implement**

Como arriba; `page.tsx` con `RequirePersonal`, como `app/pedidos/page.tsx`.

- [ ] **Step 4: Run tests to verify they pass**

Run: `cd frontend && npx vitest run src/features/configuracion-tienda && npm run lint && npx tsc --noEmit`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add -- frontend/src/app/configuracion-tienda frontend/src/app/panel/page.tsx frontend/src/features/configuracion-tienda frontend/src/features/auth/permisos.ts
git commit -m "Pago por transferencia: pantalla de configuración de la tienda"
```

---

### Task 8: Frontend — elegir cómo pagar y pantalla de pago

**Tier:** heavy · **Depende de:** el contrato de las Tareas 4 y 5

**Files:**
- Create: `frontend/src/features/tienda/carrito/pago.ts`, `frontend/src/features/tienda/carrito/pago-por-transferencia.tsx`
- Modify: `frontend/src/features/tienda/carrito/api.ts`, `frontend/src/features/tienda/carrito/pagina-carrito.tsx`
- Test: `frontend/src/features/tienda/carrito/pago.test.ts`, `pago-por-transferencia.test.tsx`, `pagina-carrito.test.tsx`

**Interfaces:**
- Consumes: `GET /api/v1/mi-cuenta/opciones-de-pago`, `POST /api/v1/mi-cuenta/pedidos` con `formaDePago`, `POST …/pedidos/{id}/comprobante`, DTOs de la Tarea 5; `formatearMonto`, `usePuedeGuardar`, `BotonWhatsApp`, `linkDeWhatsApp`.
- Produces:
  - En `api.ts`: `FormaDePago = "whatsapp" | "transferencia"`; `EstadoDePago = "sin_pagar" | "informado" | "pagado" | "rechazado" | "a_devolver" | "devuelto"`; `ComprobanteDto = { id; tipoContenido; subidoEn; estado: "pendiente" | "aceptado" | "rechazado"; motivoRechazo: string | null; revisadoEn: string | null }`; `DatosParaTransferirDto = { alias: string; cbu: string; titular: string; banco: string; cuit: string | null }`; `OpcionesDePago = { transferenciaDisponible: boolean; horasDeReserva: number }`; `PedidoResumenDto` suma `formaDePago`, `estadoDePago`; `PedidoDto` suma `medioDePago`, `pagadoEn`, `devueltoEn`, `comprobantes`, `datosParaTransferir: DatosParaTransferirDto | null`; `DatosDelPedido` suma `formaDePago`; `obtenerOpcionesDePago(token, signal?)`, `subirComprobante(token, pedidoId, archivo: File): Promise<PedidoDto>` (campo `archivo`), `obtenerComprobante(token, pedidoId, comprobanteId, signal?): Promise<Blob>`.
  - En `pago.ts`: `fechaHoraDeArgentina(iso: string): string`, `textoDelPlazoDePago(venceEn: string): string`, `montoParaCopiar(monto: number): string` (`25000` → `"25000"`, `25000.5` → `"25000,50"`), `horasDeReserva(pedido: Pick<PedidoResumenDto, "creadoEn" | "venceEn">): number` (redondeado), `copiarTexto(texto: string): Promise<boolean>` (false si no hay `navigator.clipboard` o falla), `validarComprobante(archivo: File): string | null`.
  - `PagoPorTransferencia({ pedido, obtenerToken, onPedido }: { pedido: PedidoDto; obtenerToken: () => Promise<string>; onPedido: (pedido: PedidoDto) => void })`.

Estructura y copy:
- Formulario del carrito (`FormularioDePedido`): al montar con sesión de cliente pide `obtenerOpcionesDePago`; si `transferenciaDisponible`, `fieldset.car-entrega` "Pago" con `label.car-opcion` "Pagar por transferencia" (nota "Te mostramos los datos para transferir y subís el comprobante.") y "Coordinar por WhatsApp" (nota "Te escribimos para coordinar el pago y la entrega."), con "Pagar por transferencia" elegido de entrada; si no hay transferencia o las opciones fallan, sin `fieldset` y por WhatsApp. La nota de reserva usa `horasDeReserva` de las opciones (12 si fallan): con WhatsApp "No se paga ahora: te escribimos para coordinar el pago y la entrega. Reservamos el stock {horas} horas."; con transferencia "Reservamos el stock {horas} horas: si no subís el comprobante antes, el pedido se cancela." Botón "Confirmar pedido" sin cambios. `transferencia_no_disponible` → muestra su mensaje, vuelve a pedir las opciones y deja WhatsApp.
- Confirmación: con `formaDePago === "transferencia"` el bloque "Qué sigue" se reemplaza por `PagoPorTransferencia`; con WhatsApp queda el texto de hoy con las horas del pedido (`horasDeReserva(pedido)`).
- `PagoPorTransferencia` (`section.car-confirmacion-pasos`, título "Pagá por transferencia"):
  - con `datosParaTransferir`: "Transferí exactamente {formatearMonto(total)} a esta cuenta:"; `dl` con Alias, CBU, Titular, Banco, CUIT (si hay) y Monto; botón `btn btn-quiet btn-small` "Copiar" junto a alias, CBU y monto (`aria-label="Copiar alias"`, etc.; copia `montoParaCopiar` para el monto) con "Copiado" por 2 s o "No se pudo copiar: mantené apretado el texto para copiarlo."; el texto queda seleccionable; `textoDelPlazoDePago(venceEn)` si el pedido está `pendiente`; `input type="file" accept="image/jpeg,image/png,image/webp,application/pdf"` "Comprobante de la transferencia" + botón "Subir comprobante"/"Subiendo…" (desactivado mientras sube, sin archivo o sin conexión); validación local con `validarComprobante` ("El comprobante tiene que ser una imagen (JPG, PNG o WebP) o un PDF." / "El comprobante puede pesar hasta 10 MB."); éxito → `onPedido(pedido)` y "Recibimos tu comprobante. Lo revisamos y te confirmamos el pago."; con `estadoDePago === "rechazado"` arriba: "Rechazamos el comprobante anterior: {motivoRechazo}. Subí otro."; errores 409 con el `title` del backend.
  - con `estadoDePago === "informado"`: "Recibimos tu comprobante. Lo revisamos y te confirmamos el pago." (sin datos ni subida); `pagado`: "Pago confirmado."
  - sin `datosParaTransferir` y sin pago en curso: "Escribinos por WhatsApp para coordinar el pago." + `BotonWhatsApp`.

- [ ] **Step 1: Write the failing tests**

```ts
// pago.test.ts
expect(textoDelPlazoDePago("2026-12-20T18:30:00Z")).toBe(
  "Subí el comprobante antes de 20 de dic de 2026, 15:30, si no el pedido se cancela y los productos se liberan.",
);
expect(montoParaCopiar(25000)).toBe("25000");
expect(montoParaCopiar(25000.5)).toBe("25000,50");
expect(horasDeReserva({ creadoEn: "2026-12-20T03:00:00Z", venceEn: "2026-12-20T15:00:00Z" })).toBe(12);
Object.defineProperty(navigator, "clipboard", { value: undefined, configurable: true }); expect(await copiarTexto("x")).toBe(false);
// pagina-carrito.test.tsx
it("con transferencia disponible elige transferencia y muestra los datos y el plazo al confirmar", async () => {
  // GET opciones → { transferenciaDisponible: true, horasDeReserva: 12 }; POST pedidos → pedido con datosParaTransferir
  fireEvent.click(await screen.findByRole("button", { name: "Confirmar pedido" }));
  expect(JSON.parse(String(llamada("POST /api/v1/mi-cuenta/pedidos").body)).formaDePago).toBe("transferencia");
  expect(await screen.findByText("2850590940090418135201")).toBeInTheDocument();
  expect(screen.getByText(/^Subí el comprobante antes de /)).toBeInTheDocument();
});
```
Más en `pagina-carrito.test.tsx`: `sin transferencia disponible no muestra la elección y manda whatsapp`; la nota "No se paga ahora: te escribimos para coordinar el pago y la entrega. Reservamos el stock 12 horas." reemplaza a la de 48 (actualizar la prueba existente); `transferencia_no_disponible vuelve a WhatsApp con el mensaje`. En `pago-por-transferencia.test.tsx`: `copia el CBU y avisa "Copiado"` (`navigator.clipboard.writeText` simulado con `"2850590940090418135201"`); `sin clipboard muestra "No se pudo copiar: mantené apretado el texto para copiarlo."`; `sube el comprobante una sola vez aunque se toque dos veces` (un solo POST, botón desactivado mientras sube); `una HEIC no se sube`; `sin datos del local ofrece WhatsApp`; `con rechazado muestra el motivo y deja subir otro`; `sin conexión "Subir comprobante" está desactivado`.

- [ ] **Step 2: Run tests to verify they fail**

Run: `cd frontend && npx vitest run src/features/tienda/carrito`
Expected: FAIL.

- [ ] **Step 3: Implement**

Como arriba. `fechaHoraDeArgentina` con el `Intl.DateTimeFormat` de Global Constraints.

- [ ] **Step 4: Run tests to verify they pass**

Run: `cd frontend && npx vitest run src/features/tienda && npm run lint && npx tsc --noEmit`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add -- frontend/src/features/tienda/carrito
git commit -m "Pago por transferencia: elección en el carrito y pantalla de pago"
```

---

### Task 9: Frontend — Mis compras con el pago

**Tier:** medium · **Depende de:** Tarea 8

**Files:**
- Create: `frontend/src/features/tienda/carrito/vista-de-comprobante.tsx`
- Modify: `frontend/src/features/cuenta/pestana-compras.tsx`, `frontend/src/app/globals.css` (chips `pago-estado`)
- Test: `frontend/src/features/cuenta/pestana-compras.test.tsx`, `frontend/src/features/tienda/carrito/vista-de-comprobante.test.tsx`

**Interfaces:**
- Consumes: Tarea 8 (`PagoPorTransferencia`, `obtenerComprobante`, tipos, `horasDeReserva`).
- Produces: `VistaDeComprobante({ comprobante, cargar }: { comprobante: ComprobanteDto; cargar: (signal: AbortSignal) => Promise<Blob> })` (imagen: miniatura `foto-miniatura` en un enlace a la blob URL; PDF: enlace "Ver comprobante (PDF)"; la URL se revoca al desmontar); `textoDeEstadoDePago(estado: string): string | null` (`informado` "Pago informado", `pagado` "Pagado", `rechazado` "Comprobante rechazado", `a_devolver` "Te lo devolvemos", `devuelto` "Devuelto", `sin_pagar` → null); `descripcionDeEstado` pasa a recibir también `creadoEn` y `venceEn`.

Cambios en la pestaña:
- Fila: chip `estado-chip pago-estado` con `data-estado` cuando `textoDeEstadoDePago` no es null.
- `descripcionDeEstado`: vencido → `Venció la reserva de ${horasDeReserva(pedido)} horas` (un pedido viejo dice 48, uno nuevo 12).
- Detalle, sección "Pago" (`dl.cuenta-compra-datos` "Forma de pago" y "Estado del pago"): si `datosParaTransferir` y `formaDePago === "transferencia"` → `PagoPorTransferencia`; si es por WhatsApp y trae `datosParaTransferir` → botón `btn btn-quiet` "Pagar por transferencia" que lo despliega; lista "Comprobantes" con fecha, estado ("En revisión", "Aceptado", "Rechazado: {motivo}") y `VistaDeComprobante`; `a_devolver` → "Cancelamos el pedido: te devolvemos lo que pagaste por transferencia."; `devuelto` → "Te devolvimos el pago el {fecha}."
- "Cancelar pedido" se oculta con pago `informado` o `pagado` y aparece "Ya nos informaste el pago: para cancelar el pedido escribinos por WhatsApp."; un 409 `pago_en_curso` muestra ese mismo texto y recarga.
- `globals.css` junto a `.estado-chip.pedido-estado`: `pago-estado` `informado` `#e8b04a`, `pagado` `#3ccf7a`, `rechazado` `#f0646e`, `a_devolver` `var(--violet)`, `devuelto` `#7d7889` con `opacity: 0.85`.

- [ ] **Step 1: Write the failing tests**

```ts
expect(descripcionDeEstado({ ...pedido(), estado: "cancelado", canceladoPor: "vencimiento",
  creadoEn: "2026-12-20T03:00:00Z", venceEn: "2026-12-20T15:00:00Z" })).toBe("Venció la reserva de 12 horas");
expect(descripcionDeEstado({ ...pedido(), estado: "cancelado", canceladoPor: "vencimiento" })).toBe("Venció la reserva de 48 horas"); // fixture actual: 05 → 07 dic
```
Más: `con pago informado no ofrece cancelar y lo explica`; `un pedido por WhatsApp con datos ofrece "Pagar por transferencia" y lo despliega`; `muestra los comprobantes con su estado y el motivo del rechazo`; `la fila muestra el chip "Pago informado"`; `a_devolver lo explica`. `vista-de-comprobante.test.tsx`: `un PDF se ofrece como "Ver comprobante (PDF)"` y `una imagen se muestra como miniatura`.

- [ ] **Step 2: Run tests to verify they fail**

Run: `cd frontend && npx vitest run src/features/cuenta src/features/tienda/carrito/vista-de-comprobante.test.tsx`
Expected: FAIL.

- [ ] **Step 3: Implement**

Como arriba.

- [ ] **Step 4: Run tests to verify they pass**

Run: `cd frontend && npx vitest run src/features/cuenta src/features/tienda && npm run lint && npx tsc --noEmit`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add -- frontend/src/features/cuenta frontend/src/features/tienda/carrito/vista-de-comprobante.tsx frontend/src/features/tienda/carrito/vista-de-comprobante.test.tsx frontend/src/app/globals.css
git commit -m "Pago por transferencia: pago y comprobantes en Mis compras"
```

---

### Task 10: Frontend — Pedidos del panel con pagos

**Tier:** heavy · **Depende de:** Tarea 9 y el contrato de la Tarea 6

**Files:**
- Modify: `frontend/src/features/pedidos/api.ts`, `frontend/src/features/pedidos/pedidos-page.tsx`, `frontend/src/features/pedidos/pedido-detalle.tsx`
- Test: `frontend/src/features/pedidos/api.test.ts`, `pedidos-page.test.tsx`, `pedido-detalle.test.tsx`

**Interfaces:**
- Consumes: endpoints de la Tarea 6; `VistaDeComprobante`, `textoDeEstadoDePago` (Tarea 9); `ComprobanteDto` (Tarea 8).
- Produces (en `features/pedidos/api.ts`): `FILTROS_DE_PAGO` (`""` "Todos", `informado` "Pagos para revisar", `sin_pagar` "Sin pagar", `pagado` "Pagados", `a_devolver` "A devolver"); `FiltrosPedidos` suma `pago: string`; `PedidoPanelResumen` suma `formaDePago`, `estadoDePago`; `PedidoPanel` suma `medioDePago`, `pagadoEn`, `devueltoEn`, `comprobantes: ComprobanteDto[]`; `MEDIOS_DE_PAGO` (`transferencia` "Transferencia", `efectivo` "Efectivo", `otro` "Otro"); `confirmarPago(token, id, comprobanteId)` (cuerpo `{ comprobanteId }`), `rechazarComprobante(token, id, comprobanteId, motivo)` (cuerpo `{ comprobanteId, motivo }`), `registrarPago(token, id, medio)`, `registrarDevolucion(token, id)`, `obtenerComprobanteDePedido(token, id, comprobanteId, signal?)`; `metodoDeCobroSugerido(medio: string | null): string` (`transferencia` → `"transferencia_bancaria"`, `efectivo` → `"efectivo"`, resto → `""`).

Cambios:
- Lista: `select` "Pago" (`FILTROS_DE_PAGO`, por defecto "Todos") junto a "Estado", manda `pago=` solo si no está vacío; chip `estado-chip pago-estado` en la fila con `textoDeEstadoDePago`.
- Ficha: `section.client-form` "Pago" con forma de pago ("Transferencia" / "Coordinar por WhatsApp"), estado del pago, medio y fecha si está pagado, monto exacto (`formatearMonto(total)`), y "Comprobantes" (fecha, estado, motivo, `VistaDeComprobante`). Acciones con `pedidos.gestionar` y `usePuedeGuardar`:
  - `informado`: "Confirmar pago" (`DialogoConfirmacion` "¿Confirmás el pago de {monto}?", "Revisá que la transferencia esté acreditada en la cuenta.", confirmar "Sí, confirmar el pago") y "Rechazar comprobante" (diálogo con `textarea` "Motivo" obligatorio 3–200, confirmar "Sí, rechazar el comprobante"; el diálogo no se cierra con `motivo_requerido`/`motivo_invalido`).
  - `sin_pagar`/`rechazado` con el pedido no cancelado: "Marcar como pagado" (diálogo con `select` "Medio" de `MEDIOS_DE_PAGO`, confirmar "Marcar pagado").
  - `a_devolver`: aviso destacado "Devolvé el pago por transferencia y después tocá \"Marqué la devolución\"." + botón "Marqué la devolución" (diálogo "¿Ya devolviste el pago?", confirmar "Sí, ya lo devolví").
- Diálogo de entregar: el método arranca con `metodoDeCobroSugerido(medioDePago)` si el pago está `pagado`; con `informado` el botón "Marcar entregado" sigue visible y un 409 `pago_por_revisar` muestra "Revisá el comprobante antes: confirmá o rechazá el pago." Diálogo de cancelar con pago `pagado`: suma "El pago no se devuelve solo: devolvelo por transferencia y después tocá \"Marqué la devolución\"."
- Mensajes de éxito: "Pago confirmado.", "Comprobante rechazado: el cliente puede subir otro.", "Pago registrado.", "Devolución registrada."; `comprobanteId` es el del último comprobante de la ficha que se está mostrando. Errores `pago_no_informado`, `comprobante_desactualizado`, `pago_ya_registrado`, `sin_devolucion_pendiente` → su texto y recarga la ficha.

- [ ] **Step 1: Write the failing tests**

```ts
it("con pago informado confirma el pago y muestra el comprobante", async () => {
  // GET /api/v1/pedidos/p12 → estadoDePago "informado" con un comprobante PDF; POST …/pago/confirmar con { comprobanteId } → pagado
  expect(await screen.findByRole("link", { name: "Ver comprobante (PDF)" })).toBeInTheDocument();
  fireEvent.click(screen.getByRole("button", { name: "Confirmar pago" }));
  fireEvent.click(screen.getByRole("button", { name: "Sí, confirmar el pago" }));
  await screen.findByText("Pago confirmado.");
});
```
Más: `rechazar pide el motivo y lo manda` (cuerpo `{ comprobanteId, motivo: "No se ve el monto" }`); `marcar como pagado manda el medio` (`{ medio: "efectivo" }`); `a_devolver ofrece "Marqué la devolución"`; `entregar un pagado por transferencia arranca con "Transferencia bancaria"`; `cancelar un pagado avisa que el pago no se devuelve solo`; `sin pedidos.gestionar no hay acciones de pago`; en `pedidos-page.test.tsx`: `el filtro "Pagos para revisar" manda pago=informado` y `la fila muestra el chip del pago`; en `api.test.ts`: `listarPedidos` sin `pago` no lo manda.

- [ ] **Step 2: Run tests to verify they fail**

Run: `cd frontend && npx vitest run src/features/pedidos`
Expected: FAIL.

- [ ] **Step 3: Implement**

Como arriba; reutilizar `DialogoConfirmacion` y el manejo de errores de diálogo que ya tiene `pedido-detalle.tsx` (`ERRORES_DEL_DIALOGO`).

- [ ] **Step 4: Run tests to verify they pass**

Run: `cd frontend && npx vitest run src/features/pedidos && npm run lint && npx tsc --noEmit`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add -- frontend/src/features/pedidos
git commit -m "Pago por transferencia: pagos en los pedidos del panel"
```

---

### Task 11: Verificación completa y documentación

**Tier:** light · **Depende de:** Tareas 1–10

**Files:**
- Modify: `docs/SDD.md` (párrafo de S23.10: reserva de 12 h, estado de pago, comprobantes, `tienda.configurar`, endpoints nuevos), `docs/ROADMAP.md` (ítem nuevo con los resultados reales), `docs/planes/S23.10-carrito-y-pedidos.md` (nota al pie: "La reserva pasó a 12 h y se suma el pago por transferencia: ver `docs/superpowers/plans/2026-12-20-pago-por-transferencia.md`").

- [ ] **Step 1: Run the whole backend suite**

Run: `cd backend && dotnet build && dotnet test`
Expected: build sin advertencias nuevas; todo PASS (si Docker no corre, anotar que las de integración quedaron sin correr).

- [ ] **Step 2: Run the whole frontend suite**

Run: `cd frontend && npx vitest run && npm run lint && npx tsc --noEmit && npm run build`
Expected: todo PASS, build sin errores.

- [ ] **Step 3: Update docs with the real numbers**

Conteos reales de cada comando (no inventar), la migración `PagoPorTransferencia` y los pasos del dueño: cargar alias, CBU, titular y banco en *Configuración de la tienda*.

- [ ] **Step 4: Commit**

```bash
git add -- docs/SDD.md docs/ROADMAP.md docs/planes/S23.10-carrito-y-pedidos.md
git commit -m "Pago por transferencia: documentación y verificación"
```
