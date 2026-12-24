using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Application.Features.Reparaciones.CrearVersionPresupuesto;

/// <summary>
/// La mano de obra de un presupuesto cuando la arma alguien sin <c>presupuestos.mano_de_obra</c>: la base del local, o un monto que ya
/// estaba en la versión vigente (lo puso alguien que podía), cada uno una vez. Va una sola, o tantas como tenía la vigente: si no,
/// agregando la base dos veces se cobraría otro monto.
/// </summary>
internal sealed class ManoDeObraSinPermiso(VersionDePresupuesto? vigente, decimal manoDeObraBase)
{
    private readonly List<decimal> _deLaVigente =
        vigente?.Items.Where(i => i.Tipo == TiposDeItemPresupuesto.ManoDeObra).Select(i => i.Monto).ToList() ?? [];

    private int _lugares = Math.Max(1, vigente?.Items.Count(i => i.Tipo == TiposDeItemPresupuesto.ManoDeObra) ?? 0);

    /// <summary>El monto que vale (sin monto, la base) o null si ese no se puede.</summary>
    public decimal? Resolver(decimal monto)
    {
        if (_lugares-- <= 0)
        {
            return null;
        }

        return _deLaVigente.Remove(monto) ? monto
            : monto == 0 || monto == manoDeObraBase ? manoDeObraBase
            : null;
    }
}
