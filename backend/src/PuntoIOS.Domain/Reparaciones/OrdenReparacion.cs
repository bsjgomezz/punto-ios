using PuntoIOS.Domain.Auditoria;

namespace PuntoIOS.Domain.Reparaciones;

/// <summary>
/// Orden de reparación: un equipo de un cliente que entra al taller. El número es correlativo y lo asigna la base.
/// El código de desbloqueo se guarda cifrado (lo cifra la capa de aplicación) y se borra al entregar el equipo o al
/// cancelar la orden.
/// </summary>
public sealed class OrdenReparacion
{
    public const int LargoMaximoProblema = 2000;
    public const int LargoMaximoOtroTipo = 200;
    public const int LargoMaximoTextoTecnico = 2000;
    public const int LargoMaximoComponenteAfectado = 60;
    public const int MaximoComponentesAfectados = 20;

    /// <summary>Tope del monto cobrado al entregar: entra cómodo en numeric(12,2).</summary>
    public const decimal MontoCobradoMaximo = 99_999_999.99m;

    /// <summary>Largo mínimo del informe de "No realizarlo" (lo lee el cliente en el portal).</summary>
    public const int LargoMinimoInformeNoRealizado = 10;

    /// <summary>Largo máximo del informe de "No realizarlo".</summary>
    public const int LargoMaximoInformeNoRealizado = 2000;

    private OrdenReparacion()
    {
    }

    public Guid Id { get; private set; }

    public Guid LocalId { get; private set; }

    /// <summary>Número correlativo para el ticket ("orden 25"). Lo genera una secuencia de PostgreSQL al guardar.</summary>
    public long Numero { get; private set; }

    public Guid ClienteId { get; private set; }

    public Guid DispositivoId { get; private set; }

    /// <summary>Lo que cuenta el cliente, con sus palabras.</summary>
    public string ProblemaInformado { get; private set; } = string.Empty;

    public List<string> TiposReparacion { get; private set; } = [];

    public string? OtroTipoDescripcion { get; private set; }

    public Guid? TecnicoUsuarioId { get; private set; }

    /// <summary>
    /// Fecha orientativa: se calcula con lo que cuenta el cliente y puede cambiar si al revisar el equipo
    /// aparecen otros problemas (por ejemplo, si llegó sin encender).
    /// </summary>
    public DateOnly? FechaEstimadaEntrega { get; private set; }

    public string Estado { get; private set; } = EstadosDeReparacion.Recibido;

    public string? DesbloqueoTipo { get; private set; }

    public string? DesbloqueoCifrado { get; private set; }

    public Guid? CreadoPorUsuarioId { get; private set; }

    public DateTimeOffset CreadoEn { get; private set; }

    /// <summary>Ítems revisados al recibir el equipo (los no revisados no figuran).</summary>
    public List<ItemChecklist> ChecklistItems { get; private set; } = [];

    /// <summary>Salud de la batería en % (0 a 100), si se pudo ver.</summary>
    public int? SaludBateria { get; private set; }

    public string? NotasChecklist { get; private set; }

    /// <summary>Pruebas que se le hicieron al equipo. Lo completa quien trabaja en la reparación.</summary>
    public string? Pruebas { get; private set; }

    /// <summary>Lo que se determinó al revisar el equipo.</summary>
    public string? Diagnostico { get; private set; }

    /// <summary>Mediciones tomadas (voltajes, consumos, etc.).</summary>
    public string? Mediciones { get; private set; }

    /// <summary>
    /// Etiquetas libres de los componentes afectados ("Pantalla", "Conector de carga", "IC de carga").
    /// No es un catálogo fijo: las escribe quien repara. Sin repetidos y en el orden en que se cargaron.
    /// </summary>
    public List<string> ComponentesAfectados { get; private set; } = [];

    /// <summary>Lo que se hizo para repararlo. Lo completa quien trabaja en la reparación.</summary>
    public string? TrabajoRealizado { get; private set; }

    /// <summary>
    /// Notas privadas del taller. NUNCA se expone en el portal público de seguimiento del cliente (S18) ni en
    /// ningún otro DTO de cara al cliente — si en el futuro agregás un DTO público para una orden, no incluyas este campo.
    /// </summary>
    public string? NotasInternas { get; private set; }

