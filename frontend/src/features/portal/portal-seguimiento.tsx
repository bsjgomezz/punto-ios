"use client";

import { useCallback, useEffect, useRef, useState, type ReactNode } from "react";
import { ComentarioDe } from "@/features/comentarios/comentar";
import { EntradaSuelta } from "@/features/comentarios/entrada-suelta";
import {
  useFuenteDelPortal,
  useMisComentarios,
  type ComentariosDelCliente,
  type FuenteDeComentarios,
} from "@/features/comentarios/use-mis-comentarios";
import {
  AVISO_FECHA_ESTIMADA,
  formatearFecha,
  nombreDeEstado,
  nombreDeTipo,
  nombreDeTipoItemPresupuesto,
} from "@/features/reparaciones/api";
import { ApiError } from "@/lib/api/client";
import { linkDeWhatsApp } from "@/lib/whatsapp";
import {
  AVISO_RECHAZO_30_DIAS,
  TEXTO_RECHAZO_CLIENTE,
  TEXTO_SIN_SOLUCION,
  avisoDePlazoDevolucion,
  avisoDePlazoListo,
  avisoDePlazoVencido,
  consultarPortal,
  convieneActualizarTrasResponder,
  enlaceDeRepuestoMasBarato,
  esCodigoInvalido,
  esCodigoInvalidoAlResponder,
  formatearFechaPlazo,
  formatearMontoPortal,
  MENSAJE_CODIGO_INVALIDO,
  mensajeDeErrorDelPortal,
  mensajeDeErrorDeRespuesta,
  responderPresupuestoPortal,
  textoDeEstadoParaCliente,
  type EquipoPortal,
  type PortalData,
  type PresupuestoPortal,
  type ReparacionPortal,
} from "./api";

type Estado = { tipo: "cargando" } | { tipo: "error"; error: unknown } | { tipo: "listo"; datos: PortalData };

/** Estado de la respuesta al presupuesto de UNA reparación (se guarda por número de orden). */
type EstadoRespuesta =
  | { tipo: "confirmando"; aprobado: boolean }
  | { tipo: "enviando"; aprobado: boolean }
  | { tipo: "exito"; aprobado: boolean }
  | { tipo: "error"; error: unknown }
  | { tipo: "actualizando" }
  | { tipo: "errorAlActualizar"; error: unknown };

type AccionesRespuesta = {
  pedirConfirmacion: (numeroOrden: number, aprobado: boolean) => void;
  cancelar: (numeroOrden: number) => void;
  confirmar: (numeroOrden: number, versionPresupuesto: number, aprobado: boolean) => void;
  actualizar: (numeroOrden: number) => void;
};

/** Tras estos errores aprobar/rechazar ya no tiene sentido hasta ver la información nueva. */
function bloqueaLaRespuesta(error: unknown): boolean {
  return convieneActualizarTrasResponder(error) || esCodigoInvalidoAlResponder(error);
}

/** Para fechas con hora (ISO): se muestran en la zona horaria del celular del cliente. */
const formatoFechaLarga = new Intl.DateTimeFormat("es-AR", { dateStyle: "long" });

function FechaIso({ valor }: { valor: string }) {
  return <time dateTime={valor}>{formatoFechaLarga.format(new Date(valor))}</time>;
}

function FechaDia({ valor }: { valor: string }) {
  return <time dateTime={valor}>{formatearFecha(valor)}</time>;
}

function IconoWhatsApp() {
  return (
    <svg aria-hidden="true" viewBox="0 0 24 24" width="18" height="18" fill="currentColor">
      <path d="M12 2a10 10 0 0 0-8.6 15.1L2 22l5-1.3A10 10 0 1 0 12 2Zm0 18.2c-1.5 0-3-.4-4.3-1.2l-.3-.2-3 .8.8-2.9-.2-.3A8.2 8.2 0 1 1 12 20.2Zm4.5-6.1c-.2-.1-1.5-.7-1.7-.8-.2-.1-.4-.1-.6.1l-.8 1c-.1.2-.3.2-.5.1a6.7 6.7 0 0 1-3.3-2.9c-.2-.4.2-.4.7-1.3.1-.2 0-.3 0-.4l-.8-1.8c-.2-.5-.4-.4-.6-.4h-.5a1 1 0 0 0-.7.3 3 3 0 0 0-.9 2.2 5.2 5.2 0 0 0 1.1 2.8 11.9 11.9 0 0 0 4.6 4c1.7.7 2.3.8 3.2.6.5-.1 1.5-.6 1.8-1.2.2-.6.2-1.1.1-1.2l-.5-.3Z" />
    </svg>
  );
}

