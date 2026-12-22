"use client";

import { COLOR_ESTADO, ORDEN_ESTADOS, type TecnicoTablero, nombreEstado, obtenerTablero } from "./api";
import { MarcoControl, useConsultaDeControl } from "./comunes";

/** Tablero del taller (`/control`): las órdenes activas de cada técnico, por estado, y cuánto tarda en promedio. */
export function TableroPage() {
  const consulta = useConsultaDeControl(obtenerTablero);
  const { datos: tablero, error } = consulta;

  return (
    <MarcoControl ruta="/control" titulo="Tablero" bajada="Cómo viene el trabajo de cada técnico." consulta={consulta}>
      {tablero && (
        <p className="control-resumen" aria-label={`Resumen: ${tablero.totalActivas} activas, ${tablero.totalAtrasadas} atrasadas`}>
          <span className="control-resumen-item">
            <span className="control-led is-violet" aria-hidden="true" />
            <strong className="control-num">{tablero.totalActivas}</strong> activas
          </span>
          <span className="control-resumen-item">
            <span className="control-led is-red" aria-hidden="true" />
            <strong className="control-num">{tablero.totalAtrasadas}</strong> atrasadas
          </span>
        </p>
      )}

      <div className="control-panel">
        {!tablero && !error && <SkeletonTarjetas />}
        {tablero &&
          (tablero.tecnicos.length === 0 ? (
            <p className="muted">No hay órdenes activas ni reparaciones terminadas en los últimos 90 días.</p>
          ) : (
            <div className="control-grid">
              {ordenarTecnicos(tablero.tecnicos).map((t) => (
                <TarjetaTecnico key={t.tecnicoUsuarioId ?? "sin-tecnico"} tecnico={t} />
              ))}
            </div>
          ))}
      </div>
    </MarcoControl>
  );
}

function ordenarTecnicos(tecnicos: TecnicoTablero[]) {
  return [...tecnicos].sort((a, b) => {
    const aSin = a.tecnicoUsuarioId == null ? 1 : 0;
    const bSin = b.tecnicoUsuarioId == null ? 1 : 0;
    if (aSin !== bSin) return aSin - bSin;
    return a.nombre.localeCompare(b.nombre, "es");
  });
}

function TarjetaTecnico({ tecnico }: { tecnico: TecnicoTablero }) {
  const sinTecnico = tecnico.tecnicoUsuarioId == null;
  const segmentos = estadosParaBarra(tecnico);
  const totalBarra = segmentos.reduce((acc, s) => acc + s.cantidad, 0);
  const ariaBarra = segmentos.length === 0
    ? `${tecnico.nombre}: sin órdenes activas`
    : `${tecnico.nombre}: ${segmentos.map((s) => `${nombreEstado(s.estado)} ${s.cantidad}`).join(", ")}`;

  return (
    <article className={`control-card${sinTecnico ? " es-sin-tecnico" : ""}`}>
      <div className="control-card-head">
        <h2 className="control-card-nombre">{tecnico.nombre}</h2>
        <p className="control-card-activas">
          <strong className="control-num">{tecnico.totalActivas}</strong>{" "}
          <span className="muted">{tecnico.totalActivas === 1 ? "activa" : "activas"}</span>
        </p>
      </div>

      {tecnico.atrasadas > 0 && (
        <p className="control-atrasadas">
          <span className="control-led is-red" aria-hidden="true" />
          <span className="control-num">{tecnico.atrasadas}</span> {tecnico.atrasadas === 1 ? "atrasada" : "atrasadas"}
        </p>
      )}

      <div
        className="control-barra"
        role="img"
        aria-label={ariaBarra}
        title={ariaBarra}
      >
        {totalBarra > 0 ? (
          segmentos.map((s) => (
            <span
              key={s.estado}
              className="control-barra-seg"
              style={{ flexGrow: s.cantidad, backgroundColor: COLOR_ESTADO[s.estado] ?? "var(--muted)" }}
            />
          ))
        ) : (
          <span className="control-barra-seg es-vacio" style={{ flexGrow: 1 }} />
        )}
      </div>

      {segmentos.length > 0 && (
        <p className="control-leyenda">
          {segmentos.map((s) => (
            <span key={s.estado} className="control-leyenda-item">
              <span className="control-dot" style={{ backgroundColor: COLOR_ESTADO[s.estado] ?? "var(--muted)" }} aria-hidden="true" />
              {nombreEstado(s.estado)} <span className="control-num">{s.cantidad}</span>
            </span>
          ))}
        </p>
      )}

      <p className="control-promedio muted">
        Promedio de reparación: {textoPromedio(tecnico)}
      </p>
    </article>
  );
}

function estadosParaBarra(tecnico: TecnicoTablero) {
  const mapa = new Map(tecnico.porEstado.map((e) => [e.estado, e.cantidad]));
  const ordenados: { estado: string; cantidad: number }[] = [];
  for (const estado of ORDEN_ESTADOS) {
    const cantidad = mapa.get(estado);
    if (cantidad) {
      ordenados.push({ estado, cantidad });
      mapa.delete(estado);
    }
  }
  for (const [estado, cantidad] of mapa) {
    if (cantidad > 0) ordenados.push({ estado, cantidad });
  }
  return ordenados;
}

function formatearDias(valor: number) {
  return valor.toLocaleString("es-AR", { maximumFractionDigits: 1, minimumFractionDigits: 0 });
}

function textoPromedio(tecnico: TecnicoTablero) {
  const p = tecnico.promedio;
  const partes: string[] = [];
  if (p.muestras30 && p.dias30 != null) {
    partes.push(`${formatearDias(p.dias30)} días (30 días, ${p.muestras30} ${p.muestras30 === 1 ? "orden" : "órdenes"})`);
  }
  if (p.muestras90 && p.dias90 != null) {
    partes.push(`${formatearDias(p.dias90)} días (90 días, ${p.muestras90} ${p.muestras90 === 1 ? "orden" : "órdenes"})`);
  }
  if (partes.length === 0) return "sin datos";
  return partes.join(" · ");
}

function SkeletonTarjetas() {
  return (
    <div className="control-grid" aria-hidden="true">
      {[0, 1, 2].map((i) => (
        <div key={i} className="control-card control-skeleton">
          <div className="control-skel-line control-skel-line-lg" />
          <div className="control-skel-line" />
          <div className="control-skel-bar" />
          <div className="control-skel-line control-skel-line-sm" />
        </div>
      ))}
    </div>
  );
}
