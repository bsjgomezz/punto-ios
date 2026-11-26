using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Notificaciones.ConsultarNotificaciones;
using PuntoIOS.Application.Features.Notificaciones.MarcarLeidas;
using PuntoIOS.Domain.Notificaciones;
using PuntoIOS.UnitTests.Clientes;
using PuntoIOS.UnitTests.Identidad;

namespace PuntoIOS.UnitTests.Notificaciones;

public class ConsultarYMarcarNotificacionesTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 20, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid LocalId = Guid.NewGuid();
    private static readonly Guid Yo = Guid.NewGuid();
    private static readonly Guid Otro = Guid.NewGuid();

    private readonly NotificacionRepoEnMemoria _repo = new();
    private readonly RelojFijo _reloj = new(Ahora.AddHours(1));

    private Notificacion Agregar(Guid usuarioId, int minutos)
    {
        var notificacion = Notificacion.Crear(
            LocalId, usuarioId, TiposDeNotificacion.EstadoCambiado, $"Aviso {minutos}", "Texto", "/reparaciones/x",
            Guid.NewGuid(), Ahora.AddMinutes(minutos));
        _repo.Agregar(notificacion);
        return notificacion;
    }

    [Fact]
    public async Task El_listado_trae_solo_las_mias_de_la_mas_nueva_a_la_mas_vieja()
    {
        Agregar(Yo, 1);
        Agregar(Otro, 2);
        var leida = Agregar(Yo, 3);
        leida.MarcarLeida(Ahora);
        Agregar(Yo, 5);

        var todas = await new ListarNotificacionesHandler(_repo, new UsuarioFijo(Yo)).HandleAsync(false, new PageRequest(), default);
        var noLeidas = await new ListarNotificacionesHandler(_repo, new UsuarioFijo(Yo)).HandleAsync(true, new PageRequest(), default);
        var cantidad = await new ContarNotificacionesNoLeidasHandler(_repo, new UsuarioFijo(Yo)).HandleAsync(default);

        Assert.Equal(["Aviso 5", "Aviso 3", "Aviso 1"], todas.Items.Select(n => n.Titulo));
        Assert.Equal(["Aviso 5", "Aviso 1"], noLeidas.Items.Select(n => n.Titulo));
        Assert.Equal(2, cantidad.Cantidad);
    }

    [Fact]
    public async Task El_tamano_de_pagina_no_pasa_de_50()
    {
        for (var i = 0; i < 60; i++)
        {
            Agregar(Yo, i);
        }

        var pagina = await new ListarNotificacionesHandler(_repo, new UsuarioFijo(Yo))
            .HandleAsync(false, new PageRequest(1, 100), default);

        Assert.Equal(ListarNotificacionesHandler.MaximoPorPagina, pagina.PageSize);
        Assert.Equal(50, pagina.Items.Count);
        Assert.Equal(60, pagina.TotalCount);
        Assert.Equal(2, pagina.TotalPages);
    }

    [Fact]
    public async Task Marcar_una_es_idempotente_y_una_ajena_es_igual_que_una_inexistente()
    {
        var mia = Agregar(Yo, 1);
        var ajena = Agregar(Otro, 2);
        var handler = new MarcarNotificacionLeidaHandler(_repo, new UsuarioFijo(Yo), _reloj);

        var primera = await handler.HandleAsync(mia.Id, default);
        _reloj.Ahora = Ahora.AddHours(2);
        var segunda = await handler.HandleAsync(mia.Id, default);
        var deOtro = await handler.HandleAsync(ajena.Id, default);
        var inexistente = await handler.HandleAsync(Guid.NewGuid(), default);

        Assert.Equal(Ahora.AddHours(1), primera.Valor!.LeidaEn);
        Assert.Equal(primera.Valor, segunda.Valor);
        Assert.Equal(1, _repo.Guardados);
        Assert.Same(deOtro.Error, inexistente.Error);
        Assert.Equal(MarcarNotificacionLeidaHandler.NotificacionInexistente, deOtro.Error!.Codigo);
        Assert.Null(ajena.LeidaEn);
    }

    [Fact]
    public async Task Marcar_todas_marca_solo_las_no_leidas_mias()
    {
        Agregar(Yo, 1);
        Agregar(Yo, 2).MarcarLeida(Ahora);
        Agregar(Yo, 3);
        var ajena = Agregar(Otro, 4);
        var handler = new MarcarTodasLeidasHandler(_repo, new UsuarioFijo(Yo), _reloj);

        var primera = await handler.HandleAsync(default);
        var segunda = await handler.HandleAsync(default);

        Assert.Equal(2, primera.Marcadas);
        Assert.Equal(0, segunda.Marcadas);
        Assert.Null(ajena.LeidaEn);
        Assert.Equal(0, (await new ContarNotificacionesNoLeidasHandler(_repo, new UsuarioFijo(Yo)).HandleAsync(default)).Cantidad);
    }
}