    /// <summary>Código de garantía elegido al entregar (ver <see cref="OpcionesDeGarantia"/>). Null hasta entregar.</summary>
    public string? GarantiaCodigo { get; private set; }

    /// <summary>Duración de la garantía en días, grabada al entregar (snapshot). Null si no tiene garantía o no se entregó.</summary>
    public int? GarantiaDias { get; private set; }

    /// <summary>Fecha de vencimiento de la garantía, ya calculada al entregar (snapshot). Null si no tiene garantía o no se entregó.</summary>
    public DateOnly? GarantiaVenceEn { get; private set; }

    /// <summary>Monto cobrado al entregar. Null hasta entregar.</summary>
    public decimal? MontoCobrado { get; private set; }

    /// <summary>Método de pago del cobro al entregar (ver <see cref="MetodosDePago"/>). Null hasta entregar.</summary>
    public string? MetodoPago { get; private set; }

    /// <summary>Momento en que se registró la entrega (cobro y garantía). Null hasta entregar.</summary>
    public DateTimeOffset? EntregadoEn { get; private set; }

    /// <summary>
    /// Id del cobro de la entrega en el libro de dinero desde que se deshizo una; null = el de la orden. Un movimiento del libro
    /// nunca se borra, así que cada entrega nueva necesita el suyo.
    /// </summary>
    public Guid? CobroId { get; private set; }

    /// <summary>El id con el que el cobro de la entrega (el vigente o el próximo) figura en el libro.</summary>
    public Guid OrigenDelCobro => CobroId ?? Id;

    /// <summary>
    /// Informe del técnico al elegir "No realizarlo" (no hay solución). Lo ve el cliente en el portal junto a una disculpa
    /// (S23.3), así que NO es una nota interna. Null si la orden nunca pasó por "No realizarlo".
    /// </summary>
    public string? InformeNoRealizado { get; private set; }

    /// <summary>
    /// Desde cuándo corre el plazo de retiro de 30 días (hora del servidor): se graba al entrar a "listo para retirar" o
    /// "devolución sin reparar" y se borra al salir de esos estados (también al entregar). Null en cualquier otro estado.
    /// </summary>
    public DateTimeOffset? PlazoRetiroDesde { get; private set; }

    /// <summary>
    /// Cuándo se avisó por primera vez que venció el plazo de retiro (S23.5). Evita avisos repetidos; se borra junto con
    /// <see cref="PlazoRetiroDesde"/> al salir de "listo para retirar" o "devolución sin reparar" (por ejemplo al entregar).
    /// </summary>
    public DateTimeOffset? PlazoVencidoNotificadoEn { get; private set; }

    /// <summary>Datos del formulario público si la orden nació de un pedido web (S23.4); null si se cargó en el local.</summary>
    public SolicitudWeb? SolicitudWeb { get; private set; }

    public bool TieneDesbloqueo => DesbloqueoCifrado is not null;

    /// <summary>
    /// El presupuesto se puede armar, enviar o eliminar solo mientras se diagnostica, se espera la aprobación o está
    /// aprobado. Listo para retirar, devolución sin reparar, entregado y cancelado ya no se presupuestan; recibido y a la
    /// espera de recibir, todavía no (primero hay que empezar a diagnosticar).
    /// </summary>
    public bool PresupuestoEditable => Estado is EstadosDeReparacion.Diagnosticando
        or EstadosDeReparacion.EsperandoAprobacion
        or EstadosDeReparacion.Aprobado;

    /// <summary>Se pueden quitar fotos mientras la orden no está terminada (ni entregada ni cancelada).</summary>
    public bool FotosEditables => Estado is not (EstadosDeReparacion.Entregado or EstadosDeReparacion.Cancelado);

    /// <summary>Llegó sin encender: no se puede determinar la falla completa ni una fecha estimada.</summary>
    public bool NoEnciende => ChecklistItems.Any(i => i.Codigo == ItemsDeChecklist.Enciende && !i.Valor);

