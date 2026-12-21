using PuntoIOS.Domain.Canjes;

namespace PuntoIOS.UnitTests.Canjes;

/// <summary>Plan canje: la lista fija de modelos de iPhone (del 8 en adelante) y sus capacidades.</summary>
public class ModelosDeIphoneTests
{
    [Fact]
    public void El_catalogo_va_del_iphone_8_en_adelante_sin_repetir_codigos()
    {
        Assert.Equal(40, ModelosDeIphone.Todos.Count);
        Assert.Equal("iphone_duo", ModelosDeIphone.Todos[0].Codigo); // del más nuevo al más viejo
        Assert.Equal("iphone_8", ModelosDeIphone.Todos[^1].Codigo);
        Assert.Null(ModelosDeIphone.Buscar("iphone_7"));
        Assert.Equal(ModelosDeIphone.Todos.Count, ModelosDeIphone.Todos.Select(m => m.Codigo).Distinct().Count());
        Assert.All(ModelosDeIphone.Todos, m => Assert.NotEmpty(m.Capacidades));
    }

    [Fact]
    public void Buscar_devuelve_el_modelo_con_su_nombre()
    {
        Assert.Equal("iPhone 13", ModelosDeIphone.Buscar("iphone_13")!.Nombre);
        Assert.Equal("iPhone SE (3.ª generación)", ModelosDeIphone.Buscar("iphone_se_3")!.Nombre);
        Assert.Null(ModelosDeIphone.Buscar(null));
        Assert.Null(ModelosDeIphone.Buscar(""));
    }

    [Theory]
    [InlineData("iphone_17_pro_max", "2 TB", true)]
    [InlineData("iphone_13", "64 GB", false)]
    [InlineData("iphone_8", "128 GB", true)]
    [InlineData("iphone_x", "128 GB", false)]
    [InlineData(null, "64 GB", false)]
    [InlineData("iphone_15", null, false)]
    public void Solo_valen_las_capacidades_que_existen_para_el_modelo(string? modelo, string? capacidad, bool valida) =>
        Assert.Equal(valida, ModelosDeIphone.CapacidadValida(modelo, capacidad));
}
