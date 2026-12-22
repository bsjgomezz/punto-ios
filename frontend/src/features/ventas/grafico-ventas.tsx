"use client";

import {
  memo,
  useEffect,
  useId,
  useRef,
  useState,
  type KeyboardEvent,
  type MouseEvent,
  type PointerEvent,
} from "react";
import { diaCorto, diaLargo, escalaDelEje } from "@/features/finanzas/grafico-serie-diaria";
import { formatearMonto } from "@/features/reparaciones/api";
import { leerMonto, type Canal, type DiaDeVentas } from "./api";
import { MontoConSigno } from "./monto-con-signo";

/*
 * Ventas por día: una barra por día con lo del local abajo y lo de la web arriba, separadas por 2 px de fondo. La altura
 * es lo vendido (nunca negativo); la ganancia, que sí puede serlo, va escrita. Los colores están validados para daltonismo
 * contra el fondo de la consola (ver .ven-pagina en consola.css).
 *
 * Toda la columna es tocable. Con el dedo: deslizar de costado muestra cada día y tocar lo elige; hacia arriba o abajo la
 * página se desplaza como siempre (touch-action en el CSS, sin preventDefault). Si no entran barras de 3 px, el gráfico
 * se desliza de costado.
 */

const ALTO = 200;
const ARRIBA = 12;
const ABAJO = 32;
const BASE = ARRIBA + ALTO;
const ALTO_TOTAL = BASE + ABAJO;
const ANCHO_INICIAL = 640;
/** Barra mínima de 3 px más 2 px de separación. */
const PASO_MINIMO = 5;
const BARRA_MAXIMA = 24;
/** Una venta chica al lado de una enorme se tiene que ver igual. */
const ALTO_MINIMO = 2;
const SEPARACION = 2;
const ANCHO_TOOLTIP = 190;
/** Con más días que estos, el eje marca el comienzo de cada mes. */
const DIAS_PARA_MARCAR_MESES = 92;

const formatoEje = new Intl.NumberFormat("es-AR", { notation: "compact", maximumFractionDigits: 1 });
const montoEje = (v: number) => (v === 0 ? "$ 0" : `$ ${formatoEje.format(v)}`);

const vendidoEn = (d: DiaDeVentas) => d.vendidoLocales + d.vendidoWeb;
const textoSinCosto = (n: number) => `${n} ${n === 1 ? "venta" : "ventas"} sin costo cargado`;

/** El día en palabras, para el lector de pantalla. */
function lectura(d: DiaDeVentas): string {
  if (d.cantidad === 0) return `${diaLargo(d.fecha)}: sin ventas.`;
  const partes = [`vendido ${leerMonto(vendidoEn(d))}`, `ganancia ${leerMonto(d.ganancia)}`];
  if (d.sinCosto > 0) partes.push(textoSinCosto(d.sinCosto));
  return `${diaLargo(d.fecha)}: ${partes.join(", ")}.`;
}