function IconoAdvertencia() {
  return (
    <svg aria-hidden="true" viewBox="0 0 24 24" width="22" height="22" fill="none" stroke="currentColor" strokeWidth="2">
      <path strokeLinecap="round" strokeLinejoin="round" d="M12 3 2.5 20h19L12 3Z" />
      <path strokeLinecap="round" d="M12 9v5" />
      <circle cx="12" cy="17.5" r="0.8" fill="currentColor" stroke="none" />
    </svg>
  );
}

function EnlaceWhatsApp({ href, texto }: { href: string; texto: string }) {
  return (
    <a
      className="btn btn-whatsapp portal-aviso-whatsapp"
      href={href}
      target="_blank"
      rel="noopener noreferrer"
      aria-label={texto}
    >
      <IconoWhatsApp />
      {texto}
    </a>
  );
}

function textoDeEquipo(equipo: EquipoPortal): string {
  const partes = [`${equipo.marca} ${equipo.modelo}`.trim()];
  if (equipo.almacenamiento) partes.push(equipo.almacenamiento);
  if (equipo.color) partes.push(equipo.color);
  if (equipo.imeiUltimosDigitos) partes.push(`IMEI …${equipo.imeiUltimosDigitos}`);
  return partes.join(" · ");
}

function textoDeTipos(reparacion: ReparacionPortal): string {
  return reparacion.tiposReparacion
    .map((codigo) =>
      codigo === "otro" && reparacion.otroTipoDescripcion ? `Otro: ${reparacion.otroTipoDescripcion}` : nombreDeTipo(codigo),
    )
    .join(", ");
}

function ConfirmacionRespuesta({
  aprobado,
  total,
  enviando,
  onConfirmar,
  onVolver,
}: {
  aprobado: boolean;
  total: number;
  enviando: boolean;
  onConfirmar: () => void;
  onVolver: () => void;
}) {
  const dialogo = useRef<HTMLDivElement>(null);
  const onVolverRef = useRef(onVolver);
  useEffect(() => {
    onVolverRef.current = onVolver;
  }, [onVolver]);

  // Diálogo accesible: al abrir, el foco entra; Tab y Shift+Tab no salen; Escape vuelve sin enviar.
  useEffect(() => {
    dialogo.current?.querySelector<HTMLElement>("button:not([disabled])")?.focus();
    function alTeclear(event: KeyboardEvent) {
      if (event.key === "Escape") {
        event.preventDefault();
        onVolverRef.current();
        return;
      }
      if (event.key !== "Tab" || !dialogo.current) return;
      const focusables = Array.from(
        dialogo.current.querySelectorAll<HTMLElement>(
          'button:not([disabled]), a[href], input:not([disabled]), [tabindex]:not([tabindex="-1"])',
        ),
      );
      if (focusables.length === 0) {
        event.preventDefault();
        dialogo.current.focus();
        return;
      }
      const primero = focusables[0];
      const ultimo = focusables[focusables.length - 1];
      const activo = document.activeElement;
      if (!dialogo.current.contains(activo)) {
        event.preventDefault();
        primero.focus();
      } else if (event.shiftKey && activo === primero) {
        event.preventDefault();
        ultimo.focus();
      } else if (!event.shiftKey && activo === ultimo) {
        event.preventDefault();
        primero.focus();
      }
    }
    document.addEventListener("keydown", alTeclear);
    return () => document.removeEventListener("keydown", alTeclear);
  }, []);

  const etiqueta = aprobado ? "Confirmar aprobación" : "Confirmar rechazo";
  const pregunta = aprobado
    ? `¿Confirmás que aceptás la reparación de ${formatearMontoPortal(total)}?`
    : `¿Confirmás que rechazás el presupuesto de ${formatearMontoPortal(total)}? Vamos a avisarle al taller que no querés avanzar con la reparación.`;
  return (
    <div ref={dialogo} className="dup-warning portal-dialogo" role="dialog" aria-modal="true" aria-label={etiqueta} tabIndex={-1}>
      <p>{pregunta}</p>
      {aprobado ? null : (
        <p className="portal-aviso-plazo portal-aviso-devolucion" role="alert">
          <IconoAdvertencia />
          <span>{AVISO_RECHAZO_30_DIAS}</span>
        </p>
      )}
      <div className="form-actions">
        <button
          type="button"
          className={aprobado ? "btn portal-btn-aceptar" : "btn btn-quiet"}
          disabled={enviando}
          onClick={onConfirmar}
        >
          {aprobado ? "Sí, aceptar" : "Sí, rechazar"}
        </button>
        <button type="button" className="btn btn-quiet" disabled={enviando} onClick={onVolver}>
          Volver
        </button>
      </div>
      {enviando ? (
        <p className="client-meta" role="status">
          Enviando…
        </p>
      ) : null}
    </div>
  );
}

