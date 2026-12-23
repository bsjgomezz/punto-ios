namespace PuntoIOS.Application.Common.Exceptions;

/// <summary>La fila cambió en la base después de leerla (otra persona guardó primero).</summary>
public sealed class ConflictoDeConcurrenciaException : Exception
{
    public ConflictoDeConcurrenciaException()
        : base("La entidad fue modificada por otra persona.")
    {
    }
}

/// <summary>Violación del índice único del nombre normalizado de un rol.</summary>
public sealed class ConflictoDeNombreDeRolException : Exception
{
    public ConflictoDeNombreDeRolException()
        : base("Ya existe un rol con ese nombre.")
    {
    }
}

/// <summary>
/// Violación del índice único de <c>cuentas_cliente.cliente_id</c>: otra cuenta vinculó la misma ficha de cliente al mismo
/// tiempo (S23.8). Infrastructure traduce la violación de PostgreSQL a esta excepción.
/// </summary>
public sealed class ConflictoDeClienteVinculadoException : Exception
{
    public ConflictoDeClienteVinculadoException()
        : base("Esa ficha de cliente ya está vinculada a otra cuenta.")
    {
    }
}

/// <summary>
/// Violación del índice único del SKU de las variantes de accesorios (S23.9): otra variante del local tomó el mismo SKU
/// al mismo tiempo. Infrastructure traduce la violación de PostgreSQL a esta excepción.
/// </summary>
public sealed class ConflictoDeSkuException : Exception
{
    public ConflictoDeSkuException()
        : base("Ese SKU ya está en otra variante.")
    {
    }
}

/// <summary>
/// Violación del índice único del IMEI de los celulares en stock: otra persona lo cargó al mismo tiempo. Infrastructure
/// traduce la violación de PostgreSQL a esta excepción.
/// </summary>
public sealed class ConflictoDeImeiException : Exception
{
    public ConflictoDeImeiException()
        : base("Ese IMEI ya está en otro celular en stock.")
    {
    }
}

/// <summary>
/// Violación del índice único de los comentarios de clientes: la compra ya tenía uno, o llegaron dos al mismo tiempo.
/// Infrastructure traduce la violación de PostgreSQL a esta excepción.
/// </summary>
public sealed class ConflictoDeComentarioException : Exception
{
    public ConflictoDeComentarioException()
        : base("Esa compra ya tiene un comentario.")
    {
    }
}
