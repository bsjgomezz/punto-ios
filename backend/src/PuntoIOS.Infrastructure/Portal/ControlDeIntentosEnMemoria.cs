using System.Collections.Concurrent;
using PuntoIOS.Application.Features.Portal;
using PuntoIOS.Application.Features.Portal.Puertos;

namespace PuntoIOS.Infrastructure.Portal;

/// <summary>
/// Control de intentos del portal público, en memoria. Se registra como singleton: el estado vive mientras viva el proceso.
/// <para>
/// Es POR INSTANCIA: si algún día la API corre en varias instancias (o se reinicia seguido), cada una lleva su propia
/// cuenta y los límites se multiplican. En ese caso hace falta un almacén compartido (por ejemplo Redis o una tabla).
/// </para>
/// <para>
/// Cupos: ventana fija de 60 segundos que arranca con la primera consulta (más simple y barata que una ventana
/// deslizante; en el peor caso permite el doble del cupo en el borde entre dos ventanas, lo que con cupos de 5 por IP
/// sigue siendo muy estricto). Bloqueo: progresivo según la cantidad de códigos inválidos de la IP (1, 5, 15 y 60
/// minutos); el contador se olvida si pasan 24 horas sin fallas, y un acierto no lo reinicia.
/// </para>
/// <para>
/// Concurrencia: <see cref="ConcurrentDictionary{TKey,TValue}"/> más un lock por entrada. Para que la memoria no crezca
/// sin límite, cada tanto se barren las entradas vencidas (sin cupo en curso, sin bloqueo vigente y sin fallas de las
/// últimas 24 horas). Una entrada barrida se marca como descartada dentro de su lock, y quien la tenía en la mano vuelve
/// a buscarla: así ninguna actualización se pierde.
/// </para>
/// Usa <see cref="TimeProvider"/> (nunca la hora del sistema directo) para poder probarlo con un reloj controlado.
/// </summary>
public sealed class ControlDeIntentosEnMemoria : IControlDeIntentosDelPortal
{
    public static readonly TimeSpan DuracionDeVentana = TimeSpan.FromMinutes(1);

    /// <summary>Tiempo sin fallas después del cual se olvidan los códigos inválidos de una IP.</summary>
    public static readonly TimeSpan OlvidoDeFallas = TimeSpan.FromHours(24);

    /// <summary>Bloqueo al llegar al umbral, al siguiente, al otro y desde ahí en adelante.</summary>
    private static readonly TimeSpan[] Bloqueos =
    [
        TimeSpan.FromMinutes(1),
        TimeSpan.FromMinutes(5),
        TimeSpan.FromMinutes(15),
        TimeSpan.FromMinutes(60),
    ];

    /// <summary>Cada cuántas llamadas se barren las entradas vencidas en uso normal.</summary>
    private const int LlamadasEntreBarridos = 1_000;

    /// <summary>Con muchas entradas en memoria se barre más seguido.</summary>
    private const int EntradasParaBarrerSeguido = 10_000;

    private const int LlamadasEntreBarridosConMuchasEntradas = 100;

    private readonly ConcurrentDictionary<string, EstadoDeIp> _ips = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, EstadoDeCodigo> _codigos = new(StringComparer.Ordinal);
    private readonly int _cupoPorIp;
    private readonly int _cupoPorCodigo;
    private readonly int _invalidosParaBloquear;
    private readonly TimeProvider _reloj;
    private long _llamadas;
    private int _barriendo;

    public ControlDeIntentosEnMemoria(PortalOptions opciones, TimeProvider reloj)
    {
        _cupoPorIp = Math.Max(1, opciones.ConsultasPorMinutoPorIp);
        _cupoPorCodigo = Math.Max(1, opciones.ConsultasPorMinutoPorCodigo);
        _invalidosParaBloquear = Math.Max(1, opciones.IntentosInvalidosParaBloquear);
        _reloj = reloj;
    }

    /// <summary>Entradas guardadas (IPs más códigos). Sirve para controlar que el barrido libera memoria.</summary>
    public int EntradasEnMemoria => _ips.Count + _codigos.Count;

    public DecisionDelControl AdmitirConsulta(string ip)
    {
        var ahora = _reloj.GetUtcNow();
        return ConEntrada(_ips, ip, estado =>
            ahora < estado.BloqueadaHasta
                ? DecisionDelControl.Rechazar(MotivoDeRechazo.Bloqueado, estado.BloqueadaHasta - ahora)
                : estado.Cupo.Admitir(ahora, _cupoPorIp));
    }

    public DecisionDelControl AdmitirConsultaDeCodigo(string huella)
    {
        var ahora = _reloj.GetUtcNow();
        return ConEntrada(_codigos, huella, estado => estado.Cupo.Admitir(ahora, _cupoPorCodigo));
    }

