namespace PuntoIOS.Application.Features.Identidad.ObtenerSesion;

/// <summary>
/// El insert de una cuenta chocó con el índice único de <c>firebase_uid</c> (otra solicitud creó la misma cuenta).
/// Infrastructure traduce la violación de unicidad de PostgreSQL a esta excepción, sin filtrar el driver de datos.
/// </summary>
public sealed class ConflictoDeCuentaException : Exception;
