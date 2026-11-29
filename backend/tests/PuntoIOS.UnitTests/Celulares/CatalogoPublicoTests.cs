using PuntoIOS.Application.Features.CatalogoPublico;
using PuntoIOS.Application.Features.CatalogoPublico.Puertos;
using PuntoIOS.Domain.Celulares;

namespace PuntoIOS.UnitTests.Celulares;

/// <summary>S23: qué estados ve el catálogo público y qué lleva su DTO.</summary>
public class CatalogoPublicoTests
{
    [Theory]
    [InlineData(EstadosDeCelular.Borrador, false)]
    [InlineData(EstadosDeCelular.Disponible, true)]
    [InlineData(EstadosDeCelular.Reservado, true)]
    [InlineData(EstadosDeCelular.Vendido, false)]
    [InlineData(EstadosDeCelular.Oculto, false)]
    [InlineData(EstadosDeCelular.Archivado, false)]
    public void Solo_disponible_y_reservado_se_ven_en_el_catalogo(string estado, bool visible)
    {
        Assert.Equal(visible, EstadosDeCelular.EsVisibleEnCatalogo(estado));
    }

    [Fact]
    public void El_dto_publico_lleva_el_nombre_del_estado_fisico_y_las_fotos_en_el_orden_recibido()
    {
        var celular = CelularEnVentaTests.Nuevo();
        var fotos = new[] { Guid.NewGuid(), Guid.NewGuid() };

        var dto = CelularPublicoDto.Desde(new CelularPublicado(celular, fotos));

        Assert.Equal(celular.Id, dto.Id);
        Assert.Equal(celular.EstadoFisico, dto.EstadoFisico.Codigo);
        Assert.Equal(EstadosFisicos.Catalogo[celular.EstadoFisico], dto.EstadoFisico.Nombre);
        Assert.Equal(celular.PrecioVenta, dto.PrecioVenta);
        Assert.Equal(fotos, dto.FotoIds);
    }

    [Fact]
    public void El_dto_publico_no_tiene_propiedades_de_imei_costos_ni_auditoria()
    {
        var nombres = typeof(CelularPublicoDto).GetProperties().Select(p => p.Name).Order(StringComparer.Ordinal);

        Assert.Equal(
            new[]
            {
                "Almacenamiento", "Color", "Defectos", "Estado", "EstadoFisico", "FotoIds", "Id", "Marca", "Modelo",
                "PrecioVenta", "SaludBateria",
            },
            nombres);
    }
}