    public static OrdenReparacion Recibir(
        Guid localId,
        Guid clienteId,
        Guid dispositivoId,
        string problemaInformado,
        IEnumerable<string> tiposReparacion,
        string? otroTipoDescripcion,
        Guid? tecnicoUsuarioId,
        DateOnly? fechaEstimadaEntrega,
        string? desbloqueoTipo,
        string? desbloqueoCifrado,
        Guid? creadoPorUsuarioId,
        DateTimeOffset ahora,
        ChecklistIngreso? checklist = null)
    {
        if (string.IsNullOrWhiteSpace(problemaInformado))
        {
            throw new ArgumentException("El problema informado es obligatorio.", nameof(problemaInformado));
        }

        var tipos = tiposReparacion.Distinct().ToList();
        if (tipos.Count == 0 || tipos.Any(t => !TiposDeReparacion.Catalogo.ContainsKey(t)))
        {
            throw new ArgumentException("Hay que indicar al menos un tipo de reparación válido.", nameof(tiposReparacion));
        }

        var otro = string.IsNullOrWhiteSpace(otroTipoDescripcion) ? null : otroTipoDescripcion.Trim();
        if (tipos.Contains(TiposDeReparacion.Otro) && otro is null)
        {
            throw new ArgumentException("Falta describir el otro tipo de reparación.", nameof(otroTipoDescripcion));
        }

        if ((desbloqueoTipo is null) != (desbloqueoCifrado is null)
            || (desbloqueoTipo is not null && !TiposDeDesbloqueo.Todos.Contains(desbloqueoTipo)))
        {
            throw new ArgumentException("El desbloqueo no es válido.", nameof(desbloqueoTipo));
        }

        var items = checklist?.Items.ToList() ?? [];
        if (items.Any(i => !ItemsDeChecklist.Existe(i.Codigo)) || items.Select(i => i.Codigo).Distinct().Count() != items.Count)
        {
            throw new ArgumentException("El checklist tiene ítems inválidos o repetidos.", nameof(checklist));
        }

        if (checklist?.SaludBateria is < 0 or > 100)
        {
            throw new ArgumentException("La salud de la batería va de 0 a 100.", nameof(checklist));
        }

        var notas = checklist?.Notas?.Trim() is { Length: > 0 } texto ? texto : null;
        if (notas?.Length > ItemsDeChecklist.LargoMaximoNotas)
        {
            throw new ArgumentException("Las notas del checklist son demasiado largas.", nameof(checklist));
        }

        var noEnciende = items.Any(i => i.Codigo == ItemsDeChecklist.Enciende && !i.Valor);
        if (noEnciende && fechaEstimadaEntrega is not null)
        {
            throw new ArgumentException(ItemsDeChecklist.RazonSinFecha, nameof(fechaEstimadaEntrega));
        }

        return new OrdenReparacion
        {
            Id = Guid.CreateVersion7(),
            LocalId = localId,
            ClienteId = clienteId,
            DispositivoId = dispositivoId,
            ProblemaInformado = problemaInformado.Trim(),
            TiposReparacion = tipos,
            OtroTipoDescripcion = tipos.Contains(TiposDeReparacion.Otro) ? otro : null,
            TecnicoUsuarioId = tecnicoUsuarioId,
            FechaEstimadaEntrega = fechaEstimadaEntrega,
            Estado = EstadosDeReparacion.Recibido,
            DesbloqueoTipo = desbloqueoTipo,
            DesbloqueoCifrado = desbloqueoCifrado,
            CreadoPorUsuarioId = creadoPorUsuarioId,
            CreadoEn = ahora,
            ChecklistItems = items,
            SaludBateria = checklist?.SaludBateria,
            NotasChecklist = notas,
        };
    }

    /// <summary>
    /// Orden de un pedido hecho desde la web ("Solicitá tu reparación", S23.4): nace "a la espera de recibir" hasta que el
    /// equipo llega al local y Recepción lo marca recibido. Sin técnico, fecha estimada, desbloqueo ni checklist (eso se
    /// carga al recibirlo). El tipo de reparación queda en "diagnóstico".
    /// </summary>
    public static OrdenReparacion PendienteDeRecepcion(
        Guid localId,
        Guid clienteId,
        Guid dispositivoId,
        string problemaInformado,
        DateTimeOffset ahora,
        SolicitudWeb? solicitudWeb = null)
    {
        var orden = Recibir(
            localId, clienteId, dispositivoId, problemaInformado, [TiposDeReparacion.Diagnostico], null, null, null, null, null,
            null, ahora);
        orden.Estado = EstadosDeReparacion.EsperandoRecepcion;
        orden.SolicitudWeb = solicitudWeb;
        return orden;
    }

