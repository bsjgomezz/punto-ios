using PuntoIOS.Application.Features.Pedidos.Puertos;

namespace PuntoIOS.Infrastructure.Pedidos;

/// <summary>
/// Cuenta en memoria, como los demás límites por IP: no se guarda en la base desde dónde pidió cada uno, y se olvida al
/// reiniciar. Es por instancia. El tope por teléfono sí sale de los pedidos guardados.
/// </summary>
public sealed class TopeDiarioPorConexionEnMemoria(TimeProvider reloj) : ITopeDiarioPorConexion
{
    private static readonly TimeSpan Dia = TimeSpan.FromDays(1);

    private readonly Dictionary<string, Queue<DateTimeOffset>> _pedidos = new(StringComparer.Ordinal);
    private readonly Lock _turno = new();

    public TimeSpan? Tomar(string ip, int maximo)
    {
        var ahora = reloj.GetUtcNow();
        lock (_turno)
        {
            // Son pocos (uno por pedido hecho): se limpian todos cada vez y la memoria nunca crece más que los de un día.
            foreach (var (conexion, fechas) in _pedidos)
            {
                while (fechas.Count > 0 && ahora - fechas.Peek() >= Dia)
                {
                    fechas.Dequeue();
                }

                if (fechas.Count == 0)
                {
                    _pedidos.Remove(conexion);
                }
            }

            if (!_pedidos.TryGetValue(ip, out var propios))
            {
                propios = _pedidos[ip] = new Queue<DateTimeOffset>();
            }

            if (propios.Count >= maximo)
            {
                return propios.Peek() + Dia - ahora;
            }

            propios.Enqueue(ahora);
            return null;
        }
    }
}
