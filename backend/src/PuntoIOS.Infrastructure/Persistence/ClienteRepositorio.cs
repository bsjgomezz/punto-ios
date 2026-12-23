using Microsoft.EntityFrameworkCore;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Clientes.Puertos;
using PuntoIOS.Domain.Clientes;

namespace PuntoIOS.Infrastructure.Persistence;

internal sealed class ClienteRepositorio(PuntoIosDbContext db) : IClienteRepositorio
{
    private const int MinimoDigitosParaBuscarTelefono = 3;

    public Task<Cliente?> ObtenerPorIdAsync(Guid id, CancellationToken ct) =>
        db.Clientes.FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<IReadOnlyList<Cliente>> ObtenerPorIdsAsync(IEnumerable<Guid> ids, CancellationToken ct)
    {
        var lista = ids.ToList();
        return await db.Clientes.Where(c => lista.Contains(c.Id)).ToListAsync(ct);
    }

    // Una ficha anulada ya no tiene código (lo cedió a la que la reemplazó), pero se filtra igual (S23.8b).
    public Task<Cliente?> ObtenerPorHuellaDeCodigoAsync(string huella, CancellationToken ct) =>
        db.Clientes.FirstOrDefaultAsync(c => c.CodigoSeguimientoHuella == huella && c.AnuladaEn == null, ct);

    public async Task<IReadOnlyList<Cliente>> BuscarPorTelefonoAsync(string telefonoNormalizado, CancellationToken ct) =>
        await db.Clientes
            .Where(c => c.TelefonoNormalizado == telefonoNormalizado && c.AnuladaEn == null)
            .OrderBy(c => c.Apellido).ThenBy(c => c.Nombre)
            .Take(5)
            .ToListAsync(ct);

    public async Task<PagedResult<Cliente>> BuscarAsync(string? texto, PageRequest pagina, CancellationToken ct)
    {
        // Las fichas anuladas no aparecen en el listado ni en la búsqueda (S23.8b).
        IQueryable<Cliente> consulta = db.Clientes.Where(c => c.AnuladaEn == null);

        var busqueda = texto ?? string.Empty;
        var esBusquedaDeTelefono = busqueda.All(c => !char.IsLetter(c))
            && Cliente.ContarDigitos(busqueda) >= MinimoDigitosParaBuscarTelefono;

        if (esBusquedaDeTelefono)
        {
            // Solo números y símbolos ("+54 9 3498-12-3456"): se compara contra el teléfono normalizado.
            var digitos = Cliente.NormalizarTelefono(busqueda);
            consulta = consulta.Where(c => c.TelefonoNormalizado.Contains(digitos));
        }
        else
        {
            // Cada palabra debe aparecer en el nombre, apellido o email (todas las palabras juntas).
            foreach (var palabra in busqueda.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            {
                var patron = $"%{EscaparLike(palabra)}%";
                consulta = consulta.Where(c =>
                    EF.Functions.ILike(c.Nombre, patron)
                    || EF.Functions.ILike(c.Apellido, patron)
                    || (c.Email != null && EF.Functions.ILike(c.Email, patron)));
            }
        }

        var total = await consulta.CountAsync(ct);
        var items = await consulta
            .OrderBy(c => c.Apellido).ThenBy(c => c.Nombre).ThenBy(c => c.Id)
            .Skip(pagina.Skip).Take(pagina.PageSize)
            .ToListAsync(ct);

        return new PagedResult<Cliente>(items, pagina.Page, pagina.PageSize, total);
    }

    /// <summary>
    /// Mismo mecanismo que <see cref="OrdenReparacionRepositorio.EjecutarConOrdenBloqueadaAsync{T}"/>: estrategia de
    /// ejecución, seguimiento limpio, transacción explícita y bloqueo de filas. Se bloquean primero las fichas y
    /// después las cuentas (las pedidas y las vinculadas con esas fichas), cada grupo en orden de id, para que dos
    /// operaciones cruzadas no se traben entre sí. Las filas que no existen no se bloquean: la operación las verá como
    /// inexistentes.
    /// <para>
    /// Las fichas van <c>FOR NO KEY UPDATE</c>: un pedido bloquea la cuenta y después, por la clave foránea, toma la ficha
    /// (<c>FOR KEY SHARE</c>); con <c>FOR UPDATE</c> los dos se esperarían cruzados. Alcanza porque una ficha no se borra ni
    /// cambia de clave. Recibir un equipo sí espera (<see cref="CompartirFichaAsync"/>).
    /// </para>
    /// </summary>
    public Task<T> EjecutarConFichasBloqueadasAsync<T>(
        IReadOnlyCollection<Guid> clienteIds,
        IReadOnlyCollection<Guid> cuentaIds,
        Func<CancellationToken, Task<T>> operacion,
        CancellationToken ct)
    {
        var fichas = clienteIds.Distinct().ToArray();
        var cuentas = cuentaIds.Distinct().ToArray();
        var estrategia = db.Database.CreateExecutionStrategy();
        return estrategia.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var transaccion = await db.Database.BeginTransactionAsync(ct);

            if (fichas.Length > 0)
            {
                await db.Database.ExecuteSqlAsync(
                    $"SELECT id FROM clientes WHERE id = ANY({fichas}) ORDER BY id FOR NO KEY UPDATE", ct);
            }

            if (fichas.Length > 0 || cuentas.Length > 0)
            {
                await db.Database.ExecuteSqlAsync(
                    $"SELECT id FROM cuentas_cliente WHERE id = ANY({cuentas}) OR cliente_id = ANY({fichas}) ORDER BY id FOR UPDATE",
                    ct);
            }

            var resultado = await operacion(ct);
            await transaccion.CommitAsync(ct);
            return resultado;
        });
    }

    public Task CompartirFichaAsync(Guid clienteId, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync($"SELECT id FROM clientes WHERE id = {clienteId} FOR SHARE", ct);

    public void Agregar(Cliente cliente) => db.Clientes.Add(cliente);

    public Task GuardarCambiosAsync(CancellationToken ct) => db.SaveChangesAsync(ct);

    private static string EscaparLike(string valor) =>
        valor.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}
