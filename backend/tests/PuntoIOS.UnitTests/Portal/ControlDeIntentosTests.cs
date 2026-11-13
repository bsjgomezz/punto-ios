using PuntoIOS.Application.Features.Portal;
using PuntoIOS.Application.Features.Portal.Puertos;
using PuntoIOS.Infrastructure.Portal;
using PuntoIOS.UnitTests.Identidad;

namespace PuntoIOS.UnitTests.Portal;

public class ControlDeIntentosTests
{
    private const string IpA = "203.0.113.10";
    private const string IpB = "198.51.100.20";

    private static readonly DateTimeOffset Inicio = new(2026, 11, 12, 10, 0, 0, TimeSpan.Zero);

    private readonly RelojFijo _reloj = new(Inicio);

    /// <summary>Con los valores por defecto (5 por IP, 20 por código, bloqueo al 3.º inválido).</summary>
    private ControlDeIntentosEnMemoria Crear(PortalOptions? opciones = null) => new(opciones ?? new PortalOptions(), _reloj);

    /// <summary>Cupos altos para probar solo el bloqueo (consultar si está bloqueada también cuenta para el cupo).</summary>
    private ControlDeIntentosEnMemoria CrearSoloBloqueo() =>
        Crear(new PortalOptions { ConsultasPorMinutoPorIp = 1000, ConsultasPorMinutoPorCodigo = 1000 });

    private void Avanzar(TimeSpan tiempo) => _reloj.Ahora += tiempo;

    private static void FallarVeces(ControlDeIntentosEnMemoria control, string ip, int veces)
    {
        for (var i = 0; i < veces; i++)
        {
            control.RegistrarCodigoInvalido(ip);
        }
    }

    private static void AssertBloqueada(DecisionDelControl decision, int segundos)
    {
        Assert.False(decision.Permitida);
        Assert.Equal(MotivoDeRechazo.Bloqueado, decision.Motivo);
        Assert.Equal(segundos, decision.ReintentarEnSegundos);
    }

    [Fact]
    public void Los_valores_por_defecto_son_los_acordados()
    {
        var opciones = new PortalOptions();

        Assert.Equal(5, opciones.ConsultasPorMinutoPorIp);
        Assert.Equal(20, opciones.ConsultasPorMinutoPorCodigo);
        Assert.Equal(3, opciones.IntentosInvalidosParaBloquear);
        Assert.Equal("Portal", PortalOptions.Seccion);
    }

    [Fact]
    public void La_sexta_consulta_de_una_ip_en_el_mismo_minuto_se_rechaza_y_al_minuto_siguiente_vuelve_a_permitirse()
    {
        var control = Crear();
        for (var i = 0; i < 5; i++)
        {
            Assert.True(control.AdmitirConsulta(IpA).Permitida);
            Avanzar(TimeSpan.FromSeconds(10));
        }

        // Pasaron 50 segundos desde la primera consulta: faltan 10 para que arranque otra ventana.
        var sexta = control.AdmitirConsulta(IpA);
        Assert.False(sexta.Permitida);
        Assert.Equal(MotivoDeRechazo.Cupo, sexta.Motivo);
        Assert.Equal(10, sexta.ReintentarEnSegundos);

        Avanzar(TimeSpan.FromSeconds(10));
        Assert.True(control.AdmitirConsulta(IpA).Permitida);
    }

    [Fact]
    public void Las_consultas_rechazadas_por_cupo_no_suman_fallas()
    {
        var control = Crear();
        for (var i = 0; i < 20; i++)
        {
            control.AdmitirConsulta(IpA);
        }

        Avanzar(TimeSpan.FromMinutes(1));

        Assert.True(control.AdmitirConsulta(IpA).Permitida);
    }