export function GraficoVentas({
  serie,
  dias,
  canal,
  elegido,
  onElegir,
}: {
  /** null mientras carga: queda el marco vacío, del mismo tamaño. */
  serie: DiaDeVentas[] | null;
  /** Días del período: con ellos el gráfico conserva el ancho (y el desplazamiento) mientras carga. */
  dias: number;
  canal: Canal;
  elegido: string | null;
  onElegir: (fecha: string) => void;
}) {
  const id = useId();
  const marcoRef = useRef<HTMLDivElement>(null);
  const deslizaRef = useRef<HTMLDivElement>(null);
  const conPuntero = useRef(false);
  const [ancho, setAncho] = useState(ANCHO_INICIAL);
  const [desplazado, setDesplazado] = useState(0);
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

  const n = serie?.length ?? dias;
  const anchoEje = ancho < 480 ? 50 : 62;
  const anchoVisible = Math.max(40, ancho - anchoEje);
  const paso = Math.max(PASO_MINIMO, anchoVisible / Math.max(1, n));
  const anchoTotal = paso * n;
  const seDesliza = anchoTotal > anchoVisible + 0.5;

  const { tope, paso: pasoY } = escalaDelEje(Math.max(0, ...(serie ?? []).map(vendidoEn)));
  const marcasY: number[] = [];
  for (let v = 0; v <= tope + pasoY / 2; v += pasoY) marcasY.push(v);
  const y = (v: number) => BASE - (v / tope) * ALTO;

  const indiceElegido = serie && elegido ? serie.findIndex((d) => d.fecha === elegido) : -1;
  const indiceActivo = serie && activo !== null && activo < n ? activo : null;
  const dia = serie && indiceActivo !== null ? serie[indiceActivo] : null;

  useEffect(() => {
    if (indiceElegido >= 0) acercarColumna(deslizaRef.current, indiceElegido, paso);
  }, [indiceElegido, paso]);

  function columnaEn(e: MouseEvent<SVGRectElement>): number {
    const x = e.clientX - e.currentTarget.getBoundingClientRect().left;
    return Math.min(n - 1, Math.max(0, Math.floor(x / paso)));
  }

  const senalar = (e: PointerEvent<SVGRectElement>) => setActivo(columnaEn(e));

  function teclado(e: KeyboardEvent<HTMLDivElement>) {
    if (!serie || n === 0) return;
    const actual = indiceActivo ?? (indiceElegido >= 0 ? indiceElegido : n - 1);
    const destino: Record<string, number> = {
      ArrowRight: Math.min(n - 1, actual + 1),
      ArrowLeft: Math.max(0, actual - 1),
      Home: 0,
      End: n - 1,
    };
    if (e.key in destino) {
      e.preventDefault();
      setActivo(destino[e.key]);
      acercarColumna(deslizaRef.current, destino[e.key], paso);
    } else if ((e.key === "Enter" || e.key === " ") && indiceActivo !== null) {
      e.preventDefault();
      onElegir(serie[indiceActivo].fecha);
    } else if (e.key === "Escape") {
      setActivo(null);
    }
  }

  // Fechas del eje: el comienzo de cada mes en los períodos largos; si no, una cada tantos días como entren.
  const porMes = n > DIAS_PARA_MARCAR_MESES;
  const cadaCuantos = Math.max(1, Math.ceil(64 / paso));
  const llevaFecha = (d: DiaDeVentas, i: number) => (porMes ? d.fecha.endsWith("-01") : i % cadaCuantos === 0);
  const centro = (i: number) => paso * (i + 0.5);

  // El tooltip va al costado de la barra, sin pisarla.
  const alCostado = anchoDeBarra(paso) / 2 + 8;
  const xActivo = indiceActivo === null ? 0 : anchoEje + centro(indiceActivo) - desplazado;
  const claves = (["locales", "web"] as const).filter((c) => canal === "todas" || canal === c);

  return (
    <div className="fin-grafico">
      <ul className="fin-grafico-leyenda" aria-hidden="true">
        {claves.map((c) => (
          <li key={c}>
            <span className="ven-clave" data-serie={c} />
            {c === "web" ? "Web" : "Locales"}
          </li>
        ))}
      </ul>

      <div
        ref={marcoRef}
        className="fin-grafico-marco ven-marco"
        tabIndex={0}
        role="group"
        aria-label="Gráfico de ventas por día. Con las flechas recorrés los días y con Enter ves las ventas del que elijas; la tabla con los mismos datos está a continuación."
        aria-describedby={`${id}-lectura`}
        onKeyDown={teclado}
        onFocus={() => {
          // Al tocar o hacer clic ya se sabe qué día es: solo el teclado arranca en el elegido.
          if (!conPuntero.current && indiceElegido >= 0) setActivo((a) => a ?? indiceElegido);
        }}
        onBlur={() => {
          conPuntero.current = false;
          setActivo(null);
        }}
      >
        <svg width={anchoEje} height={ALTO_TOTAL} aria-hidden="true" focusable="false" className="fin-grafico-svg ven-eje">
          {serie &&
            marcasY.map((v) => (
              <text key={v} className="fin-eje-texto" x={anchoEje - 8} y={y(v)} dy="0.32em" textAnchor="end">
                {montoEje(v)}
              </text>
            ))}
        </svg>

        {/* tabIndex -1: sin él, el navegador agrega una parada de Tab más por ser una zona que se desliza. */}
        <div
          ref={deslizaRef}
          className="ven-desliza"
          tabIndex={-1}
          data-se-desliza={seDesliza || undefined}
          data-hay-antes={(seDesliza && desplazado > 1) || undefined}
          data-hay-despues={(seDesliza && desplazado < anchoTotal - anchoVisible - 1) || undefined}
          onScroll={(e) => setDesplazado(e.currentTarget.scrollLeft)}
        >
          <svg
            width={anchoTotal}
            height={ALTO_TOTAL}
            viewBox={`0 0 ${anchoTotal} ${ALTO_TOTAL}`}
            aria-hidden="true"
            focusable="false"
            className="fin-grafico-svg"
          >
            {indiceElegido >= 0 && (
              <rect className="ven-elegido" x={paso * indiceElegido} y={ARRIBA - 6} width={paso} height={ALTO + 6} />
            )}
            {indiceActivo !== null && indiceActivo !== indiceElegido && (
              <rect className="ven-senalado" x={paso * indiceActivo} y={ARRIBA - 6} width={paso} height={ALTO + 6} />
            )}
            {marcasY.map((v) => (
              <line
                key={v}
                className={v === 0 ? "fin-eje-base" : "fin-eje-grilla"}
                x1={0}
                x2={anchoTotal}
                y1={y(v)}
                y2={y(v)}
              />
            ))}
            {serie && <Barras serie={serie} paso={paso} tope={tope} />}
            {indiceElegido >= 0 && (
              <path className="ven-marca" d={`M${centro(indiceElegido) - 5},${BASE + 9}l5,-6l5,6z`} />
            )}
            {serie?.map((d, i) => {
              if (!llevaFecha(d, i)) return null;
              const x = centro(i);
              const [ancla, xTexto]: ["start" | "end" | "middle", number] =
                x < 20 ? ["start", 0] : x > anchoTotal - 20 ? ["end", anchoTotal] : ["middle", x];
              return (
                <text key={d.fecha} className="fin-eje-texto" x={xTexto} y={BASE + 25} textAnchor={ancla}>
                  {diaCorto(d.fecha)}
                </text>
              );
            })}
            {serie && (
              <rect
                className="ven-zona"
                x={0}
                y={0}
                width={anchoTotal}
                height={ALTO_TOTAL}
                onPointerDown={(e) => {
                  conPuntero.current = true;
                  senalar(e);
                }}
                onPointerMove={senalar}
                onPointerLeave={() => setActivo(null)}
                onPointerCancel={() => {
                  conPuntero.current = false;
                  setActivo(null);
                }}
                onClick={(e) => {
                  conPuntero.current = false;
                  onElegir(serie[columnaEn(e)].fecha);
                }}
              />
            )}
          </svg>
        </div>

        {dia && (
          <div
            className="fin-tooltip ven-tooltip"
            aria-hidden="true"
            style={
              xActivo > ancho / 2
                ? { right: Math.min(Math.max(4, ancho - xActivo + alCostado), Math.max(4, ancho - ANCHO_TOOLTIP)) }
                : { left: Math.min(Math.max(4, xActivo + alCostado), Math.max(4, ancho - ANCHO_TOOLTIP)) }
            }
          >
            <p className="fin-tooltip-dia">{diaLargo(dia.fecha)}</p>
            {dia.cantidad === 0 ? (
              <p>Sin ventas</p>
            ) : (
              <>
                <p>
                  <strong>{formatearMonto(vendidoEn(dia))}</strong> <span className="muted">vendido</span>
                </p>
                {dia.vendidoLocales > 0 && dia.vendidoWeb > 0 && (
                  <>
                    <p className="ven-tooltip-canal">
                      <span className="ven-clave" data-serie="locales" />
                      {formatearMonto(dia.vendidoLocales)} <span className="muted">local</span>
                    </p>
                    <p className="ven-tooltip-canal">
                      <span className="ven-clave" data-serie="web" />
                      {formatearMonto(dia.vendidoWeb)} <span className="muted">web</span>
                    </p>
                  </>
                )}
                <p>
                  <strong>
                    <MontoConSigno valor={dia.ganancia} />
                  </strong>{" "}
                  <span className="muted">ganancia</span>
                </p>
                {dia.sinCosto > 0 && <p className="ven-sin-costo">{textoSinCosto(dia.sinCosto)}</p>}
              </>
            )}
          </div>
        )}
        <p id={`${id}-lectura`} className="sr-only" aria-live="polite">
          {dia ? lectura(dia) : ""}
        </p>
      </div>

      {serie && <TablaDeDias serie={serie} elegido={elegido} onElegir={onElegir} />}
    </div>
  );
}