function AvisoDePlazo({ reparacion }: { reparacion: ReparacionPortal }) {
  const fecha = reparacion.plazoRetiroHasta;
  if (!fecha) return null;
  const fechaTexto = formatearFechaPlazo(fecha);
  const vencido = reparacion.plazoVencido === true;
  const esDevolucion = reparacion.estado === "devolucion_sin_reparar";
  const texto = vencido
    ? avisoDePlazoVencido(fechaTexto)
    : esDevolucion
      ? avisoDePlazoDevolucion(fechaTexto)
      : avisoDePlazoListo(fechaTexto);
  const whatsapp = vencido ? linkDeWhatsApp(texto) : null;
  return (
    <div className={`portal-aviso-plazo${esDevolucion ? " portal-aviso-devolucion" : ""}`} role="alert">
      <IconoAdvertencia />
      <div>
        <p>{texto}</p>
        {whatsapp ? <EnlaceWhatsApp href={whatsapp} texto="Comunicate por WhatsApp" /> : null}
      </div>
    </div>
  );
}

function AvisosDeDevolucion({ reparacion }: { reparacion: ReparacionPortal }) {
  if (reparacion.estado !== "devolucion_sin_reparar") return null;
  if (reparacion.motivoDevolucion === "sin_solucion") {
    return (
      <>
        <p className="portal-disculpa">{TEXTO_SIN_SOLUCION}</p>
        {reparacion.informeNoRealizado ? (
          <section className="portal-informe" aria-label="Informe del técnico">
            <h4>Informe del técnico</h4>
            <p className="texto-largo">{reparacion.informeNoRealizado}</p>
          </section>
        ) : null}
      </>
    );
  }
  if (reparacion.motivoDevolucion === "rechazado_por_cliente") {
    return <p className="portal-motivo-devolucion">{TEXTO_RECHAZO_CLIENTE}</p>;
  }
  return null;
}

function AvisoDeRespuesta({
  respuesta,
  onActualizar,
}: {
  respuesta: EstadoRespuesta | undefined;
  onActualizar: () => void;
}) {
  if (!respuesta) return null;
  if (respuesta.tipo === "exito") {
    return (
      <p className="identity" data-state="ok" role="status">
        {respuesta.aprobado
          ? "¡Listo! Registramos tu aprobación del presupuesto."
          : "Registramos que rechazaste el presupuesto."}
      </p>
    );
  }
  if (respuesta.tipo === "actualizando") {
    return (
      <p className="client-meta" role="status">
        Actualizando la información…
      </p>
    );
  }
  if (respuesta.tipo === "error" || respuesta.tipo === "errorAlActualizar") {
    const alResponder = respuesta.tipo === "error";
    const mensaje = alResponder ? mensajeDeErrorDeRespuesta(respuesta.error) : mensajeDeErrorDelPortal(respuesta.error);
    // Cada consulta cuenta contra el límite: se ofrece actualizar solo a pedido, nunca automáticamente.
    const ofrecerActualizar = alResponder
      ? convieneActualizarTrasResponder(respuesta.error)
      : !esCodigoInvalido(respuesta.error) && !(respuesta.error instanceof ApiError && respuesta.error.status === 429);
    return (
      <>
        <p className="form-error" role="alert">
          {mensaje}
        </p>
        {ofrecerActualizar ? (
          <div className="form-actions">
            <button type="button" className="btn btn-quiet" onClick={onActualizar}>
              Actualizar información
            </button>
          </div>
        ) : null}
      </>
    );
  }
  return null;
}

