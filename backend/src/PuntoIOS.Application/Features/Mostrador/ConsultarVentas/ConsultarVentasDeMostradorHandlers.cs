using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Accesorios.Puertos;
using PuntoIOS.Application.Features.Celulares.Puertos;
using PuntoIOS.Application.Features.Clientes.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Application.Features.Mostrador.Puertos;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Mostrador;

namespace PuntoIOS.Application.Features.Mostrador.ConsultarVentas;

/// <param name="Desde">Primer día incluido (días de Argentina); null = hoy.</param>
/// <param name="Hasta">Último día incluido; null = el mismo que desde.</param>
public sealed record ListarVentasDeMostradorQuery(DateOnly? Desde, DateOnly? Hasta, string? Estado, PageRequest Pagina);

/// <summary>
/// Ventas de mostrador de un período (por defecto, hoy), la más nueva primero, con el resumen del período: cantidad y
/// total de las registradas y el desglose por método de pago (las anuladas solo se cuentan). Hasta 92 días. 400
/// <c>rango_invalido</c> / <c>estado_invalido</c>.
/// </summary>
public sealed class ListarVentasDeMostradorHandler(
    IVentaDeMostradorRepositorio ventas, IDirectorioDeUsuarios directorio, IClienteRepositorio clientes, TimeProvider reloj)
{
    public const int DiasMaximos = 92;

    public async Task<Resultado<ListadoDeVentasDto>> HandleAsync(ListarVentasDeMostradorQuery consulta, CancellationToken ct)
    {
        var desde = consulta.Desde ?? ErroresDeMostrador.Hoy(reloj.GetUtcNow());
        var hasta = consulta.Hasta ?? desde;
        if (desde > hasta || hasta.DayNumber - desde.DayNumber >= DiasMaximos)
        {
            return Resultado<ListadoDeVentasDto>.Falla(ErroresDeMostrador.Invalido(
                "rango_invalido", $"El período va de una fecha a otra igual o posterior, hasta {DiasMaximos} días."));
        }

        var estado = string.IsNullOrWhiteSpace(consulta.Estado) ? null : consulta.Estado.Trim();
        if (estado is not null && !EstadosDeVentaDeMostrador.Catalogo.ContainsKey(estado))
        {
            return Resultado<ListadoDeVentasDto>.Falla(ErroresDeMostrador.Invalido("estado_invalido", "El estado no existe."));
        }

        var inicio = ErroresDeMostrador.InicioDelDia(desde);
        var fin = ErroresDeMostrador.InicioDelDia(hasta.AddDays(1));
        var pagina = await ventas.ListarAsync(new FiltroDeVentas(inicio, fin, estado), consulta.Pagina, ct);
        var totales = await ventas.TotalesAsync(inicio, fin, ct);
        var fichas = await FichaDeVenta.ArmarAsync(pagina.Items, ventas, directorio, clientes, ct);

        var porMetodo = totales.PorMetodo
            .OrderByDescending(t => t.Total)
            .Select(t => new TotalPorMetodoDto(t.Metodo, ErroresDeMostrador.NombreDeMetodo(t.Metodo), t.Ventas, t.Total))
            .ToList();
        var resumen = new ResumenDeVentasDto(porMetodo.Sum(t => t.Ventas), porMetodo.Sum(t => t.Total), totales.Anuladas, porMetodo);
        return Resultado<ListadoDeVentasDto>.Ok(new ListadoDeVentasDto(
            new PagedResult<VentaDeMostradorDto>(fichas, pagina.Page, pagina.PageSize, pagina.TotalCount), resumen));
    }
}

/// <summary>Ficha de una venta (para el comprobante). 404 <c>venta_inexistente</c>.</summary>
public sealed class ObtenerVentaDeMostradorHandler(
    IVentaDeMostradorRepositorio ventas, IDirectorioDeUsuarios directorio, IClienteRepositorio clientes)
{
    public async Task<Resultado<VentaDeMostradorDto>> HandleAsync(Guid id, CancellationToken ct) =>
        await ventas.ObtenerPorIdAsync(id, ct) is { } venta
            ? Resultado<VentaDeMostradorDto>.Ok(await FichaDeVenta.ArmarAsync(venta, ventas, directorio, clientes, ct))
            : Resultado<VentaDeMostradorDto>.Falla(ErroresDeMostrador.Inexistente());
}