/** Más que el fundido de los bordes (28 px en .ven-desliza), que si no apagaría la barra elegida. */
const AIRE_DE_COLUMNA = 36;

/** Corre el gráfico lo justo para que la columna quede entera a la vista. */
function acercarColumna(zona: HTMLDivElement | null, i: number, paso: number) {
  if (!zona) return;
  const desde = paso * i - AIRE_DE_COLUMNA;
  const hasta = paso * (i + 1) + AIRE_DE_COLUMNA;
  if (desde < zona.scrollLeft) zona.scrollLeft = desde;
  else if (hasta > zona.scrollLeft + zona.clientWidth) zona.scrollLeft = hasta - zona.clientWidth;
}

const anchoDeBarra = (paso: number) =>
  Math.min(BARRA_MAXIMA, Math.max(3, Math.min(paso - SEPARACION, Math.round(paso * 0.7))));

/** Rectángulo con la punta de arriba redondeada y la base recta. */
function trazo(x: number, y: number, ancho: number, alto: number, radio: number) {
  const r = Math.min(radio, ancho / 2, alto);
  const f = (v: number) => v.toFixed(2);
  return `M${f(x)},${f(y + alto)}V${f(y + r)}Q${f(x)},${f(y)} ${f(x + r)},${f(y)}H${f(x + ancho - r)}Q${f(x + ancho)},${f(y)} ${f(x + ancho)},${f(y + r)}V${f(y + alto)}Z`;
}