function BloquePresupuesto({
  presupuesto,
  numeroOrden,
  puedeResponder,
  respuesta,
  acciones,
  enlaceRepuesto,
}: {
  presupuesto: PresupuestoPortal;
  numeroOrden: number;
  /** Solo con la orden esperando aprobación el cliente puede responder desde acá. */
  puedeResponder: boolean;
  respuesta: EstadoRespuesta | undefined;
  acciones: AccionesRespuesta;
  /** Pedido de un repuesto más barato; null si el local no tiene WhatsApp configurado. */
  enlaceRepuesto: string | null;
}) {
  const idTitulo = `presupuesto-${numeroOrden}`;
  const ocupado = respuesta?.tipo === "enviando" || respuesta?.tipo === "actualizando";
  const bloqueado =
    ocupado ||
    respuesta?.tipo === "errorAlActualizar" ||
    (respuesta?.tipo === "error" && bloqueaLaRespuesta(respuesta.error));
  const confirmacion = respuesta?.tipo === "confirmando" || respuesta?.tipo === "enviando" ? respuesta : null;
  return (
    <section className="portal-presupuesto" aria-labelledby={idTitulo}>
      <h4 id={idTitulo} className="portal-presupuesto-titulo">
        Presupuesto <span className="client-meta">· versión {presupuesto.numero}</span>
      </h4>
      <ul className="portal-items">
        {presupuesto.items.map((item, i) => (
          <li key={i} className="portal-item">
            <span>
              {item.descripcion}
              <span className="client-meta"> · {nombreDeTipoItemPresupuesto(item.tipo)}</span>
            </span>
            <span className="portal-monto">{formatearMontoPortal(item.monto)}</span>
          </li>
        ))}
      </ul>
      <p className="portal-total">
        <span>Total</span>
        <span className="portal-monto">{formatearMontoPortal(presupuesto.total)}</span>
      </p>
      {presupuesto.estado === "pendiente" && puedeResponder ? (
        <>
          <p className="portal-presupuesto-estado" data-estado="pendiente">
            Pendiente de tu respuesta
          </p>
          <div className="form-actions">
            <button
              type="button"
              className="btn portal-btn-aceptar"
              disabled={bloqueado}
              onClick={() => acciones.pedirConfirmacion(numeroOrden, true)}
            >
              Aceptar reparación
            </button>
            <button
              type="button"
              className="btn btn-quiet"
              disabled={bloqueado}
              onClick={() => acciones.pedirConfirmacion(numeroOrden, false)}
            >
              Rechazar
            </button>
          </div>
          {enlaceRepuesto ? <EnlaceWhatsApp href={enlaceRepuesto} texto="Gestionar una reparación más barata" /> : null}
          {confirmacion ? (
            <ConfirmacionRespuesta
              aprobado={confirmacion.aprobado}
              total={presupuesto.total}
              enviando={confirmacion.tipo === "enviando"}
              onConfirmar={() => acciones.confirmar(numeroOrden, presupuesto.numero, confirmacion.aprobado)}
              onVolver={() => acciones.cancelar(numeroOrden)}
            />
          ) : null}
        </>
      ) : presupuesto.estado === "pendiente" ? (
        // Pendiente pero la orden no está esperando aprobación: solo informativo, sin botones.
        <p className="portal-presupuesto-estado" data-estado="pendiente">
          Pendiente
        </p>
      ) : (
        <p className="portal-presupuesto-estado" data-estado={presupuesto.estado}>
          {presupuesto.estado === "aprobado" ? "Aprobado" : "Rechazado"}
          {presupuesto.respondidoEn ? (
            <span className="client-meta">
              {" "}
              el <FechaIso valor={presupuesto.respondidoEn} />
            </span>
          ) : null}
        </p>
      )}
      <AvisoDeRespuesta respuesta={respuesta} onActualizar={() => acciones.actualizar(numeroOrden)} />
    </section>
  );
}

