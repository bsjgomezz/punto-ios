using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Domain.Finanzas;

namespace PuntoIOS.Application.Features.Finanzas.Puertos;

/// <summary>Lo que entró y salió de la cuenta de efectivo, y en cuántos movimientos.</summary>
public sealed record TotalesDeEfectivo(decimal Entro, decimal Salio, int Cantidad);

/// <summary>
/// Conteos de efectivo del local actual (filtro global por local). Comparte la unidad de trabajo con el libro de dinero.
/// "Desde un conteo" es lo que se registró después de él, tenga la fecha que tenga, sin su propio ajuste; sin conteo, todo.
/// </summary>
public interface IConteoDeEfectivoRepositorio
{
    /// <summary>
    /// Bloquea en exclusiva (<c>FOR UPDATE</c>) la fila de la cuenta, dentro de una transacción: espera a los movimientos en
    /// curso, que la comparten (<see cref="IFinanzasRepositorio.CompartirCuentasAsync"/>), y frena a los nuevos. Lo que haya
    /// que leer para contar se lee después. Quien la toma no puede haberla compartido antes (dos así se traban).
    /// </summary>
    Task BloquearCuentaAsync(Guid cuentaId, CancellationToken ct);

    Task<ConteoDeEfectivo?> ObtenerUltimoAsync(Guid cuentaId, CancellationToken ct);

    /// <summary><paramref name="ocultos"/>: orígenes que no se suman ni se cuentan (<see cref="MovimientosOcultos"/>).</summary>
    Task<TotalesDeEfectivo> TotalesDesdeAsync(
        Guid cuentaId, ConteoDeEfectivo? conteo, IReadOnlyCollection<string> ocultos, CancellationToken ct);

    /// <summary>El más nuevo primero, hasta <paramref name="maximo"/> y sin los de orígenes <paramref name="ocultos"/>.</summary>
    Task<IReadOnlyList<MovimientoDeDinero>> MovimientosDesdeAsync(
        Guid cuentaId, ConteoDeEfectivo? conteo, IReadOnlyCollection<string> ocultos, int maximo, CancellationToken ct);

    /// <summary>Agrega el conteo a la unidad de trabajo.</summary>
    void Agregar(ConteoDeEfectivo conteo);

    /// <summary>Todos los conteos, el más nuevo primero.</summary>
    Task<PagedResult<ConteoDeEfectivo>> ListarAsync(PageRequest pagina, CancellationToken ct);

    /// <summary>
    /// Ejecuta varias lecturas sobre una misma foto de la base: un cobro o un conteo que entra en el medio no las deja desparejas.
    /// </summary>
    Task<T> LeerJuntoAsync<T>(Func<CancellationToken, Task<T>> lectura, CancellationToken ct);
}