    /// <summary>
    /// Pasa la orden a otro estado si la transición está permitida (<see cref="MaquinaDeEstados"/>). Mantiene el plazo de
    /// retiro (<see cref="PlazoRetiroDesde"/>) con <paramref name="ahora"/>, la hora del servidor. Al entregar el equipo o
    /// cancelar la orden se borra el código de desbloqueo: ya no hace falta. Quién y cuándo lo registra la auditoría. Las acciones con datos propios ("No
    /// realizarlo" con su informe, la entrega con su cobro) validan esos datos antes de llamar acá.
    /// </summary>
    public void CambiarEstado(string nuevoEstado, DateTimeOffset ahora)
    {
        if (nuevoEstado is null || !EstadosDeReparacion.Catalogo.ContainsKey(nuevoEstado))
        {
            throw new ArgumentException("El estado no existe.", nameof(nuevoEstado));
        }

        if (!MaquinaDeEstados.PuedeTransicionar(Estado, nuevoEstado))
        {
            throw new ArgumentException($"No se puede pasar de \"{Estado}\" a \"{nuevoEstado}\".", nameof(nuevoEstado));
        }

        AplicarEstado(nuevoEstado, ahora);
        if (nuevoEstado is EstadosDeReparacion.Entregado or EstadosDeReparacion.Cancelado)
        {
            BorrarDesbloqueo();
        }
    }

    /// <summary>
    /// Hace una acción sin datos propios (recibir, empezar a diagnosticar, enviar el presupuesto, terminar, cancelar):
    /// valida que se pueda desde el estado actual (<see cref="MaquinaDeEstados.Acciones"/>) y cambia el estado. "No
    /// realizarlo" tiene su propio método (<see cref="NoRealizar"/>, por el informe); la respuesta al presupuesto y la
    /// entrega pasan por acá después de registrar sus datos.
    /// </summary>
    public void Ejecutar(AccionDeEstado accion, DateTimeOffset ahora)
    {
        if (accion == AccionDeEstado.NoRealizar)
        {
            throw new ArgumentException("\"No realizarlo\" lleva informe: usá NoRealizar.", nameof(accion));
        }

        if (!MaquinaDeEstados.PuedeEjecutar(accion, Estado))
        {
            throw new ArgumentException(
                $"No se puede pasar de \"{Estado}\" a \"{MaquinaDeEstados.Destino(accion)}\".", nameof(accion));
        }

        CambiarEstado(MaquinaDeEstados.Destino(accion), ahora);
    }

    /// <summary>
    /// "No realizarlo": el técnico no encontró solución. Pasa de "diagnosticando" a "devolución sin reparar" con el informe
    /// obligatorio (de <see cref="LargoMinimoInformeNoRealizado"/> a <see cref="LargoMaximoInformeNoRealizado"/>
    /// caracteres, sin contar espacios de los bordes) que verá el cliente. Valida todo antes de tocar nada.
    /// </summary>
    public void NoRealizar(string? informe, DateTimeOffset ahora)
    {
        var texto = informe?.Trim() ?? string.Empty;
        if (texto.Length < LargoMinimoInformeNoRealizado || texto.Length > LargoMaximoInformeNoRealizado)
        {
            throw new ArgumentException(
                $"El informe es obligatorio y va de {LargoMinimoInformeNoRealizado} a {LargoMaximoInformeNoRealizado} caracteres.",
                nameof(informe));
        }

        if (Estado != EstadosDeReparacion.Diagnosticando)
        {
            throw new ArgumentException(
                $"No se puede pasar de \"{Estado}\" a \"{EstadosDeReparacion.DevolucionSinReparar}\".", nameof(informe));
        }

        CambiarEstado(EstadosDeReparacion.DevolucionSinReparar, ahora);
        InformeNoRealizado = texto;
    }