function TarjetaActiva({
  datos,
  reparacion,
  respuesta,
  acciones,
}: {
  datos: PortalData;
  reparacion: ReparacionPortal;
  respuesta: EstadoRespuesta | undefined;
  acciones: AccionesRespuesta;
}) {
  const idTitulo = `orden-${reparacion.numero}`;
  const listo = reparacion.estado === "listo_para_retirar";
  return (
    <article className={`portal-orden${listo ? " portal-orden-listo" : ""}`} aria-labelledby={idTitulo}>
      <div className="portal-orden-head">
        <h3 id={idTitulo} className="portal-orden-titulo">
          Orden {reparacion.numero}
        </h3>
        <span className="estado-chip" data-estado={reparacion.estado}>
          {nombreDeEstado(reparacion.estado)}
        </span>
      </div>
      <p className={`portal-frase${listo ? " portal-frase-destacada" : ""}`}>
        {textoDeEstadoParaCliente(reparacion.estado)}
      </p>
      <AvisosDeDevolucion reparacion={reparacion} />
      <AvisoDePlazo reparacion={reparacion} />
      <dl className="detail-list">
        <div>
          <dt>Equipo</dt>
          <dd>{textoDeEquipo(reparacion.equipo)}</dd>
        </div>
        <div>
          <dt>Problema informado</dt>
          <dd className="texto-largo">{reparacion.problemaInformado}</dd>
        </div>
        {reparacion.tiposReparacion.length > 0 ? (
          <div>
            <dt>Reparación</dt>
            <dd>{textoDeTipos(reparacion)}</dd>
          </div>
        ) : null}
        <div>
          <dt>Ingreso</dt>
          <dd>
            <FechaIso valor={reparacion.ingresoEn} />
          </dd>
        </div>
        {reparacion.fechaEstimadaEntrega ? (
          <div>
            <dt>Entrega estimada</dt>
            <dd>
              <FechaDia valor={reparacion.fechaEstimadaEntrega} />
              <span className="client-meta aviso-fecha">{AVISO_FECHA_ESTIMADA}</span>
            </dd>
          </div>
        ) : null}
      </dl>
      {reparacion.presupuesto ? (
        <BloquePresupuesto
          presupuesto={reparacion.presupuesto}
          numeroOrden={reparacion.numero}
          puedeResponder={reparacion.estado === "esperando_aprobacion"}
          respuesta={respuesta}
          acciones={acciones}
          enlaceRepuesto={enlaceDeRepuestoMasBarato(datos, reparacion.equipo)}
        />
      ) : null}
    </article>
  );
}

function FilaHistorial({ reparacion, mis }: { reparacion: ReparacionPortal; mis: ComentariosDelCliente | null }) {
  return (
    <li className="history-item">
      <p className="history-head portal-orden-head">
        <strong>Orden {reparacion.numero}</strong>
        <span className="estado-chip" data-estado={reparacion.estado}>
          {nombreDeEstado(reparacion.estado)}
        </span>
      </p>
      <p className="client-meta">
        {textoDeEquipo(reparacion.equipo)}
        {reparacion.entregadoEn ? (
          <>
            {" · Entregado el "}
            <FechaIso valor={reparacion.entregadoEn} />
          </>
        ) : null}
      </p>
      <ComentarioDe mis={mis} es={(e) => e.tipo === "reparacion" && e.numero === reparacion.numero} />
    </li>
  );
}

