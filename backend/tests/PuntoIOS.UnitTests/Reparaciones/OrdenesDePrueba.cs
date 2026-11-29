using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.UnitTests.Reparaciones;

/// <summary>Ayudas para dejar una orden en un estado dado en las pruebas (directo en el dominio, sin auditoría).</summary>
internal static class OrdenesDePrueba
{
    /// <summary>
    /// Lleva la orden hasta <paramref name="estado"/> por el camino normal del flujo (SDD §6). Una orden "a la espera de
    /// recibir" primero se marca recibida. Devuelve la misma orden.
    /// </summary>
    public static OrdenReparacion En(OrdenReparacion orden, string estado, DateTimeOffset ahora)
    {
        if (orden.Estado == estado)
        {
            return orden;
        }

        if (orden.Estado == EstadosDeReparacion.EsperandoRecepcion)
        {
            orden.Ejecutar(AccionDeEstado.Recibir, ahora);
        }

        foreach (var accion in Camino(estado).SkipWhile(a => !MaquinaDeEstados.PuedeEjecutar(a, orden.Estado)))
        {
            orden.Ejecutar(accion, ahora);
        }

        Assert.Equal(estado, orden.Estado);
        return orden;
    }

    /// <summary>Acciones desde "recibido" hasta <paramref name="estado"/>.</summary>
    public static AccionDeEstado[] Camino(string estado) => estado switch
    {
        EstadosDeReparacion.Recibido => [],
        EstadosDeReparacion.Diagnosticando => [AccionDeEstado.EmpezarDiagnostico],
        EstadosDeReparacion.EsperandoAprobacion => [AccionDeEstado.EmpezarDiagnostico, AccionDeEstado.EnviarPresupuesto],
        EstadosDeReparacion.Aprobado =>
            [AccionDeEstado.EmpezarDiagnostico, AccionDeEstado.EnviarPresupuesto, AccionDeEstado.AprobarPresupuesto],
        EstadosDeReparacion.ListoParaRetirar =>
        [
            AccionDeEstado.EmpezarDiagnostico, AccionDeEstado.EnviarPresupuesto, AccionDeEstado.AprobarPresupuesto,
            AccionDeEstado.Terminar,
        ],
        EstadosDeReparacion.DevolucionSinReparar =>
            [AccionDeEstado.EmpezarDiagnostico, AccionDeEstado.EnviarPresupuesto, AccionDeEstado.RechazarPresupuesto],
        EstadosDeReparacion.Entregado =>
        [
            AccionDeEstado.EmpezarDiagnostico, AccionDeEstado.EnviarPresupuesto, AccionDeEstado.AprobarPresupuesto,
            AccionDeEstado.Terminar, AccionDeEstado.Entregar,
        ],
        EstadosDeReparacion.Cancelado => [AccionDeEstado.Cancelar],
        _ => throw new ArgumentException($"No hay camino de prueba hasta \"{estado}\".", nameof(estado)),
    };
}
