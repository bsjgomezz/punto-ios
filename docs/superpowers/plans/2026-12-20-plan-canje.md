# Plan canje — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Que un cliente con cuenta ofrezca su iPhone usado como parte de pago de uno de la tienda (modelo, almacenamiento, % de batería, IMEI, captura del historial de piezas y fotos), que el local lo cotice a mano desde la sección **Canjes** del panel y que el cliente acepte o rechace la oferta desde *Mi cuenta*.

**Architecture:** Módulo nuevo `Canjes` del monolito (Hexagonal + Vertical Slice), calcado de los pedidos de la tienda (S23.10, `docs/planes/S23.10-carrito-y-pedidos.md`): entidad `SolicitudDeCanje` por local (filtro global) con ofertas e imágenes en columnas JSON, repositorio con transacción y `FOR UPDATE`, casos de uso por slice, avisos internos, permisos sembrados y límite por IP. Las imágenes van al almacén existente (`IAlmacenDeArchivos`, `FormatoDeImagen`). Frontend: página pública `/plan-canje`, pestaña "Canjes" en *Mi cuenta* y sección `/canjes` del panel, con los componentes y estilos que ya existen.

**Tech Stack:** ASP.NET Core 10, EF Core 10 + Npgsql (PostgreSQL 16), xUnit + Testcontainers; Next.js 16.4.5, React 19.3, Vitest + Testing Library, Playwright.

**Spec:** `docs/superpowers/specs/2026-12-19-compra-online-y-plan-canje-design.md` (sección "Plan canje — reglas").

## Global Constraints

- Sin dependencias nuevas (ni NuGet ni npm).
- Código, nombres, códigos de error, textos y commits en español; textos de la UI con mayúscula solo al inicio (sentence case) y voseo ("Elegí", "Subí").
- Nada en `.env` ni secretos: los límites tienen valor por defecto en código (sección `Canjes`).
- Hexagonal + Vertical Slice: Domain sin dependencias, Application solo con puertos, Infrastructure los implementa, la API es delgada; `PuntoIOS.ArchitectureTests` tiene que seguir pasando.
- Dinero: `decimal` en C#, `numeric(12,2)` en PostgreSQL, número JSON en pesos. Fechas ISO 8601; el plazo de la oferta es un día `yyyy-MM-dd` de Argentina (UTC−03:00, sin horario de verano), inclusive.
- Errores: ProblemDetails con `codigo` (y datos extra como `campo`/`campos`); el 429 lo escribe el `OnRejected` común (`demasiadas_consultas`).
- Migración con `dotnet ef migrations add PlanCanje -p src/PuntoIOS.Infrastructure -s src/PuntoIOS.Api -o Persistence/Migrations` desde `backend/`; solo se agrega a mano el bloque SQL de datos de la Tarea 2; no se aplica a mano.
- Imágenes: JPG/PNG/WebP reconocidas por contenido (`FormatoDeImagen`, sin HEIC), hasta 10 MB cada una, en `IAlmacenDeArchivos` bajo `canjes/{solicitudId}/{imagenId}.{ext}`; solo las ven el cliente dueño y el personal con `canjes.ver`.
- IMEI completo obligatorio: se guarda normalizado (solo dígitos), 15 dígitos con dígito verificador de Luhn; se muestra completo solo al cliente dueño y al personal con `canjes.ver` (nunca en un DTO público).
- Abiertas = `nueva`, `cotizada`, `aceptada`: hasta 3 por cuenta. Una oferta con plazo finalizado **no cambia el estado**; nada se da de baja solo (sin vigilante).
- Cerrar (`cerrada`) se permite desde cualquier estado no final (`nueva`, `cotizada`, `aceptada`, `rechazada`) con motivo `concretada` o `sin_acuerdo`; el cliente cancela solo `nueva` o `cotizada`; una oferta nueva solo desde `nueva`, `cotizada` o `rechazada`.
- Aceptar y rechazar mandan el número de la oferta que el cliente vio (`ofertaNumero`): si no es la vigente, 409 `oferta_desactualizada`.
- Copy obligatorio, verbatim, siempre visible junto a las fotos: `Si el dispositivo de las fotos no es el mismo al momento de la compra o se ocultan los "detalles" del mismo, el precio puede variar considerablemente`.
- Frontend: Next 16 `cacheComponents` — todo lo que lee `params`/`searchParams` va dentro de `<Suspense>`; todo botón que guarda usa `usePuedeGuardar` (`disabled={… || !puedeGuardar}` y `title={tituloSinConexion(puedeGuardar)}`).
- Estilo: reutilizar las clases existentes (`cat-*` en lo público, `cuenta-*` en Mi cuenta, `shell`/`client-form`/`orden-row`/`estado-chip`/`toolbar` en el panel). CSS nuevo solo en `frontend/src/features/canjes/canje.css`, con las variables y colores que ya usa la app (violeta oscuro de marca; Bricolage Grotesque y Figtree ya son globales: no agregar fuentes).
- Entorno de este repo en la nube: `dotnet` está en `/opt/dotnet10` (`export PATH=/opt/dotnet10:$PATH DOTNET_ROOT=/opt/dotnet10`); las pruebas de integración usan Testcontainers y necesitan Docker (si no corre: `nohup dockerd > /tmp/dockerd.log 2>&1 &`). Si Docker no levanta, escribí las pruebas de integración, corré las demás e informalo.
- Si `graphify` está instalado, `graphify update .` al cerrar cada tarea.
- Este plan y `2026-12-20-pago-por-transferencia.md` tocan los mismos archivos de catálogo (`Permisos.cs`, `IdentidadConfiguraciones.cs`, `TiposDeNotificacion`, `AccionesAuditadas`, `permisos.ts`, `app/panel/page.tsx`) y el snapshot de migraciones: no se ejecutan en paralelo en ramas distintas. Orden sugerido por el spec: primero este.
- Commits chicos al cerrar cada tarea, solo con los archivos de la tarea (`git add -- <rutas>`).

## Review Focus

1. **IMEI pegado con espacios o guiones, o con 14/16 dígitos** ("35 693803-5643809", "35693803564380"): se normaliza a dígitos y se valida 15 + Luhn; mensaje claro en el campo, nunca un 500 ni un 400 genérico. → Tarea 1 (`ImeiEsValido`), Tarea 3 (`imei_invalido`), Tarea 6 (`imeiEsValido`).
2. **Foto HEIC, imagen de más de 10 MB o 7 fotos**: 400 con `campo` (`captura` o `fotos`) y el formulario marca ese campo sin perder lo escrito; el frontend lo frena antes de subir. → Tarea 3, Tarea 6 (`validarImagen`), Tarea 7.
3. **El cliente acepta mientras Gestión manda otra oferta, o justo a la medianoche de Argentina del último día**: 409 `oferta_desactualizada` / `plazo_finalizado`, la pantalla recarga y lo explica; el borde del plazo se cuenta en días de Argentina. → Tarea 1 (borde), Tarea 4, Tarea 8.
4. **Doble clic en "Pedir cotización" o dos pestañas a la vez con 2 abiertas**: nunca más de 3 abiertas (cuenta bloqueada `FOR UPDATE`), el botón queda desactivado mientras envía. → Tarea 3 (bloqueo), Tarea 7.
5. **Otro cliente o una sesión del personal sin permiso pide la ficha o una imagen ajena**: 404 uniforme (`canje_inexistente` / `imagen_inexistente`) o 403, nunca el archivo. → Tarea 4, Tarea 5.

---

### Task 1: Dominio del canje

**Tier:** careful · **Depende de:** nada

**Files:**
- Create: `backend/src/PuntoIOS.Domain/Canjes/ModelosDeIphone.cs`
- Create: `backend/src/PuntoIOS.Domain/Canjes/CatalogosDeCanje.cs`
- Create: `backend/src/PuntoIOS.Domain/Canjes/SolicitudDeCanje.cs`
- Modify: `backend/src/PuntoIOS.Domain/Clientes/Dispositivo.cs` (solo `private static bool CumpleLuhn` → `internal static`, sin tocar el cuerpo)
- Test: `backend/tests/PuntoIOS.UnitTests/Canjes/ModelosDeIphoneTests.cs`, `backend/tests/PuntoIOS.UnitTests/Canjes/SolicitudDeCanjeTests.cs`

**Interfaces:**
- Consumes: `CuentaCliente` (Domain/Cuentas), `PedidoDeTienda.CamposFaltantesDelPerfil(CuentaCliente)` (mismo criterio de perfil: nombre y teléfono), `Producto.Limpiar`/`Producto.NormalizarParaBusqueda`, `Dispositivo.CumpleLuhn(string)`.
- Produces (namespace `PuntoIOS.Domain.Canjes`):
  - `sealed record ModeloDeIphone(string Codigo, string Nombre, IReadOnlyList<string> Capacidades)`; `static class ModelosDeIphone { IReadOnlyList<ModeloDeIphone> Todos; ModeloDeIphone? Buscar(string? codigo); bool CapacidadValida(string? codigo, string? capacidad); }`
  - `static class EstadosDeCanje { Nueva="nueva", Cotizada="cotizada", Aceptada="aceptada", Rechazada="rechazada", Cerrada="cerrada", Cancelada="cancelada"; Catalogo (código → "Nueva", "Cotizada", "Aceptada", "Rechazada", "Cerrada", "Cancelada"); bool EsAbierta(string); bool EsFinal(string); string Nombre(string) }`
  - `static class MotivosDeCierre { Concretada="concretada", SinAcuerdo="sin_acuerdo"; Catalogo { "Canje concretado", "Se cayó la negociación" } }`
  - `static class RespuestasDeOferta { Aceptada="aceptada", Rechazada="rechazada" }`; `static class TiposDeImagenDeCanje { Historial="historial", Foto="foto" }`
  - `sealed record ImagenNuevaDeCanje(string Tipo, string Extension, string TipoContenido, long Tamano)`
  - `sealed record ImagenDeCanje(Guid Id, string Tipo, string Ruta, string TipoContenido, long Tamano, int Orden)`
  - `sealed record OfertaDeCanje(int Numero, decimal Monto, string? Nota, DateOnly PlazoHasta, DateTimeOffset CreadaEn, Guid? CreadaPorUsuarioId, string? Respuesta, DateTimeOffset? RespondidaEn)`
  - `sealed record DatosDeCanje(string Modelo, string Almacenamiento, int PorcentajeBateria, string Imei, bool SinHistorialDePiezas, string? Comentario)`
  - `sealed class SolicitudDeCanje` con constantes `PrefijoNumero="CAN-"`, `LargoMaximoNumero=20`, `MaximoFotos=6`, `TamanoMaximoImagenBytes=10*1024*1024`, `LargoMaximoComentario=500`, `LargoMaximoNota=500`, `MaximoAbiertasPorCuenta=3`, `DiasMaximosDePlazo=30`, `MontoMaximo=9_999_999_999.99m`, `LargoImei=15`, `LargoMaximoNombreCliente=170`, `LargoMaximoTextoBusqueda=400`, `HusoHorario=TimeSpan.FromHours(-3)`; propiedades `Id, LocalId, Numero, CuentaClienteId, ClienteId?, NombreCliente, TelefonoCliente, CelularInteresId?, CelularInteresNombre?, Modelo, Almacenamiento, PorcentajeBateria, Imei, SinHistorialDePiezas, Comentario?, Estado, List<ImagenDeCanje> Imagenes, List<OfertaDeCanje> Ofertas, DateOnly? PlazoVigenteHasta, MotivoCierre?, NotaCierre?, CerradaEn?, CerradaPorUsuarioId?, CanceladaEn?, CreadaEn, ActualizadaEn, TextoBusqueda`; `OfertaDeCanje? OfertaVigente`; `string ModeloNombre`.
  - Métodos: `static string NumeroGenerado(long)`, `static string? NormalizarImei(string?)`, `static bool ImeiEsValido(string?)`, `static DateOnly Hoy(DateTimeOffset ahora)`, `static bool PlazoEsValido(DateOnly plazo, DateTimeOffset ahora)`, `static bool MontoEsValido(decimal)`, `static SolicitudDeCanje Crear(Guid localId, long numero, CuentaCliente cuenta, DatosDeCanje datos, IReadOnlyList<ImagenNuevaDeCanje> imagenes, (Guid Id, string Nombre)? celularInteres, DateTimeOffset ahora)`, `bool PlazoFinalizado(DateTimeOffset ahora)`, `void Ofertar(decimal monto, string? nota, DateOnly plazoHasta, Guid? usuarioId, DateTimeOffset ahora)`, `void Aceptar(int ofertaNumero, DateTimeOffset ahora)`, `void Rechazar(int ofertaNumero, DateTimeOffset ahora)`, `void Cancelar(DateTimeOffset ahora)`, `void Cerrar(string motivo, string? nota, Guid? usuarioId, DateTimeOffset ahora)`. Datos inválidos → `ArgumentException`; estado o número de oferta que no corresponde → `InvalidOperationException`.

