using System.Globalization;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Mostrador;
using PuntoIOS.Application.Features.Notificaciones;
using PuntoIOS.Application.Features.Notificaciones.Puertos;
using PuntoIOS.Domain.Notificaciones;

namespace PuntoIOS.Application.Features.Entregas;

/// <summary>Pedido de deshacer una entrega o una venta ya cobrada (solo entregas.anular).</summary>
/// <param name="Id">La reparación, el pedido o el celular.</param>
/// <param name="Visto">
/// Cuándo se entregó (o vendió) según la pantalla: si mientras tanto se deshizo y se entregó de nuevo, no se toca la nueva.
/// </param>
/// <param name="OperacionId">Id del envío que puso la pantalla (opcional): repetirlo devuelve cómo quedó, sin deshacer nada más.</param>
public sealed record DeshacerCommand(Guid Id, string? Motivo, DateTimeOffset? Visto = null, Guid? OperacionId = null);

/// <summary>Reglas y errores comunes de deshacer una entrega cobrada.</summary>
internal static class ReglasParaDeshacer
{
    public const int LargoMinimoMotivo = 5;
    public const int LargoMaximoMotivo = 300;

    /// <summary>La base guarda microsegundos y el navegador puede llegar a los milisegundos.</summary>
    private static readonly TimeSpan Tolerancia = TimeSpan.FromMilliseconds(1);

    public static Error? ValidarMotivo(string? motivo)
    {
        if (string.IsNullOrWhiteSpace(motivo))
        {
            return new(TipoError.Validacion, "motivo_requerido", "Escribí por qué lo deshacés.");
        }

        return motivo.Trim().Length is >= LargoMinimoMotivo and <= LargoMaximoMotivo
            ? null
            : new(
                TipoError.Validacion,
                "motivo_invalido",
                $"El motivo tiene que tener entre {LargoMinimoMotivo} y {LargoMaximoMotivo} caracteres.");
    }

    public static bool EsLaVista(DateTimeOffset? visto, DateTimeOffset? actual) =>
        visto is not { } v || (actual is { } a && (v - a).Duration() < Tolerancia);

    public static Error NoEstaEntregado() =>
        new(TipoError.Conflicto, "no_esta_entregado", "Ya no figura entregado: puede que otra persona ya lo haya deshecho. Actualizá la página.");

    public static Error Cambio() =>
        new(TipoError.Conflicto, "entrega_cambio", "Cambió mientras tenías la página abierta. Actualizala y fijate cómo quedó.");

    public static Error Recomprado(IReadOnlyList<CelularConProblemaDto> celulares) =>
        new(
            TipoError.Conflicto,
            "celular_recomprado",
            "No se puede deshacer: después de esta venta el equipo volvió al local y tiene otra ficha con el mismo IMEI: "
            + $"{Nombres(celulares)}. Si esa ficha se cargó por error, archivala y probá de nuevo.",
            new Dictionary<string, object?> { ["celulares"] = celulares });

    public static Error NoVendido(IReadOnlyList<CelularConProblemaDto> celulares) =>
        new(
            TipoError.Conflicto,
            "celular_no_vendido",
            $"No se puede deshacer: ya no figura vendido por este pedido: {Nombres(celulares)}.",
            new Dictionary<string, object?> { ["celulares"] = celulares });

    public static Error StockMaximo(Guid varianteId, string nombre) =>
        new(
            TipoError.Conflicto,
            "stock_maximo",
            $"No se puede devolver el stock de {nombre}.",
            new Dictionary<string, object?> { ["varianteId"] = varianteId });

    private static string Nombres(IReadOnlyList<CelularConProblemaDto> celulares) => string.Join(", ", celulares.Select(c => c.Nombre));

    public static string? Monto(decimal? monto) => monto?.ToString("0.00", CultureInfo.InvariantCulture);
}

/// <summary>
/// Aviso <c>entrega_deshecha</c> a los otros Administradores activos cuando uno deshace una entrega o una venta cobrada. NO guarda:
/// se confirma en la misma transacción.
/// </summary>
public sealed class NotificadorDeEntregasDeshechas(
    INotificacionRepositorio notificaciones, IDestinatariosDeNotificaciones destinatarios, ICurrentUserAccessor usuarioActual)
{
    /// <param name="que">"la entrega de la reparación 25", "la venta del iPhone 13 128 GB".</param>
    /// <param name="devuelto">La plata que volvió a salir; null o cero, no se había cobrado.</param>
    public async Task AvisarAsync(
        Guid localId, string que, decimal? devuelto, string motivo, string enlace, Guid entidadId, DateTimeOffset ahora, CancellationToken ct)
    {
        var quien = usuarioActual.GetCurrentUser();
        var plata = devuelto is > 0 ? $" ({NotificadorDeReparaciones.Pesos(devuelto.Value)})" : string.Empty;
        foreach (var id in (await destinatarios.AdministradoresAsync(ct)).Where(id => id != quien?.UsuarioId).Distinct())
        {
            notificaciones.Agregar(Notificacion.Crear(
                localId,
                id,
                TiposDeNotificacion.EntregaDeshecha,
                $"Se deshizo {que}",
                $"{quien?.NombreUsuario ?? "Un Administrador"} deshizo {que}{plata}. Motivo: {motivo}",
                enlace,
                entidadId,
                ahora));
        }
    }
}
