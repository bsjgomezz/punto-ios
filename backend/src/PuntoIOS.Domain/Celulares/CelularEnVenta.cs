using System.Globalization;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Clientes;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Domain.Celulares;

/// <summary>
/// Datos editables de la ficha (todo menos el IMEI, que se maneja aparte porque la pantalla no lo conoce completo).
/// <c>Accesorios</c>: códigos de <see cref="AccesoriosDeCelular"/>. <c>PrecioVenta</c>: en pesos, opcional (hace falta para
/// publicar). El costo de compra no viaja acá: se cambia aparte y solo con el permiso de costos.
/// </summary>
public sealed record DatosDeCelular(
    string Marca,
    string Modelo,
    string Almacenamiento,
    string? Color,
    string EstadoFisico,
    int? SaludBateria,
    string? Defectos,
    IReadOnlyCollection<string> Accesorios,
    string? OtrosAccesorios,
    decimal? PrecioVenta = null);

/// <summary>
/// Ficha de un celular en venta: una unidad física por registro (SDD §5, S21). El IMEI es obligatorio y sensible: se
/// guarda normalizado con las mismas reglas que el de los equipos de clientes (<see cref="Dispositivo.NormalizarImei"/>,
/// <see cref="Dispositivo.ImeiEsValido"/>) y fuera de la consulta con permiso se muestra enmascarado. Montos en pesos (S22):
/// el precio de venta lo ve todo el personal; el costo de compra y los gastos de reacondicionamiento
/// (<see cref="GastoReacondicionamiento"/>) solo quien tiene el permiso de costos.
/// </summary>
public sealed class CelularEnVenta
{
    public const int LargoMaximoMarca = Dispositivo.LargoMaximoMarca;
    public const int LargoMaximoModelo = Dispositivo.LargoMaximoModelo;
    public const int LargoMaximoAlmacenamiento = Dispositivo.LargoMaximoAlmacenamiento;
    public const int LargoMaximoColor = Dispositivo.LargoMaximoColor;
    public const int LargoMaximoImei = Dispositivo.MaximoCaracteresImei;
    public const int LargoMaximoDefectos = 1000;
    public const int LargoMaximoOtrosAccesorios = 200;
    public const int SaludBateriaMinima = 0;
    public const int SaludBateriaMaxima = 100;

    /// <summary>Fotos por celular como máximo. La primera según su orden es la foto principal (la portada).</summary>
    public const int MaximoFotos = 6;

    /// <summary>Tope del precio, del costo de compra y de cada gasto: el mismo que los montos del presupuesto (numeric(12,2)).</summary>
    public const decimal MontoMaximo = ItemDePresupuesto.MontoMaximo;

    private CelularEnVenta()
    {
    }

    public Guid Id { get; private set; }

    public Guid LocalId { get; private set; }

    public string Marca { get; private set; } = string.Empty;

    public string Modelo { get; private set; } = string.Empty;

    public string Almacenamiento { get; private set; } = string.Empty;

    public string? Color { get; private set; }

    /// <summary>Código de <see cref="EstadosFisicos"/>.</summary>
    public string EstadoFisico { get; private set; } = string.Empty;

    /// <summary>Salud de la batería en % (0 a 100), si se pudo ver.</summary>
    public int? SaludBateria { get; private set; }

    /// <summary>IMEI o número de serie normalizado. Nunca se devuelve completo salvo con el permiso celulares.ver_imei.</summary>
    public string Imei { get; private set; } = string.Empty;

    public string? Defectos { get; private set; }

    /// <summary>Códigos de <see cref="AccesoriosDeCelular"/>, sin repetidos y en el orden del catálogo.</summary>
    public List<string> Accesorios { get; private set; } = [];

    public string? OtrosAccesorios { get; private set; }

    /// <summary>Precio de venta en pesos (mayor a cero). Hace falta para publicar y no se puede borrar si está publicado o reservado.</summary>
    public decimal? PrecioVenta { get; private set; }

    /// <summary>Costo de compra en pesos (cero o más). Sensible: solo con el permiso celulares.ver_costos.</summary>
    public decimal? CostoCompra { get; private set; }