    /// <summary>
    /// Fija el estado y mantiene el plazo de retiro: entra a un estado con plazo → se graba <paramref name="ahora"/>; sale
    /// de esos estados → se borra. Pasar entre dos estados con plazo no pasa (no hay transición así), pero si pasara se
    /// conservaría la fecha original.
    /// </summary>
    private void AplicarEstado(string nuevoEstado, DateTimeOffset ahora)
    {
        var teniaPlazo = EstadosDeReparacion.ConPlazoDeRetiro.Contains(Estado);
        Estado = nuevoEstado;
        if (!EstadosDeReparacion.ConPlazoDeRetiro.Contains(nuevoEstado))
        {
            PlazoRetiroDesde = null;
            PlazoVencidoNotificadoEn = null;
        }
        else if (!teniaPlazo || PlazoRetiroDesde is null)
        {
            PlazoRetiroDesde = ahora;
        }
    }

    /// <summary>
    /// Estado al que vuelve la orden cuando se elimina la versión vigente del presupuesto, o null si no cambia.
    /// Eliminar un borrador (<paramref name="eliminada"/> sin enviar) nunca cambia el estado: el cliente no lo vio. Eliminar
    /// una versión enviada solo mueve la orden si estaba "esperando aprobación" (era lo que el cliente tenía para
    /// responder). Según la versión enviada que queda vigente (<paramref name="nuevaEnviadaVigente"/>, ya sin la
    /// eliminada): ninguna o una rechazada → diagnosticando (hay que volver a presupuestar); aprobada → aprobado; sin
    /// respuesta → queda esperando aprobación (el cliente responde esa).
    /// </summary>
    /// <summary>
    /// Marca la primera vez que se avisó del vencimiento del plazo (S23.5). Devuelve false si ya estaba marcada o si la
    /// orden no está en un estado con plazo: así dos corridas del vigilante no avisan dos veces.
    /// </summary>
    public bool MarcarPlazoVencidoNotificado(DateTimeOffset ahora)
    {
        if (PlazoVencidoNotificadoEn is not null
            || !EstadosDeReparacion.ConPlazoDeRetiro.Contains(Estado)
            || !PlazoDeRetiro.Vencido(PlazoRetiroDesde, ahora))
        {
            return false;
        }

        PlazoVencidoNotificadoEn = ahora;
        return true;
    }

    public string? EstadoTrasEliminarPresupuesto(VersionDePresupuesto eliminada, VersionDePresupuesto? nuevaEnviadaVigente)
    {
        if (!eliminada.EstaEnviada || Estado != EstadosDeReparacion.EsperandoAprobacion)
        {
            return null;
        }

        string? destino = nuevaEnviadaVigente?.RespuestaAprobada switch
        {
            true => EstadosDeReparacion.Aprobado,
            null when nuevaEnviadaVigente is not null => null,
            _ => EstadosDeReparacion.Diagnosticando,
        };
        return destino == Estado ? null : destino;
    }

    /// <summary>
    /// Aplica <see cref="EstadoTrasEliminarPresupuesto"/> y devuelve si el estado cambió. Las vueltas atrás posibles
    /// (esperando aprobación → diagnosticando o → aprobado) NO están en la tabla de transiciones: solo las puede provocar
    /// la eliminación del presupuesto, así que se aplican como transición del sistema y no aparecen como acción. Ninguno
    /// de esos destinos tiene plazo de retiro ni es "entregado", así que no hay nada más que tocar. Quién y cuándo lo
    /// registra la auditoría, igual que cualquier cambio de estado.
    /// </summary>
    public bool AjustarEstadoTrasEliminarPresupuesto(
        VersionDePresupuesto eliminada, VersionDePresupuesto? nuevaEnviadaVigente, DateTimeOffset ahora)
    {
        if (nuevaEnviadaVigente is { EstaEliminada: true } || nuevaEnviadaVigente is { EstaEnviada: false })
        {
            throw new ArgumentException(
                "La nueva versión enviada vigente no puede estar eliminada ni ser un borrador.", nameof(nuevaEnviadaVigente));
        }

        var destino = EstadoTrasEliminarPresupuesto(eliminada, nuevaEnviadaVigente);
        if (destino is null)
        {
            return false;
        }

        AplicarEstado(destino, ahora);
        return true;
    }

