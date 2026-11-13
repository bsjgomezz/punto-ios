"use client";

import { useEffect, useState, type ReactNode } from "react";
import {
  AVISO_FECHA_ESTIMADA,
  formatearFecha,
  formatearMonto,
  nombreDeEstado,
  nombreDeTipo,
  nombreDeTipoItemPresupuesto,
} from "@/features/reparaciones/api";
import {
  consultarPortal,
  esCodigoInvalido,
  MENSAJE_CODIGO_INVALIDO,
  mensajeDeErrorDelPortal,
  textoDeEstadoParaCliente,
  type EquipoPortal,
  type PortalData,
  type PresupuestoPortal,
  type ReparacionPortal,
} from "./api";

type Estado = { tipo: "cargando" } | { tipo: "error"; error: unknown } | { tipo: "listo"; datos: PortalData };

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

function BloquePresupuesto({ presupuesto, numeroOrden }: { presupuesto: PresupuestoPortal; numeroOrden: number }) {
  const idTitulo = `presupuesto-${numeroOrden}`;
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
      {presupuesto.estado === "pendiente" ? (
        <>
          <p className="portal-presupuesto-estado" data-estado="pendiente">
            Pendiente de tu respuesta
          </p>
          {/* S19: acá van los botones para aprobar o rechazar el presupuesto desde el portal. */}
          <p className="client-meta">Para responder, comunicate con nosotros por WhatsApp.</p>
        </>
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
    </section>
  );
}

function TarjetaActiva({ reparacion }: { reparacion: ReparacionPortal }) {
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
        <BloquePresupuesto presupuesto={reparacion.presupuesto} numeroOrden={reparacion.numero} />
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

function Contenido({ datos }: { datos: PortalData }) {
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
              <TarjetaActiva key={r.numero} reparacion={r} />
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
    cuerpo = <Contenido datos={estado.datos} />;
  }

  return (
    <>
      {cuerpo}
      <p className="portal-pie client-meta">Cualquier consulta, escribinos por WhatsApp.</p>
    </>
  );
}