/// <summary>
/// Buscador del mostrador: variantes activas de accesorios no archivados (nunca repuestos) por nombre, marca, modelo o SKU
/// (un SKU exacto, como el de un escáner, va primero). <see cref="ListarAsync"/>: paginado y con el texto opcional, las que
/// tienen stock primero. <see cref="HandleAsync"/>: la lista de hasta 20 de la versión anterior de la página, con texto de 1 a
/// 60 caracteres. 400 <c>texto_invalido</c>.
/// </summary>
public sealed class BuscarParaVenderHandler(IVentaDeMostradorRepositorio ventas, IProductoRepositorio productos)
{
    public const int Limite = 20;
    public const int LargoMaximoTexto = 60;

    public async Task<Resultado<IReadOnlyList<VarianteParaVenderDto>>> HandleAsync(string? texto, CancellationToken ct)
    {
        var limpio = texto?.Trim() ?? string.Empty;
        if (limpio.Length is 0 or > LargoMaximoTexto)
        {
            return Resultado<IReadOnlyList<VarianteParaVenderDto>>.Falla(ErroresDeMostrador.Invalido(
                "texto_invalido", $"Escribí entre 1 y {LargoMaximoTexto} caracteres para buscar."));
        }

        var encontradas = await ventas.BuscarParaVenderAsync(limpio, Limite, ct);
        return Resultado<IReadOnlyList<VarianteParaVenderDto>>.Ok(await ConPortadasAsync(encontradas, ct));
    }

    public async Task<Resultado<PagedResult<VarianteParaVenderDto>>> ListarAsync(
        string? texto, PageRequest pagina, CancellationToken ct)
    {
        var limpio = texto?.Trim() ?? string.Empty;
        if (limpio.Length > LargoMaximoTexto)
        {
            return Resultado<PagedResult<VarianteParaVenderDto>>.Falla(ErroresDeMostrador.Invalido(
                "texto_invalido", $"Escribí hasta {LargoMaximoTexto} caracteres para buscar."));
        }

        var encontradas = await ventas.ListarParaVenderAsync(limpio, pagina, ct);
        return Resultado<PagedResult<VarianteParaVenderDto>>.Ok(new PagedResult<VarianteParaVenderDto>(
            await ConPortadasAsync(encontradas.Items, ct), encontradas.Page, encontradas.PageSize, encontradas.TotalCount));
    }

    private async Task<IReadOnlyList<VarianteParaVenderDto>> ConPortadasAsync(
        IReadOnlyList<VarianteParaVender> encontradas, CancellationToken ct)
    {
        var portadas = await productos.ObtenerPortadasAsync(encontradas.Select(e => e.Producto.Id), ct);
        return encontradas
            .Select(e => VarianteParaVenderDto.Desde(e.Variante, e.Producto, portadas.GetValueOrDefault(e.Producto.Id)?.FotoId))
            .ToList();
    }
}

/// <summary>
/// Celulares que se pueden vender en el mostrador: disponibles y con precio, el más nuevo primero, con el mismo buscador que el
/// listado de celulares. La respuesta no lleva IMEI ni costos.
/// </summary>
public sealed class BuscarCelularesParaVenderHandler(ICelularRepositorio celulares)
{
    /// <param name="id">Solo ese celular (si no se puede vender, la lista va vacía); null = todos.</param>
    public async Task<PagedResult<CelularParaVenderDto>> HandleAsync(
        string? texto, Guid? id, PageRequest pagina, CancellationToken ct)
    {
        var limpio = string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();
        var encontrados = await celulares.ListarAsync(
            new FiltroDeCelulares(limpio, EstadosDeCelular.Disponible, ConPrecio: true, Id: id), pagina, ct);
        var portadas = await celulares.ObtenerPortadasAsync(encontrados.Items.Select(c => c.Id), ct);
        return new PagedResult<CelularParaVenderDto>(
            encontrados.Items.Select(c => CelularParaVenderDto.Desde(c, portadas.GetValueOrDefault(c.Id)?.FotoId)).ToList(),
            encontrados.Page,
            encontrados.PageSize,
            encontrados.TotalCount);
    }
}
