import type { CSSProperties } from "react";
import {
  ESCALA_DE_ESTADO,
  PASOS_DE_ESTADO,
  mensajeDeBateria,
  nivelDeBateria,
  nivelDeEstadoFisico,
  rellenoDeBateria,
  textoDeBateria,
} from "./equipo";

type Variables = CSSProperties & Record<`--${string}`, string>;

/**
 * Glifo de batería al estilo iPhone: contorno redondeado con borne y relleno proporcional (violeta desde 80 %, ámbar de 60 a
 * 79 %, rojo debajo de 60 %). Decorativo: el porcentaje va siempre en texto al lado. Con `retrasoMs` (no null) el relleno
 * se anima desde 0 al cargar; sin movimiento reducido no se anima nada.
 */
export function GlifoDeBateria({ porcentaje, retrasoMs = null }: { porcentaje: number; retrasoMs?: number | null }) {
  const estilo: Variables = { "--relleno": `${rellenoDeBateria(porcentaje)}%` };
  if (retrasoMs !== null) estilo["--retraso"] = `${retrasoMs}ms`;
  return (
    <span className="cat-bateria" data-nivel={nivelDeBateria(porcentaje)} aria-hidden="true">
      <span className="cat-bateria-cuerpo">
        <span className="cat-bateria-relleno" data-animar={retrasoMs !== null || undefined} style={estilo} />
      </span>
      <span className="cat-bateria-borne" />
    </span>
  );
}

/** Glifo + "92 %", con "Batería" para lectores de pantalla. */
export function DatoDeBateria({ porcentaje, retrasoMs = null }: { porcentaje: number; retrasoMs?: number | null }) {
  return (
    <span className="cat-bateria-dato">
      <GlifoDeBateria porcentaje={porcentaje} retrasoMs={retrasoMs} />
      <span>
        <span className="sr-only">Batería: </span>
        {textoDeBateria(porcentaje)}
      </span>
    </span>
  );
}

/** Bloque de la ficha modelado en Ajustes › Batería › Condición de la batería. */
export function CondicionDeBateria({ porcentaje }: { porcentaje: number }) {
  return (
    <section className="cat-seccion" aria-labelledby="cat-titulo-bateria">
      <h2 id="cat-titulo-bateria" className="cat-grupo-titulo">
        Condición de la batería
      </h2>
      <div className="cat-grupo">
        <div className="cat-grupo-fila">
          <span>Capacidad máxima</span>
          <span className="cat-grupo-valor">
            <GlifoDeBateria porcentaje={porcentaje} />
            {textoDeBateria(porcentaje)}
          </span>
        </div>
        <p className="cat-grupo-nota">{mensajeDeBateria(porcentaje)}</p>
      </div>
    </section>
  );
}

/** Escala de 5 segmentos llenos hasta el nivel del equipo (sellado = 5 … con detalles = 1), con su nombre al lado. */
export function EscalaDeEstado({ codigo, nombre }: { codigo: string; nombre: string }) {
  const nivel = nivelDeEstadoFisico(codigo);
  return (
    <span className="cat-escala">
      <span className="cat-escala-pasos" aria-hidden="true">
        {Array.from({ length: PASOS_DE_ESTADO }, (_, i) => (
          <span key={i} className="cat-escala-paso" data-lleno={i < nivel || undefined} />
        ))}
      </span>
      <span>
        <span className="sr-only">Estado físico: </span>
        {nombre}
      </span>
    </span>
  );
}

/** Escala completa para la ficha: los 5 pasos con su nombre, de peor (izquierda) a mejor (derecha). */
export function EscalaDeEstadoCompleta({ codigo }: { codigo: string }) {
  const nivel = nivelDeEstadoFisico(codigo);
  const pasos = [...ESCALA_DE_ESTADO].reverse();
  return (
    <ol className="cat-escala-completa" aria-label="Escala de estado físico">
      {pasos.map((paso, i) => (
        <li
          key={paso.codigo}
          className="cat-escala-completa-paso"
          data-lleno={i < nivel || undefined}
          aria-current={paso.codigo === codigo ? "true" : undefined}
        >
          <span className="cat-escala-paso" aria-hidden="true" />
          <span className="cat-escala-completa-nombre">{paso.nombre}</span>
        </li>
      ))}
    </ol>
  );
}