    /// <summary>
    /// Reemplaza los datos técnicos y devuelve únicamente los campos que realmente cambiaron.
    /// Los textos vacíos quedan en null; los componentes se recortan, se descartan los vacíos y se quitan los
    /// repetidos (queda la primera aparición). Valida todo antes de tocar nada: si algo no es válido no cambia ningún campo.
    /// En el historial, una lista de componentes vacía se registra como null (vacío).
    /// </summary>
    public IReadOnlyList<CambioDeCampo> ActualizarDatosTecnicos(
        string? pruebas,
        string? diagnostico,
        string? mediciones,
        List<string>? componentesAfectados,
        string? trabajoRealizado,
        string? notasInternas)
    {
        var pruebasNuevas = TextoTecnico(pruebas, "Las pruebas admiten", nameof(pruebas));
        var diagnosticoNuevo = TextoTecnico(diagnostico, "El diagnóstico admite", nameof(diagnostico));
        var medicionesNuevas = TextoTecnico(mediciones, "Las mediciones admiten", nameof(mediciones));
        var trabajoNuevo = TextoTecnico(trabajoRealizado, "El trabajo realizado admite", nameof(trabajoRealizado));
        var notasInternasNuevas = TextoTecnico(notasInternas, "Las notas internas admiten", nameof(notasInternas));

        var componentesNuevos = (componentesAfectados ?? [])
            .Select(VacioANulo)
            .OfType<string>()
            .Distinct()
            .ToList();
        if (componentesNuevos.Any(c => c.Length > LargoMaximoComponenteAfectado))
        {
            throw new ArgumentException(
                $"Cada componente afectado admite hasta {LargoMaximoComponenteAfectado} caracteres.", nameof(componentesAfectados));
        }

        if (componentesNuevos.Count > MaximoComponentesAfectados)
        {
            throw new ArgumentException(
                $"Se pueden cargar hasta {MaximoComponentesAfectados} componentes afectados.", nameof(componentesAfectados));
        }

        var cambios = new List<CambioDeCampo>();

        if (pruebasNuevas != Pruebas)
        {
            cambios.Add(new CambioDeCampo("pruebas", Pruebas, pruebasNuevas));
            Pruebas = pruebasNuevas;
        }

        if (diagnosticoNuevo != Diagnostico)
        {
            cambios.Add(new CambioDeCampo("diagnostico", Diagnostico, diagnosticoNuevo));
            Diagnostico = diagnosticoNuevo;
        }

        if (medicionesNuevas != Mediciones)
        {
            cambios.Add(new CambioDeCampo("mediciones", Mediciones, medicionesNuevas));
            Mediciones = medicionesNuevas;
        }

        if (!componentesNuevos.SequenceEqual(ComponentesAfectados))
        {
            cambios.Add(new CambioDeCampo(
                "componentes_afectados", UnirComponentes(ComponentesAfectados), UnirComponentes(componentesNuevos)));
            ComponentesAfectados = componentesNuevos;
        }

        if (trabajoNuevo != TrabajoRealizado)
        {
            cambios.Add(new CambioDeCampo("trabajo_realizado", TrabajoRealizado, trabajoNuevo));
            TrabajoRealizado = trabajoNuevo;
        }

        if (notasInternasNuevas != NotasInternas)
        {
            cambios.Add(new CambioDeCampo("notas_internas", NotasInternas, notasInternasNuevas));
            NotasInternas = notasInternasNuevas;
        }

        return cambios;
    }