    /// <summary>Las columnas de <see cref="PagoCompra"/>.</summary>
    public string? PagoCompraForma { get; private set; }

    public decimal? PagoCompraMonto { get; private set; }

    public Guid? PagoCompraMovimientoId { get; private set; }

    public DateTimeOffset? PagoCompraEn { get; private set; }

    /// <summary>Cómo se pagó el equipo; null sin dato. Tan sensible como el costo.</summary>
    public PagoDeCosto? PagoCompra => PagoDeCosto.Desde(PagoCompraForma, PagoCompraMonto, PagoCompraMovimientoId, PagoCompraEn);

    /// <summary>Código de <see cref="EstadosDeCelular"/>. Toda ficha nace en borrador.</summary>
    public string Estado { get; private set; } = EstadosDeCelular.Borrador;

    /// <summary>
    /// El pedido de la tienda que lo tiene reservado, o null si no está reservado o lo está por una reserva con seña
    /// (<see cref="ReservaDeCelular"/>). Uno solo por celular.
    /// </summary>
    public Guid? ReservadoPorPedidoId { get; private set; }

    public Guid? CreadoPorUsuarioId { get; private set; }

    public DateTimeOffset CreadoEn { get; private set; }

    public string ImeiEnmascarado => Dispositivo.Enmascarar(Imei);

    /// <summary>
    /// "iPhone 13 128 GB Azul". La marca se omite si es Apple o si el modelo ya empieza con ella; si no, va adelante
    /// ("Samsung Galaxy S23 256 GB"). Misma regla que <c>nombreCompleto</c> del frontend.
    /// </summary>
    public string NombreComercial => NombreComercialDe(Marca, Modelo, Almacenamiento, Color);

    /// <summary>La regla de <see cref="NombreComercial"/> para los datos sueltos de un equipo (p. ej. la copia de un pedido).</summary>
    public static string NombreComercialDe(string marca, string modelo, string almacenamiento, string? color)
    {
        var nombre = NombreDelModelo(marca, modelo);
        return color is null ? $"{nombre} {almacenamiento}" : $"{nombre} {almacenamiento} {color}";
    }

    /// <summary>El <see cref="NombreComercial"/> sin el almacenamiento ni el color: "iPhone 13", "Samsung Galaxy S23".</summary>
    public static string NombreDelModelo(string marca, string modelo)
    {
        var omitirMarca = marca.Equals("Apple", StringComparison.OrdinalIgnoreCase)
            || modelo.StartsWith(marca, StringComparison.OrdinalIgnoreCase);
        return omitirMarca ? modelo : $"{marca} {modelo}";
    }

    public bool EsEditable => EstadosDeCelular.EsEditable(Estado);

    /// <summary>Se puede llevar en una venta de mostrador: disponible (no reservado) y con precio de venta.</summary>
    public bool SeVendeEnMostrador => Estado == EstadosDeCelular.Disponible && PrecioVenta is not null;

    /// <summary>Se pueden cambiar el costo de compra y los gastos (todo menos vendido y archivado).</summary>
    public bool AdmiteCambiosDeCostos => EstadosDeCelular.AdmiteCambiosDeCostos(Estado);

    /// <summary>
    /// Igual que <see cref="AdmiteCambiosDeCostos"/> y, además, vendido mientras <paramref name="venta"/> (la suya) no tenga
    /// costo: se carga para completarla (<see cref="VentaDeCelular.CompletarCosto"/>). Un archivado, nunca.
    /// </summary>
    public bool AdmiteCambiosDeCostosCon(VentaDeCelular? venta) =>
        AdmiteCambiosDeCostos
        || (Estado == EstadosDeCelular.Vendido && venta is { CostoTotalSnapshot: null } && venta.CelularId == Id);

