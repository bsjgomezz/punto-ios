namespace PuntoIOS.Domain.Reparaciones;

/// <summary>Tipos de ítem de un presupuesto: mano de obra o repuesto.</summary>
public static class TiposDeItemPresupuesto
{
    public const string ManoDeObra = "mano_obra";
    public const string Repuesto = "repuesto";

    public static readonly IReadOnlyDictionary<string, string> Catalogo = new Dictionary<string, string>
    {
        [ManoDeObra] = "Mano de obra",
        [Repuesto] = "Repuesto",
    };
}

/// <summary>
/// Un ítem de una versión de presupuesto: mano de obra o repuesto, con su monto. Un repuesto lleva además la marca, la
/// calidad (opcional) y el proveedor; <c>ProveedorNombre</c> es una copia del nombre del proveedor al crear la versión
/// (como el resto de la versión, no cambia después). Una mano de obra no lleva ninguno de esos datos. Las versiones
/// creadas antes de que existieran esos datos no los tienen (quedan en null).
/// <para>
/// S30a: un repuesto puede venir del stock (<c>VarianteId</c> + <c>Cantidad</c>, con la descripción y el costo del
/// servidor) o ser "a comprar" (sin variante). <c>CostoUnitario</c> es lo que le cuesta al local: nunca se expone en
/// el portal ni en DTOs públicos.
/// </para>
/// </summary>
public sealed record ItemDePresupuesto(
    string Descripcion,
    string Tipo,
    decimal Monto,
    string? Marca = null,
    string? Calidad = null,
    Guid? ProveedorId = null,
    string? ProveedorNombre = null,
    Guid? VarianteId = null,
    int Cantidad = 1,
    decimal? CostoUnitario = null)
{
    public const int LargoMaximoDescripcion = 200;
    public const int LargoMaximoMarca = 100;
    public const int LargoMaximoCalidad = 50;

    /// <summary>Unidades de un repuesto del stock en un mismo ítem.</summary>
    public const int CantidadMaxima = 20;

    /// <summary>Tope por ítem: con <see cref="VersionDePresupuesto.MaximoItems"/> ítems el total entra en numeric(12,2).</summary>
    public const decimal MontoMaximo = 99_999_999.99m;
}