    /// <summary>
    /// Registra la garantía elegida y el cobro al entregar el equipo. Valida todo antes de tocar nada: si algo no es
    /// válido no cambia ningún campo. No cambia el estado de la orden — eso lo hace quien llama, DESPUÉS, con
    /// <see cref="CambiarEstado"/> (las reglas dependen del estado actual):
    /// <list type="bullet">
    /// <item>Listo para retirar (reparado): garantía, monto (0 o más) y método de pago obligatorios.</item>
    /// <item>Devolución sin reparar: sin garantía (se acepta null o "sin garantía"; cualquier otra se rechaza) y el cobro
    /// es opcional: sin monto no va método; con monto (p. ej. el cargo de revisión), el método es obligatorio.</item>
    /// </list>
    /// </summary>
    public void RegistrarEntrega(string? garantiaCodigo, decimal? montoCobrado, string? metodoPago, DateTimeOffset ahora)
    {
        var devolucion = Estado == EstadosDeReparacion.DevolucionSinReparar;
        if (devolucion)
        {
            if (garantiaCodigo is not null && garantiaCodigo != OpcionesDeGarantia.SinGarantia)
            {
                throw new ArgumentException("Un equipo devuelto sin reparar no lleva garantía.", nameof(garantiaCodigo));
            }

            garantiaCodigo = OpcionesDeGarantia.SinGarantia;
            if (montoCobrado is null && metodoPago is not null)
            {
                throw new ArgumentException("Sin monto cobrado no va método de pago.", nameof(metodoPago));
            }
        }
        else if (garantiaCodigo is null || !OpcionesDeGarantia.Catalogo.ContainsKey(garantiaCodigo))
        {
            throw new ArgumentException("La garantía elegida no existe.", nameof(garantiaCodigo));
        }

        if (montoCobrado is null && !devolucion)
        {
            throw new ArgumentException("El monto cobrado es obligatorio.", nameof(montoCobrado));
        }

        if (montoCobrado is not null && (metodoPago is null || !MetodosDePago.Catalogo.ContainsKey(metodoPago)))
        {
            throw new ArgumentException("El método de pago no existe.", nameof(metodoPago));
        }

        if (montoCobrado is { } monto && (monto < 0 || monto > MontoCobradoMaximo || decimal.Round(monto, 2) != monto))
        {
            throw new ArgumentException("El monto cobrado no es válido.", nameof(montoCobrado));
        }

        var dias = OpcionesDeGarantia.Duraciones[garantiaCodigo];
        GarantiaCodigo = garantiaCodigo;
        GarantiaDias = dias;
        GarantiaVenceEn = OpcionesDeGarantia.VenceEn(dias, ahora);
        MontoCobrado = montoCobrado;
        MetodoPago = montoCobrado is null ? null : metodoPago;
        EntregadoEn = ahora;
    }

    /// <summary>
    /// Deshace la entrega: la orden vuelve a esperar el retiro, sin garantía ni cobro y con un plazo nuevo desde
    /// <paramref name="ahora"/>. <paramref name="devolucion"/>: se había devuelto sin reparar. El código de desbloqueo ya se borró y
    /// los repuestos usados siguen usados. El próximo cobro va al libro con otro id. Es una transición del sistema: no está en
    /// <see cref="MaquinaDeEstados"/>. Lanza <see cref="InvalidOperationException"/> si no está entregada.
    /// </summary>
    public void DeshacerEntrega(bool devolucion, DateTimeOffset ahora)
    {
        if (Estado != EstadosDeReparacion.Entregado)
        {
            throw new InvalidOperationException("Solo se deshace la entrega de una orden entregada.");
        }

        AplicarEstado(devolucion ? EstadosDeReparacion.DevolucionSinReparar : EstadosDeReparacion.ListoParaRetirar, ahora);
        GarantiaCodigo = null;
        GarantiaDias = null;
        GarantiaVenceEn = null;
        MontoCobrado = null;
        MetodoPago = null;
        EntregadoEn = null;
        CobroId = Guid.CreateVersion7();
    }

    /// <summary>Borra el código de desbloqueo. Se llama al entregar el equipo o cancelar la orden.</summary>
    public void BorrarDesbloqueo()
    {
        DesbloqueoTipo = null;
        DesbloqueoCifrado = null;
    }

    private static string? TextoTecnico(string? valor, string inicioDelMensaje, string parametro)
    {
        var texto = VacioANulo(valor);
        if (texto?.Length > LargoMaximoTextoTecnico)
        {
            throw new ArgumentException($"{inicioDelMensaje} hasta {LargoMaximoTextoTecnico} caracteres.", parametro);
        }

        return texto;
    }

    /// <summary>Texto para el historial: "Pantalla, Conector de carga", o null si no hay ninguno.</summary>
    private static string? UnirComponentes(List<string> componentes) =>
        componentes.Count == 0 ? null : string.Join(", ", componentes);

    private static string? VacioANulo(string? valor) => string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();
}