    public static CelularEnVenta Registrar(
        Guid localId, DatosDeCelular datos, string imei, Guid? creadoPorUsuarioId, DateTimeOffset ahora)
    {
        var accesorios = Validar(datos);
        var normalizado = ValidarImei(imei);

        return new CelularEnVenta
        {
            Id = Guid.CreateVersion7(),
            LocalId = localId,
            Marca = datos.Marca.Trim(),
            Modelo = datos.Modelo.Trim(),
            Almacenamiento = datos.Almacenamiento.Trim(),
            Color = VacioANulo(datos.Color),
            EstadoFisico = datos.EstadoFisico,
            SaludBateria = datos.SaludBateria,
            Imei = normalizado,
            Defectos = VacioANulo(datos.Defectos),
            Accesorios = accesorios,
            OtrosAccesorios = VacioANulo(datos.OtrosAccesorios),
            PrecioVenta = datos.PrecioVenta,
            Estado = EstadosDeCelular.Borrador,
            CreadoPorUsuarioId = creadoPorUsuarioId,
            CreadoEn = ahora,
        };
    }

    /// <summary>
    /// Reemplaza los datos editables y devuelve los campos que cambiaron. Solo en borrador, disponible u oculto. El IMEI
    /// solo cambia si <paramref name="actualizarImei"/> es verdadero (sigue siendo obligatorio), y en el historial queda
    /// enmascarado. El precio de venta no se puede borrar mientras esté publicado o reservado.
    /// </summary>
    public IReadOnlyList<CambioDeCampo> Actualizar(DatosDeCelular datos, bool actualizarImei, string? imei)
    {
        if (!EsEditable)
        {
            throw new InvalidOperationException($"Un celular en estado \"{Estado}\" no se puede editar.");
        }

        var accesorios = Validar(datos);
        if (datos.PrecioVenta is null && EstadosDeCelular.ExigePrecio(Estado))
        {
            throw new InvalidOperationException("Un celular publicado o reservado tiene que tener precio de venta.");
        }

        var imeiNuevo = actualizarImei ? ValidarImei(imei) : Imei;

        var cambios = new List<CambioDeCampo>();

        void Aplicar(string campo, string? anterior, string? nuevo, Action<string?> asignar)
        {
            if (anterior == nuevo)
            {
                return;
            }

            cambios.Add(new CambioDeCampo(campo, anterior, nuevo));
            asignar(nuevo);
        }

        Aplicar("marca", Marca, datos.Marca.Trim(), v => Marca = v!);
        Aplicar("modelo", Modelo, datos.Modelo.Trim(), v => Modelo = v!);
        Aplicar("almacenamiento", Almacenamiento, datos.Almacenamiento.Trim(), v => Almacenamiento = v!);
        Aplicar("color", Color, VacioANulo(datos.Color), v => Color = v);
        Aplicar("estado_fisico", EstadoFisico, datos.EstadoFisico, v => EstadoFisico = v!);
        Aplicar(
            "salud_bateria",
            SaludBateria?.ToString(System.Globalization.CultureInfo.InvariantCulture),
            datos.SaludBateria?.ToString(System.Globalization.CultureInfo.InvariantCulture),
            _ => SaludBateria = datos.SaludBateria);

        if (imeiNuevo != Imei)
        {
            // En el historial nunca queda el IMEI completo.
            cambios.Add(new CambioDeCampo("imei", Dispositivo.Enmascarar(Imei), Dispositivo.Enmascarar(imeiNuevo)));
            Imei = imeiNuevo;
        }

        Aplicar("defectos", Defectos, VacioANulo(datos.Defectos), v => Defectos = v);
        Aplicar(
            "accesorios",
            UnirAccesorios(Accesorios),
            UnirAccesorios(accesorios),
            _ => Accesorios = accesorios);
        Aplicar("otros_accesorios", OtrosAccesorios, VacioANulo(datos.OtrosAccesorios), v => OtrosAccesorios = v);
        Aplicar("precio_venta", FormatearMonto(PrecioVenta), FormatearMonto(datos.PrecioVenta), _ => PrecioVenta = datos.PrecioVenta);

        return cambios;
    }