- [ ] **Step 1: Write the failing tests**

`ModelosDeIphoneTests`:
```csharp
[Fact] public void El_catalogo_va_del_iphone_8_en_adelante_sin_repetir_codigos()
{
    Assert.Equal(40, ModelosDeIphone.Todos.Count);
    Assert.Equal("iphone_duo", ModelosDeIphone.Todos[0].Codigo);      // del más nuevo al más viejo
    Assert.Equal("iphone_8", ModelosDeIphone.Todos[^1].Codigo);
    Assert.Null(ModelosDeIphone.Buscar("iphone_7"));
    Assert.Equal(ModelosDeIphone.Todos.Count, ModelosDeIphone.Todos.Select(m => m.Codigo).Distinct().Count());
    Assert.All(ModelosDeIphone.Todos, m => Assert.NotEmpty(m.Capacidades));
}
[Theory]
[InlineData("iphone_17_pro_max", "2 TB", true)] [InlineData("iphone_13", "64 GB", false)]
[InlineData("iphone_8", "128 GB", true)] [InlineData("iphone_x", "128 GB", false)]
[InlineData(null, "64 GB", false)] [InlineData("iphone_15", null, false)]
public void Solo_valen_las_capacidades_que_existen_para_el_modelo(string? modelo, string? capacidad, bool valida) =>
    Assert.Equal(valida, ModelosDeIphone.CapacidadValida(modelo, capacidad));
```
`SolicitudDeCanjeTests` (cuenta con perfil "Ana" "Pérez", teléfono "3498 12-3456"; `Ahora = 2026-12-20T15:00:00Z`; `Datos()` = `iphone_13`, `"128 GB"`, 87, `"35 693803-5643809"`, false, null; `Imagenes()` = 1 historial + 1 foto JPEG):
```csharp
[Fact] public void Crear_normaliza_el_imei_copia_el_perfil_y_arma_las_rutas()
{
    var s = SolicitudDeCanje.Crear(LocalId, 7, Cuenta, Datos(), Imagenes(), null, Ahora);
    Assert.Equal("CAN-000007", s.Numero);
    Assert.Equal("356938035643809", s.Imei);
    Assert.Equal(EstadosDeCanje.Nueva, s.Estado);
    Assert.Equal("Ana Pérez", s.NombreCliente);
    Assert.Equal("iPhone 13", s.ModeloNombre);
    Assert.Equal([TiposDeImagenDeCanje.Historial, TiposDeImagenDeCanje.Foto], s.Imagenes.Select(i => i.Tipo));
    Assert.All(s.Imagenes, i => Assert.StartsWith($"canjes/{s.Id}/", i.Ruta));
    Assert.Equal([0, 1], s.Imagenes.Select(i => i.Orden));
    Assert.Null(s.PlazoVigenteHasta);
}
[Theory]
[InlineData("490154203237518", true)] [InlineData("356938035643809", true)]
[InlineData("356938035643808", false)] [InlineData("35693803564380", false)]
[InlineData("3569380356438090", false)] [InlineData("ABCDEFGHIJKLMNO", false)] [InlineData("", false)] [InlineData(null, false)]
public void Imei_de_15_digitos_con_luhn(string? imei, bool valido) => Assert.Equal(valido, SolicitudDeCanje.ImeiEsValido(imei));
```
Más casos (cada uno con su `Assert.Throws`):
- `Crear_rechaza_bateria_fuera_de_0_a_100` (−1 y 101 lanzan `ArgumentException`; 0 y 100 no).
- `Crear_rechaza_modelo_o_almacenamiento_que_no_existen` (`"iphone_7"`; `"iphone_15"` + `"64 GB"`).
- `La_captura_es_obligatoria_salvo_que_no_aparezca_la_seccion` (sin historial y `SinHistorialDePiezas=false` lanza; con `true` crea con 0 imágenes de historial).
- `Admite_hasta_6_fotos_de_10_MB_en_jpg_png_o_webp` (7 fotos lanza; `Tamano = 10*1024*1024 + 1` lanza; `"image/heic"` lanza).
- `Crear_exige_nombre_y_telefono_en_el_perfil`, `Crear_rechaza_comentario_de_mas_de_500`.
- `Ofertar_desde_nueva_pasa_a_cotizada_y_guarda_el_plazo`:
```csharp
s.Ofertar(450_000m, "Con caja", new DateOnly(2026, 12, 22), Gestor, Ahora);
Assert.Equal(EstadosDeCanje.Cotizada, s.Estado);
Assert.Equal(1, s.OfertaVigente!.Numero);
Assert.Equal(new DateOnly(2026, 12, 22), s.PlazoVigenteHasta);
```
- `Una_oferta_nueva_despues_de_rechazar_conserva_el_historial` (2 ofertas, la 1 con `Respuesta == "rechazada"`, estado `cotizada`, `OfertaVigente.Numero == 2`).
- `Ofertar_valida_monto_y_plazo` (monto 0, −1, 10.555m y `MontoMaximo + 0.01m` lanzan; plazo 2026-12-19 y 2027-01-20 lanzan; 2026-12-20 y 2027-01-19 valen con `Ahora`).
- `No_se_oferta_una_solicitud_aceptada_cerrada_o_cancelada` (`InvalidOperationException`).
- `El_plazo_se_cuenta_en_dias_de_Argentina`:
```csharp
s.Ofertar(100m, null, new DateOnly(2026, 12, 20), null, Ahora);
Assert.False(s.PlazoFinalizado(DateTimeOffset.Parse("2026-12-21T02:59:59Z"))); // 23:59:59 del 20 en Argentina
Assert.True(s.PlazoFinalizado(DateTimeOffset.Parse("2026-12-21T03:00:00Z")));
```
- `Aceptar_exige_la_oferta_vigente_y_el_plazo` (número 1 con vigente 2 lanza; después del plazo lanza; si no, `Estado == "aceptada"` y `OfertaVigente.Respuesta == "aceptada"`, `RespondidaEn == ahora`). `Rechazar` acepta un plazo finalizado.
- `Cancelar_solo_nueva_o_cotizada` (desde `aceptada`, `rechazada`, `cerrada` lanza; desde `nueva` queda `cancelada` con `CanceladaEn`).
- `Cerrar_desde_cualquier_estado_no_final_con_motivo` (`"concretada"` desde `aceptada`, `"sin_acuerdo"` desde `cotizada` y `nueva`; motivo `"otro"` lanza `ArgumentException`; cerrar una `cerrada` o `cancelada` lanza `InvalidOperationException`; nota > 500 lanza).
- `El_texto_de_busqueda_lleva_numero_nombre_telefono_e_imei` (`TextoBusqueda` contiene `"can-000007"`, `"ana perez"`, `"3498123456"`, `"356938035643809"`).

- [ ] **Step 2: Run tests to verify they fail**

Run: `cd backend && dotnet test tests/PuntoIOS.UnitTests --filter "FullyQualifiedName~Canjes"`
Expected: FAIL de compilación (`SolicitudDeCanje`, `ModelosDeIphone` no existen).

- [ ] **Step 3: Implement the domain**

`ModelosDeIphone.Todos` (dato estático, del más nuevo al más viejo; capacidades con los textos exactos `"64 GB"`, `"128 GB"`, `"256 GB"`, `"512 GB"`, `"1 TB"`, `"2 TB"`; verificado contra apple.com y macrumors.com el 2026-12-20):

| Código | Nombre | Capacidades |
|---|---|---|
| iphone_duo | iPhone Duo | 256 GB, 512 GB, 1 TB, 2 TB |
| iphone_18_pro_max | iPhone 18 Pro Max | 256 GB, 512 GB, 1 TB, 2 TB |
| iphone_18_pro | iPhone 18 Pro | 256 GB, 512 GB, 1 TB, 2 TB |
| iphone_17e | iPhone 17e | 256 GB, 512 GB |
| iphone_17_pro_max | iPhone 17 Pro Max | 256 GB, 512 GB, 1 TB, 2 TB |
| iphone_17_pro | iPhone 17 Pro | 256 GB, 512 GB, 1 TB |
| iphone_air | iPhone Air | 256 GB, 512 GB, 1 TB |
| iphone_17 | iPhone 17 | 256 GB, 512 GB |
| iphone_16e | iPhone 16e | 128 GB, 256 GB, 512 GB |
| iphone_16_pro_max | iPhone 16 Pro Max | 256 GB, 512 GB, 1 TB |
| iphone_16_pro | iPhone 16 Pro | 128 GB, 256 GB, 512 GB, 1 TB |
| iphone_16_plus / iphone_16 | iPhone 16 Plus / iPhone 16 | 128 GB, 256 GB, 512 GB |
| iphone_15_pro_max | iPhone 15 Pro Max | 256 GB, 512 GB, 1 TB |
| iphone_15_pro | iPhone 15 Pro | 128 GB, 256 GB, 512 GB, 1 TB |
| iphone_15_plus / iphone_15 | iPhone 15 Plus / iPhone 15 | 128 GB, 256 GB, 512 GB |
| iphone_14_pro_max / iphone_14_pro | iPhone 14 Pro Max / iPhone 14 Pro | 128 GB, 256 GB, 512 GB, 1 TB |
| iphone_14_plus / iphone_14 | iPhone 14 Plus / iPhone 14 | 128 GB, 256 GB, 512 GB |
| iphone_se_3 | iPhone SE (3.ª generación) | 64 GB, 128 GB, 256 GB |
| iphone_13_pro_max / iphone_13_pro | iPhone 13 Pro Max / iPhone 13 Pro | 128 GB, 256 GB, 512 GB, 1 TB |
| iphone_13 / iphone_13_mini | iPhone 13 / iPhone 13 mini | 128 GB, 256 GB, 512 GB |
| iphone_12_pro_max / iphone_12_pro | iPhone 12 Pro Max / iPhone 12 Pro | 128 GB, 256 GB, 512 GB |
| iphone_12 / iphone_12_mini | iPhone 12 / iPhone 12 mini | 64 GB, 128 GB, 256 GB |
| iphone_se_2 | iPhone SE (2.ª generación) | 64 GB, 128 GB, 256 GB |
| iphone_11_pro_max / iphone_11_pro | iPhone 11 Pro Max / iPhone 11 Pro | 64 GB, 256 GB, 512 GB |
| iphone_11 | iPhone 11 | 64 GB, 128 GB, 256 GB |
| iphone_xs_max / iphone_xs | iPhone XS Max / iPhone XS | 64 GB, 256 GB, 512 GB |
| iphone_xr | iPhone XR | 64 GB, 128 GB, 256 GB |
| iphone_x | iPhone X | 64 GB, 256 GB |
| iphone_8_plus / iphone_8 | iPhone 8 Plus / iPhone 8 | 64 GB, 128 GB, 256 GB |

(Las filas con "/" son dos modelos con las mismas capacidades, en ese orden.)

`NormalizarImei`: deja solo dígitos ASCII (`char.IsAsciiDigit`); vacío → null. `ImeiEsValido`: normalizado de exactamente 15 dígitos y `Dispositivo.CumpleLuhn`. Un texto con letras no es válido (no se descartan letras: `"ABCDEFGHIJKLMNO"` → false). `Hoy(ahora)` = `DateOnly.FromDateTime(ahora.ToOffset(HusoHorario).DateTime)`. `PlazoEsValido`: `Hoy ≤ plazo ≤ Hoy + 30`. `MontoEsValido`: `> 0`, `≤ MontoMaximo`, `== decimal.Round(monto, 2)`. `PlazoFinalizado(ahora)` = `Estado == Cotizada && PlazoVigenteHasta is {} p && Hoy(ahora) > p`. `Ofertar` agrega `OfertaDeCanje(Ofertas.Count + 1, …)`, fija `PlazoVigenteHasta` y `Estado = Cotizada`. `Aceptar`/`Rechazar` reemplazan la última oferta con `with { Respuesta, RespondidaEn }` (como `PedidoDeTienda.Entregar` hace con `Items`). Todo método que cambia algo actualiza `ActualizadaEn`. Imágenes: el historial con `Orden 0` y las fotos `1..n`, `Id = Guid.CreateVersion7()`, `Ruta = $"canjes/{Id de la solicitud}/{imagen.Id}.{Extension}"`. `TextoBusqueda` como `PedidoDeTienda.ArmarTextoBusqueda` más el IMEI, recortado a 400.

- [ ] **Step 4: Run tests to verify they pass**