    [Fact]
    public void El_cupo_por_codigo_rechaza_la_consulta_21_del_minuto_sin_importar_la_ip()
    {
        var control = Crear();
        for (var i = 0; i < 20; i++)
        {
            Assert.True(control.AdmitirConsultaDeCodigo("huella-1").Permitida);
        }

        var rechazada = control.AdmitirConsultaDeCodigo("huella-1");
        Assert.False(rechazada.Permitida);
        Assert.Equal(MotivoDeRechazo.Cupo, rechazada.Motivo);
        Assert.Equal(60, rechazada.ReintentarEnSegundos);

        // Otro código tiene su propio cupo, y al minuto siguiente el primero vuelve a estar disponible.
        Assert.True(control.AdmitirConsultaDeCodigo("huella-2").Permitida);
        Avanzar(TimeSpan.FromMinutes(1));
        Assert.True(control.AdmitirConsultaDeCodigo("huella-1").Permitida);
    }

    [Fact]
    public void Dos_codigos_invalidos_no_bloquean_y_el_tercero_bloquea_un_minuto()
    {
        var control = CrearSoloBloqueo();

        FallarVeces(control, IpA, 2);
        Assert.True(control.AdmitirConsulta(IpA).Permitida);

        control.RegistrarCodigoInvalido(IpA);
        AssertBloqueada(control.AdmitirConsulta(IpA), 60);
    }

    [Fact]
    public void El_bloqueo_es_progresivo_1_5_15_y_60_minutos()
    {
        var control = CrearSoloBloqueo();
        FallarVeces(control, IpA, 3);
        AssertBloqueada(control.AdmitirConsulta(IpA), 60);

        var esperados = new[] { 5, 15, 60, 60 };
        var bloqueoAnterior = TimeSpan.FromMinutes(1);
        foreach (var minutos in esperados)
        {
            Avanzar(bloqueoAnterior);
            control.RegistrarCodigoInvalido(IpA);
            AssertBloqueada(control.AdmitirConsulta(IpA), minutos * 60);
            bloqueoAnterior = TimeSpan.FromMinutes(minutos);
        }
    }

    [Fact]
    public void El_bloqueo_vence()
    {
        var control = CrearSoloBloqueo();
        FallarVeces(control, IpA, 3);

        Avanzar(TimeSpan.FromSeconds(59));
        AssertBloqueada(control.AdmitirConsulta(IpA), 1);

        Avanzar(TimeSpan.FromSeconds(1));
        Assert.True(control.AdmitirConsulta(IpA).Permitida);
    }

    [Fact]
    public void Pasadas_24_horas_sin_fallas_el_contador_se_reinicia()
    {
        var control = CrearSoloBloqueo();
        FallarVeces(control, IpA, 2);

        Avanzar(TimeSpan.FromHours(24));
        control.RegistrarCodigoInvalido(IpA);

        // Es la primera falla de la cuenta nueva: no bloquea.
        Assert.True(control.AdmitirConsulta(IpA).Permitida);
    }

    [Fact]
    public void Antes_de_24_horas_sin_fallas_el_contador_se_conserva()
    {
        var control = CrearSoloBloqueo();
        FallarVeces(control, IpA, 2);

        Avanzar(TimeSpan.FromHours(24) - TimeSpan.FromMinutes(1));
        control.RegistrarCodigoInvalido(IpA);

        AssertBloqueada(control.AdmitirConsulta(IpA), 60);
    }

    [Fact]
    public void Mientras_esta_bloqueada_una_ip_no_suma_fallas()
    {
        var control = CrearSoloBloqueo();
        FallarVeces(control, IpA, 3);

        // Fallas durante el bloqueo: no cuentan.
        FallarVeces(control, IpA, 10);
        AssertBloqueada(control.AdmitirConsulta(IpA), 60);

        Avanzar(TimeSpan.FromMinutes(1));
        Assert.True(control.AdmitirConsulta(IpA).Permitida);

        // Es la 4.ª falla, no la 14.ª: corresponden 5 minutos.
        control.RegistrarCodigoInvalido(IpA);
        AssertBloqueada(control.AdmitirConsulta(IpA), 5 * 60);
    }

