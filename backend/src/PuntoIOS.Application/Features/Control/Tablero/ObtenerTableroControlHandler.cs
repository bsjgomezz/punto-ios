using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Control;
using PuntoIOS.Application.Features.Control.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Application.Features.Control.Tablero;

/// <summary>
/// Tablero de trabajo del taller (S30c): por técnico, órdenes activas por estado, atrasadas y tiempo promedio de
/// reparación (recibido → listo_para_retirar) en los últimos 30 y 90 días, calculado a partir del historial de estados.
/// </summary>
public sealed class ObtenerTableroControlHandler(
    IControlRepositorio control,
    IDirectorioDeUsuarios directorio,
    TimeProvider reloj)
{
    private static readonly TimeSpan HusoHorario = TimeSpan.FromHours(-3);

    private static readonly string[] EstadosActivos =
    [
        EstadosDeReparacion.EsperandoRecepcion,
        EstadosDeReparacion.Recibido,
        EstadosDeReparacion.Diagnosticando,
        EstadosDeReparacion.EsperandoAprobacion,
        EstadosDeReparacion.Aprobado,
        EstadosDeReparacion.ListoParaRetirar,
        EstadosDeReparacion.DevolucionSinReparar,
    ];

    public async Task<Resultado<TableroControlDto>> HandleAsync(CancellationToken ct)
    {
        var ahora = reloj.GetUtcNow();
        var hoy = DateOnly.FromDateTime(ahora.ToOffset(HusoHorario).DateTime);
        var corte90 = ahora.AddDays(-90);
        var corte30 = ahora.AddDays(-30);

        var activas = await control.ListarOrdenesActivasAsync(ct);
        var completadas = await control.ListarReparacionesCompletadasAsync(corte90, ct);

        var idsTecnicos = activas.Select(o => o.TecnicoUsuarioId)
            .Concat(completadas.Select(c => c.TecnicoUsuarioId))
            .OfType<Guid>()
            .Distinct()
            .ToList();
        var nombres = idsTecnicos.Count == 0
            ? new Dictionary<Guid, string>()
            : await directorio.ObtenerNombresAsync(idsTecnicos, ct);

        var porTecnico = new SortedDictionary<string, Acumulado>(StringComparer.Ordinal);

        void Asegurar(Guid? tecnicoId)
        {
            var clave = tecnicoId?.ToString() ?? string.Empty;
            if (porTecnico.ContainsKey(clave)) return;
            var nombre = tecnicoId is { } id ? nombres.GetValueOrDefault(id) ?? "Técnico" : "Sin técnico";
            porTecnico[clave] = new Acumulado(tecnicoId, nombre);
        }

        foreach (var orden in activas)
        {
            Asegurar(orden.TecnicoUsuarioId);
            var clave = orden.TecnicoUsuarioId?.ToString() ?? string.Empty;
            var acum = porTecnico[clave];
            acum.PorEstado.TryGetValue(orden.Estado, out var actual);
            acum.PorEstado[orden.Estado] = actual + 1;
            acum.TotalActivas++;
            if (EsAtrasada(orden, hoy))
            {
                acum.Atrasadas++;
            }
        }

        foreach (var reparacion in completadas)
        {
            Asegurar(reparacion.TecnicoUsuarioId);
            var clave = reparacion.TecnicoUsuarioId?.ToString() ?? string.Empty;
            var acum = porTecnico[clave];
            var dias = (decimal)(reparacion.ListoEn - reparacion.RecibidoEn).TotalDays;
            if (dias < 0) dias = 0;
            if (reparacion.ListoEn >= corte90)
            {
                acum.SumaDias90 += dias;
                acum.Muestras90++;
            }
            if (reparacion.ListoEn >= corte30)
            {
                acum.SumaDias30 += dias;
                acum.Muestras30++;
            }
        }

        var tecnicos = porTecnico.Values
            .OrderBy(t => t.TecnicoUsuarioId is null ? 1 : 0)
            .ThenBy(t => t.Nombre, StringComparer.OrdinalIgnoreCase)
            .Select(t => new TecnicoTableroDto(
                t.TecnicoUsuarioId,
                t.Nombre,
                EstadosActivos
                    .Where(e => t.PorEstado.ContainsKey(e))
                    .Select(e => new EstadoCantidadDto(e, t.PorEstado[e]))
                    .ToList(),
                t.TotalActivas,
                t.Atrasadas,
                new PromedioReparacionDto(
                    t.Muestras30 > 0 ? Math.Round(t.SumaDias30 / t.Muestras30, 2) : null,
                    t.Muestras30,
                    t.Muestras90 > 0 ? Math.Round(t.SumaDias90 / t.Muestras90, 2) : null,
                    t.Muestras90)))
            .ToList();

        return Resultado<TableroControlDto>.Ok(new TableroControlDto(
            tecnicos,
            tecnicos.Sum(t => t.TotalActivas),
            tecnicos.Sum(t => t.Atrasadas)));
    }

    private static bool EsAtrasada(OrdenActivaControl orden, DateOnly hoy) =>
        orden.FechaEstimadaEntrega is { } estimada
        && estimada < hoy
        && orden.Estado != EstadosDeReparacion.ListoParaRetirar
        && orden.Estado != EstadosDeReparacion.DevolucionSinReparar;

    private sealed class Acumulado(Guid? tecnicoUsuarioId, string nombre)
    {
        public Guid? TecnicoUsuarioId { get; } = tecnicoUsuarioId;
        public string Nombre { get; } = nombre;
        public Dictionary<string, int> PorEstado { get; } = new(StringComparer.Ordinal);
        public int TotalActivas { get; set; }
        public int Atrasadas { get; set; }
        public decimal SumaDias30 { get; set; }
        public int Muestras30 { get; set; }
        public decimal SumaDias90 { get; set; }
        public int Muestras90 { get; set; }
    }
}