/** Aparte y memorizadas: señalar un día no vuelve a dibujar las barras (pueden ser 366). */
const Barras = memo(function Barras({ serie, paso, tope }: { serie: DiaDeVentas[]; paso: number; tope: number }) {
  const ancho = anchoDeBarra(paso);
  const altoDe = (v: number) => Math.max(ALTO_MINIMO, (v / tope) * ALTO);
  return serie.map((d, i) => {
    const x = paso * (i + 0.5) - ancho / 2;
    const locales = d.vendidoLocales > 0 ? altoDe(d.vendidoLocales) : 0;
    const base = locales > 0 ? locales + SEPARACION : 0;
    // La separación sale del tramo de arriba, así la barra entera mide lo vendido.
    const web = d.vendidoWeb > 0 ? Math.max(ALTO_MINIMO, altoDe(vendidoEn(d)) - base) : 0;
    return (
      <g key={d.fecha}>
        {locales > 0 && (
          <path
            className="ven-barra"
            data-serie="locales"
            data-ancho={ancho}
            data-alto={locales}
            d={trazo(x, BASE - locales, ancho, locales, web > 0 ? 0 : 4)}
          />
        )}
        {web > 0 && (
          <path
            className="ven-barra"
            data-serie="web"
            data-ancho={ancho}
            data-alto={web}
            d={trazo(x, BASE - base - web, ancho, web, 4)}
          />
        )}
      </g>
    );
  });
});

/**
 * Los mismos datos en una tabla para lectores de pantalla. Cada día con ventas tiene su botón, fuera del recorrido con
 * Tab: quien ve la pantalla usa el gráfico o "Día anterior" y "Día siguiente", no una fila de botones invisibles.
 */
const TablaDeDias = memo(function TablaDeDias({
  serie,
  elegido,
  onElegir,
}: {
  serie: DiaDeVentas[];
  elegido: string | null;
  onElegir: (fecha: string) => void;
}) {
  return (
    <div className="sr-only">
      <table>
        <caption>Ventas por día</caption>
        <thead>
          <tr>
            <th scope="col">Día</th>
            <th scope="col">Vendido en el local</th>
            <th scope="col">Vendido por la web</th>
            <th scope="col">Ganancia</th>
          </tr>
        </thead>
        <tbody>
          {serie.map((d) => (
            <tr key={d.fecha}>
              <th scope="row">
                {d.cantidad > 0 ? (
                  <button
                    type="button"
                    tabIndex={-1}
                    aria-current={d.fecha === elegido ? "date" : undefined}
                    onClick={() => onElegir(d.fecha)}
                  >
                    Ver las ventas del {diaLargo(d.fecha)}
                  </button>
                ) : (
                  diaLargo(d.fecha)
                )}
              </th>
              <td>{formatearMonto(d.vendidoLocales)}</td>
              <td>{formatearMonto(d.vendidoWeb)}</td>
              <td>
                {leerMonto(d.ganancia)}
                {d.sinCosto > 0 && ` (${textoSinCosto(d.sinCosto)})`}
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
});
