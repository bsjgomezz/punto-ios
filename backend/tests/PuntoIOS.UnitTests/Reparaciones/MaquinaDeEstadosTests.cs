using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.UnitTests.Reparaciones;

/// <summary>Tabla de transiciones del flujo simplificado (SDD §6, Fase 8b) y su aplicación en el dominio.</summary>
public class MaquinaDeEstadosTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);

    private static OrdenReparacion Orden(string? desbloqueoTipo = null, string? desbloqueoCifrado = null) =>
        OrdenReparacion.Recibir(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "No carga", [TiposDeReparacion.ConectorDeCarga], null, null, null,
            desbloqueoTipo, desbloqueoCifrado, null, Ahora);

    /// <summary>Todas las transiciones permitidas, exactamente las de la tabla del SDD §6.</summary>
    public static TheoryData<string, string> Permitidas => new()
    {
        { "esperando_recepcion", "recibido" },
        { "esperando_recepcion", "cancelado" },
        { "recibido", "diagnosticando" },
        { "recibido", "cancelado" },
        { "diagnosticando", "esperando_aprobacion" },
        { "diagnosticando", "devolucion_sin_reparar" },
        { "esperando_aprobacion", "aprobado" },
        { "esperando_aprobacion", "devolucion_sin_reparar" },
        { "aprobado", "listo_para_retirar" },
        { "aprobado", "esperando_aprobacion" },
        { "listo_para_retirar", "entregado" },
        { "devolucion_sin_reparar", "entregado" },
    };

    [Fact]
    public void Hay_nueve_estados_y_todos_tienen_sus_transiciones_definidas()
    {
        Assert.Equal(9, EstadosDeReparacion.Catalogo.Count);
        Assert.Equal(
            [
                "esperando_recepcion", "recibido", "diagnosticando", "esperando_aprobacion", "aprobado", "listo_para_retirar",
                "devolucion_sin_reparar", "entregado", "cancelado",
            ],
            EstadosDeReparacion.Catalogo.Keys);
        Assert.Equal(
            EstadosDeReparacion.Catalogo.Keys.Order(StringComparer.Ordinal),
            MaquinaDeEstados.Transiciones.Keys.Order(StringComparer.Ordinal));
        Assert.All(
            MaquinaDeEstados.Transiciones.Values.SelectMany(destinos => destinos),
            destino => Assert.True(EstadosDeReparacion.Catalogo.ContainsKey(destino)));
        Assert.Equal("A la espera de recibir", EstadosDeReparacion.Catalogo["esperando_recepcion"]);
        Assert.Equal("Devolución sin reparar", EstadosDeReparacion.Catalogo["devolucion_sin_reparar"]);
    }

    [Fact]
    public void La_tabla_tiene_exactamente_las_transiciones_del_sdd()
    {
        var tabla = MaquinaDeEstados.Transiciones
            .SelectMany(t => t.Value.Select(hacia => (t.Key, hacia)))
            .Order()
            .ToList();
        var esperadas = Permitidas.Select(fila => ((string)fila[0], (string)fila[1])).Order().ToList();

        Assert.Equal(esperadas, tabla);
    }

    [Theory]
    [MemberData(nameof(Permitidas))]
    public void Permite_las_transiciones_de_la_tabla(string desde, string hacia) =>
        Assert.True(MaquinaDeEstados.PuedeTransicionar(desde, hacia));

    [Theory]
    [InlineData("recibido", "entregado")]
    [InlineData("recibido", "recibido")]
    [InlineData("recibido", "esperando_aprobacion")]
    [InlineData("diagnosticando", "cancelado")]
    [InlineData("diagnosticando", "aprobado")]
    [InlineData("esperando_aprobacion", "cancelado")]
    [InlineData("esperando_aprobacion", "esperando_aprobacion")]
    [InlineData("aprobado", "cancelado")]
    [InlineData("aprobado", "devolucion_sin_reparar")]
    [InlineData("listo_para_retirar", "aprobado")]
    [InlineData("devolucion_sin_reparar", "diagnosticando")]
    [InlineData("entregado", "recibido")]
    [InlineData("cancelado", "recibido")]
    [InlineData("cancelado", "entregado")]
    public void Rechaza_lo_que_no_esta_en_la_tabla_y_cualquier_salida_de_un_estado_terminal(string desde, string hacia) =>
        Assert.False(MaquinaDeEstados.PuedeTransicionar(desde, hacia));

    [Theory]
    [InlineData("en_pruebas", "en_diagnostico")]
    [InlineData("presupuesto_rechazado", "entregado")]
    [InlineData("irreparable", "entregado")]
    [InlineData("recibido", "en_pruebas")]
    public void Los_estados_del_flujo_anterior_no_permiten_nada(string desde, string hacia) =>
        Assert.False(MaquinaDeEstados.PuedeTransicionar(desde, hacia));

    [Fact]
    public void Cada_transicion_sale_de_exactamente_una_accion_y_cada_accion_esta_en_la_tabla()
    {
        var porAccion = MaquinaDeEstados.Acciones
            .SelectMany(a => a.Value.Desde.Select(desde => (Desde: desde, Hacia: a.Value.Hacia)))
            .ToList();

        Assert.All(porAccion, par => Assert.True(MaquinaDeEstados.PuedeTransicionar(par.Desde, par.Hacia)));
        Assert.Equal(porAccion.Count, porAccion.Distinct().Count());
        foreach (var fila in Permitidas)
        {
            Assert.Contains(((string)fila[0], (string)fila[1]), porAccion);
        }

        Assert.Equal(Enum.GetValues<AccionDeEstado>().Length, MaquinaDeEstados.Acciones.Count);
    }

    [Theory]
    [InlineData(AccionDeEstado.Recibir, "esperando_recepcion", "recibido")]
    [InlineData(AccionDeEstado.EmpezarDiagnostico, "recibido", "diagnosticando")]
    [InlineData(AccionDeEstado.EnviarPresupuesto, "diagnosticando", "esperando_aprobacion")]
    [InlineData(AccionDeEstado.EnviarPresupuesto, "aprobado", "esperando_aprobacion")]
    [InlineData(AccionDeEstado.NoRealizar, "diagnosticando", "devolucion_sin_reparar")]
    [InlineData(AccionDeEstado.AprobarPresupuesto, "esperando_aprobacion", "aprobado")]
    [InlineData(AccionDeEstado.RechazarPresupuesto, "esperando_aprobacion", "devolucion_sin_reparar")]
    [InlineData(AccionDeEstado.Terminar, "aprobado", "listo_para_retirar")]
    [InlineData(AccionDeEstado.Entregar, "listo_para_retirar", "entregado")]
    [InlineData(AccionDeEstado.Entregar, "devolucion_sin_reparar", "entregado")]
    [InlineData(AccionDeEstado.Cancelar, "esperando_recepcion", "cancelado")]
    [InlineData(AccionDeEstado.Cancelar, "recibido", "cancelado")]
    public void Cada_accion_va_de_sus_estados_a_su_destino(AccionDeEstado accion, string desde, string hacia)
    {
        Assert.True(MaquinaDeEstados.PuedeEjecutar(accion, desde));
        Assert.Equal(hacia, MaquinaDeEstados.Destino(accion));
    }

    [Theory]
    [InlineData(AccionDeEstado.Recibir, "recibido")]
    [InlineData(AccionDeEstado.EmpezarDiagnostico, "esperando_recepcion")]
    [InlineData(AccionDeEstado.EnviarPresupuesto, "esperando_aprobacion")]
    [InlineData(AccionDeEstado.NoRealizar, "esperando_aprobacion")]
    [InlineData(AccionDeEstado.NoRealizar, "aprobado")]
    [InlineData(AccionDeEstado.Terminar, "esperando_aprobacion")]
    [InlineData(AccionDeEstado.Entregar, "aprobado")]
    [InlineData(AccionDeEstado.Cancelar, "diagnosticando")]
    [InlineData(AccionDeEstado.Cancelar, "esperando_aprobacion")]
    [InlineData(AccionDeEstado.Cancelar, "cancelado")]
    public void Una_accion_fuera_de_sus_estados_no_se_puede(AccionDeEstado accion, string estado) =>
        Assert.False(MaquinaDeEstados.PuedeEjecutar(accion, estado));

    [Fact]
    public void Un_estado_inexistente_no_permite_nada_y_no_tira_excepcion()
    {
        Assert.False(MaquinaDeEstados.PuedeTransicionar("teletransportado", "recibido"));
        Assert.False(MaquinaDeEstados.PuedeTransicionar("recibido", "teletransportado"));
        Assert.Empty(MaquinaDeEstados.SiguientesEstados("teletransportado"));
    }

    [Fact]
    public void Los_estados_terminales_no_tienen_siguientes()
    {
        Assert.Empty(MaquinaDeEstados.SiguientesEstados(EstadosDeReparacion.Entregado));
        Assert.Empty(MaquinaDeEstados.SiguientesEstados(EstadosDeReparacion.Cancelado));
        Assert.Equal(
            [EstadosDeReparacion.Diagnosticando, EstadosDeReparacion.Cancelado],
            MaquinaDeEstados.SiguientesEstados(EstadosDeReparacion.Recibido));
    }

    [Fact]
    public void Los_nombres_heredados_se_muestran_pero_no_son_estados()
    {
        Assert.Equal("En diagnóstico", EstadosDeReparacion.Nombre("en_diagnostico"));
        Assert.Equal("Irreparable", EstadosDeReparacion.Nombre("irreparable"));
        Assert.Equal("Presupuesto rechazado", EstadosDeReparacion.Nombre("presupuesto_rechazado"));
        Assert.Equal("Diagnosticando", EstadosDeReparacion.Nombre("diagnosticando"));
        Assert.Equal("teletransportado", EstadosDeReparacion.Nombre("teletransportado"));
        Assert.Empty(EstadosDeReparacion.NombresHeredados.Keys.Intersect(EstadosDeReparacion.Catalogo.Keys));
        Assert.False(EstadosDeReparacion.Catalogo.ContainsKey("en_reparacion"));
    }

    [Fact]
    public void Cambiar_a_un_estado_que_no_existe_tira_excepcion()
    {
        var orden = Orden();

        Assert.Throws<ArgumentException>(() => orden.CambiarEstado("teletransportado", Ahora));
        Assert.Throws<ArgumentException>(() => orden.CambiarEstado("en_pruebas", Ahora));
        Assert.Equal(EstadosDeReparacion.Recibido, orden.Estado);
    }

    [Fact]
    public void Una_transicion_no_permitida_tira_excepcion_y_no_cambia_el_estado()
    {
        var orden = Orden();

        Assert.Throws<ArgumentException>(() => orden.CambiarEstado(EstadosDeReparacion.Entregado, Ahora));
        Assert.Throws<ArgumentException>(() => orden.CambiarEstado(EstadosDeReparacion.Recibido, Ahora));
        Assert.Throws<ArgumentException>(() => orden.Ejecutar(AccionDeEstado.Terminar, Ahora));
        Assert.Equal(EstadosDeReparacion.Recibido, orden.Estado);
    }

    [Fact]
    public void Una_accion_permitida_cambia_el_estado()
    {
        var orden = Orden();

        orden.Ejecutar(AccionDeEstado.EmpezarDiagnostico, Ahora);

        Assert.Equal(EstadosDeReparacion.Diagnosticando, orden.Estado);
    }

    [Fact]
    public void Una_orden_cargada_en_el_local_nace_recibida_y_un_pedido_web_a_la_espera_de_recibir()
    {
        Assert.Equal(EstadosDeReparacion.Recibido, Orden().Estado);

        var pedido = OrdenReparacion.PendienteDeRecepcion(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "No enciende", Ahora);

        Assert.Equal(EstadosDeReparacion.EsperandoRecepcion, pedido.Estado);
        pedido.Ejecutar(AccionDeEstado.Recibir, Ahora);
        Assert.Equal(EstadosDeReparacion.Recibido, pedido.Estado);
    }

    [Fact]
    public void No_realizar_exige_informe_y_lo_guarda()
    {
        var orden = Orden();
        orden.Ejecutar(AccionDeEstado.EmpezarDiagnostico, Ahora);

        Assert.Throws<ArgumentException>(() => orden.NoRealizar(null, Ahora));
        Assert.Throws<ArgumentException>(() => orden.NoRealizar("   corto  ", Ahora));
        Assert.Throws<ArgumentException>(() => orden.NoRealizar(new string('x', 2001), Ahora));
        Assert.Throws<ArgumentException>(() => orden.Ejecutar(AccionDeEstado.NoRealizar, Ahora));
        Assert.Equal(EstadosDeReparacion.Diagnosticando, orden.Estado);
        Assert.Null(orden.InformeNoRealizado);

        orden.NoRealizar("  La placa tiene un corto que no se puede reparar.  ", Ahora);

        Assert.Equal(EstadosDeReparacion.DevolucionSinReparar, orden.Estado);
        Assert.Equal("La placa tiene un corto que no se puede reparar.", orden.InformeNoRealizado);
        Assert.Equal(Ahora, orden.PlazoRetiroDesde);
    }

    [Fact]
    public void No_realizar_solo_desde_diagnosticando()
    {
        var orden = Orden();

        Assert.Throws<ArgumentException>(() => orden.NoRealizar("La placa tiene un corto.", Ahora));
        Assert.Equal(EstadosDeReparacion.Recibido, orden.Estado);
    }

    [Fact]
    public void El_plazo_de_retiro_se_graba_al_entrar_a_listo_para_retirar_y_se_borra_al_salir()
    {
        var orden = Orden();
        orden.Ejecutar(AccionDeEstado.EmpezarDiagnostico, Ahora);
        orden.Ejecutar(AccionDeEstado.EnviarPresupuesto, Ahora);
        orden.Ejecutar(AccionDeEstado.AprobarPresupuesto, Ahora);
        Assert.Null(orden.PlazoRetiroDesde);

        var terminada = Ahora.AddHours(5);
        orden.Ejecutar(AccionDeEstado.Terminar, terminada);
        Assert.Equal(terminada, orden.PlazoRetiroDesde);

        orden.Ejecutar(AccionDeEstado.Entregar, terminada.AddDays(3));
        Assert.Null(orden.PlazoRetiroDesde);
    }

    [Fact]
    public void El_plazo_de_retiro_corre_tambien_cuando_el_cliente_rechaza()
    {
        var orden = Orden();
        orden.Ejecutar(AccionDeEstado.EmpezarDiagnostico, Ahora);
        orden.Ejecutar(AccionDeEstado.EnviarPresupuesto, Ahora);

        orden.Ejecutar(AccionDeEstado.RechazarPresupuesto, Ahora.AddDays(1));

        Assert.Equal(EstadosDeReparacion.DevolucionSinReparar, orden.Estado);
        Assert.Equal(Ahora.AddDays(1), orden.PlazoRetiroDesde);
    }

    [Fact]
    public void Al_entregar_el_equipo_se_borra_el_desbloqueo()
    {
        var orden = Orden(TiposDeDesbloqueo.Pin, "cifrado");
        orden.Ejecutar(AccionDeEstado.EmpezarDiagnostico, Ahora);
        orden.Ejecutar(AccionDeEstado.EnviarPresupuesto, Ahora);
        orden.Ejecutar(AccionDeEstado.RechazarPresupuesto, Ahora);
        Assert.True(orden.TieneDesbloqueo);

        orden.Ejecutar(AccionDeEstado.Entregar, Ahora);

        Assert.Equal(EstadosDeReparacion.Entregado, orden.Estado);
        Assert.False(orden.TieneDesbloqueo);
        Assert.Null(orden.DesbloqueoTipo);
        Assert.Null(orden.DesbloqueoCifrado);
    }

    [Fact]
    public void Cancelar_tambien_borra_el_desbloqueo()
    {
        var orden = Orden(TiposDeDesbloqueo.Pin, "cifrado");

        orden.Ejecutar(AccionDeEstado.Cancelar, Ahora);

        Assert.Equal(EstadosDeReparacion.Cancelado, orden.Estado);
        Assert.False(orden.TieneDesbloqueo);
        Assert.Null(orden.DesbloqueoTipo);
        Assert.Null(orden.DesbloqueoCifrado);
    }

    [Theory]
    [InlineData("diagnosticando", true)]
    [InlineData("esperando_aprobacion", true)]
    [InlineData("aprobado", true)]
    [InlineData("recibido", false)]
    [InlineData("listo_para_retirar", false)]
    [InlineData("devolucion_sin_reparar", false)]
    [InlineData("entregado", false)]
    [InlineData("cancelado", false)]
    public void El_presupuesto_solo_se_edita_mientras_se_diagnostica_espera_aprobacion_o_esta_aprobado(string estado, bool editable)
    {
        var orden = OrdenesDePrueba.En(Orden(), estado, Ahora);

        Assert.Equal(editable, orden.PresupuestoEditable);
    }
}