function Contenido({
  datos,
  respuestas,
  acciones,
  conSaludo,
  mis,
}: {
  datos: PortalData;
  respuestas: ReadonlyMap<number, EstadoRespuesta>;
  acciones: AccionesRespuesta;
  conSaludo: boolean;
  mis: ComentariosDelCliente | null;
}) {
  const activas = datos.reparaciones.filter((r) => r.activa);
  const cerradas = datos.reparaciones.filter((r) => !r.activa);
  // Lo que se puede comentar y no está en el historial se muestra igual, abajo.
  const sinFila =
    mis?.entradas.filter((e) => e.tipo === "reparacion" && !cerradas.some((r) => r.numero === e.numero)) ?? [];

  return (
    <>
      {conSaludo ? (
        <>
          <h1 className="page-title">Hola, {datos.nombre}</h1>
          <p className="hero-lead">Acá podés seguir el estado de tus equipos.</p>
        </>
      ) : null}

      {datos.reparaciones.length === 0 ? (
        <p className="list-count">Todavía no tenés reparaciones registradas.</p>
      ) : null}

      {activas.length > 0 ? (
        <section className="history" aria-labelledby="portal-en-curso">
          <h2 id="portal-en-curso" className="client-form-title">
            En curso
          </h2>
          <div className="portal-ordenes">
            {activas.map((r) => (
              <TarjetaActiva
                key={r.numero}
                datos={datos}
                reparacion={r}
                respuesta={respuestas.get(r.numero)}
                acciones={acciones}
              />
            ))}
          </div>
        </section>
      ) : null}

      {cerradas.length > 0 ? (
        <section className="history" aria-labelledby="portal-historial">
          <h2 id="portal-historial" className="client-form-title">
            Historial
          </h2>
          <ul className="history-list">
            {cerradas.map((r) => (
              <FilaHistorial key={r.numero} reparacion={r} mis={mis} />
            ))}
          </ul>
        </section>
      ) : null}

      {mis && sinFila.length > 0 ? (
        <section className="history" aria-labelledby="portal-sin-fila">
          <h2 id="portal-sin-fila" className="client-form-title">
            Otras reparaciones
          </h2>
          <ul className="history-list">
            {sinFila.map((entrada) => (
              <EntradaSuelta key={entrada.clave} entrada={entrada} mis={mis} />
            ))}
          </ul>
        </section>
      ) : null}

      {datos.equipos.length > 0 ? (
        <section className="history" aria-labelledby="portal-equipos">
          <h2 id="portal-equipos" className="client-form-title">
            Tus equipos
          </h2>
          <ul className="history-list">
            {datos.equipos.map((equipo, i) => (
              <li key={i} className="history-item">
                {textoDeEquipo(equipo)}
              </li>
            ))}
          </ul>
        </section>
      ) : null}
    </>
  );
}

/** De dónde salen los datos del portal y cómo se responde un presupuesto. */
export type FuentePortal = {
  /** Consulta los equipos y reparaciones. Debe ser estable (useCallback): cambiarla vuelve a consultar. */
  consultar: (signal?: AbortSignal) => Promise<PortalData>;
  /** Aprueba o rechaza la versión `versionPresupuesto` del presupuesto de la orden; devuelve el portal actualizado. */
  responder: (numeroOrden: number, versionPresupuesto: number, aprobado: boolean) => Promise<PortalData>;
};

/**
 * Equipos y reparaciones del cliente con la respuesta al presupuesto. Lo usan el portal público (por código) y
 * "Mi cuenta" (con la sesión). Consulta una sola vez al montar: nada de reintentos automáticos ni polling.
 * `conSaludo` = false omite el título "Hola, …" (Mi cuenta ya tiene su propia cabecera). Los comentarios se piden recién si
 * hay algo entregado: en el portal cada consulta cuenta contra el límite.
 */
