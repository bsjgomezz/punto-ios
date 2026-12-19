"use client";

import {
  useEffect,
  useId,
  useRef,
  useState,
  type KeyboardEvent,
  type PointerEvent,
} from "react";
import { formatearMonto } from "@/features/reparaciones/api";
import type { DiaDelResumen } from "./api";

/*
 * Ventas y gastos por día (S34). Dos series del mismo monto en pesos sobre UN eje: dos líneas de 2 px (azul = ventas,
 * naranja = gastos; slots 1 y 2 de la paleta de dataviz, validados contra el fondo de la consola). Leyenda arriba,
 * cruz que sigue al puntero o a las flechas del teclado con un tooltip, y una tabla equivalente para lectores de pantalla.
 */

const ALTO_GRAFICO = 220;
const MARGEN = { arriba: 12, derecha: 14, abajo: 28, izquierda: 64 };
const ANCHO_INICIAL = 640;

const formatoEje = new Intl.NumberFormat("es-AR", {
  notation: "compact",
  maximumFractionDigits: 1,
});
const formatoDiaCorto = new Intl.DateTimeFormat("es-AR", {
  day: "numeric",
  month: "short",
  timeZone: "UTC",
});
const formatoDiaLargo = new Intl.DateTimeFormat("es-AR", {
  weekday: "short",
  day: "numeric",
  month: "short",
  year: "numeric",
  timeZone: "UTC",
});

const aFecha = (dia: string) => new Date(`${dia}T00:00:00Z`);
/** "5 dic" (el día del backend ya es de Argentina: se formatea sin correrlo). */
export const diaCorto = (dia: string) =>
  formatoDiaCorto.format(aFecha(dia)).replace(".", "");
/** "vie, 5 dic 2026". */
export const diaLargo = (dia: string) =>
  formatoDiaLargo.format(aFecha(dia)).replace(/\./g, "");

/** Tope redondo del eje y su paso: 1, 2 o 5 × 10ⁿ, con unas 4 marcas. */
export function escalaDelEje(maximo: number): { tope: number; paso: number } {
  if (!(maximo > 0)) return { tope: 1000, paso: 250 };
  const crudo = maximo / 4;
  const potencia = 10 ** Math.floor(Math.log10(crudo));
  const paso =
    [1, 2, 2.5, 5, 10].map((f) => f * potencia).find((p) => p >= crudo) ??
    10 * potencia;
  return { tope: Math.ceil(maximo / paso) * paso, paso };
}

const montoEje = (v: number) => (v === 0 ? "$ 0" : `$ ${formatoEje.format(v)}`);

