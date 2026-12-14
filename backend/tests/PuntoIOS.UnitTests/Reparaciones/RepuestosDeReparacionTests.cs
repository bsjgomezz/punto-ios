using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.UnitTests.Reparaciones;

/// <summary>Dominio de S30a: reservas de repuestos de una reparación.</summary>
public class ReservaDeRepuestoTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);

    private static ReservaDeRepuesto Crear(int cantidad = 2, int reservada = 2, string? descripcion = "Pantalla iPhone 13 · OLED") =>
        ReservaDeRepuesto.Crear(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            descripcion, cantidad, reservada, Ahora);

    [Fact]
    public void Nace_reservada_con_la_descripcion_recortada()
    {
        var reserva = Crear(descripcion: "  Batería iPhone 11  ");

        Assert.Equal(EstadosDeReservaDeRepuesto.Reservada, reserva.Estado);
        Assert.Equal("Batería iPhone 11", reserva.Descripcion);
        Assert.Null(reserva.CerradaEn);
        Assert.False(reserva.Faltante);
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(3, 0)]
    public void Queda_faltante_si_no_se_pudo_reservar_todo(int cantidad, int reservada)
    {
        Assert.True(Crear(cantidad, reservada).Faltante);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(ReservaDeRepuesto.CantidadMaxima + 1, 0)]
    [InlineData(2, 3)]
    [InlineData(2, -1)]
    public void Rechaza_cantidades_invalidas(int cantidad, int reservada)
    {
        Assert.Throws<ArgumentException>(() => Crear(cantidad, reservada));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public void Exige_descripcion(string? descripcion)
    {
        Assert.Throws<ArgumentException>(() => Crear(descripcion: descripcion));
    }

    [Fact]
    public void Exige_descripcion_que_no_supere_el_largo_maximo()
    {
        Assert.Throws<ArgumentException>(() => Crear(descripcion: new string('x', ReservaDeRepuesto.LargoMaximoDescripcion + 1)));
    }

    [Fact]
    public void Consumir_cierra_la_reserva()
    {
        var reserva = Crear();

        reserva.Consumir(Ahora.AddHours(1));

        Assert.Equal(EstadosDeReservaDeRepuesto.Consumida, reserva.Estado);
        Assert.Equal(Ahora.AddHours(1), reserva.CerradaEn);
    }

    [Fact]
    public void Liberar_cierra_la_reserva()
    {
        var reserva = Crear();

        reserva.Liberar(Ahora);

        Assert.Equal(EstadosDeReservaDeRepuesto.Liberada, reserva.Estado);
    }

    [Fact]
    public void Una_reserva_cerrada_no_se_vuelve_a_cerrar()
    {
        var reserva = Crear();
        reserva.Consumir(Ahora);

        Assert.Throws<InvalidOperationException>(() => reserva.Liberar(Ahora));
        Assert.Throws<InvalidOperationException>(() => reserva.Consumir(Ahora));
    }
}

/// <summary>Dominio de S30a-bis: regla de precio del presupuesto (repuesto × multiplicador + mano de obra).</summary>
public class AjustesDePresupuestoTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Por_defecto_es_por_dos_mas_veinte_mil_sin_bloquear()
    {
        var ajustes = AjustesDePresupuesto.PorDefecto(Guid.NewGuid());

        Assert.Equal(2.00m, ajustes.MultiplicadorRepuesto);
        Assert.Equal(20000m, ajustes.ManoDeObraBase);
        Assert.False(ajustes.Bloqueado);
        Assert.Null(ajustes.ActualizadoEn);
    }

    [Theory]
    [InlineData(15000, 1, 2.00, 30000)]
    [InlineData(15000, 2, 2.00, 60000)]
    [InlineData(10000.10, 1, 1.5, 15000.15)]
    [InlineData(0.01, 1, 1.25, 0.01)]
    public void Precio_sugerido_es_costo_por_cantidad_por_multiplicador_redondeado(
        decimal costo, int cantidad, decimal multiplicador, decimal esperado)
    {
        Assert.Equal(esperado, AjustesDePresupuesto.PrecioSugerido(costo, cantidad, multiplicador));
    }

    [Theory]
    [InlineData(1.00, true)]
    [InlineData(10.00, true)]
    [InlineData(2.55, true)]
    [InlineData(0.99, false)]
    [InlineData(10.01, false)]
    [InlineData(2.555, false)]
    public void Valida_el_multiplicador(decimal multiplicador, bool valido)
    {
        Assert.Equal(valido, AjustesDePresupuesto.MultiplicadorEsValido(multiplicador));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(20000, true)]
    [InlineData(-1, false)]
    [InlineData(100.001, false)]
    public void Valida_la_mano_de_obra(decimal monto, bool valido)
    {
        Assert.Equal(valido, AjustesDePresupuesto.ManoDeObraBaseEsValida(monto));
    }

    [Fact]
    public void Mano_de_obra_por_encima_del_tope_no_es_valida()
    {
        Assert.False(AjustesDePresupuesto.ManoDeObraBaseEsValida(AjustesDePresupuesto.ManoDeObraBaseMaxima + 1));
    }

    [Fact]
    public void Actualizar_guarda_valores_quien_y_cuando()
    {
        var ajustes = AjustesDePresupuesto.PorDefecto(Guid.NewGuid());
        var usuario = Guid.NewGuid();

        ajustes.Actualizar(2.5m, 25000m, true, usuario, Ahora);

        Assert.Equal(2.5m, ajustes.MultiplicadorRepuesto);
        Assert.Equal(25000m, ajustes.ManoDeObraBase);
        Assert.True(ajustes.Bloqueado);
        Assert.Equal(usuario, ajustes.ActualizadoPorUsuarioId);
        Assert.Equal(Ahora, ajustes.ActualizadoEn);
    }

    [Theory]
    [InlineData(0.5, 20000)]
    [InlineData(2, -5)]
    public void Actualizar_con_valores_invalidos_no_toca_nada(decimal multiplicador, decimal manoDeObra)
    {
        var ajustes = AjustesDePresupuesto.PorDefecto(Guid.NewGuid());

        Assert.Throws<ArgumentException>(() => ajustes.Actualizar(multiplicador, manoDeObra, true, Guid.NewGuid(), Ahora));

        Assert.Equal(2.00m, ajustes.MultiplicadorRepuesto);
        Assert.Equal(20000m, ajustes.ManoDeObraBase);
        Assert.False(ajustes.Bloqueado);
    }
}
