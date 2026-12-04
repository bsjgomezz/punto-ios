using Microsoft.EntityFrameworkCore;
using PuntoIOS.Application.Common.Exceptions;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Identidad.ObtenerSesion;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Domain.Clientes;
using PuntoIOS.Domain.Cuentas;
using PuntoIOS.Infrastructure.Persistence.Configurations;

namespace PuntoIOS.Infrastructure.Persistence;

/// <summary>
/// Cuentas de Firebase que no son personal. La exclusión se hace en la misma consulta (por uid o por email
/// normalizado de un usuario local), así que una cuenta dada de alta como personal deja de figurar enseguida.
/// </summary>
internal sealed class CuentaClienteRepositorio(PuntoIosDbContext db) : ICuentaClienteRepositorio
{
    /// <summary>Dígitos mínimos para tratar la búsqueda de cuentas web como un teléfono (igual que en clientes).</summary>
    private const int MinimoDigitosParaBuscarTelefono = 3;

    private IQueryable<CuentaCliente> SinPersonal => db.CuentasCliente.Where(c =>
        !db.Usuarios.Any(u => u.FirebaseUid == c.FirebaseUid || u.Email == c.Email));

    public Task<CuentaCliente?> ObtenerPorFirebaseUidAsync(string uid, CancellationToken ct) =>
        db.CuentasCliente.FirstOrDefaultAsync(c => c.FirebaseUid == uid, ct);

    public Task<CuentaCliente?> ObtenerPorEmailAsync(string emailNormalizado, CancellationToken ct) =>
        db.CuentasCliente.FirstOrDefaultAsync(c => c.Email == emailNormalizado, ct);

    public Task<CuentaCliente?> ObtenerPorIdAsync(Guid id, CancellationToken ct) =>
        db.CuentasCliente.FirstOrDefaultAsync(c => c.Id == id, ct);

    public Task<CuentaCliente?> ObtenerPorClienteIdAsync(Guid clienteId, CancellationToken ct) =>
        db.CuentasCliente.FirstOrDefaultAsync(c => c.ClienteId == clienteId, ct);

    public async Task<IReadOnlyList<CuentaCliente>> ListarPorClienteIdsAsync(IEnumerable<Guid> clienteIds, CancellationToken ct)
    {
        var ids = clienteIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return [];
        }