export function VistaPortal({
  consultar,
  responder,
  conSaludo = true,
  fuenteDeComentarios,
}: FuentePortal & { conSaludo?: boolean; fuenteDeComentarios: FuenteDeComentarios }) {
  const [estado, setEstado] = useState<Estado>({ tipo: "cargando" });
  const [intento, setIntento] = useState(0);
  // Por número de orden: así el aviso de éxito o error sobrevive al reemplazo de los datos.
  const [respuestas, setRespuestas] = useState<ReadonlyMap<number, EstadoRespuesta>>(new Map());
  // Órdenes con un envío o una actualización en curso: evita el doble envío aunque el botón aún no se haya deshabilitado.
  const ocupadas = useRef(new Set<number>());
  const hayEntregadas = estado.tipo === "listo" && estado.datos.reparaciones.some((r) => r.estado === "entregado");
  const mis = useMisComentarios(hayEntregadas ? fuenteDeComentarios : null);

  useEffect(() => {
    const control = new AbortController();
    consultar(control.signal).then(
      (datos) => {
        if (!control.signal.aborted) setEstado({ tipo: "listo", datos });
      },
      (error: unknown) => {
        if (!control.signal.aborted) setEstado({ tipo: "error", error });
      },
    );
    return () => control.abort();
  }, [consultar, intento]);

  function reintentar() {
    setEstado({ tipo: "cargando" });
    setIntento((n) => n + 1);
  }

  function fijarRespuesta(numeroOrden: number, valor: EstadoRespuesta | null) {
    setRespuestas((previas) => {
      const nuevas = new Map(previas);
      if (valor) nuevas.set(numeroOrden, valor);
      else nuevas.delete(numeroOrden);
      return nuevas;
    });
  }

  const acciones: AccionesRespuesta = {
    pedirConfirmacion(numeroOrden, aprobado) {
      if (ocupadas.current.has(numeroOrden)) return;
      fijarRespuesta(numeroOrden, { tipo: "confirmando", aprobado });
    },
    cancelar(numeroOrden) {
      if (ocupadas.current.has(numeroOrden)) return;
      fijarRespuesta(numeroOrden, null);
    },
    confirmar(numeroOrden, versionPresupuesto, aprobado) {
      if (ocupadas.current.has(numeroOrden)) return;
      ocupadas.current.add(numeroOrden);
      fijarRespuesta(numeroOrden, { tipo: "enviando", aprobado });
      responder(numeroOrden, versionPresupuesto, aprobado)
        .then(
          (datos) => {
            setEstado({ tipo: "listo", datos });
            fijarRespuesta(numeroOrden, { tipo: "exito", aprobado });
          },
          (error: unknown) => fijarRespuesta(numeroOrden, { tipo: "error", error }),
        )
        .finally(() => ocupadas.current.delete(numeroOrden));
    },
    actualizar(numeroOrden) {
      if (ocupadas.current.has(numeroOrden)) return;
      ocupadas.current.add(numeroOrden);
      fijarRespuesta(numeroOrden, { tipo: "actualizando" });
      consultar()
        .then(
          (datos) => {
            setEstado({ tipo: "listo", datos });
            fijarRespuesta(numeroOrden, null);
          },
          (error: unknown) => fijarRespuesta(numeroOrden, { tipo: "errorAlActualizar", error }),
        )
        .finally(() => ocupadas.current.delete(numeroOrden));
    },
  };

  if (estado.tipo === "cargando") {
    return (
      <p className="gate-message" role="status">
        Cargando tus equipos…
      </p>
    );
  }
  if (estado.tipo === "error") {
    return (
      <>
        {conSaludo ? <h1 className="page-title">Seguimiento de tus equipos</h1> : null}
        <p className="form-error" role="alert">
          {mensajeDeErrorDelPortal(estado.error)}
        </p>
        {esCodigoInvalido(estado.error) ? null : (
          <p className="hero-actions">
            <button type="button" className="btn" onClick={reintentar}>
              Reintentar
            </button>
          </p>
        )}
      </>
    );
  }
  return <Contenido datos={estado.datos} respuestas={respuestas} acciones={acciones} conSaludo={conSaludo} mis={mis} />;
}

/**
 * Portal público: el cliente entra con el link de seguimiento, sin cuenta. Cada consulta cuenta contra el límite.
 */
export function PortalSeguimiento({ codigo }: { codigo: string }) {
  const codigoLimpio = codigo.trim();
  const consultar = useCallback((signal?: AbortSignal) => consultarPortal(codigoLimpio, signal), [codigoLimpio]);
  const responder = useCallback(
    (numeroOrden: number, versionPresupuesto: number, aprobado: boolean) =>
      responderPresupuestoPortal(codigoLimpio, numeroOrden, versionPresupuesto, aprobado),
    [codigoLimpio],
  );
  const fuenteDeComentarios = useFuenteDelPortal(codigoLimpio);

  let cuerpo: ReactNode;
  if (!codigoLimpio) {
    // Sin código no hay nada que consultar: no gastamos una consulta del límite.
    cuerpo = (
      <>
        <h1 className="page-title">Seguimiento de tus equipos</h1>
        <p className="form-error" role="alert">
          {MENSAJE_CODIGO_INVALIDO}
        </p>
      </>
    );
  } else {
    cuerpo = <VistaPortal consultar={consultar} responder={responder} fuenteDeComentarios={fuenteDeComentarios} />;
  }

  return (
    <>
      {cuerpo}
      <p className="portal-pie client-meta">Cualquier consulta, escribinos por WhatsApp.</p>
    </>
  );
}