    /// <summary>
    /// Cambia el costo de compra (null = sin cargar) y devuelve el cambio para el historial, o null si quedó igual. No se
    /// puede en archivado, ni en vendido salvo que su <paramref name="venta"/> no tenga costo.
    /// </summary>
    public CambioDeCampo? CambiarCostoCompra(decimal? costo, VentaDeCelular? venta = null)
    {
        if (!AdmiteCambiosDeCostosCon(venta))
        {
            throw new InvalidOperationException($"Un celular en estado \"{Estado}\" no admite cambios de costo.");
        }

        if (costo is { } valor && !CostoEsValido(valor))
        {
            throw new ArgumentException("El costo de compra no puede ser negativo y admite hasta 2 decimales.", nameof(costo));
        }

        if (costo == CostoCompra)
        {
            return null;
        }

        var cambio = new CambioDeCampo("costo_compra", FormatearMonto(CostoCompra), FormatearMonto(costo));
        CostoCompra = costo;
        return cambio;
    }

    /// <summary>
    /// Anota cómo se pagó el costo de compra (null = sin dato). Se puede en cualquier estado: no cambia el costo. El caso de uso
    /// registra la plata. Lanza <see cref="ArgumentException"/> si no hay costo o la plata puesta lo supera.
    /// </summary>
    public void AnotarPagoDeCompra(PagoDeCosto? pago)
    {
        PagoDeCosto.Validar(pago, CostoCompra);
        PagoCompraForma = pago?.FormaDePago;
        PagoCompraMonto = pago?.Monto;
        PagoCompraMovimientoId = pago?.MovimientoId;
        PagoCompraEn = pago?.PagadoEn;
    }

    /// <summary>
    /// Registra un gasto de reacondicionamiento de este celular. No se puede en archivado, ni en vendido salvo que su
    /// <paramref name="venta"/> no tenga costo.
    /// </summary>
    public GastoReacondicionamiento RegistrarGasto(
        string concepto, decimal monto, Guid? usuarioId, DateTimeOffset ahora, VentaDeCelular? venta = null)
    {
        if (!AdmiteCambiosDeCostosCon(venta))
        {
            throw new InvalidOperationException($"Un celular en estado \"{Estado}\" no admite cambios de gastos.");
        }

        return GastoReacondicionamiento.Registrar(LocalId, Id, concepto, monto, usuarioId, ahora);
    }

    /// <summary>Precio válido: mayor a cero, hasta 2 decimales y sin superar <see cref="MontoMaximo"/>.</summary>
    public static bool PrecioEsValido(decimal precio) => precio > 0 && MontoEnRango(precio);

    /// <summary>Costo válido: cero o más, hasta 2 decimales y sin superar <see cref="MontoMaximo"/>.</summary>
    public static bool CostoEsValido(decimal costo) => costo >= 0 && MontoEnRango(costo);

    /// <summary>Hasta 2 decimales y sin superar <see cref="MontoMaximo"/> (no mira el signo).</summary>
    public static bool MontoEnRango(decimal monto) => monto <= MontoMaximo && decimal.Round(monto, 2) == monto;

    /// <summary>Monto como queda en el historial: punto decimal y siempre 2 decimales (null = vacío).</summary>
    public static string? FormatearMonto(decimal? monto) => monto?.ToString("0.00", CultureInfo.InvariantCulture);

    /// <summary>
    /// Pasa la ficha a otro estado si la transición manual está permitida (<see cref="MaquinaDeEstadosDeCelular"/>). Para
    /// publicarla (pasar a disponible) tiene que tener al menos una foto y el precio de venta. Quién y cuándo lo registra la
    /// auditoría.
    /// </summary>
    public void CambiarEstado(string nuevoEstado, int cantidadDeFotos)
    {
        if (nuevoEstado is null || !EstadosDeCelular.Catalogo.ContainsKey(nuevoEstado))
        {
            throw new ArgumentException("El estado no existe.", nameof(nuevoEstado));
        }

        if (!MaquinaDeEstadosDeCelular.PuedeTransicionar(Estado, nuevoEstado))
        {
            throw new ArgumentException($"No se puede pasar de \"{Estado}\" a \"{nuevoEstado}\".", nameof(nuevoEstado));
        }

        if (nuevoEstado == EstadosDeCelular.Disponible && cantidadDeFotos < 1)
        {
            throw new InvalidOperationException("Para publicar el celular hace falta al menos una foto.");
        }

        if (nuevoEstado == EstadosDeCelular.Disponible && PrecioVenta is null)
        {
            throw new InvalidOperationException("Para publicar el celular hace falta el precio de venta.");
        }

        Estado = nuevoEstado;
    }