Run: `cd backend && dotnet test tests/PuntoIOS.UnitTests --filter "FullyQualifiedName~Canjes"`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add -- backend/src/PuntoIOS.Domain/Canjes backend/src/PuntoIOS.Domain/Clientes/Dispositivo.cs backend/tests/PuntoIOS.UnitTests/Canjes
git commit -m "Canje: dominio (solicitud, ofertas, modelos de iPhone)"
```

---

### Task 2: Persistencia, permisos, avisos y migración

**Tier:** medium · **Depende de:** Tarea 1

**Files:**
- Create: `backend/src/PuntoIOS.Application/Features/Canjes/Puertos/ICanjeRepositorio.cs`
- Create: `backend/src/PuntoIOS.Infrastructure/Persistence/Configurations/CanjesConfiguraciones.cs`
- Create: `backend/src/PuntoIOS.Infrastructure/Persistence/CanjeRepositorio.cs`
- Create: `backend/src/PuntoIOS.Infrastructure/Persistence/Migrations/<timestamp>_PlanCanje.cs` (generada)
- Modify: `backend/src/PuntoIOS.Infrastructure/Persistence/PuntoIosDbContext.cs`, `backend/src/PuntoIOS.Infrastructure/DependencyInjection.cs`
- Modify: `backend/src/PuntoIOS.Domain/Identidad/Permisos.cs`, `backend/src/PuntoIOS.Infrastructure/Persistence/Configurations/IdentidadConfiguraciones.cs`
- Modify: `backend/src/PuntoIOS.Domain/Notificaciones/Notificacion.cs` (`TiposDeNotificacion`), `backend/src/PuntoIOS.Domain/Auditoria/RegistroAuditoria.cs`
- Test: `backend/tests/PuntoIOS.IntegrationTests/MigracionPlanCanjeTests.cs`; Modify: `backend/tests/PuntoIOS.UnitTests/Notificaciones/NotificacionTests.cs` (el conteo de `TiposDeNotificacion.Todos` sube en 2)

**Interfaces:**
- Consumes: `SolicitudDeCanje` y compañía (Tarea 1).
- Produces:
  - `Permisos.CanjesVer = "canjes.ver"` ("Ver las solicitudes de canje"), `Permisos.CanjesGestionar = "canjes.gestionar"` ("Cargar ofertas y cerrar solicitudes de canje"), `Permisos.GrupoCanjes = "Canjes"` (en `OrdenDeGrupos` después de `GrupoPedidos`).
  - `TiposDeNotificacion.CanjeNuevo = "canje_nuevo"`, `TiposDeNotificacion.CanjeRespondido = "canje_respondido"` (ambos en `Todos`).
  - `EntidadesAuditadas.Canje = "canje"`; `AccionesAuditadas.OfertaEnviada = "oferta_enviada"`, `OfertaAceptada = "oferta_aceptada"`, `OfertaRechazada = "oferta_rechazada"`, `Cerrado = "cerrado"` (alta y cancelación reusan `Creado` y `Cancelado`).
  - `sealed record FiltroDeCanjes(IReadOnlyCollection<string>? Estados, bool SoloPlazoFinalizado, DateOnly Hoy, string? Texto)`.
  - `interface ICanjeRepositorio { Task<long> ReservarNumeroAsync(CancellationToken); void Agregar(SolicitudDeCanje); Task<SolicitudDeCanje?> ObtenerPorIdAsync(Guid id, CancellationToken); Task<SolicitudDeCanje?> ObtenerDeLaCuentaAsync(Guid id, Guid cuentaClienteId, CancellationToken); Task<int> ContarAbiertasAsync(Guid cuentaClienteId, CancellationToken); Task<PagedResult<SolicitudDeCanje>> ListarDeLaCuentaAsync(Guid cuentaClienteId, PageRequest pagina, CancellationToken); Task<PagedResult<SolicitudDeCanje>> ListarAsync(FiltroDeCanjes filtro, PageRequest pagina, CancellationToken); Task<T> EjecutarEnTransaccionAsync<T>(Func<CancellationToken, Task<T>> operacion, CancellationToken); Task BloquearCuentaAsync(Guid cuentaClienteId, CancellationToken); Task BloquearSolicitudAsync(Guid solicitudId, CancellationToken); Task GuardarCambiosAsync(CancellationToken); }`
  - Tabla `solicitudes_canje` (columnas en snake_case como `pedidos_tienda`), secuencia `canjes_numero_seq` (`SolicitudDeCanjeConfiguration.SecuenciaNumero`).

- [ ] **Step 1: Write the failing integration tests**

`MigracionPlanCanjeTests` (patrón de `MigracionComprasYPermisosTests`: `Database:MigrateOnStartup = false`, `IMigrator`; `MigracionAnterior` = la última migración antes de `PlanCanje`, hoy `"20261219110756_CostoEnLineasDeVenta"`):
```csharp
[Fact] public async Task Los_permisos_de_canje_llegan_a_admin_admin2_gestion_recepcion_y_al_gestion_hecho_a_mano()
{
    // migra hasta MigracionAnterior, crea el rol ' GESTIÓN ' (nombre_normalizado 'gestion') y migra hasta PlanCanje
    foreach (var rol in new[] { RolesDeSistema.AdministradorId, RolesDeSistema.Admin2Id, RolesDeSistema.GestionId, RolesDeSistema.RecepcionVentasId, GestionPropiaId })
        Assert.Superset(new HashSet<string> { "canjes.ver", "canjes.gestionar" }, (await PermisosAsync(conexion, rol)).ToHashSet());
    Assert.DoesNotContain("canjes.ver", await PermisosAsync(conexion, RolesDeSistema.TecnicoId));
}
[Fact] public async Task El_repositorio_guarda_y_lee_ofertas_imagenes_y_filtra_el_plazo_finalizado()
{
    // crea una solicitud con 1 historial + 2 fotos, Ofertar(450_000m, "Con caja", 2026-12-22), guarda; en otro scope:
    Assert.Equal(new DateOnly(2026, 12, 22), leida!.Ofertas.Single().PlazoHasta);
    Assert.Equal(3, leida.Imagenes.Count);
    Assert.Equal(1, await repo.ContarAbiertasAsync(cuentaId, ct));
    var vencidas = await repo.ListarAsync(new FiltroDeCanjes([EstadosDeCanje.Cotizada], true, new DateOnly(2026, 12, 23), null), new PageRequest(1, 20), ct);
    Assert.Single(vencidas.Items);
    Assert.Empty((await repo.ListarAsync(new FiltroDeCanjes([EstadosDeCanje.Cotizada], true, new DateOnly(2026, 12, 22), null), new PageRequest(1, 20), ct)).Items);
    Assert.Single((await repo.ListarAsync(new FiltroDeCanjes(null, false, default, "5643809"), new PageRequest(1, 20), ct)).Items);
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `cd backend && dotnet test tests/PuntoIOS.IntegrationTests --filter "FullyQualifiedName~MigracionPlanCanjeTests"`
Expected: FAIL de compilación (`ICanjeRepositorio`, `CanjeRepositorio` no existen).

- [ ] **Step 3: Implement persistence, catalog entries and migration**

- `SolicitudDeCanjeConfiguration`: tabla `solicitudes_canje` con checks `estado IN ('nueva','cotizada','aceptada','rechazada','cerrada','cancelada')` y `porcentaje_bateria >= 0 AND porcentaje_bateria <= 100`; `numero` único por local (`IX_solicitudes_canje_local_id_numero`); `OwnsMany(Imagenes, i => i.ToJson("imagenes"))`, `OwnsMany(Ofertas, o => o.ToJson("ofertas"))`, `Monto` con precisión (12,2); índices `(LocalId, Estado, ActualizadaEn)` y `(CuentaClienteId, CreadaEn)`; FKs restrict a `locales`, `cuentas_cliente` y `clientes`; `celular_interes_id` sin FK (referencia informativa; el nombre queda copiado); `Ignore(OfertaVigente)`, `Ignore(ModeloNombre)`.
- `PuntoIosDbContext`: `DbSet<SolicitudDeCanje> SolicitudesCanje`, `HasSequence<long>(SolicitudDeCanjeConfiguration.SecuenciaNumero).StartsAt(1)`, filtro global `s.LocalId == LocalActualId`.
- `CanjeRepositorio`: igual que `PedidoRepositorio` en transacción, bloqueos (`SELECT … FOR UPDATE` sobre `cuentas_cliente` y `solicitudes_canje`) y búsqueda por palabras con `Producto.NormalizarParaBusqueda` + `LIKE`. `ContarAbiertasAsync` cuenta `nueva`, `cotizada`, `aceptada`. `ListarDeLaCuentaAsync`: la más nueva primero. `ListarAsync`: `SoloPlazoFinalizado` = `Estado == cotizada && PlazoVigenteHasta < Hoy`; orden: las `nueva` primero (la más vieja primero), después el resto por `ActualizadaEn` descendente. Registrar `ICanjeRepositorio` en `DependencyInjection`.
- Permisos: catálogo, grupos y `OrdenDeGrupos`; en `IdentidadConfiguraciones` sumar los dos al arreglo `recepcion` (Administrador, Admin2 y Gestión los reciben por el catálogo).
- Generar la migración: `cd backend && dotnet tool restore && dotnet ef migrations add PlanCanje -p src/PuntoIOS.Infrastructure -s src/PuntoIOS.Api -o Persistence/Migrations`. Al final de `Up` agregar el bloque SQL de `20261214225806_PermisoStockMinimo` (rol con nombre normalizado `gestion`) para `canjes.ver` y `canjes.gestionar`, y en `Down` el `DELETE` equivalente.

- [ ] **Step 4: Run tests to verify they pass**

Run: `cd backend && dotnet build && dotnet test tests/PuntoIOS.IntegrationTests --filter "FullyQualifiedName~MigracionPlanCanjeTests" && dotnet test tests/PuntoIOS.UnitTests --filter "FullyQualifiedName~Notificacion|FullyQualifiedName~GestionDeRoles"`
Expected: PASS (build sin advertencias nuevas).

- [ ] **Step 5: Commit**

```bash
git add -- backend/src backend/tests/PuntoIOS.IntegrationTests/MigracionPlanCanjeTests.cs backend/tests/PuntoIOS.UnitTests/Notificaciones/NotificacionTests.cs
git commit -m "Canje: tabla, repositorio, permisos y migración PlanCanje"
```

---

### Task 3: Pedir la cotización (cliente) y modelos públicos

**Tier:** careful · **Depende de:** Tarea 2

**Files:**
- Create: `backend/src/PuntoIOS.Application/Features/Canjes/CanjeDtos.cs`, `CanjesErrores.cs`, `ImagenesDeCanje.cs`, `NotificadorDeCanjes.cs`
- Create: `backend/src/PuntoIOS.Application/Features/Canjes/CrearSolicitud/CrearSolicitudDeCanjeHandler.cs`, `backend/src/PuntoIOS.Application/Features/Canjes/Modelos/ListarModelosDeIphoneHandler.cs`
- Create: `backend/src/PuntoIOS.Api/Canjes/LimitesDeCanjes.cs`, `backend/src/PuntoIOS.Api/Controllers/CanjesPublicoController.cs`, `backend/src/PuntoIOS.Api/Controllers/MiCuentaCanjesController.cs`
- Modify: `backend/src/PuntoIOS.Api/Program.cs` (`builder.Services.AddPlanCanje();` junto a `AddPedidosDeLaTienda`), `backend/src/PuntoIOS.Api/Extensions/ServiceCollectionExtensions.cs`
- Test: `backend/tests/PuntoIOS.UnitTests/Canjes/FakesCanjes.cs` (`CanjeRepoEnMemoria : ICanjeRepositorio` con `Solicitudes`, `CuentasBloqueadas`, `SolicitudesBloqueadas`, `UltimoFiltro`, `Guardados`, como `PedidoRepoEnMemoria`), `backend/tests/PuntoIOS.UnitTests/Canjes/CanjesHandlersTests.cs`, `backend/tests/PuntoIOS.IntegrationTests/CanjesEndpointTests.cs`

**Interfaces:**
- Consumes: `ICanjeRepositorio` (Tarea 2), `ICuentaClienteRepositorio`, `ICelularRepositorio.ObtenerPorIdAsync` + `EstadosDeCelular.EsVisibleEnCatalogo`, `IAlmacenDeArchivos`, `FormatoDeImagen`, `IAuditoriaRepositorio`, `INotificacionRepositorio`, `IDestinatariosDeNotificaciones`, `ILocalActual`, `TimeProvider`, `CuentaDelCliente.ErrorCuentaInexistente`, `CelularEnVenta` (marca, modelo, almacenamiento, color para el nombre "iPhone 13 128 GB Azul").
- Produces:
  - DTOs (en `CanjeDtos.cs`): `ModeloDeIphoneDto(string Codigo, string Nombre, IReadOnlyList<string> Capacidades)`; `ImagenDeCanjeDto(Guid Id, string Tipo)`; `OfertaDeCanjeDto(int Numero, decimal Monto, string? Nota, DateOnly PlazoHasta, DateTimeOffset CreadaEn, string? Respuesta, DateTimeOffset? RespondidaEn)`; `SolicitudDeCanjeResumenDto(Guid Id, string Numero, string Estado, string Modelo, string ModeloNombre, string Almacenamiento, DateTimeOffset CreadaEn, OfertaDeCanjeDto? OfertaVigente, bool PlazoFinalizado)` con `static Desde(SolicitudDeCanje, DateTimeOffset ahora)`; `SolicitudDeCanjeDto` = los campos del resumen + `int PorcentajeBateria, string Imei, bool SinHistorialDePiezas, string? Comentario, Guid? CelularInteresId, string? CelularInteresNombre, IReadOnlyList<ImagenDeCanjeDto> Imagenes, IReadOnlyList<OfertaDeCanjeDto> Ofertas, string? MotivoCierre, DateTimeOffset? CerradaEn, DateTimeOffset? CanceladaEn`, con `static Desde(SolicitudDeCanje, DateTimeOffset ahora)`.
  - `CanjesErrores` (constantes y fábricas `internal`): `canje_inexistente`, `imagen_inexistente` (404); `perfil_incompleto` (409, `campos`), `demasiadas_solicitudes` (409), `transicion_invalida`, `oferta_desactualizada`, `plazo_finalizado` (409); `modelo_invalido`, `almacenamiento_invalido`, `bateria_invalida`, `imei_invalido`, `comentario_invalido`, `captura_requerida`, `demasiadas_fotos`, `imagen_muy_grande` (`campo`), `formato_no_admitido` (`campo`), `celular_no_disponible`, `monto_invalido`, `nota_invalida`, `plazo_invalido`, `motivo_invalido`, `estado_invalido` (400).
  - `sealed record ArchivoEntrante(Stream Contenido, long Tamano)`; `sealed record ImagenLeida(MemoryStream Contenido, string Extension, string TipoContenido)`; `internal static class LectorDeImagenesDeCanje { Task<Resultado<ImagenLeida>> LeerAsync(ArchivoEntrante archivo, string campo, CancellationToken ct) }`.
  - `sealed class NotificadorDeCanjes(INotificacionRepositorio, IDestinatariosDeNotificaciones) { const string Permiso = Permisos.CanjesGestionar; static string Enlace(Guid id) => $"/canjes/{id}"; Task<int> SolicitudCreadaAsync(SolicitudDeCanje, DateTimeOffset, CancellationToken); Task<int> RespondidaAsync(SolicitudDeCanje, DateTimeOffset, CancellationToken); }` (no guarda, como `NotificadorDePedidos`).
  - `sealed record CrearSolicitudDeCanjeCommand(string Uid, string? CelularInteresId, string? Modelo, string? Almacenamiento, string? PorcentajeBateria, string? Imei, bool SinHistorialDePiezas, string? Comentario, ArchivoEntrante? Captura, IReadOnlyList<ArchivoEntrante> Fotos)`; `CrearSolicitudDeCanjeHandler.HandleAsync(CrearSolicitudDeCanjeCommand, CancellationToken) → Task<Resultado<SolicitudDeCanjeDto>>`.
  - `ListarModelosDeIphoneHandler.Handle() → IReadOnlyList<ModeloDeIphoneDto>`.
  - Endpoints: `GET /api/v1/publico/canjes/modelos` (anónimo, política `LimitesDelCatalogoPublico.Consultas`, `Cache-Control: public, max-age=3600`) → 200 `ModeloDeIphoneDto[]`. `POST /api/v1/mi-cuenta/canjes` (política `sesion-valida`, `multipart/form-data`: texto `celularInteresId`, `modelo`, `almacenamiento`, `porcentajeBateria`, `imei`, `sinHistorialDePiezas` (`"true"`/`"false"`), `comentario`; archivos `captura` (0–1) y `fotos` (0–6)) → 201 `SolicitudDeCanjeDto` con `Location` a `GET /api/v1/mi-cuenta/canjes/{id}` (la acción la agrega la Tarea 4; hasta entonces `Created($"/api/v1/mi-cuenta/canjes/{id}", dto)`); 404 `cuenta_inexistente`; 429.
  - `CanjesOptions` (sección `Canjes`): `SolicitudesPor10MinutosPorIp = 10`, `SolicitudesPorDiaPorIp = 30`; `LimitesDeCanjes.Solicitudes = "canjes"` (ventanas encadenadas como `LimitesDePedidosWeb`), `LimitesDeCanjes.MaximoDelFormulario = 7 * 10 * 1024 * 1024 + 1024 * 1024`, `IServiceCollection AddPlanCanje(this IServiceCollection)`.

- [ ] **Step 1: Write the failing tests**

`CanjesHandlersTests` (fakes existentes: `CuentaClienteRepositorioEnMemoria`, `CelularRepoEnMemoria`, `AlmacenEnMemoria`, `AuditoriaRepoEnMemoria`, `NotificacionRepoEnMemoria`, `DestinatariosEnMemoria` con un gestor con `canjes.gestionar` y un técnico sin él, `LocalFijo`, `RelojFijo(2026-12-20T15:00Z)`; JPEG = `[0xFF,0xD8,0xFF,0xE0, …]`):
```csharp
[Fact] public async Task Crear_guarda_las_imagenes_audita_y_avisa_a_quienes_gestionan_canjes()
{
    var r = await Handler().HandleAsync(Comando(fotos: 2), ct);
    Assert.True(r.EsExitoso);
    Assert.Equal("CAN-000001", r.Valor!.Numero);
    Assert.Equal("356938035643809", r.Valor.Imei);
    Assert.Equal(3, _almacen.Archivos.Keys.Count(k => k.StartsWith($"canjes/{r.Valor.Id}/")));
    Assert.Equal(AccionesAuditadas.Creado, _auditoria.Registros.Single().Accion);
    var aviso = Assert.Single(_notificaciones.Notificaciones);
    Assert.Equal((Gestor, TiposDeNotificacion.CanjeNuevo, "Canje nuevo CAN-000001", "/canjes/" + r.Valor.Id), (aviso.UsuarioId, aviso.Tipo, aviso.Titulo, aviso.Enlace));
    Assert.Equal("Ana Pérez ofrece su iPhone 13 128 GB (batería 87 %).", aviso.Texto);
}
[Theory]
[InlineData("iphone_7", "128 GB", "87", "356938035643809", "modelo_invalido")]
[InlineData("iphone_15", "64 GB", "87", "356938035643809", "almacenamiento_invalido")]
[InlineData("iphone_13", "128 GB", "101", "356938035643809", "bateria_invalida")]
[InlineData("iphone_13", "128 GB", "ochenta", "356938035643809", "bateria_invalida")]
[InlineData("iphone_13", "128 GB", "87", "356938035643808", "imei_invalido")]
public async Task Crear_valida_cada_campo_con_su_codigo(string modelo, string almacenamiento, string bateria, string imei, string codigo)
{
    var r = await Handler().HandleAsync(Comando(modelo, almacenamiento, bateria, imei), ct);
    Assert.Equal((TipoError.Validacion, codigo), (r.Error!.Tipo, r.Error.Codigo));
    Assert.Empty(_almacen.Archivos);
}
```
Más casos: `Sin_captura_responde_captura_requerida_salvo_sin_historial`; `Siete_fotos_responde_demasiadas_fotos`; `Una_imagen_heic_o_de_mas_de_10_MB_responde_con_el_campo` (bytes `ftypheic` en `fotos` → `formato_no_admitido` con `Datos["campo"] == "fotos"`; captura de `10*1024*1024 + 1` → `imagen_muy_grande` con `campo == "captura"`); `Comentario_de_501_responde_comentario_invalido`; `Sin_telefono_responde_perfil_incompleto_con_los_campos` (`Datos["campos"]` = `["telefono"]`); `Con_3_abiertas_responde_demasiadas_solicitudes_y_bloquea_la_cuenta` (`CuentasBloqueadas` contiene la cuenta; una `rechazada` y una `cancelada` no cuentan: con 2 abiertas + 1 rechazada + 1 cancelada sí crea); `Un_celular_que_no_esta_a_la_venta_responde_celular_no_disponible` (borrador, vendido, id inexistente y `"no-es-guid"`); `El_celular_de_interes_queda_con_su_nombre` (`CelularInteresNombre == "iPhone 15 Pro 256 GB Natural"`).

`CanjesEndpointTests` (límites altos `Canjes:SolicitudesPor10MinutosPorIp`/`SolicitudesPorDiaPorIp = 10000` como en `PedidosEndpointTests`; helper `FormularioDeCanje(...)` → `MultipartFormDataContent`):
- `Crear_devuelve_201_con_el_imei_completo_y_la_cuarta_abierta_responde_409` (201, `Location` con el id, `imei == "356938035643809"`; la cuarta → 409 `demasiadas_solicitudes`).
- `Crear_valida_imei_y_formato_con_problem_details` (400 `imei_invalido`; foto HEIC → 400 `formato_no_admitido` con `campo == "fotos"`; `porcentajeBateria = "abc"` → 400 `bateria_invalida`, nunca el 400 genérico del model binding).
- `Los_modelos_son_publicos_y_cacheables` (`GET /api/v1/publico/canjes/modelos` sin token → 200, 40 modelos, `Cache-Control` con `max-age=3600`).
- `El_personal_no_pide_canjes` (token del administrador → 404 `cuenta_inexistente`).

- [ ] **Step 2: Run tests to verify they fail**

Run: `cd backend && dotnet test tests/PuntoIOS.UnitTests --filter "FullyQualifiedName~CanjesHandlersTests"`
Expected: FAIL de compilación (`CrearSolicitudDeCanjeHandler` no existe).

- [ ] **Step 3: Implement handler, notifier, limits and controllers**

Orden del caso de uso (las fallas de validación no tocan el almacén): cuenta (404) → `modelo`, `almacenamiento`, `porcentajeBateria` (`int.TryParse` con `NumberStyles.None`, 0–100), `imei`, `comentario`, `captura_requerida` (sin captura y `SinHistorialDePiezas == false`), `demasiadas_fotos` (> 6) → leer cada archivo con `LectorDeImagenesDeCanje` (tamaño `0 < t ≤ 10 MB`, `FormatoDeImagen.Detectar`) → celular de interés (si viene: `Guid.TryParse` y visible en el catálogo) → `EjecutarEnTransaccionAsync`: `BloquearCuentaAsync`, releer la cuenta, `perfil_incompleto`, `ContarAbiertasAsync ≥ 3`, `ReservarNumeroAsync`, `SolicitudDeCanje.Crear`, `almacen.GuardarAsync(imagen.Ruta, …)` por cada imagen, `Agregar`, auditoría `creado` en `canje` (cambios `numero`, `modelo`, `almacenamiento`, `imagenes`; el IMEI enmascarado con `Dispositivo.Enmascarar`), `SolicitudCreadaAsync`, `GuardarCambiosAsync`. Mensajes fijos:
- `imei_invalido`: "El IMEI tiene 15 números. Marcá *#06# o andá a Ajustes > General > Información > IMEI."
- `captura_requerida`: "Subí la captura del historial de piezas y servicios, o marcá \"No me aparece esa sección\"."
- `demasiadas_solicitudes`: "Ya tenés 3 solicitudes de canje abiertas. Esperá nuestra oferta o cancelá alguna."
- `formato_no_admitido`: "Las imágenes tienen que ser JPG, PNG o WebP." · `imagen_muy_grande`: "Cada imagen puede pesar hasta 10 MB."

`RespondidaAsync` (lo usa la Tarea 4): títulos "Aceptaron la oferta del canje {Numero}", "Rechazaron la oferta del canje {Numero}", "Cancelaron el canje {Numero}" según el estado; texto `"{NombreCliente} · {ModeloNombre} {Almacenamiento}"`.

Controlador `MiCuentaCanjesController` (`[Authorize(Policy = Politicas.SesionValida)]`, `[Route("api/v1/mi-cuenta")]`, `[EncabezadosDelPortal]` como `MiCuentaPedidosController`): `POST canjes` con `[EnableRateLimiting(LimitesDeCanjes.Solicitudes)]`, `[RequestSizeLimit(LimitesDeCanjes.MaximoDelFormulario)]`, `[RequestFormLimits(MultipartBodyLengthLimit = LimitesDeCanjes.MaximoDelFormulario)]`; los campos de texto se leen con `[FromForm] CrearCanjeForm` (clase con propiedades `string?`, así un valor mal escrito llega al caso de uso y responde su código) y los archivos con `Request.Form.Files.GetFile("captura")` y `GetFiles("fotos")`; abre y cierra los streams.

- [ ] **Step 4: Run tests to verify they pass**

Run: `cd backend && dotnet test tests/PuntoIOS.UnitTests --filter "FullyQualifiedName~Canjes" && dotnet test tests/PuntoIOS.IntegrationTests --filter "FullyQualifiedName~CanjesEndpointTests"`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add -- backend/src backend/tests/PuntoIOS.UnitTests/Canjes backend/tests/PuntoIOS.IntegrationTests/CanjesEndpointTests.cs
git commit -m "Canje: pedir cotización (POST /mi-cuenta/canjes) y modelos públicos"
```

---

### Task 4: Mis canjes — ver, imágenes, aceptar, rechazar, cancelar

**Tier:** medium · **Depende de:** Tarea 3

**Files:**
- Create: `backend/src/PuntoIOS.Application/Features/Canjes/MisCanjes/MisCanjesHandlers.cs`
- Modify: `backend/src/PuntoIOS.Api/Controllers/MiCuentaCanjesController.cs`, `backend/src/PuntoIOS.Api/Extensions/ServiceCollectionExtensions.cs`
- Test: `backend/tests/PuntoIOS.UnitTests/Canjes/CanjesHandlersTests.cs`, `backend/tests/PuntoIOS.IntegrationTests/CanjesEndpointTests.cs`

**Interfaces:**
- Consumes: Tareas 1–3 (`SolicitudDeCanjeDto`, `CanjesErrores`, `NotificadorDeCanjes.RespondidaAsync`).
- Produces:
  - `ListarMisCanjesHandler.HandleAsync(string uid, PageRequest pagina, CancellationToken) → Resultado<PagedResult<SolicitudDeCanjeResumenDto>>`
  - `ObtenerMiCanjeHandler.HandleAsync(string uid, Guid id, CancellationToken) → Resultado<SolicitudDeCanjeDto>`
  - `sealed record ResponderOfertaCommand(string Uid, Guid SolicitudId, int? OfertaNumero, bool Acepta)`; `ResponderOfertaDeCanjeHandler.HandleAsync(ResponderOfertaCommand, CancellationToken) → Resultado<SolicitudDeCanjeDto>`
  - `CancelarMiCanjeHandler.HandleAsync(string uid, Guid id, CancellationToken) → Resultado<SolicitudDeCanjeDto>`
  - `sealed record ArchivoDeImagenDeCanje(Stream Contenido, string TipoContenido)` (en `CanjeDtos.cs`); `ObtenerImagenDeMiCanjeHandler.HandleAsync(string uid, Guid solicitudId, Guid imagenId, CancellationToken) → Resultado<ArchivoDeImagenDeCanje>`
  - Endpoints en `/api/v1/mi-cuenta`: `GET canjes?page=&pageSize=` → 200 página (`{ items, page, pageSize, totalCount, totalPages }`); `GET canjes/{id:guid}` → 200 / 404 `canje_inexistente`; `POST canjes/{id:guid}/aceptar` y `POST canjes/{id:guid}/rechazar`, cuerpo `ResponderOfertaRequest(int? OfertaNumero)` → 200 / 404 / 409 `transicion_invalida` | `oferta_desactualizada` | `plazo_finalizado` (solo aceptar); `POST canjes/{id:guid}/cancelar` → 200 / 409 `transicion_invalida`; `GET canjes/{id:guid}/imagenes/{imagenId:guid}` → archivo con `X-Content-Type-Options: nosniff` y `Cache-Control: private, max-age=3600`, 404 `imagen_inexistente` (también si la solicitud es ajena). Las escrituras usan `LimitesDeMiCuenta.Escrituras`.

- [ ] **Step 1: Write the failing tests**

Unitarias (en `CanjesHandlersTests`):
```csharp
[Fact] public async Task Aceptar_la_oferta_vigente_avisa_y_audita()
{
    var s = SolicitudCotizada(plazo: new DateOnly(2026, 12, 22));
    var r = await Responder().HandleAsync(new ResponderOfertaCommand(Uid, s.Id, 1, Acepta: true), ct);
    Assert.Equal(EstadosDeCanje.Aceptada, r.Valor!.Estado);
    Assert.Equal(AccionesAuditadas.OfertaAceptada, _auditoria.Registros.Last().Accion);
    Assert.Equal("Aceptaron la oferta del canje CAN-000001", _notificaciones.Notificaciones.Single().Titulo);
    Assert.Contains(s.Id, _canjes.SolicitudesBloqueadas);
}
[Fact] public async Task Aceptar_con_otra_oferta_responde_oferta_desactualizada_y_no_cambia_nada()
{
    var s = SolicitudCotizada(); s.Rechazar(1, Ahora); s.Ofertar(500_000m, null, new DateOnly(2026, 12, 22), null, Ahora);
    var r = await Responder().HandleAsync(new ResponderOfertaCommand(Uid, s.Id, 1, true), ct);
    Assert.Equal("oferta_desactualizada", r.Error!.Codigo);
    Assert.Equal(EstadosDeCanje.Cotizada, s.Estado);
}
```
Más: `Aceptar_con_el_plazo_finalizado_responde_plazo_finalizado` (reloj en `2026-12-23T12:00Z`, plazo 2026-12-22); `Rechazar_con_el_plazo_finalizado_se_permite`; `Responder_sin_oferta_numero_responde_oferta_desactualizada`; `Cancelar_una_aceptada_responde_transicion_invalida`; `Cancelar_una_nueva_avisa_canje_respondido`; `Un_canje_ajeno_es_canje_inexistente` (otro uid → 404 `canje_inexistente`; su imagen → 404 `imagen_inexistente`); `Mis_canjes_lista_solo_los_de_la_cuenta_del_mas_nuevo_al_mas_viejo`.

Integración (en `CanjesEndpointTests`; la oferta se carga con el dominio dentro de un scope, el panel llega en la Tarea 5):
- `El_cliente_ve_su_canje_y_sus_imagenes_y_otro_cliente_no` (200 con `image/jpeg` y `nosniff`; otro cliente → 404 en la ficha y en la imagen; sin token → 401).
- `Aceptar_rechazar_y_cancelar_responden_los_409_esperados` (aceptar con `ofertaNumero = 2` → 409 `oferta_desactualizada`; aceptar con 1 → 200 `aceptada`; cancelar después → 409 `transicion_invalida`).

- [ ] **Step 2: Run tests to verify they fail**

Run: `cd backend && dotnet test tests/PuntoIOS.UnitTests --filter "FullyQualifiedName~CanjesHandlersTests"`
Expected: FAIL de compilación (`ResponderOfertaDeCanjeHandler` no existe).

- [ ] **Step 3: Implement handlers and endpoints**

Cada escritura corre en `EjecutarEnTransaccionAsync` con `BloquearSolicitudAsync` y relee con `ObtenerDeLaCuentaAsync`. Orden de los 409 al responder: estado ≠ `cotizada` → `transicion_invalida`; `OfertaNumero` null o distinto de `OfertaVigente.Numero` → `oferta_desactualizada`; aceptar con `PlazoFinalizado(ahora)` → `plazo_finalizado`. Auditoría `oferta_aceptada` / `oferta_rechazada` / `cancelado` con el cambio de `estado`; aviso `RespondidaAsync`. Mensajes: `oferta_desactualizada` "La oferta cambió. Te mostramos la nueva."; `plazo_finalizado` "El plazo de esta oferta terminó. Escribinos por WhatsApp si te sigue interesando."; `transicion_invalida` "Esta solicitud cambió mientras tanto. Actualizala y probá de nuevo." Reemplazar el `Created(...)` de la Tarea 3 por `CreatedAtAction(nameof(Canje), …)`.

- [ ] **Step 4: Run tests to verify they pass**

Run: `cd backend && dotnet test tests/PuntoIOS.UnitTests --filter "FullyQualifiedName~Canjes" && dotnet test tests/PuntoIOS.IntegrationTests --filter "FullyQualifiedName~CanjesEndpointTests"`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add -- backend/src backend/tests/PuntoIOS.UnitTests/Canjes backend/tests/PuntoIOS.IntegrationTests/CanjesEndpointTests.cs
git commit -m "Canje: mis canjes, imágenes privadas y respuesta a la oferta"
```

---

### Task 5: Panel de canjes (backend)

**Tier:** medium · **Depende de:** Tarea 4

**Files:**
- Create: `backend/src/PuntoIOS.Application/Features/Canjes/Panel/CanjesPanelHandlers.cs`
- Create: `backend/src/PuntoIOS.Api/Controllers/CanjesController.cs`
- Modify: `backend/src/PuntoIOS.Application/Features/Canjes/CanjeDtos.cs`, `backend/src/PuntoIOS.Api/Extensions/ServiceCollectionExtensions.cs`
- Test: `backend/tests/PuntoIOS.UnitTests/Canjes/CanjesPanelHandlersTests.cs`, `backend/tests/PuntoIOS.IntegrationTests/CanjesEndpointTests.cs`

**Interfaces:**
- Consumes: Tareas 1–4.
- Produces:
  - DTOs: `ClienteDelCanjeDto(Guid CuentaClienteId, Guid? ClienteId, string Nombre, string Telefono)`; `SolicitudDeCanjePanelResumenDto(Guid Id, string Numero, string Estado, string ModeloNombre, string Almacenamiento, int PorcentajeBateria, DateTimeOffset CreadaEn, DateTimeOffset ActualizadaEn, OfertaDeCanjeDto? OfertaVigente, bool PlazoFinalizado, ClienteDelCanjeDto Cliente)`; `SolicitudDeCanjePanelDto` = campos de `SolicitudDeCanjeDto` + `DateTimeOffset ActualizadaEn, string? NotaCierre, ClienteDelCanjeDto Cliente`. Ambos con `static Desde(SolicitudDeCanje, DateTimeOffset ahora)`.
  - `static class FiltrosDeEstadoDeCanje { Activas = "activas", PlazoFinalizado = "plazo_finalizado" }`; `sealed record ListarCanjesQuery(string? Estado, string? Buscar, PageRequest Pagina)`; `ListarCanjesHandler.HandleAsync(ListarCanjesQuery, CancellationToken) → Resultado<PagedResult<SolicitudDeCanjePanelResumenDto>>`.
  - `ObtenerCanjeHandler.HandleAsync(Guid id, CancellationToken) → Resultado<SolicitudDeCanjePanelDto>`.
  - `sealed record OfertarCanjeCommand(Guid SolicitudId, decimal? Monto, string? Nota, string? PlazoHasta)`; `OfertarCanjeHandler.HandleAsync(OfertarCanjeCommand, CancellationToken) → Resultado<SolicitudDeCanjePanelDto>`.
  - `sealed record CerrarCanjeCommand(Guid SolicitudId, string? Motivo, string? Nota)`; `CerrarCanjeHandler.HandleAsync(CerrarCanjeCommand, CancellationToken) → Resultado<SolicitudDeCanjePanelDto>`.
  - `ObtenerImagenDeCanjeHandler.HandleAsync(Guid solicitudId, Guid imagenId, CancellationToken) → Resultado<ArchivoDeImagenDeCanje>`.
  - Endpoints en `/api/v1/canjes`: `GET ?estado=&q=&page=&pageSize=` (`canjes.ver`; `estado` vacío = todas, `activas` = nueva+cotizada+aceptada+rechazada, `plazo_finalizado`, o un estado; otro → 400 `estado_invalido`); `GET {id:guid}` (`canjes.ver`, 404 `canje_inexistente`); `POST {id:guid}/ofertas` (`canjes.gestionar`, cuerpo `OfertaCanjeRequest(decimal? Monto, string? Nota, string? PlazoHasta)` con `plazoHasta` `yyyy-MM-dd`) → 200 / 400 `monto_invalido` | `nota_invalida` | `plazo_invalido` / 409 `transicion_invalida`; `POST {id:guid}/cerrar` (`canjes.gestionar`, `CerrarCanjeRequest(string? Motivo, string? Nota)`) → 200 / 400 `motivo_invalido` | `nota_invalida` / 409 `transicion_invalida`; `GET {id:guid}/imagenes/{imagenId:guid}` (`canjes.ver`).

- [ ] **Step 1: Write the failing tests**

`CanjesPanelHandlersTests`:
```csharp
[Theory]
[InlineData(null, null, false)] [InlineData("activas", new[] { "nueva", "cotizada", "aceptada", "rechazada" }, false)]
[InlineData("plazo_finalizado", new[] { "cotizada" }, true)] [InlineData("cerrada", new[] { "cerrada" }, false)]
public async Task Listar_arma_el_filtro(string? estado, string[]? estados, bool soloVencidas)
{
    await Listar().HandleAsync(new ListarCanjesQuery(estado, " 5643809 ", new PageRequest(1, 20)), ct);
    Assert.Equal(estados, _canjes.UltimoFiltro!.Estados?.ToArray());
    Assert.Equal((soloVencidas, new DateOnly(2026, 12, 20), "5643809"), (_canjes.UltimoFiltro.SoloPlazoFinalizado, _canjes.UltimoFiltro.Hoy, _canjes.UltimoFiltro.Texto));
}
[Theory]
[InlineData(0, "2026-12-22", "monto_invalido")] [InlineData(1.234, "2026-12-22", "monto_invalido")]
[InlineData(100, "22/12/2026", "plazo_invalido")] [InlineData(100, "2026-12-19", "plazo_invalido")] [InlineData(100, "2027-01-20", "plazo_invalido")]
public async Task Ofertar_valida_monto_y_plazo(double monto, string plazo, string codigo) { /* 400 con codigo; la solicitud sigue nueva */ }
```
Más: `Listar_con_un_estado_desconocido_responde_estado_invalido`; `Ofertar_pasa_a_cotizada_y_audita_oferta_enviada` (cambios `oferta` "1", `monto` "450000.00", `plazo` "2026-12-22"; usuario del `UsuarioFijo`); `Ofertar_desde_rechazada_vuelve_a_cotizada_con_el_historial`; `Ofertar_una_aceptada_responde_transicion_invalida`; `Ofertar_con_nota_de_501_responde_nota_invalida`; `Cerrar_con_motivo_desconocido_responde_motivo_invalido`; `Cerrar_una_cancelada_responde_transicion_invalida`; `Cerrar_concretada_audita_cerrado_con_el_motivo`.

Integración (en `CanjesEndpointTests`):
- `Flujo_completo_solicitud_oferta_aceptacion_y_cierre` (cliente crea → admin ve la lista `estado=activas` con `cliente.telefono` y la ficha con el IMEI completo y la imagen → `POST ofertas` → cliente acepta con `ofertaNumero = 1` → admin `POST cerrar` con `"concretada"` → la ficha del cliente muestra `motivoCierre == "concretada"`).
- `Permisos_del_panel_recepcion_si_tecnico_y_clientes_no` (Recepción/Ventas: 200 en la lista y en `ofertas`; Técnico: 403; cuenta de cliente: 403).
- `El_filtro_plazo_finalizado_lista_solo_las_cotizadas_vencidas` (tras ofertar, `UPDATE solicitudes_canje SET plazo_vigente_hasta = current_date - 2`; `?estado=plazo_finalizado` la lista con `plazoFinalizado == true`; el cliente que acepta recibe 409 `plazo_finalizado`).
- `La_busqueda_encuentra_por_imei_por_numero_y_por_telefono`.

- [ ] **Step 2: Run tests to verify they fail**

Run: `cd backend && dotnet test tests/PuntoIOS.UnitTests --filter "FullyQualifiedName~CanjesPanelHandlersTests"`
Expected: FAIL de compilación.

- [ ] **Step 3: Implement handlers and controller**

`OfertarCanjeHandler`: validar monto (`SolicitudDeCanje.MontoEsValido`), nota (≤ 500), plazo (`DateOnly.TryParseExact(plazo, "yyyy-MM-dd", CultureInfo.InvariantCulture, …)` + `PlazoEsValido`) antes de la transacción; en la transacción `BloquearSolicitudAsync`, estado `aceptada`/`cerrada`/`cancelada` → 409. Mensajes: `monto_invalido` "El monto tiene que ser mayor a cero, con hasta 2 decimales."; `plazo_invalido` "Elegí un plazo desde hoy hasta dentro de 30 días."; `motivo_invalido` "Elegí si el canje se concretó o se cayó la negociación.". El controlador lleva `[Authorize(Policy = Permisos.CanjesVer)]` / `[Authorize(Policy = Permisos.CanjesGestionar)]` por acción, como `PedidosController`.

- [ ] **Step 4: Run tests to verify they pass**

Run: `cd backend && dotnet test tests/PuntoIOS.UnitTests --filter "FullyQualifiedName~Canjes" && dotnet test tests/PuntoIOS.IntegrationTests --filter "FullyQualifiedName~Canje"`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add -- backend/src backend/tests/PuntoIOS.UnitTests/Canjes backend/tests/PuntoIOS.IntegrationTests/CanjesEndpointTests.cs
git commit -m "Canje: panel (lista, ficha, ofertas y cierre)"
```

---

### Task 6: Frontend — API, validaciones y textos del canje

**Tier:** light · **Depende de:** el contrato de las Tareas 3–5 (las pruebas simulan `fetch`; no necesita el backend corriendo)

**Files:**
- Create: `frontend/src/features/canjes/api.ts`, `frontend/src/features/canjes/validaciones.ts`, `frontend/src/features/canjes/textos.ts`, `frontend/src/features/canjes/imagen-privada.tsx`
- Modify: `frontend/src/features/auth/permisos.ts` (`"canjes.ver": "Ver las solicitudes de canje"`, `"canjes.gestionar": "Cargar ofertas y cerrar solicitudes de canje"`)
- Test: `frontend/src/features/canjes/api.test.ts`, `validaciones.test.ts`, `textos.test.ts`

**Interfaces:**
- Consumes: los endpoints y DTOs de las Tareas 3–5 (JSON en camelCase; `plazoHasta` como `"yyyy-MM-dd"`); `apiGet`, `apiGetPublico`, `apiPost`, `apiPostForm`, `apiGetBlob`, `ApiError`; `Pagina<T>` de `@/features/clientes/api`.
- Produces:
  - Tipos: `ModeloDeIphone = { codigo; nombre; capacidades: string[] }`; `EstadoDeCanje = "nueva" | "cotizada" | "aceptada" | "rechazada" | "cerrada" | "cancelada"`; `OfertaDeCanje = { numero; monto; nota: string | null; plazoHasta: string; creadaEn: string; respuesta: "aceptada" | "rechazada" | null; respondidaEn: string | null }`; `ImagenDeCanje = { id; tipo: "historial" | "foto" }`; `CanjeResumen = { id; numero; estado; modelo; modeloNombre; almacenamiento; creadaEn; ofertaVigente: OfertaDeCanje | null; plazoFinalizado: boolean }`; `Canje = CanjeResumen & { porcentajeBateria; imei; sinHistorialDePiezas; comentario: string | null; celularInteresId: string | null; celularInteresNombre: string | null; imagenes: ImagenDeCanje[]; ofertas: OfertaDeCanje[]; motivoCierre: "concretada" | "sin_acuerdo" | null; cerradaEn: string | null; canceladaEn: string | null }`; `ClienteDelCanje = { cuentaClienteId; clienteId: string | null; nombre; telefono }`; `CanjePanelResumen = Omit<CanjeResumen, "modelo"> & { porcentajeBateria; actualizadaEn; cliente: ClienteDelCanje }`; `CanjePanel = Canje & { actualizadaEn; notaCierre: string | null; cliente: ClienteDelCanje }`; `DatosDeSolicitud = { celularInteresId: string | null; modelo; almacenamiento; porcentajeBateria: number; imei; sinHistorialDePiezas: boolean; comentario: string | null; captura: File | null; fotos: File[] }`.
  - Funciones: `obtenerModelos(signal?)`, `crearSolicitudDeCanje(token, datos: DatosDeSolicitud): Promise<Canje>`, `listarMisCanjes(token, page, signal?)`, `obtenerMiCanje(token, id, signal?)`, `aceptarOferta(token, id, ofertaNumero)`, `rechazarOferta(token, id, ofertaNumero)`, `cancelarMiCanje(token, id)`, `obtenerImagenDeMiCanje(token, id, imagenId, signal?): Promise<Blob>`, `listarCanjes(token, filtros: { estado: string; q: string; page: number }, signal?)`, `obtenerCanje(token, id, signal?)`, `enviarOferta(token, id, oferta: { monto: number; nota: string | null; plazoHasta: string })`, `cerrarCanje(token, id, cierre: { motivo: "concretada" | "sin_acuerdo"; nota: string | null })`, `obtenerImagenDeCanje(token, id, imagenId, signal?)`, `codigoDeError(error: unknown): string | null`, `campoDelError(error: unknown): string | null` (lee `problem.campo`).
  - `validaciones.ts`: `TAMANO_MAXIMO_IMAGEN = 10 * 1024 * 1024`, `MAXIMO_FOTOS = 6`, `COMENTARIO_MAX = 500`, `TIPOS_DE_IMAGEN = ["image/jpeg", "image/png", "image/webp"]`, `normalizarImei(texto: string): string`, `imeiEsValido(texto: string): boolean` (15 dígitos + Luhn), `validarImagen(archivo: File): string | null`.
  - `textos.ts`: `FILTROS_DE_CANJE` (`activas` "Activas" por defecto, `nueva` "Nuevas", `cotizada` "Cotizadas", `plazo_finalizado` "Plazo finalizado", `aceptada` "Aceptadas", `rechazada` "Rechazadas", `cerrada` "Cerradas", `cancelada` "Canceladas", `""` "Todas"), `nombreDeEstadoDeCanje(estado)`, `nombreDeMotivoDeCierre(motivo)`, `formatearPlazo(dia: string): string`, `hoyEnArgentina(ahora?: Date): string`, `sumarDias(dia: string, dias: number): string`, `mensajeDeOferta(canje: CanjePanel, urlCuenta: string): string`.
  - `ImagenPrivada({ cargar, alt, ampliable }: { cargar: (signal: AbortSignal) => Promise<Blob>; alt: string; ampliable?: boolean })`: igual que `MiniaturaCelular` (blob URL, se revoca al desmontar, `foto-miniatura`).

- [ ] **Step 1: Write the failing tests**

```ts
// validaciones.test.ts
expect(normalizarImei("35 693803-5643809")).toBe("356938035643809");
expect(imeiEsValido("35 693803-5643809")).toBe(true);
expect(imeiEsValido("356938035643808")).toBe(false);
expect(imeiEsValido("35693803564380")).toBe(false);
expect(validarImagen(new File(["x"], "foto.heic", { type: "image/heic" }))).toBe("Las imágenes tienen que ser JPG, PNG o WebP.");
expect(validarImagen(archivoDe(TAMANO_MAXIMO_IMAGEN + 1, "image/jpeg"))).toBe("Cada imagen puede pesar hasta 10 MB.");
expect(validarImagen(archivoDe(1024, "image/jpeg"))).toBeNull();
// textos.test.ts
expect(formatearPlazo("2026-12-22")).toBe("22 dic 2026");             // sin correrse un día por la zona horaria
expect(hoyEnArgentina(new Date("2026-12-21T02:59:00Z"))).toBe("2026-12-20");
expect(sumarDias("2026-12-30", 3)).toBe("2027-01-02");
expect(mensajeDeOferta(canjePanel, "https://punto.ios/mi-cuenta?pestana=canjes")).toBe(
  "Hola Ana, te escribimos de Punto iOS por tu solicitud de canje CAN-000004. Por tu iPhone 13 128 GB te ofrecemos $ 450.000,00, válido hasta el 22 dic 2026. Podés aceptarla o rechazarla desde Mi cuenta, en Canjes: https://punto.ios/mi-cuenta?pestana=canjes",
); // el monto con formatearMonto; normalizá espacios como mostrador-page.test.tsx
// api.test.ts
await crearSolicitudDeCanje("t", { ...datos, comentario: null, fotos: [f1, f2] });
const cuerpo = fetchMock.mock.calls[0][1]!.body as FormData;
expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/api/v1/mi-cuenta/canjes`);
expect(cuerpo.get("imei")).toBe("356938035643809");
expect(cuerpo.get("sinHistorialDePiezas")).toBe("false");
expect(cuerpo.getAll("fotos")).toHaveLength(2);
expect(cuerpo.has("comentario")).toBe(false);
expect(cuerpo.has("celularInteresId")).toBe(false);
```
Y en `api.test.ts`: `aceptarOferta("t", "c4", 2)` manda `POST …/mi-cuenta/canjes/c4/aceptar` con `{ ofertaNumero: 2 }`; `listarCanjes` con `{ estado: "", q: " imei ", page: 2 }` arma `?q=imei&page=2` (sin `estado`); `campoDelError(new ApiError(400, { codigo: "imagen_muy_grande", campo: "fotos" }))` → `"fotos"`.

- [ ] **Step 2: Run tests to verify they fail**

Run: `cd frontend && npx vitest run src/features/canjes`
Expected: FAIL (módulos inexistentes).

- [ ] **Step 3: Implement the modules**

`formatearPlazo` arma la fecha con `new Date(año, mes - 1, día)` (nunca `new Date("2026-12-22")`, que es medianoche UTC) y `Intl.DateTimeFormat("es-AR", { dateStyle: "medium" })`. `hoyEnArgentina` usa `Intl.DateTimeFormat("en-CA", { timeZone: "America/Argentina/Buenos_Aires" })`. `imeiEsValido` repite el Luhn del backend (`Dispositivo.CumpleLuhn`).

- [ ] **Step 4: Run tests to verify they pass**

Run: `cd frontend && npx vitest run src/features/canjes && npx tsc --noEmit`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add -- frontend/src/features/canjes frontend/src/features/auth/permisos.ts
git commit -m "Canje: API, validaciones y textos del frontend"
```

---

### Task 7: Página pública "Plan canje" y botón en la ficha del iPhone

**Tier:** heavy · **Depende de:** Tarea 6

**Files:**
- Create: `frontend/src/app/plan-canje/page.tsx`, `frontend/src/features/canjes/plan-canje.tsx`, `frontend/src/features/canjes/formulario-canje.tsx`, `frontend/src/features/canjes/canje.css`
- Modify: `frontend/src/features/catalogo/equipo.ts` (exportar `esDeApple(marca: string): boolean`, la regla que hoy usa `esApple`), `frontend/src/features/catalogo/detalle-equipo-publico.tsx`, `frontend/src/features/catalogo/encabezado-publico.tsx`
- Test: `frontend/src/features/canjes/plan-canje.test.tsx`, `frontend/src/features/canjes/formulario-canje.test.tsx`, `frontend/src/features/catalogo/detalle-equipo-publico.test.tsx`, `frontend/src/features/catalogo/encabezado-publico.test.tsx`, `frontend/e2e/plan-canje.spec.ts`

**Interfaces:**
- Consumes: Tarea 6 (`obtenerModelos`, `crearSolicitudDeCanje`, `listarMisCanjes`, validaciones); `useSesion`, `useAuth`, `obtenerPerfil` (`@/features/cuenta/api`), `obtenerCatalogo` (`@/features/catalogo/api`), `usePuedeGuardar`/`tituloSinConexion`, `BotonWhatsApp`, `linkDeWhatsApp`.
- Produces: ruta `/plan-canje?equipo={celularId}`; `PlanCanje()` (lee `useSearchParams().get("equipo")`); `FormularioCanje({ modelos, equipoInicial, obtenerToken, onCreada }: { modelos: ModeloDeIphone[]; equipoInicial: string | null; obtenerToken: () => Promise<string>; onCreada: (canje: Canje) => void })` (`PlanCanje` le pasa los modelos ya cargados; el formulario pide el catálogo de equipos por su cuenta).

Estructura y estados (mismo marco que `/reparar`: `cat-pagina`, `EncabezadoPublico`, `cat-principal`, `cat-cabecera`, `PiePublico`; `PlanCanje` va dentro de `<Suspense fallback={<p className="cat-aviso" role="status">Cargando…</p>}>`):
- `h1.cat-titular.cat-titular-formulario` "Plan canje"; `p.cat-bajada` "Entregá tu iPhone usado como parte de pago de uno de la tienda. Cargá sus datos y te mandamos una oferta."
- Sesión cargando → `cat-aviso` "Cargando…". Sin sesión → "Para pedir la cotización ingresá o creá tu cuenta." + enlace `btn` "Ingresar o crear cuenta" a `/ingresar?volver=` + `encodeURIComponent("/plan-canje" + (equipo ? "?equipo=" + equipo : ""))`. Personal → "Las cuentas del personal no piden canjes." Error de sesión → "No pudimos verificar tu cuenta. Probá de nuevo en unos minutos." + "Reintentar".
- Cliente: carga perfil, modelos y mis canjes (página 1). Error → "No pudimos cargar el formulario. Verificá tu conexión e intentá de nuevo." + "Reintentar". Falta nombre o teléfono → "Para pedir la cotización necesitamos tu nombre y tu teléfono." + enlace "Completar mis datos" (`/mi-cuenta?pestana=datos`). 3 o más abiertas (`nueva`/`cotizada`/`aceptada`) → "Ya tenés 3 solicitudes de canje abiertas. Esperá nuestra oferta o cancelá alguna." + enlace "Ver mis canjes" (`/mi-cuenta?pestana=canjes`). Si no, el formulario.
- Formulario (`form.cat-formulario` `noValidate`, campos `cat-campo` con `cat-campo-hint` y `cat-campo-error` con `role="alert"`, ids `canje-*`):
  1. "iPhone que te interesa (opcional)": `select` con "Todavía no elegí" + los equipos `disponible` de `obtenerCatalogo()` con `esDeApple(marca)`, texto `nombreCompleto(equipo)`; arranca con `equipoInicial` si está en la lista (si no, vacío); si el catálogo falla queda solo "Todavía no elegí".
  2. "Modelo de tu iPhone": `select` con "Elegí el modelo" + `obtenerModelos()` en su orden.
  3. "Almacenamiento": `select` desactivado hasta elegir modelo; solo `capacidades` del modelo; al cambiar de modelo se borra si ya no existe.
  4. "Condición de la batería (%)": `input type="number" inputMode="numeric" min=0 max=100`; hint "Ajustes > Batería > Estado y carga > Capacidad máxima".
  5. "IMEI": `input inputMode="numeric" autoComplete="off" maxLength=20`; hint "Marcá *#06# o andá a Ajustes > General > Información > IMEI. Son 15 números."; error local con el mismo texto de `imei_invalido`.
  6. "Captura del historial de piezas y servicios" (con la casilla marcada pasa a "Captura del historial de piezas y servicios (opcional)"): `input type="file" accept="image/jpeg,image/png,image/webp"`; hint `Ajustes > General > Información > "Historial de piezas y servicios". Sacale una captura de pantalla y subila acá.`; casilla "No me aparece esa sección".
  7. "Fotos del equipo (opcional)": `input type="file" multiple` (mismo `accept`), hasta 6, miniaturas con blob URL y botón "Quitar" por foto (`aria-label="Quitar foto N"`); el aviso verbatim en un `p role="note"` dentro del mismo `cat-campo`, siempre visible.
  8. "Comentario (opcional)": `textarea maxLength=500` con contador `n/500`.
  - Envío: `button.cat-boton` "Pedir cotización" / "Enviando…", `disabled` mientras envía o sin conexión (`title` de `tituloSinConexion`); hint "Si las fotos son pesadas puede tardar un poco." Validación local antes de enviar (todos los errores a la vez, foco en el primero). Errores del backend: código con campo → error en ese campo (`imagen_muy_grande`/`formato_no_admitido` usan `campo`; `modelo_invalido` → modelo, etc.); `celular_no_disponible` → en el primer campo "Ese iPhone ya no está a la venta. Elegí otro o dejalo en \"Todavía no elegí\"." y recarga la lista; `perfil_incompleto`/`demasiadas_solicitudes` → el aviso correspondiente de arriba; 429 → `mensajeDeErrorDelPortal`; otro → "No pudimos enviar la solicitud. Verificá tu conexión e intentá de nuevo." Nunca se borra lo escrito.
  - Éxito: `cat-aviso` con `h2` enfocado "Recibimos tu solicitud CAN-000004", "Te vamos a mandar una oferta. La vas a ver en Mi cuenta, en Canjes, y te avisamos por WhatsApp.", enlace "Ver mis canjes" y `BotonWhatsApp` "Escribinos por WhatsApp" con el mensaje "Hola, hice la solicitud de canje CAN-000004."
- `canje.css`: `.cat-campo select` igual a `.cat-campo input` (copiar sus declaraciones), grilla de miniaturas y el estilo del aviso con los colores existentes (borde ámbar `#e8b04a` como `pendiente`).
- Ficha (`FichaPublica`): si `!reservado && esDeApple(equipo.marca)`, enlace `btn btn-quiet` "Entregá tu iPhone como parte de pago" a `/plan-canje?equipo={id}` dentro de `cat-detalle-cta`, después del WhatsApp (aparece aunque no haya número de WhatsApp).
- Encabezado público: `<li><Link href="/plan-canje">Plan canje</Link></li>` después de "Solicitá tu reparación".

- [ ] **Step 1: Write the failing tests**

`plan-canje.test.tsx` (mocks de `use-sesion`, `auth-provider` y `next/navigation` como `mi-cuenta.test.tsx`; `fetch` simulado):
```ts
it("sin sesión ofrece ingresar y volver al plan con el equipo", async () => {
  mocks.query = "equipo=c1"; mocks.sesion = { estado: "sin-sesion", sesion: null, recargar: vi.fn() };
  render(<PlanCanje />);
  expect(screen.getByRole("link", { name: "Ingresar o crear cuenta" })).toHaveAttribute("href", "/ingresar?volver=%2Fplan-canje%3Fequipo%3Dc1");
});
```
Más: `la cuenta del personal ve "Las cuentas del personal no piden canjes."`; `sin teléfono en el perfil pide completar los datos` (enlace `/mi-cuenta?pestana=datos`, sin formulario); `con 3 abiertas no muestra el formulario` (enlace `/mi-cuenta?pestana=canjes`; con 2 abiertas + 1 rechazada sí).

`formulario-canje.test.tsx`:
```ts
it("el aviso de las fotos está siempre visible", () => {
  expect(screen.getByText('Si el dispositivo de las fotos no es el mismo al momento de la compra o se ocultan los "detalles" del mismo, el precio puede variar considerablemente')).toBeVisible();
});
it("el almacenamiento ofrece solo las capacidades del modelo", async () => {
  elegir("Modelo de tu iPhone", "iPhone 17 Pro Max");
  expect(opciones("Almacenamiento")).toEqual(["256 GB", "512 GB", "1 TB", "2 TB"]);
  elegir("Almacenamiento", "2 TB"); elegir("Modelo de tu iPhone", "iPhone X");
  expect(screen.getByLabelText("Almacenamiento")).toHaveValue("");
});
```
Más: `un IMEI con el dígito verificador mal no se envía` (`fetch` sin el POST, texto de `imei_invalido` en el campo); `la captura es obligatoria salvo con "No me aparece esa sección"`; `no deja elegir una HEIC ni más de 6 fotos` (mensajes de `validarImagen` y "Podés subir hasta 6 fotos."); `envía y muestra "Recibimos tu solicitud CAN-000004"` (FormData con `modelo = "iphone_13"`, `porcentajeBateria = "87"`); `un 400 imagen_muy_grande con campo fotos marca las fotos y conserva el IMEI escrito`; `celular_no_disponible deja "Todavía no elegí" y lo explica`; `el botón queda desactivado mientras envía y sin conexión` (`ConexionContext.Provider value="sin-internet"` → `disabled` y `title` = `MOTIVO_SIN_CONEXION`); `arranca con el iPhone de la ficha elegido`.

`detalle-equipo-publico.test.tsx`: `un iPhone disponible ofrece "Entregá tu iPhone como parte de pago"` (href `/plan-canje?equipo={id}`); reservado o marca Samsung → no aparece. `encabezado-publico.test.tsx`: enlace "Plan canje" a `/plan-canje`.

`e2e/plan-canje.spec.ts`: `/plan-canje?equipo=c1` sin sesión muestra el `h1` "Plan canje" y el enlace "Ingresar o crear cuenta" con `volver`.

- [ ] **Step 2: Run tests to verify they fail**

Run: `cd frontend && npx vitest run src/features/canjes src/features/catalogo`
Expected: FAIL (componentes inexistentes, enlace ausente).

- [ ] **Step 3: Implement the page, form, button and link**

Como arriba. `PlanCanje` usa `useSesion()` y `useAuth().user.getIdToken`; los tres pedidos del cliente van en paralelo con un `AbortController`.

- [ ] **Step 4: Run tests to verify they pass**

Run: `cd frontend && npx vitest run src/features/canjes src/features/catalogo && npm run lint && npx tsc --noEmit && npx playwright test e2e/plan-canje.spec.ts`
Expected: PASS. (Si Playwright no tiene navegadores instalados, informalo.)

- [ ] **Step 5: Commit**

```bash
git add -- frontend/src/app/plan-canje frontend/src/features/canjes frontend/src/features/catalogo frontend/e2e/plan-canje.spec.ts
git commit -m "Canje: página pública Plan canje y botón en la ficha del iPhone"
```

---

### Task 8: Mi cuenta — pestaña "Canjes"

**Tier:** medium · **Depende de:** Tarea 6

**Files:**
- Create: `frontend/src/features/cuenta/pestana-canjes.tsx`
- Modify: `frontend/src/features/cuenta/mi-cuenta.tsx`
- Test: `frontend/src/features/cuenta/pestana-canjes.test.tsx`, `frontend/src/features/cuenta/mi-cuenta.test.tsx`

**Interfaces:**
- Consumes: Tarea 6 (`listarMisCanjes`, `obtenerMiCanje`, `aceptarOferta`, `rechazarOferta`, `cancelarMiCanje`, `obtenerImagenDeMiCanje`, `ImagenPrivada`, `nombreDeEstadoDeCanje`, `formatearPlazo`, `codigoDeError`); `DialogoConfirmacion` (ya respeta `usePuedeGuardar`); `formatearMonto`; `BotonWhatsApp`, `linkDeWhatsApp`.
- Produces: `PestanaCanjes({ obtenerToken }: { obtenerToken: () => Promise<string> })`; `descripcionDeCanje(canje: Canje): string`; pestaña `canjes` ("Canjes") entre "Compras" y "Mis datos"; `?pestana=canjes` la abre.

Estructura (misma mecánica y clases que `PestanaCompras`: lista `cuenta-compras-lista`/`cuenta-compra`, "Ver más", detalle `cuenta-compra-detalle` con "Volver a mis canjes", foco al título; se monta la primera vez que se abre):
- Cargando "Cargando tus canjes…"; error "No pudimos cargar tus canjes. Verificá tu conexión e intentá de nuevo." + "Reintentar"; vacío "Todavía no pediste canjes." + "Entregá tu iPhone usado como parte de pago de uno de la tienda." + enlace "Ver el Plan canje" (`/plan-canje`).
- Fila: número, fecha, `{modeloNombre} {almacenamiento}`, chip `estado-chip canje-estado` con `data-estado`, monto de la oferta vigente y la etiqueta "Plazo finalizado" si `plazoFinalizado`.
- Detalle: chip; `descripcionDeCanje`; datos (`dl.cuenta-compra-datos`): iPhone que te interesa, Modelo, Almacenamiento, Batería "87 %", IMEI completo, "Historial de piezas: no te aparecía la sección" si corresponde, Comentario; imágenes con `ImagenPrivada` (`alt` "Captura del historial de piezas" / "Foto N del equipo", `ampliable`); "Ofertas": la vigente con monto, nota y "Válida hasta el {formatearPlazo}" o "Plazo finalizado", y las anteriores con su respuesta.
- `descripcionDeCanje`: nueva "Recibimos tu solicitud. Estamos revisando los datos para mandarte una oferta."; cotizada vigente "Te ofrecemos {monto} por tu iPhone. La oferta vale hasta el {fecha}."; cotizada con plazo finalizado "El plazo de la oferta terminó. Escribinos por WhatsApp si te sigue interesando."; aceptada "Aceptaste la oferta. Te escribimos por WhatsApp para coordinar el canje."; rechazada "Rechazaste la oferta."; cerrada concretada "Canje concretado."; cerrada sin acuerdo "Cerramos la solicitud."; cancelada "Cancelaste la solicitud."
- Acciones (`cuenta-compra-acciones`): cotizada vigente → "Aceptar oferta" (`DialogoConfirmacion` titulo "¿Aceptás la oferta de {monto}?", cuerpo "Te escribimos por WhatsApp para coordinar la entrega de tu iPhone y la compra.", confirmar "Sí, acepto la oferta") y "Rechazar oferta" ("¿Rechazás la oferta?", "Sí, rechazar"); cotizada con plazo finalizado → solo "Rechazar oferta"; nueva o cotizada → "Cancelar solicitud" ("¿Cancelar la solicitud {numero}?", "Sí, cancelar la solicitud"); siempre `BotonWhatsApp` "Escribinos por WhatsApp" con "Hola, te escribo por la solicitud de canje {numero}." Errores: `oferta_desactualizada`, `plazo_finalizado`, `transicion_invalida` → su mensaje (los de la Tarea 4) y recarga; otro → "No pudimos guardar tu respuesta. Verificá tu conexión e intentá de nuevo." La fila de la lista se actualiza con el estado nuevo.

- [ ] **Step 1: Write the failing tests**

```ts
it("acepta la oferta vigente mandando su número", async () => {
  // GET detalle cotizada con ofertaVigente.numero = 2; POST …/c4/aceptar → aceptada
  fireEvent.click(await screen.findByRole("button", { name: "Aceptar oferta" }));
  fireEvent.click(screen.getByRole("button", { name: "Sí, acepto la oferta" }));
  await screen.findByText("Aceptaste la oferta. Te escribimos por WhatsApp para coordinar el canje.");
  expect(JSON.parse(String(llamada("POST …/aceptar").body))).toEqual({ ofertaNumero: 2 });
});
```
Más: `con el plazo finalizado muestra "Plazo finalizado" y no ofrece aceptar`; `oferta_desactualizada recarga y avisa "La oferta cambió. Te mostramos la nueva."`; `cancelar solo aparece en nueva o cotizada`; `lista vacía ofrece "Ver el Plan canje"`; `muestra el IMEI completo y las imágenes` (`apiGetBlob` simulado). En `mi-cuenta.test.tsx`: `?pestana=canjes abre la pestaña Canjes` y el orden de pestañas `["Reparaciones", "Compras", "Canjes", "Mis datos"]`.

- [ ] **Step 2: Run tests to verify they fail**

Run: `cd frontend && npx vitest run src/features/cuenta`
Expected: FAIL.

- [ ] **Step 3: Implement the tab**

Como arriba; en `mi-cuenta.tsx` sumar `"canjes"` a `Pestana`, `PESTANAS`, `pestanaDe` y un panel montado de forma diferida como "Compras".

- [ ] **Step 4: Run tests to verify they pass**

Run: `cd frontend && npx vitest run src/features/cuenta && npm run lint && npx tsc --noEmit`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add -- frontend/src/features/cuenta
git commit -m "Canje: pestaña Canjes en Mi cuenta"
```

---

### Task 9: Panel — sección "Canjes"

**Tier:** heavy · **Depende de:** Tarea 6

**Files:**
- Create: `frontend/src/app/canjes/page.tsx`, `frontend/src/app/canjes/[id]/page.tsx`
- Create: `frontend/src/features/canjes/panel/canjes-page.tsx`, `frontend/src/features/canjes/panel/canje-detalle.tsx`, `frontend/src/features/canjes/panel/link-canjes.tsx`
- Modify: `frontend/src/app/panel/page.tsx` (`<LinkCanjes />` después de `<LinkPedidos />`), `frontend/src/features/canjes/canje.css` (colores de `canje-estado`)
- Test: `frontend/src/features/canjes/panel/canjes-page.test.tsx`, `canje-detalle.test.tsx`, `link-canjes.test.tsx`

**Interfaces:**
- Consumes: Tarea 6 (`listarCanjes`, `obtenerCanje`, `enviarOferta`, `cerrarCanje`, `obtenerImagenDeCanje`, `FILTROS_DE_CANJE`, `mensajeDeOferta`, `hoyEnArgentina`, `sumarDias`, `formatearPlazo`, `ImagenPrivada`); `RequirePersonal`, `useAuth`, `useMe`, `SessionBar`, `Marca`, `BackLink`, `CampoMonto`, `parsearMonto`, `formatearMonto`, `DialogoConfirmacion`, `numeroWhatsapp`, `linkDeWhatsApp`, `usePuedeGuardar`, `IconoModulo`.
- Produces: rutas `/canjes` y `/canjes/[id]` (la de `[id]` con `<Suspense fallback={null}>` como `/pedidos/[id]`); `CanjesPage()`, `CanjeDetalle({ id }: { id: string })`, `LinkCanjes()` (solo con `canjes.ver`; `IconoModulo nombre="celulares"`, "Canjes", hint "Solicitudes de canje de iPhones para cotizar").

Estructura (calcada de `PedidosPage`/`PedidoDetalle`):
- Lista: `shell shell-wide`, `panel-head`, `BackLink` "Volver al panel", título "Canjes", `toolbar` con búsqueda (placeholder "Número, nombre, teléfono o IMEI") y `select` "Estado" (`FILTROS_DE_CANJE`, por defecto "Activas"); estados "Cargando canjes…", "Tu rol no permite ver los canjes." (403), "No se pudo cargar la lista. Verificá que el backend esté corriendo e intentá de nuevo.", vacío "No hay canjes para mostrar." / "Ningún canje coincide con la búsqueda."; filas `orden-row` → `/canjes/{id}`: `{numero} · {cliente.nombre}`, meta `{modeloNombre} {almacenamiento} · batería {n} %` + `· oferta {formatearMonto}` + etiqueta "Plazo finalizado" (`pedido-vence` con `data-vencido`), chip `estado-chip canje-estado`; paginación como pedidos.
- Ficha: secciones `client-form` + `client-form-title`: "Cliente" (nombre, teléfono, botón `BotonWhatsApp`/enlace "Avisar por WhatsApp" con `mensajeDeOferta(canje, `${window.location.origin}/mi-cuenta?pestana=canjes`)` si hay oferta vigente o "Hola {nombre}, te escribimos de Punto iOS por tu solicitud de canje {numero}." si no; si `numeroWhatsapp` da null: "El teléfono del cliente no sirve para WhatsApp."), "Equipo ofrecido" (modelo, almacenamiento, batería, IMEI completo, "El cliente indicó que no le aparece el historial de piezas y servicios." si corresponde, comentario), "iPhone que le interesa" (nombre o "No eligió"), "Imágenes" (`ImagenPrivada` ampliable; la captura con el título "Historial de piezas y servicios"), "Ofertas" (historial con monto, nota, plazo, respuesta y "Plazo finalizado").
- Acciones con `canjes.gestionar`: formulario de oferta en `nueva` ("Cargar oferta") y en `cotizada`/`rechazada` ("Mandar oferta nueva"): `CampoMonto` "Monto (en pesos)", `textarea` "Nota para el cliente (opcional)" (500), `input type="date"` "Plazo" (`min = hoyEnArgentina()`, `max = sumarDias(hoy, 30)`, sin valor por defecto), botón "Enviar oferta"/"Enviando…"; "Cerrar solicitud" en estados no finales → `DialogoConfirmacion` con radios "Canje concretado" / "Se cayó la negociación" y nota opcional, confirmar "Cerrar solicitud". Errores de campo dentro del formulario o del diálogo (`monto_invalido`, `plazo_invalido`, `nota_invalida`, `motivo_invalido`); `transicion_invalida` → "Ese cambio ya no es posible: la solicitud cambió mientras tanto. Actualizamos la ficha." y recarga; 403 → "Tu rol no permite gestionar canjes." Éxitos: "Oferta enviada. Avisale al cliente por WhatsApp." / "Solicitud cerrada."
- `canje.css`: `.estado-chip.canje-estado[data-estado="nueva"] { --chip: #e8b04a; }`, `cotizada` `var(--violet)`, `aceptada` `#3ccf7a`, `rechazada` `#f0646e`, `cerrada` y `cancelada` `#7d7889` con `opacity: 0.85` (`cancelada` además tachado), los mismos valores que ya usan los chips de pedidos y reparaciones.

- [ ] **Step 1: Write the failing tests**

```ts
it("manda la oferta con el plazo elegido y ofrece avisar por WhatsApp", async () => {
  // GET /api/v1/canjes/c4 → nueva; POST /api/v1/canjes/c4/ofertas → cotizada con ofertaVigente
  fireEvent.change(screen.getByLabelText("Monto (en pesos)"), { target: { value: "450.000" } });
  fireEvent.change(screen.getByLabelText("Plazo"), { target: { value: "2026-12-22" } });
  fireEvent.click(screen.getByRole("button", { name: "Enviar oferta" }));
  await screen.findByText("Oferta enviada. Avisale al cliente por WhatsApp.");
  expect(JSON.parse(String(llamada("POST /api/v1/canjes/c4/ofertas").body))).toEqual({ monto: 450000, nota: null, plazoHasta: "2026-12-22" });
  expect(screen.getByRole("link", { name: /Avisar por WhatsApp/ }).getAttribute("href")).toContain(encodeURIComponent("te ofrecemos"));
});
```
Más: `lista con el filtro Activas por defecto y "Plazo finalizado" manda estado=plazo_finalizado`; `la fila muestra la etiqueta Plazo finalizado`; `sin canjes.gestionar no hay acciones`; `cerrar pide el motivo y manda { motivo: "sin_acuerdo", nota: null }`; `plazo_invalido queda en el formulario`; `sin conexión "Enviar oferta" está desactivado`; `muestra el IMEI completo y la captura del historial`. `link-canjes.test.tsx`: aparece solo con `canjes.ver`.

- [ ] **Step 2: Run tests to verify they fail**

Run: `cd frontend && npx vitest run src/features/canjes/panel`
Expected: FAIL.

- [ ] **Step 3: Implement pages, link and styles**

Como arriba; las rutas con `RequirePersonal` como `app/pedidos`.

- [ ] **Step 4: Run tests to verify they pass**

Run: `cd frontend && npx vitest run src/features/canjes && npm run lint && npx tsc --noEmit`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add -- frontend/src/app/canjes frontend/src/app/panel/page.tsx frontend/src/features/canjes
git commit -m "Canje: sección Canjes del panel"
```

---

### Task 10: Verificación completa y documentación

**Tier:** light · **Depende de:** Tareas 1–9

**Files:**
- Modify: `docs/SDD.md` (párrafo "Plan canje" junto al de S23.10: tabla, estados, permisos, endpoints, límites), `docs/ROADMAP.md` (ítem nuevo con el resultado real de las pruebas)

- [ ] **Step 1: Run the whole backend suite**

Run: `cd backend && dotnet build && dotnet test`
Expected: build sin advertencias nuevas; todas las pruebas PASS (si Docker no corre, las de integración quedan sin correr: anotarlo).

- [ ] **Step 2: Run the whole frontend suite**

Run: `cd frontend && npx vitest run && npm run lint && npx tsc --noEmit && npm run build`
Expected: todo PASS, build sin errores.

- [ ] **Step 3: Update docs with the real numbers**

Escribir en `docs/ROADMAP.md` los conteos reales de cada comando (no inventar), la migración `PlanCanje` y que el dueño tiene que revisar la lista de modelos (`ModelosDeIphone`) cuando salgan iPhones nuevos.

- [ ] **Step 4: Commit**

```bash
git add -- docs/SDD.md docs/ROADMAP.md
git commit -m "Canje: documentación y verificación"
```