    [Fact]
    public void Las_ips_son_independientes()
    {
        var control = Crear();
        FallarVeces(control, IpA, 3);
        AssertBloqueada(control.AdmitirConsulta(IpA), 60);

        for (var i = 0; i < 5; i++)
        {
            Assert.True(control.AdmitirConsulta(IpB).Permitida);
        }

        Assert.False(control.AdmitirConsulta(IpB).Permitida);
        Assert.Equal(MotivoDeRechazo.Bloqueado, control.AdmitirConsulta(IpA).Motivo);
    }

    [Fact]
    public void Un_acierto_no_reinicia_el_contador_de_fallas()
    {
        var control = CrearSoloBloqueo();
        FallarVeces(control, IpA, 2);

        // Consultas con un código válido en el medio: pasan los controles, pero no borran las fallas.
        for (var i = 0; i < 3; i++)
        {
            Assert.True(control.AdmitirConsulta(IpA).Permitida);
            Assert.True(control.AdmitirConsultaDeCodigo("huella-valida").Permitida);
        }

        control.RegistrarCodigoInvalido(IpA);
        AssertBloqueada(control.AdmitirConsulta(IpA), 60);
    }

    [Fact]
    public void Un_umbral_configurado_cambia_cuando_bloquea()
    {
        var control = Crear(new PortalOptions { ConsultasPorMinutoPorIp = 1000, IntentosInvalidosParaBloquear = 5 });

        FallarVeces(control, IpA, 4);
        Assert.True(control.AdmitirConsulta(IpA).Permitida);

        control.RegistrarCodigoInvalido(IpA);
        AssertBloqueada(control.AdmitirConsulta(IpA), 60);
    }

    [Fact]
    public void El_barrido_quita_las_entradas_vencidas_y_conserva_las_vigentes()
    {
        var control = CrearSoloBloqueo();
        control.AdmitirConsulta(IpA);
        control.AdmitirConsultaDeCodigo("huella-1");
        FallarVeces(control, IpB, 3); // bloqueada 1 minuto, con fallas por 24 horas
        Assert.Equal(3, control.EntradasEnMemoria);

        // Ventanas en curso: no se barre nada.
        control.BarrerVencidas();
        Assert.Equal(3, control.EntradasEnMemoria);

        // Venció el minuto: se van la IP sin fallas y el código; la IP con fallas recientes queda.
        Avanzar(TimeSpan.FromMinutes(2));
        control.BarrerVencidas();
        Assert.Equal(1, control.EntradasEnMemoria);

        // 24 horas sin fallas: también se va.
        Avanzar(TimeSpan.FromHours(24));
        control.BarrerVencidas();
        Assert.Equal(0, control.EntradasEnMemoria);

        // Después del barrido todo sigue funcionando (se crean entradas nuevas).
        Assert.True(control.AdmitirConsulta(IpB).Permitida);
    }

    [Fact]
    public void El_barrido_automatico_libera_memoria_sin_llamarlo_a_mano()
    {
        var control = Crear();
        for (var i = 0; i < 500; i++)
        {
            control.AdmitirConsulta($"10.0.{i / 256}.{i % 256}");
        }

        Avanzar(TimeSpan.FromMinutes(2));
        for (var i = 0; i < 500; i++)
        {
            control.AdmitirConsulta(IpA);
        }

        // Cada 1000 llamadas se barre: quedan solo las entradas posteriores al barrido.
        Assert.True(control.EntradasEnMemoria <= 2, $"Quedaron {control.EntradasEnMemoria} entradas.");
    }

    [Fact]
    public void Con_consultas_concurrentes_el_cupo_se_respeta_exactamente()
    {
        var control = Crear(new PortalOptions { ConsultasPorMinutoPorIp = 100 });
        var permitidas = 0;

        Parallel.For(0, 1000, _ =>
        {
            if (control.AdmitirConsulta(IpA).Permitida)
            {
                Interlocked.Increment(ref permitidas);
            }
        });

        Assert.Equal(100, permitidas);
    }
}
