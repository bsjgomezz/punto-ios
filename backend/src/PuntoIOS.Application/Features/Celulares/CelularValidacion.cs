using PuntoIOS.Application.Common.Results;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Clientes;

namespace PuntoIOS.Application.Features.Celulares;

/// <summary>Datos de la ficha tal como llegan del pedido (sin validar). <c>PrecioVenta</c>: en pesos, null = sin precio.</summary>
public sealed record DatosCelularPedido(
    string? Marca,
    string? Modelo,
    string? Almacenamiento,
    string? Color,
    string? EstadoFisico,
    int? SaludBateria,
    string? Defectos,
    IReadOnlyList<string>? Accesorios,
    string? OtrosAccesorios,
    decimal? PrecioVenta = null)
{
    /// <summary>Datos para el dominio. Llamar solo después de <see cref="CelularValidacion.Validar"/>.</summary>
    public DatosDeCelular ADominio() =>
        new(Marca!, Modelo!, Almacenamiento!, Color, EstadoFisico!, SaludBateria, Defectos, Accesorios ?? [], OtrosAccesorios, PrecioVenta);
}

/// <summary>Reglas de validación de la ficha, compartidas por el alta y la edición, y los errores del módulo.</summary>
internal static class CelularValidacion
{
    /// <param name="validarImei">Falso en una edición que deja el IMEI como está.</param>
    public static Error? Validar(DatosCelularPedido datos, bool validarImei, string? imei)
    {
        if (string.IsNullOrWhiteSpace(datos.Marca))
        {
            return Invalido("marca_obligatoria", "La marca es obligatoria.");
        }

        if (string.IsNullOrWhiteSpace(datos.Modelo))
        {
            return Invalido("modelo_obligatorio", "El modelo es obligatorio.");
        }

        if (string.IsNullOrWhiteSpace(datos.Almacenamiento))
        {
            return Invalido("almacenamiento_obligatorio", "El almacenamiento es obligatorio.");
        }

        if (datos.Marca.Trim().Length > CelularEnVenta.LargoMaximoMarca
            || datos.Modelo.Trim().Length > CelularEnVenta.LargoMaximoModelo
            || datos.Almacenamiento.Trim().Length > CelularEnVenta.LargoMaximoAlmacenamiento
            || (datos.Color?.Trim().Length ?? 0) > CelularEnVenta.LargoMaximoColor
            || (datos.Defectos?.Trim().Length ?? 0) > CelularEnVenta.LargoMaximoDefectos
            || (datos.OtrosAccesorios?.Trim().Length ?? 0) > CelularEnVenta.LargoMaximoOtrosAccesorios)
        {
            return Invalido("texto_demasiado_largo", "Algún dato supera el largo permitido.");
        }

        if (string.IsNullOrWhiteSpace(datos.EstadoFisico) || !EstadosFisicos.Catalogo.ContainsKey(datos.EstadoFisico))
        {
            return Invalido("estado_fisico_invalido", "Elegí el estado físico del equipo.");
        }

        if (datos.SaludBateria is < CelularEnVenta.SaludBateriaMinima or > CelularEnVenta.SaludBateriaMaxima)
        {
            return Invalido("salud_bateria_invalida", "La salud de la batería va de 0 a 100 %.");
        }

        if ((datos.Accesorios ?? []).Any(a => a is null || !AccesoriosDeCelular.Catalogo.ContainsKey(a)))
        {
            return Invalido("accesorio_invalido", "Hay un accesorio que no existe.");
        }

        if (datos.PrecioVenta is { } precio && !CelularEnVenta.PrecioEsValido(precio))
        {
            return Invalido(
                "precio_invalido",
                "El precio de venta tiene que ser mayor a cero, admite hasta 2 decimales y no puede superar 99.999.999,99.");
        }

        if (validarImei)
        {
            var normalizado = Dispositivo.NormalizarImei(imei);
            if (normalizado is null)
            {
                return Invalido("imei_obligatorio", "El IMEI es obligatorio.");
            }

            if (!Dispositivo.ImeiEsValido(normalizado))
            {
                return Invalido(
                    "imei_invalido",
                    $"El IMEI debe tener 15 dígitos válidos, o el número de serie entre {Dispositivo.MinimoCaracteresImei} y {Dispositivo.MaximoCaracteresImei} letras o números.");
            }
        }

        return null;
    }