        return await db.CuentasCliente
            .Where(c => c.ClienteId != null && ids.Contains(c.ClienteId.Value))
            .ToListAsync(ct);
    }

    public Task<CuentaCliente?> ObtenerCuentaWebAsync(Guid id, CancellationToken ct) =>
        SinPersonal.FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<PagedResult<CuentaCliente>> ListarSinFichaAsync(string? buscar, PageRequest pagina, CancellationToken ct)
    {
        var consulta = SinPersonal.Where(c => c.ClienteId == null);

        var busqueda = buscar?.Trim() ?? string.Empty;
        var esBusquedaDeTelefono = busqueda.All(ch => !char.IsLetter(ch))
            && Cliente.ContarDigitos(busqueda) >= MinimoDigitosParaBuscarTelefono;

        if (esBusquedaDeTelefono)
        {
            // El teléfono de la cuenta se guarda tal como lo escribió la persona: se le sacan los separadores habituales
            // en la consulta y se busca la parte comparable (últimos 10 dígitos) de lo que escribió el personal.
            var digitos = Cliente.NormalizarTelefono(busqueda);
            consulta = consulta.Where(c => c.Telefono != null
                && c.Telefono
                    .Replace(" ", string.Empty)
                    .Replace("-", string.Empty)
                    .Replace("(", string.Empty)
                    .Replace(")", string.Empty)
                    .Replace("+", string.Empty)
                    .Replace(".", string.Empty)
                    .Replace("/", string.Empty)
                    .Contains(digitos));
        }
        else
        {
            // Cada palabra tiene que aparecer en el email, el nombre, el apellido o el teléfono.
            foreach (var palabra in busqueda.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            {
                var patron = $"%{EscaparLike(palabra)}%";
                consulta = consulta.Where(c =>
                    EF.Functions.ILike(c.Email, patron)
                    || (c.Nombre != null && EF.Functions.ILike(c.Nombre, patron))
                    || (c.Apellido != null && EF.Functions.ILike(c.Apellido, patron))
                    || (c.Telefono != null && EF.Functions.ILike(c.Telefono, patron)));
            }
        }

        var total = await consulta.CountAsync(ct);
        var items = await consulta
            .OrderByDescending(c => c.CreadaEn).ThenBy(c => c.Id)
            .Skip(pagina.Skip).Take(pagina.PageSize)
            .ToListAsync(ct);
        return new PagedResult<CuentaCliente>(items, pagina.Page, pagina.PageSize, total);
    }

    private static string EscaparLike(string valor) =>
        valor.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

    public async Task<PagedResult<CuentaCliente>> ListarAsync(
        string buscar,
        PageRequest pagina,
        OrdenCuentasCliente.OpcionesOrden orden,
        CancellationToken ct)
    {
        var consulta = SinPersonal;
        if (!string.IsNullOrWhiteSpace(buscar))
        {
            // El email ya está normalizado en la base; el nombre se compara sin distinguir mayúsculas.
            var texto = buscar.Trim().ToLowerInvariant();
            consulta = consulta.Where(c => c.Email.Contains(texto) || c.Nombre != null && c.Nombre.ToLower().Contains(texto));
        }

        consulta = Ordenar(consulta, orden);
        var total = await consulta.CountAsync(ct);
        var items = await consulta
            .Skip(pagina.Skip).Take(pagina.PageSize)
            .ToListAsync(ct);
        return new PagedResult<CuentaCliente>(items, pagina.Page, pagina.PageSize, total);
    }

    /// <summary>Orden de la lista blanca; el desempate por id mantiene resultados estables entre páginas.</summary>
    private static IQueryable<CuentaCliente> Ordenar(
        IQueryable<CuentaCliente> consulta,
        OrdenCuentasCliente.OpcionesOrden orden)
    {
        IOrderedQueryable<CuentaCliente> ordenada;
        switch (orden.Campo)
        {
            case OrdenCuentasCliente.UltimoIngreso:
                ordenada = orden.Descendente
                    ? consulta.OrderByDescending(c => c.UltimoIngresoEn)
                    : consulta.OrderBy(c => c.UltimoIngresoEn);
                break;
            case OrdenCuentasCliente.Email:
                ordenada = orden.Descendente ? consulta.OrderByDescending(c => c.Email) : consulta.OrderBy(c => c.Email);
                break;
            case OrdenCuentasCliente.Nombre:
                ordenada = orden.Descendente
                    ? consulta.OrderByDescending(c => c.Nombre)
                    : consulta.OrderBy(c => c.Nombre);
                break;
            default:
                ordenada = orden.Descendente
                    ? consulta.OrderByDescending(c => c.CreadaEn)
                    : consulta.OrderBy(c => c.CreadaEn);
                break;
        }

        return ordenada.ThenBy(c => c.Id);
    }

    public void Agregar(CuentaCliente cuenta) => db.CuentasCliente.Add(cuenta);

    public async Task GuardarCambiosAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException
        {
            SqlState: Npgsql.PostgresErrorCodes.UniqueViolation,
            ConstraintName: CuentaClienteConfiguration.IndiceClienteVinculado,
        })
        {
            // Dos cuentas vincularon la misma ficha a la vez: el índice único filtrado deja pasar una sola (S23.8).
            throw new ConflictoDeClienteVinculadoException();
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is Npgsql.NpgsqlException { SqlState: "23505" }
            || (ex.InnerException?.Message.Contains("cuentas_cliente_firebase_uid", StringComparison.OrdinalIgnoreCase) ?? false))
        {
            // La cuenta que perdió la carrera queda en el contexto como "Added": se suelta para que el próximo
            // guardado (p. ej. refrescar la cuenta ganadora) no intente insertarla otra vez.
            foreach (var entrada in db.ChangeTracker.Entries<CuentaCliente>()
                         .Where(e => e.State == EntityState.Added)
                         .ToList())
            {
                entrada.State = EntityState.Detached;
            }

            // El puerto traduce la violación del índice único: Application no conoce Npgsql.
            throw new ConflictoDeCuentaException();
        }
    }
}