    /// <summary>
    /// Transición del sistema (Fase 9): disponible con precio → reservado. La usan <see cref="ReservaDeCelular"/> al
    /// reservar con seña y <see cref="ReservarParaPedido"/>; a mano no se puede (<see cref="MaquinaDeEstadosDeCelular"/>).
    /// </summary>
    internal void MarcarReservado()
    {
        if (Estado != EstadosDeCelular.Disponible || PrecioVenta is null)
        {
            throw new InvalidOperationException("Solo se reserva un celular disponible y con precio de venta.");
        }

        Estado = EstadosDeCelular.Reservado;
    }

    /// <summary>
    /// Transición del sistema: reservado → oculto, al cancelar o vencer la reserva sin venta. Queda fuera de la tienda con
    /// todos sus datos y fotos hasta que el personal lo vuelve a publicar.
    /// </summary>
    internal void LiberarReserva()
    {
        if (Estado != EstadosDeCelular.Reservado)
        {
            throw new InvalidOperationException("El celular no está reservado.");
        }

        Estado = EstadosDeCelular.Oculto;
    }

    /// <summary>
    /// Un pedido de la tienda lo reserva a su nombre, sin seña: disponible con precio → reservado. Lanza
    /// <see cref="InvalidOperationException"/> si no está disponible o no tiene precio.
    /// </summary>
    public void ReservarParaPedido(Guid pedidoId)
    {
        MarcarReservado();
        ReservadoPorPedidoId = pedidoId;
    }

    /// <summary>
    /// Se cayó el pedido: si el celular está reservado por ese pedido, vuelve a disponible
    /// (<paramref name="volverALaTienda"/>) o queda oculto para volver a publicarlo, y devuelve <c>true</c>. En cualquier
    /// otro caso (lo reservó otro pedido, tiene una reserva con seña, ya se liberó o se vendió) no toca nada y devuelve
    /// <c>false</c>.
    /// </summary>
    public bool LiberarDePedido(Guid pedidoId, bool volverALaTienda)
    {
        if (Estado != EstadosDeCelular.Reservado || ReservadoPorPedidoId != pedidoId)
        {
            return false;
        }

        Estado = volverALaTienda ? EstadosDeCelular.Disponible : EstadosDeCelular.Oculto;
        ReservadoPorPedidoId = null;
        return true;
    }

    /// <summary>Transición del sistema (Fase 9): disponible o reservado → vendido. Solo la usa <see cref="VentaDeCelular"/>.</summary>
    internal void MarcarVendido()
    {
        if (Estado is not (EstadosDeCelular.Disponible or EstadosDeCelular.Reservado))
        {
            throw new InvalidOperationException("Solo se vende un celular disponible o reservado.");
        }

        Estado = EstadosDeCelular.Vendido;
        ReservadoPorPedidoId = null;
    }

    /// <summary>
    /// Transición del sistema: vendido → oculto, al anular su venta de mostrador. Queda fuera de la tienda con sus datos,
    /// precio, fotos y costos hasta que el personal lo vuelve a publicar. Solo la usa <see cref="VentaDeCelular"/>.
    /// </summary>
    internal void DeshacerVenta()
    {
        if (Estado != EstadosDeCelular.Vendido)
        {
            throw new InvalidOperationException("El celular no está vendido.");
        }

        Estado = EstadosDeCelular.Oculto;
    }

