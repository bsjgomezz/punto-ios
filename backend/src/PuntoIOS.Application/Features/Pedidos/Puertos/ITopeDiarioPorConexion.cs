namespace PuntoIOS.Application.Features.Pedidos.Puertos;

/// <summary>Cuántos pedidos con celulares se hicieron desde una misma conexión en las últimas 24 horas.</summary>
public interface ITopeDiarioPorConexion
{
    /// <summary>
    /// Toma un lugar para esa conexión. Null si había lugar; si ya llegó a <paramref name="maximo"/>, cuánto falta para que se
    /// libere uno (y no toma ninguno).
    /// </summary>
    TimeSpan? Tomar(string ip, int maximo);
}