    public void RegistrarCodigoInvalido(string ip)
    {
        var ahora = _reloj.GetUtcNow();
        _ = ConEntrada(_ips, ip, estado =>
        {
            if (ahora < estado.BloqueadaHasta)
            {
                return false; // ya está bloqueada: no se suman fallas
            }

            if (estado.Fallas > 0 && ahora - estado.UltimaFalla >= OlvidoDeFallas)
            {
                estado.Fallas = 0;
            }

            estado.Fallas++;
            estado.UltimaFalla = ahora;
            if (estado.Fallas >= _invalidosParaBloquear)
            {
                var excedente = estado.Fallas - _invalidosParaBloquear;
                estado.BloqueadaHasta = ahora + Bloqueos[Math.Min(excedente, Bloqueos.Length - 1)];
            }

            return true;
        });
    }

    /// <summary>Quita las entradas vencidas. Se llama solo cada tanto; es público para poder probarlo.</summary>
    public void BarrerVencidas()
    {
        if (Interlocked.CompareExchange(ref _barriendo, 1, 0) != 0)
        {
            return; // ya hay otro barrido en curso
        }

        try
        {
            var ahora = _reloj.GetUtcNow();
            Barrer(_ips, ahora);
            Barrer(_codigos, ahora);
        }
        finally
        {
            Volatile.Write(ref _barriendo, 0);
        }
    }

    private static void Barrer<TEntrada>(ConcurrentDictionary<string, TEntrada> mapa, DateTimeOffset ahora)
        where TEntrada : Entrada
    {
        foreach (var par in mapa)
        {
            lock (par.Value)
            {
                if (!par.Value.Descartada && par.Value.Vencida(ahora))
                {
                    par.Value.Descartada = true;
                    mapa.TryRemove(par);
                }
            }
        }
    }

    /// <summary>Busca (o crea) la entrada de la clave y ejecuta la acción con su lock tomado.</summary>
    private T ConEntrada<TEntrada, T>(ConcurrentDictionary<string, TEntrada> mapa, string clave, Func<TEntrada, T> accion)
        where TEntrada : Entrada, new()
    {
        BarrerSiCorresponde();
        while (true)
        {
            var entrada = mapa.GetOrAdd(clave, _ => new TEntrada());
            lock (entrada)
            {
                if (!entrada.Descartada)
                {
                    return accion(entrada);
                }
            }

            // La barrió otro hilo justo antes de tomar el lock: se vuelve a buscar (se crea una nueva).
        }
    }

    private void BarrerSiCorresponde()
    {
        var llamadas = Interlocked.Increment(ref _llamadas);
        var cada = EntradasEnMemoria >= EntradasParaBarrerSeguido ? LlamadasEntreBarridosConMuchasEntradas : LlamadasEntreBarridos;
        if (llamadas % cada == 0)
        {
            BarrerVencidas();
        }
    }

    private abstract class Entrada
    {
        /// <summary>La quitó el barrido: quien la tenga en la mano debe volver a buscarla.</summary>
        public bool Descartada { get; set; }

        public abstract bool Vencida(DateTimeOffset ahora);
    }

    private sealed class EstadoDeIp : Entrada
    {
        public VentanaFija Cupo { get; } = new();

        public int Fallas { get; set; }

        public DateTimeOffset UltimaFalla { get; set; }

        public DateTimeOffset BloqueadaHasta { get; set; } = DateTimeOffset.MinValue;

        public override bool Vencida(DateTimeOffset ahora) =>
            Cupo.Vencida(ahora)
            && ahora >= BloqueadaHasta
            && (Fallas == 0 || ahora - UltimaFalla >= OlvidoDeFallas);
    }

    private sealed class EstadoDeCodigo : Entrada
    {
        public VentanaFija Cupo { get; } = new();

        public override bool Vencida(DateTimeOffset ahora) => Cupo.Vencida(ahora);
    }

    /// <summary>Cupo en una ventana fija de <see cref="DuracionDeVentana"/> que arranca con la primera consulta.</summary>
    private sealed class VentanaFija
    {
        private DateTimeOffset _inicio = DateTimeOffset.MinValue;
        private int _consultas;

        public DecisionDelControl Admitir(DateTimeOffset ahora, int cupo)
        {
            if (Vencida(ahora))
            {
                _inicio = ahora;
                _consultas = 0;
            }

            if (_consultas >= cupo)
            {
                return DecisionDelControl.Rechazar(MotivoDeRechazo.Cupo, _inicio + DuracionDeVentana - ahora);
            }

            _consultas++;
            return DecisionDelControl.Permitir;
        }

        public bool Vencida(DateTimeOffset ahora) => ahora >= _inicio + DuracionDeVentana;
    }
}
