using PuntoIOS.Application.Common.Results;
using PuntoIOS.Domain.Accesorios;

namespace PuntoIOS.Application.Features.Accesorios;

/// <summary>Datos del producto tal como llegan del pedido (sin validar).</summary>
public sealed record DatosProductoPedido(
    string? Tipo,
    string? Nombre,
    string? Marca,
    string? Descripcion,
    IReadOnlyList<string>? ModelosCompatibles)
{
    /// <summary>Datos para el dominio. Llamar solo después de <see cref="AccesorioValidacion.ValidarProducto"/>.</summary>
    public DatosDeProducto ADominio() => new(Tipo!, Nombre!, Marca, Descripcion, ModelosCompatibles ?? []);
}

/// <summary>Reglas de validación de productos, variantes y movimientos, y los errores del módulo.</summary>
internal static class AccesorioValidacion
{
    public static Error? ValidarProducto(DatosProductoPedido datos)
    {
        if (string.IsNullOrWhiteSpace(datos.Tipo) || !TiposDeAccesorio.Catalogo.ContainsKey(datos.Tipo))
        {
            return Invalido("tipo_invalido", "Elegí el tipo de accesorio.");
        }

        var nombre = Producto.Limpiar(datos.Nombre);
        if (nombre.Length is < Producto.LargoMinimoNombre or > Producto.LargoMaximoNombre)
        {
            return Invalido(
                "nombre_invalido",
                $"El nombre tiene que tener entre {Producto.LargoMinimoNombre} y {Producto.LargoMaximoNombre} caracteres.");
        }

        if ((datos.Marca?.Trim().Length ?? 0) > Producto.LargoMaximoMarca)
        {
            return Invalido("marca_invalida", $"La marca admite hasta {Producto.LargoMaximoMarca} caracteres.");
        }

        if ((datos.Descripcion?.Trim().Length ?? 0) > Producto.LargoMaximoDescripcion)
        {
            return Invalido(
                "descripcion_invalida", $"La descripción admite hasta {Producto.LargoMaximoDescripcion} caracteres.");
        }

        try
        {
            Producto.NormalizarModelos(datos.ModelosCompatibles);
        }
        catch (ArgumentException)
        {
            return Invalido(
                "modelos_invalidos",
                $"Se admiten hasta {Producto.MaximoModelos} modelos compatibles, de {Producto.LargoMinimoModelo} a {Producto.LargoMaximoModelo} caracteres cada uno.");
        }

        return null;
    }

    /// <summary>
    /// Valida los datos de una variante. <paramref name="sku"/> null o vacío es válido (al crear se genera; al editar se
    /// conserva). El costo solo se valida si viene.
    /// </summary>
    /// <param name="exigirPrecio">Falso: null vale (la edición deja el que está).</param>
    public static Error? ValidarVariante(
        string? nombre, string? sku, decimal? precio, decimal? costo, int? stockMinimo, bool exigirPrecio = true)
    {
        if (VarianteDeProducto.NormalizarNombre(nombre) is null)
        {
            return Invalido(
                "nombre_invalido",
                $"El nombre de la variante tiene que tener entre 1 y {VarianteDeProducto.LargoMaximoNombre} caracteres.");
        }

        if (!string.IsNullOrWhiteSpace(sku) && VarianteDeProducto.NormalizarSku(sku) is null)
        {
            return Invalido(
                "sku_invalido",
                $"El SKU admite de 1 a {VarianteDeProducto.LargoMaximoSku} letras (sin ñ ni tildes), números, guiones o puntos.");
        }

        if (precio is { } valor ? !VarianteDeProducto.PrecioEsValido(valor) : exigirPrecio)
        {
            return Invalido(
                "precio_invalido",
                "El precio tiene que ser mayor a cero, admite hasta 2 decimales y no puede superar 99.999.999,99.");
        }

        if (costo is { } c && !VarianteDeProducto.CostoEsValido(c))
        {
            return Invalido(
                "costo_invalido",
                "El costo no puede ser negativo, admite hasta 2 decimales y no puede superar 99.999.999,99.");
        }

        if (stockMinimo is { } minimo && !VarianteDeProducto.StockMinimoEsValido(minimo))
        {
            return Invalido(
                "stock_minimo_invalido", $"El stock mínimo va de 0 a {VarianteDeProducto.StockMinimoMaximo}.");
        }

        return null;
    }

    public static Error ProductoInexistente() =>
        new(TipoError.NoEncontrado, "producto_inexistente", "El accesorio no existe.");

    public static Error VarianteInexistente() =>
        new(TipoError.NoEncontrado, "variante_inexistente", "La variante no existe.");

    /// <summary>Archivado: los datos, las variantes y las fotos ya no se tocan.</summary>
    public static Error NoEditable(string estado) =>
        new(
            TipoError.Conflicto,
            "producto_no_editable",
            $"Un accesorio en estado \"{EstadosDeProducto.Nombre(estado)}\" no se puede editar.");

    public static Error FaltanFotos() =>
        new(TipoError.Conflicto, "faltan_fotos", "Cargá al menos una foto antes de publicarlo.");

    public static Error FaltanVariantes() =>
        new(TipoError.Conflicto, "faltan_variantes", "Cargá al menos una variante activa (con su precio) antes de publicarlo.");

    /// <summary>Un producto publicado no puede quedarse sin variantes activas.</summary>
    public static Error UltimaVarianteActiva() =>
        new(
            TipoError.Conflicto,
            "faltan_variantes",
            "Un accesorio publicado necesita al menos una variante activa: activá otra antes, o pasalo a oculto.");

    public static Error SkuDuplicado() =>
        new(TipoError.Conflicto, "sku_duplicado", "Ese SKU ya está en otra variante.");

    public static Error VarianteDuplicada() =>
        new(TipoError.Conflicto, "variante_duplicada", "Ya hay una variante con ese nombre en este accesorio.");

    public static Error MaximoVariantes() =>
        new(TipoError.Conflicto, "maximo_variantes", $"Cada accesorio admite hasta {Producto.MaximoVariantes} variantes.");

    /// <summary>Cargar un costo exige accesorios.ver_costos (repuestos.ver_costos en un repuesto).</summary>
    public static Error SinPermisoStockMinimo() =>
        new(TipoError.Prohibido, "sin_permiso_stock_minimo", "No tenés permiso para cambiar el stock mínimo.");

    public static Error SinPermisoCostos(string tipo) =>
        new(
            TipoError.Prohibido,
            "sin_permiso_costos",
            AccesoPorTipo.EsRepuesto(tipo)
                ? "No tenés permiso para cargar costos de repuestos."
                : "No tenés permiso para cargar costos de accesorios.");

    public static Error StockInsuficiente(int stockActual) =>
        new(
            TipoError.Conflicto,
            "stock_insuficiente",
            $"No hay stock suficiente: quedan {stockActual}.",
            new Dictionary<string, object?> { ["stockActual"] = stockActual });

    /// <summary>Un movimiento que resta dejaría el stock por debajo de lo reservado en pedidos de la tienda (S23.10).</summary>
    public static Error StockReservado(int stockReservado) =>
        new(
            TipoError.Conflicto,
            "stock_reservado",
            $"Hay {stockReservado} unidades reservadas en pedidos.",
            new Dictionary<string, object?> { ["stockReservado"] = stockReservado });

    public static Error Invalido(string codigo, string mensaje) => new(TipoError.Validacion, codigo, mensaje);
}
