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