    public static Error Inexistente() => new(TipoError.NoEncontrado, "celular_inexistente", "El celular no existe.");

    /// <summary>El IMEI ya está en otro celular en stock (ni archivado ni vendido): no se permite (indica cuál es).</summary>
    public static Error ImeiDuplicado(CelularEnVenta otro) =>
        new(
            TipoError.Conflicto,
            "imei_duplicado",
            "Ese IMEI ya está cargado en otro celular en venta.",
            new Dictionary<string, object?> { ["celular"] = CelularDuplicadoDto.Desde(otro) });

    /// <summary>Vendido, reservado o archivado: los datos y las fotos ya no se tocan.</summary>
    public static Error NoEditable(string estado) =>
        new(
            TipoError.Conflicto,
            "celular_no_editable",
            $"Un celular en estado \"{NombreDeEstado(estado)}\" no se puede editar.");

    public static Error FaltanFotos() =>
        new(TipoError.Conflicto, "faltan_fotos", "Cargá al menos una foto antes de publicarlo.");

    /// <summary>Publicar exige el precio de venta (además de una foto).</summary>
    public static Error SinPrecio() =>
        new(TipoError.Conflicto, "celular_sin_precio", "Cargá el precio de venta antes de publicarlo.");

    /// <summary>Publicado o reservado: el precio de venta no se puede borrar.</summary>
    public static Error PrecioObligatorio(string estado) =>
        new(
            TipoError.Conflicto,
            "precio_obligatorio",
            $"Un celular en estado \"{NombreDeEstado(estado)}\" tiene que tener precio de venta: no se puede borrar.");

    /// <summary>Archivado, o vendido con costo en su venta: el costo de compra y los gastos ya no se tocan.</summary>
    public static Error CostosNoEditables(string estado) =>
        new(
            TipoError.Conflicto,
            "costos_no_editables",
            $"Un celular en estado \"{NombreDeEstado(estado)}\" no admite cambios de costo ni de gastos.");

    public static Error CostoInvalido() =>
        Invalido(
            "costo_invalido",
            "El costo de compra no puede ser negativo, admite hasta 2 decimales y no puede superar 99.999.999,99.");

    /// <summary>Valida el gasto pedido (concepto y monto) con las mismas reglas que el dominio.</summary>
    public static Error? ValidarGasto(string? concepto, decimal? monto)
    {
        var limpio = concepto?.Trim() ?? string.Empty;
        if (limpio.Length == 0)
        {
            return Invalido("concepto_obligatorio", "Escribí el concepto del gasto.");
        }

        if (limpio.Length > GastoReacondicionamiento.LargoMaximoConcepto)
        {
            return Invalido(
                "concepto_demasiado_largo",
                $"El concepto admite hasta {GastoReacondicionamiento.LargoMaximoConcepto} caracteres.");
        }

        if (monto is not { } valor || !GastoReacondicionamiento.MontoEsValido(valor))
        {
            return Invalido(
                "monto_invalido",
                "El monto del gasto tiene que ser mayor a cero, admite hasta 2 decimales y no puede superar 99.999.999,99.");
        }

        return null;
    }

    public static Error GastoInexistente() => new(TipoError.NoEncontrado, "gasto_inexistente", "El gasto no existe.");

    public static string NombreDeEstado(string estado) => EstadosDeCelular.Catalogo.GetValueOrDefault(estado, estado);

    private static Error Invalido(string codigo, string mensaje) => new(TipoError.Validacion, codigo, mensaje);
}
