"use client";

import { useEffect, useRef, useState, type ReactNode } from "react";
import {
  AVISO_FECHA_ESTIMADA,
  formatearFecha,
  formatearMonto,
  nombreDeEstado,
  nombreDeTipo,
  nombreDeTipoItemPresupuesto,
} from "@/features/reparaciones/api";
import { ApiError } from "@/lib/api/client";
import {
  consultarPortal,
  convieneActualizarTrasResponder,
  esCodigoInvalido,
  esCodigoInvalidoAlResponder,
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
  const pregunta = aprobado
    ? `¿Confirmás que aprobás el presupuesto de ${formatearMonto(total)}?`
    : `¿Confirmás que rechazás el presupuesto de ${formatearMonto(total)}? Vamos a avisarle al taller que no querés avanzar con la reparación.`;
  return (
    <div className="dup-warning" role="group" aria-label={aprobado ? "Confirmar aprobación" : "Confirmar rechazo"}>
      <p>{pregunta}</p>
      <div className="form-actions">
        <button type="button" className={aprobado ? "btn" : "btn btn-quiet"} disabled={enviando} onClick={onConfirmar}>
          {aprobado ? "Sí, aprobar" : "Sí, rechazar"}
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
}: {
  presupuesto: PresupuestoPortal;
  numeroOrden: number;
  /** Solo con la orden esperando aprobación el cliente puede responder desde acá. */
  puedeResponder: boolean;
  respuesta: EstadoRespuesta | undefined;
  acciones: AccionesRespuesta;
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
            <span className="portal-monto">{formatearMonto(item.monto)}</span>
          </li>
        ))}
      </ul>
      <p className="portal-total">
        <span>Total</span>
        <span className="portal-monto">{formatearMonto(presupuesto.total)}</span>
      </p>
      {presupuesto.estado === "pendiente" && puedeResponder ? (
        <>
          <p className="portal-presupuesto-estado" data-estado="pendiente">
            Pendiente de tu respuesta
          </p>
          <div className="form-actions">
            <button
              type="button"
              className="btn"
              disabled={bloqueado}
              onClick={() => acciones.pedirConfirmacion(numeroOrden, true)}
            >
              Aprobar presupuesto
            </button>
            <button
              type="button"
              className="btn btn-quiet"
              disabled={bloqueado}
              onClick={() => acciones.pedirConfirmacion(numeroOrden, false)}
            >
              Rechazar presupuesto
            </button>
          </div>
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
  reparacion,
  respuesta,
  acciones,
}: {
  reparacion: ReparacionPortal;
  respuesta: EstadoRespuesta | undefined;
  acciones: AccionesRespuesta;
}) {
  const idTitulo = `orden-${reparacion.numero}`;
  return (
    <article className="portal-orden" aria-labelledby={idTitulo}>
      <div className="portal-orden-head">
        <h3 id={idTitulo} className="portal-orden-titulo">
          Orden {reparacion.numero}
        </h3>
        <span className="estado-chip" data-estado={reparacion.estado}>
          {nombreDeEstado(reparacion.estado)}
        </span>
      </div>
      <p className="portal-frase">{textoDeEstadoParaCliente(reparacion.estado)}</p>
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
        />
      ) : null}
    </article>
  );
}

function FilaHistorial({ reparacion }: { reparacion: ReparacionPortal }) {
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
    </li>
  );
}

function Contenido({
  datos,
  respuestas,
  acciones,
}: {
  datos: PortalData;
  respuestas: ReadonlyMap<number, EstadoRespuesta>;
  acciones: AccionesRespuesta;
}) {
  const activas = datos.reparaciones.filter((r) => r.activa);
  const cerradas = datos.reparaciones.filter((r) => !r.activa);

  return (
    <>
      <h1 className="page-title">Hola, {datos.nombre}</h1>
      <p className="hero-lead">Acá podés seguir el estado de tus equipos.</p>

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
              <TarjetaActiva key={r.numero} reparacion={r} respuesta={respuestas.get(r.numero)} acciones={acciones} />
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
              <FilaHistorial key={r.numero} reparacion={r} />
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

/**
 * Portal público: el cliente entra con el link de seguimiento, sin cuenta. Consulta una sola vez al
 * montar: nada de reintentos automáticos ni polling, porque cada consulta cuenta contra el límite.
 */
export function PortalSeguimiento({ codigo }: { codigo: string }) {
  const codigoLimpio = codigo.trim();
  const [estado, setEstado] = useState<Estado>({ tipo: "cargando" });
  const [intento, setIntento] = useState(0);
  // Por número de orden: así el aviso de éxito o error sobrevive al reemplazo de los datos.
  const [respuestas, setRespuestas] = useState<ReadonlyMap<number, EstadoRespuesta>>(new Map());
  // Órdenes con un envío o una actualización en curso: evita el doble envío aunque el botón aún no se haya deshabilitado.
  const ocupadas = useRef(new Set<number>());

  useEffect(() => {
    if (!codigoLimpio) return;
    const control = new AbortController();
    consultarPortal(codigoLimpio, control.signal).then(
      (datos) => {
        if (!control.signal.aborted) setEstado({ tipo: "listo", datos });
      },
      (error: unknown) => {
        if (!control.signal.aborted) setEstado({ tipo: "error", error });
      },
    );
    return () => control.abort();
  }, [codigoLimpio, intento]);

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
      responderPresupuestoPortal(codigoLimpio, numeroOrden, versionPresupuesto, aprobado)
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
      consultarPortal(codigoLimpio)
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
  } else if (estado.tipo === "cargando") {
    cuerpo = (
      <p className="gate-message" role="status">
        Cargando tus equipos…
      </p>
    );
  } else if (estado.tipo === "error") {
    cuerpo = (
      <>
        <h1 className="page-title">Seguimiento de tus equipos</h1>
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
  } else {
    cuerpo = <Contenido datos={estado.datos} respuestas={respuestas} acciones={acciones} />;
  }

  return (
    <>
      {cuerpo}
      <p className="portal-pie client-meta">Cualquier consulta, escribinos por WhatsApp.</p>
    </>
  );
}