export function GraficoSerieDiaria({ serie }: { serie: DiaDelResumen[] }) {
  const id = useId();
  const marcoRef = useRef<HTMLDivElement>(null);
  const [ancho, setAncho] = useState(ANCHO_INICIAL);
  const [activo, setActivo] = useState<number | null>(null);

  useEffect(() => {
    const marco = marcoRef.current;
    if (!marco) return;
    const medir = () => {
      const w = Math.round(marco.getBoundingClientRect().width);
      if (w > 0) setAncho(w);
    };
    medir();
    if (typeof ResizeObserver === "undefined") return;
    const observador = new ResizeObserver(medir);
    observador.observe(marco);
    return () => observador.disconnect();
  }, []);

  const n = serie.length;
  const indiceActivo = activo !== null && activo < n ? activo : null;
  const angosto = ancho < 480;
  const margen = { ...MARGEN, izquierda: angosto ? 52 : MARGEN.izquierda };
  const anchoPlot = Math.max(40, ancho - margen.izquierda - margen.derecha);
  const altoTotal = ALTO_GRAFICO + margen.arriba + margen.abajo;
  const base = margen.arriba + ALTO_GRAFICO;

  const maximo = Math.max(0, ...serie.map((d) => Math.max(d.ventas, d.gastos)));
  const { tope, paso } = escalaDelEje(maximo);
  const marcasY: number[] = [];
  for (let v = 0; v <= tope + paso / 2; v += paso) marcasY.push(v);

  const x = (i: number) =>
    margen.izquierda + (n <= 1 ? anchoPlot / 2 : (i * anchoPlot) / (n - 1));
  const y = (v: number) => base - (Math.max(0, v) / tope) * ALTO_GRAFICO;
  const linea = (valor: (d: DiaDelResumen) => number) =>
    serie
      .map(
        (d, i) =>
          `${i === 0 ? "M" : "L"}${x(i).toFixed(1)},${y(valor(d)).toFixed(1)}`,
      )
      .join(" ");

  // Fechas del eje: una cada tantos días como entren (unos 64 px por etiqueta), siempre la primera.
  const cadaCuantos = Math.max(
    1,
    Math.ceil(n / Math.max(1, Math.floor(anchoPlot / 64))),
  );
  const marcasX = serie.map((_, i) => i).filter((i) => i % cadaCuantos === 0);

  function elegirPorPuntero(e: PointerEvent<SVGRectElement>) {
    if (n === 0) return;
    const caja = e.currentTarget.getBoundingClientRect();
    const relativo = e.clientX - caja.left;
    const i =
      n <= 1 ? 0 : Math.round((relativo / Math.max(1, caja.width)) * (n - 1));
    setActivo(Math.min(n - 1, Math.max(0, i)));
  }

  function teclado(e: KeyboardEvent<HTMLDivElement>) {
    if (n === 0) return;
    const actual = indiceActivo ?? n - 1;
    const destino: Record<string, number> = {
      ArrowRight: Math.min(n - 1, actual + 1),
      ArrowLeft: Math.max(0, actual - 1),
      Home: 0,
      End: n - 1,
    };
    if (e.key in destino) {
      e.preventDefault();
      setActivo(destino[e.key]);
    } else if (e.key === "Escape") {
      setActivo(null);
    }
  }

  const dia = indiceActivo === null ? null : serie[indiceActivo];
  const xActivo = indiceActivo === null ? 0 : x(indiceActivo);
  const tooltipALaIzquierda = xActivo > ancho / 2;
  const unPunto = n <= 1;

  return (
    <div className="fin-grafico">
      <ul className="fin-grafico-leyenda" aria-hidden="true">
        <li>
          <span className="fin-clave" data-serie="ventas" />
          Ventas
        </li>
        <li>
          <span className="fin-clave" data-serie="gastos" />
          Gastos operativos
        </li>
      </ul>

      <div
        ref={marcoRef}
        className="fin-grafico-marco"
        tabIndex={0}
        role="group"
        aria-label="Gráfico de ventas y gastos por día. Usá las flechas para recorrer los días; la tabla con los mismos datos está a continuación."
        aria-describedby={`${id}-lectura`}
        onKeyDown={teclado}
        onFocus={() => setActivo((a) => a ?? (n > 0 ? n - 1 : null))}
        onBlur={() => setActivo(null)}
      >
        <svg
          width={ancho}
          height={altoTotal}
          viewBox={`0 0 ${ancho} ${altoTotal}`}
          aria-hidden="true"
          focusable="false"
          className="fin-grafico-svg"
        >
          {marcasY.map((v) => (
            <g key={v}>
              <line
                className={v === 0 ? "fin-eje-base" : "fin-eje-grilla"}
                x1={margen.izquierda}
                x2={margen.izquierda + anchoPlot}
                y1={y(v)}
                y2={y(v)}
              />
              <text
                className="fin-eje-texto"
                x={margen.izquierda - 8}
                y={y(v)}
                dy="0.32em"
                textAnchor="end"
              >
                {montoEje(v)}
              </text>
            </g>
          ))}
          {marcasX.map((i) => (
            <text
              key={serie[i].fecha}
              className="fin-eje-texto"
              x={x(i)}
              y={base + 18}
              textAnchor={
                unPunto
                  ? "middle"
                  : i === 0
                    ? "start"
                    : i === n - 1
                      ? "end"
                      : "middle"
              }
            >
              {diaCorto(serie[i].fecha)}
            </text>
          ))}

          {!unPunto && (
            <>
              <path
                className="fin-linea"
                data-serie="ventas"
                d={linea((d) => d.ventas)}
              />
              <path
                className="fin-linea"
                data-serie="gastos"
                d={linea((d) => d.gastos)}
              />
            </>
          )}

          {indiceActivo !== null && (
            <line
              className="fin-cruz"
              x1={xActivo}
              x2={xActivo}
              y1={margen.arriba}
              y2={base}
            />
          )}

          {/* Puntos: el día activo, o el único día si el rango tiene uno. Anillo del color del fondo para despegarlos. */}
          {(unPunto
            ? serie.map((_, i) => i)
            : indiceActivo === null
              ? []
              : [indiceActivo]
          ).map((i) => (
            <g key={`p${i}`}>
              <circle
                className="fin-punto"
                data-serie="ventas"
                cx={x(i)}
                cy={y(serie[i].ventas)}
                r={4}
              />
              <circle
                className="fin-punto"
                data-serie="gastos"
                cx={x(i)}
                cy={y(serie[i].gastos)}
                r={4}
              />
            </g>
          ))}

          {/* Zona de puntería: todo el ancho del gráfico, la cruz busca el día más cercano. */}
          <rect
            className="fin-grafico-hit"
            x={margen.izquierda - 6}
            y={margen.arriba}
            width={anchoPlot + 12}
            height={ALTO_GRAFICO}
            onPointerMove={elegirPorPuntero}
            onPointerDown={elegirPorPuntero}
            onPointerLeave={() => setActivo(null)}
          />
        </svg>

        {dia && (
          <div
            className="fin-tooltip"
            aria-hidden="true"
            style={
              tooltipALaIzquierda
                ? { right: Math.max(4, ancho - xActivo + 10) }
                : {
                    left: Math.min(
                      Math.max(4, xActivo + 10),
                      Math.max(4, ancho - 190),
                    ),
                  }
            }
          >
            <p className="fin-tooltip-dia">{diaLargo(dia.fecha)}</p>
            <p>
              <span className="fin-clave" data-serie="ventas" />
              <strong>{formatearMonto(dia.ventas)}</strong>{" "}
              <span className="muted">ventas</span>
            </p>
            <p>
              <span className="fin-clave" data-serie="gastos" />
              <strong>{formatearMonto(dia.gastos)}</strong>{" "}
              <span className="muted">gastos</span>
            </p>
            <p className="fin-tooltip-neta">
              <strong>{formatearMonto(dia.gananciaNeta)}</strong>{" "}
              <span className="muted">ganancia neta</span>
            </p>
          </div>
        )}
        <p id={`${id}-lectura`} className="sr-only" aria-live="polite">
          {dia
            ? `${diaLargo(dia.fecha)}: ventas ${formatearMonto(dia.ventas)}, gastos ${formatearMonto(dia.gastos)}, ganancia neta ${formatearMonto(dia.gananciaNeta)}.`
            : ""}
        </p>
      </div>

      {/* El contenedor oculta: una tabla con sr-only no respeta el ancho de 1 px y desbordaba la página. */}
      <div className="sr-only">
        <table>
          <caption>Ventas, gastos operativos y ganancia neta por día</caption>
          <thead>
            <tr>
              <th scope="col">Día</th>
              <th scope="col">Ventas</th>
              <th scope="col">Gastos operativos</th>
              <th scope="col">Ganancia neta</th>
            </tr>
          </thead>
          <tbody>
            {serie.map((d) => (
              <tr key={d.fecha}>
                <th scope="row">{diaLargo(d.fecha)}</th>
                <td>{formatearMonto(d.ventas)}</td>
                <td>{formatearMonto(d.gastos)}</td>
                <td>{formatearMonto(d.gananciaNeta)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}
