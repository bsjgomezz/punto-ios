using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Application.Features.Reparaciones.CrearVersionPresupuesto;

/// <summary>
/// Los costos ya cargados en el presupuesto de una orden, para cuando lo edita alguien que no los ve: la pantalla no los puede
/// reenviar, así que el servidor los busca por el repuesto. Primero uno igual (descripción, marca, calidad y proveedor) en
/// cualquier versión, de la vigente a la más vieja; si se cambió algo, el de la vigente con la misma descripción, o con la
/// misma marca, proveedor y precio (se corrigió la descripción). Cada costo se usa una sola vez. Si no se reconoce, queda sin
/// costo: es mejor que ponerle el de otro repuesto.
/// </summary>
internal sealed class CostosGuardados
{
    private readonly List<ItemDePresupuesto> _vigente;
    private readonly List<ItemDePresupuesto> _anteriores;

    public CostosGuardados(IReadOnlyList<VersionDePresupuesto> versiones)
    {
        var vigente = VersionDePresupuesto.VigenteEntre(versiones);
        _vigente = ConCosto(vigente is null ? [] : [vigente]);
        _anteriores = ConCosto(versiones.Where(v => v != vigente).OrderByDescending(v => v.Numero));
    }

    /// <summary>El costo de cada repuesto a comprar que viene sin él, por su posición en el pedido.</summary>
    public IReadOnlyDictionary<int, decimal> Para(IReadOnlyList<ItemPresupuestoInput> entradas)
    {
        var faltan = Enumerable.Range(0, entradas.Count)
            .Where(i => entradas[i] is { Tipo: TiposDeItemPresupuesto.Repuesto, VarianteId: null, CostoUnitario: null })
            .ToList();
        var encontrados = new Dictionary<int, decimal>();

        // Regla por regla para todos, así un repuesto igual nunca pierde su costo a manos de uno parecido.
        Buscar(_vigente, Igual);
        Buscar(_anteriores, Igual);
        Buscar(_vigente, (e, i) => Mismo(e.Descripcion, i.Descripcion) && e.ProveedorId == i.ProveedorId);
        Buscar(_vigente, (e, i) => Mismo(e.Descripcion, i.Descripcion));
        Buscar(_vigente, (e, i) => Mismo(e.Marca, i.Marca) && e.ProveedorId == i.ProveedorId && e.Monto == i.Monto);
        return encontrados;

        void Buscar(List<ItemDePresupuesto> guardados, Func<ItemPresupuestoInput, ItemDePresupuesto, bool> esElMismo)
        {
            foreach (var posicion in faltan.Where(p => !encontrados.ContainsKey(p)))
            {
                var cual = guardados.FindIndex(i => esElMismo(entradas[posicion], i));
                if (cual >= 0)
                {
                    encontrados[posicion] = guardados[cual].CostoUnitario!.Value;
                    guardados.RemoveAt(cual);
                }
            }
        }
    }

    private static List<ItemDePresupuesto> ConCosto(IEnumerable<VersionDePresupuesto> versiones) =>
        versiones.SelectMany(v => v.Items).Where(i => i.VarianteId is null && i.CostoUnitario is not null).ToList();

    private static bool Igual(ItemPresupuestoInput entrada, ItemDePresupuesto item) =>
        Mismo(entrada.Descripcion, item.Descripcion)
        && Mismo(entrada.Marca, item.Marca)
        && Mismo(entrada.Calidad, item.Calidad)
        && entrada.ProveedorId == item.ProveedorId;

    private static bool Mismo(string? uno, string? otro) =>
        string.Equals((uno ?? string.Empty).Trim(), (otro ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase);
}