    /// <summary>
    /// Transición del sistema: vendido → reservado, al deshacer su venta. Vuelve a quedar apartado para el pedido que lo vendió
    /// (<paramref name="pedidoId"/>) o para su reserva con seña (null). Solo la usa <see cref="VentaDeCelular"/>.
    /// </summary>
    internal void VolverAReservado(Guid? pedidoId)
    {
        if (Estado != EstadosDeCelular.Vendido)
        {
            throw new InvalidOperationException("El celular no está vendido.");
        }

        Estado = EstadosDeCelular.Reservado;
        ReservadoPorPedidoId = pedidoId;
    }

    /// <summary>Se puede agregar una foto más: la ficha es editable y no llegó al máximo.</summary>
    public bool PuedeAgregarFoto(int cantidadActual) => EsEditable && cantidadActual < MaximoFotos;

    /// <summary>
    /// Se puede quitar una foto: la ficha es editable y, si está publicada (disponible), no se queda sin fotos.
    /// </summary>
    public bool PuedeQuitarFoto(int cantidadActual) =>
        EsEditable && !(Estado == EstadosDeCelular.Disponible && cantidadActual <= 1);

    /// <summary>Accesorios normalizados (sin repetidos, en el orden del catálogo) o excepción si alguno no existe.</summary>
    public static List<string> NormalizarAccesorios(IEnumerable<string>? accesorios)
    {
        var pedidos = (accesorios ?? []).ToHashSet(StringComparer.Ordinal);
        if (pedidos.Any(a => !AccesoriosDeCelular.Catalogo.ContainsKey(a)))
        {
            throw new ArgumentException("Hay un accesorio que no existe.", nameof(accesorios));
        }

        return AccesoriosDeCelular.Catalogo.Keys.Where(pedidos.Contains).ToList();
    }

    private static List<string> Validar(DatosDeCelular datos)
    {
        if (string.IsNullOrWhiteSpace(datos.Marca) || datos.Marca.Trim().Length > LargoMaximoMarca)
        {
            throw new ArgumentException("La marca es obligatoria.", nameof(datos));
        }

        if (string.IsNullOrWhiteSpace(datos.Modelo) || datos.Modelo.Trim().Length > LargoMaximoModelo)
        {
            throw new ArgumentException("El modelo es obligatorio.", nameof(datos));
        }

        if (string.IsNullOrWhiteSpace(datos.Almacenamiento) || datos.Almacenamiento.Trim().Length > LargoMaximoAlmacenamiento)
        {
            throw new ArgumentException("El almacenamiento es obligatorio.", nameof(datos));
        }

        if ((datos.Color?.Trim().Length ?? 0) > LargoMaximoColor
            || (datos.Defectos?.Trim().Length ?? 0) > LargoMaximoDefectos
            || (datos.OtrosAccesorios?.Trim().Length ?? 0) > LargoMaximoOtrosAccesorios)
        {
            throw new ArgumentException("Algún dato supera el largo permitido.", nameof(datos));
        }

        if (datos.EstadoFisico is null || !EstadosFisicos.Catalogo.ContainsKey(datos.EstadoFisico))
        {
            throw new ArgumentException("El estado físico no existe.", nameof(datos));
        }

        if (datos.SaludBateria is < SaludBateriaMinima or > SaludBateriaMaxima)
        {
            throw new ArgumentException("La salud de la batería va de 0 a 100.", nameof(datos));
        }

        if (datos.PrecioVenta is { } precio && !PrecioEsValido(precio))
        {
            throw new ArgumentException("El precio de venta tiene que ser mayor a cero y admite hasta 2 decimales.", nameof(datos));
        }

        return NormalizarAccesorios(datos.Accesorios);
    }

    private static string ValidarImei(string? imei)
    {
        var normalizado = Dispositivo.NormalizarImei(imei);
        if (normalizado is null)
        {
            throw new ArgumentException("El IMEI es obligatorio.", nameof(imei));
        }

        if (!Dispositivo.ImeiEsValido(normalizado))
        {
            throw new ArgumentException("El IMEI o número de serie no es válido.", nameof(imei));
        }

        return normalizado;
    }

    private static string? UnirAccesorios(IReadOnlyCollection<string> accesorios) =>
        accesorios.Count == 0 ? null : string.Join(", ", accesorios);

    private static string? VacioANulo(string? valor) => string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();
}
