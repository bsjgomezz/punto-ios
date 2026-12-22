"use client";

import { useEffect, useRef, useState } from "react";
import { BackLink } from "@/components/back-link";
import { Marca } from "@/components/marca";
import { useAuth } from "@/features/auth/auth-provider";
import { SessionBar } from "@/features/auth/session-bar";
import { useMe } from "@/features/auth/use-me";
import { hoyEnArgentina } from "@/features/compras/api";
import { PERMISOS_FINANZAS, mensajeDeError } from "@/features/finanzas/api";
import { diasDelRango, rangoDePeriodo, validarRango, type Rango } from "@/features/finanzas/periodo";
import { PestanasDeSeccion } from "@/features/panel/pestanas-de-seccion";
import { formatearMonto } from "@/features/reparaciones/api";
import { animacionesActivas } from "@/lib/animaciones";
import { ApiError } from "@/lib/api/client";
import {
  diaConVentasAnterior,
  diaConVentasSiguiente,
  leerMonto,
  obtenerVentasDelDia,
  obtenerVentasDelPeriodo,
  rangoEnPalabras,
  ultimoDiaConVentas,
  type Canal,
  type VentasDelDia as DatosDelDia,
  type VentasDelPeriodo,
} from "./api";
import { GraficoVentas } from "./grafico-ventas";
import { MontoConSigno } from "./monto-con-signo";
import { VentasDelDia } from "./ventas-del-dia";

type Periodo = "hoy" | "ultimos_7" | "este_mes" | "personalizado";

const CANALES: { id: Canal; label: string }[] = [
  { id: "todas", label: "Todas" },
  { id: "locales", label: "Locales" },
  { id: "web", label: "Web" },
];

const PERIODOS: { id: Periodo; label: string }[] = [
  { id: "hoy", label: "Hoy" },
  { id: "ultimos_7", label: "7 días" },
  { id: "este_mes", label: "Este mes" },
  { id: "personalizado", label: "Elegir fechas" },
];

const rangoDe = (periodo: Exclude<Periodo, "personalizado">, hoy: string): Rango =>
  periodo === "hoy" ? { desde: hoy, hasta: hoy } : rangoDePeriodo(periodo, hoy);

/** Respuesta de un pedido con la clave de lo que se pidió: solo se muestra si sigue siendo lo que está elegido. */
type Resultado<T> = { clave: string } & (
  | { kind: "listo"; datos: T }
  | { kind: "sinPermiso" }
  | { kind: "error"; mensaje: string }
);

const ERROR_PERIODO = "No se pudieron cargar las ventas. Revisá la conexión e intentá de nuevo.";
const ERROR_DIA = "No se pudieron cargar las ventas de este día. Revisá la conexión e intentá de nuevo.";

function fallo<T>(clave: string, e: unknown, generico: string): Resultado<T> {
  if (e instanceof ApiError && e.status === 403) return { clave, kind: "sinPermiso" };
  return { clave, kind: "error", mensaje: mensajeDeError(e, generico) };
}

/** Sección Ventas: qué se vendió en el local y por la web, y cuánto dejó, por período, por día y venta por venta. */
export function VentasPage() {
  const { user } = useAuth();
  const me = useMe();
  const permisos = me.kind === "listo" ? me.me.permisos : [];
  const puedeVer = permisos.includes(PERMISOS_FINANZAS.ver);

  const [hoy, setHoy] = useState(() => hoyEnArgentina());
  const [canal, setCanal] = useState<Canal>("todas");
  const [periodo, setPeriodo] = useState<Periodo>("este_mes");
  const [personalizado, setPersonalizado] = useState<Rango>(() => rangoDe("este_mes", hoyEnArgentina()));
  /** Día elegido a mano, o fijado al cambiar de canal. null = el último con ventas del período. */
  const [elegido, setElegido] = useState<string | null>(null);
  const [recarga, setRecarga] = useState(0);
  const [recargaDelDia, setRecargaDelDia] = useState(0);
  const [delPeriodo, setDelPeriodo] = useState<Resultado<VentasDelPeriodo> | null>(null);
  const [delDia, setDelDia] = useState<Resultado<DatosDelDia> | null>(null);
  const cabezaDelDia = useRef<HTMLDivElement>(null);

  const errorRango = periodo === "personalizado" ? validarRango(personalizado.desde, personalizado.hasta) : null;
  const { desde, hasta } = periodo === "personalizado" ? personalizado : rangoDe(periodo, hoy);
  const dias = errorRango ? 0 : diasDelRango(desde, hasta);

  const clave = errorRango ? null : `${canal}|${desde}|${hasta}|${recarga}`;
  const vigente = delPeriodo?.clave === clave ? delPeriodo : null;
  const datos = vigente?.kind === "listo" ? vigente.datos : null;

  // El día sale del período: uno de afuera no puede quedar elegido, ni siquiera mientras llega la respuesta.
  const elegidoAdentro = !errorRango && elegido !== null && elegido >= desde && elegido <= hasta ? elegido : null;
  const dia = elegidoAdentro ?? (datos ? ultimoDiaConVentas(datos.serieDiaria) : null);
  const claveDelDia = dia === null ? null : `${canal}|${dia}|${recarga}|${recargaDelDia}`;
  const diaVigente = delDia !== null && delDia.clave === claveDelDia;

  useEffect(() => {
    if (!user || !puedeVer || clave === null) return;
    const controller = new AbortController();
    const guardar = (r: Resultado<VentasDelPeriodo>) => {
      // Lo que llega después de haber cambiado de canal o de período se descarta.
      if (!controller.signal.aborted) setDelPeriodo(r);
    };
    user
      .getIdToken()
      .then((t) => obtenerVentasDelPeriodo(t, desde, hasta, canal, controller.signal))
      .then((d) => guardar({ clave, kind: "listo", datos: d }))
      .catch((e: unknown) => guardar(fallo(clave, e, ERROR_PERIODO)));
    return () => controller.abort();
  }, [user, puedeVer, clave, desde, hasta, canal]);

  useEffect(() => {
    if (!user || !puedeVer || claveDelDia === null || dia === null) return;
    const controller = new AbortController();
    const guardar = (r: Resultado<DatosDelDia>) => {
      if (!controller.signal.aborted) setDelDia(r);
    };
    user
      .getIdToken()
      .then((t) => obtenerVentasDelDia(t, dia, canal, controller.signal))
      .then((d) => guardar({ clave: claveDelDia, kind: "listo", datos: d }))
      .catch((e: unknown) => guardar(fallo(claveDelDia, e, ERROR_DIA)));
    return () => controller.abort();
  }, [user, puedeVer, claveDelDia, dia, canal]);

  function elegirCanal(nuevo: Canal) {
    // Se conserva el día que se está viendo, también el que se abrió solo.
    setElegido(dia);
    setCanal(nuevo);
  }

  function elegirPeriodo(nuevo: Periodo) {
    // "Elegir fechas" arranca desde el período que se estaba viendo.
    if (nuevo === "personalizado" && periodo !== "personalizado") setPersonalizado({ desde, hasta });
    // La app puede quedar abierta de un día para el otro.
    setHoy(hoyEnArgentina());
    setElegido(null);
    setPeriodo(nuevo);
  }

  function cambiarFecha(cual: keyof Rango, valor: string) {
    setElegido(null);
    setPersonalizado((r) => ({ ...r, [cual]: valor }));
  }

  function elegirEnElGrafico(fecha: string) {
    setElegido(fecha);
    // En el celular la lista puede haber quedado debajo de la pantalla: se acerca lo justo para que se vea que cambió.
    cabezaDelDia.current?.scrollIntoView?.({ block: "nearest", behavior: animacionesActivas() ? "smooth" : "auto" });
  }

  const encabezado = (
    <>
      <header className="panel-head">
        <Marca />
        <SessionBar />
      </header>
      <BackLink href="/panel">Volver al panel</BackLink>
      <PestanasDeSeccion ruta="/ventas" />
      <h1 className="page-title">Ventas</h1>
    </>
  );

  if (me.kind === "cargando") {
    return (
      <main className="shell shell-wide">
        {encabezado}
        <p className="gate-message" role="status">
          Cargando…
        </p>
      </main>
    );
  }
  if (!puedeVer || vigente?.kind === "sinPermiso" || delDia?.kind === "sinPermiso") {
    return (
      <main className="shell shell-wide">
        {encabezado}
        <p className="form-error" role="alert">
          {me.kind === "error"
            ? "No se pudo verificar tu rol. Revisá la conexión y volvé a abrir la página."
            : "Tu rol no permite ver las ventas."}
        </p>
      </main>
    );
  }

  const error = vigente?.kind === "error" ? vigente.mensaje : null;
  const vacio = datos !== null && datos.cantidad === 0;
  const enPalabras = errorRango ? "" : rangoEnPalabras({ desde, hasta }, hoy);

  return (
    <main className="shell shell-wide fin-pagina ven-pagina">
      {encabezado}
      <p className="hero-lead">Qué vendiste y cuánto te dejó.</p>

      <div className="ven-filtros">
        <Opciones etiqueta="Canal de venta" opciones={CANALES} elegida={canal} onElegir={elegirCanal} />
        <Opciones etiqueta="Período" opciones={PERIODOS} elegida={periodo} onElegir={elegirPeriodo} />
        {periodo === "personalizado" && (
          <div className="ven-fechas">
            {(["desde", "hasta"] as const).map((cual) => (
              <div className="field" key={cual}>
                <label htmlFor={`ven-${cual}`}>{cual === "desde" ? "Desde" : "Hasta"}</label>
                <input
                  id={`ven-${cual}`}
                  type="date"
                  value={personalizado[cual]}
                  aria-invalid={errorRango !== null || undefined}
                  aria-describedby={errorRango ? "ven-error-rango" : undefined}
                  onChange={(e) => cambiarFecha(cual, e.target.value)}
                />
              </div>
            ))}
          </div>
        )}
      </div>

      {errorRango && (
        <p id="ven-error-rango" className="form-error" role="alert">
          {errorRango}
        </p>
      )}
      {error && (
        <div className="form-error" role="alert">
          <p>{error}</p>
          <button type="button" className="btn btn-quiet" onClick={() => setRecarga((x) => x + 1)}>
            Reintentar
          </button>
        </div>
      )}
      {vacio && (
        <p className="fin-vacio" role="status">
          {canal === "todas" ? "No hubo ventas en este período." : `No hubo ventas ${canal} en este período.`}
          <span className="muted"> {enPalabras}.</span>
        </p>
      )}

      {!errorRango && !error && !vacio && (
        <div className="ven-cuerpo">
          <GananciaDelPeriodo datos={datos} periodo={enPalabras} />

          {datos && datos.sinCosto.cantidad > 0 && (
            <p className="fin-advertencia" role="note">
              <strong>
                {datos.sinCosto.cantidad} {datos.sinCosto.cantidad === 1 ? "venta" : "ventas"} por{" "}
                <span className="fin-nowrap">{formatearMonto(datos.sinCosto.monto)}</span> sin costo cargado:
              </strong>{" "}
              {datos.sinCosto.cantidad === 1 ? "no suma" : "no suman"} a la ganancia.
            </p>
          )}

          {dias > 1 && (
            <section className="fin-bloque" aria-labelledby="ven-grafico-titulo">
              <h2 id="ven-grafico-titulo" className="fin-bloque-titulo">
                Ventas por día
              </h2>
              <GraficoVentas
                serie={datos?.serieDiaria ?? null}
                dias={dias}
                canal={canal}
                elegido={dia}
                onElegir={elegirEnElGrafico}
              />
            </section>
          )}

          {(dia !== null || delDia !== null) && (
            <VentasDelDia
              dia={dia}
              hoy={hoy}
              canal={canal}
              lectura={{
                cargando: !diaVigente,
                datos: delDia?.kind === "listo" ? delDia.datos : null,
                error: diaVigente && delDia.kind === "error" ? delDia.mensaje : null,
              }}
              vecinos={
                dias > 1 && dia !== null
                  ? {
                      anterior: datos ? diaConVentasAnterior(datos.serieDiaria, dia) : null,
                      siguiente: datos ? diaConVentasSiguiente(datos.serieDiaria, dia) : null,
                    }
                  : null
              }
              permisos={permisos}
              cabezaRef={cabezaDelDia}
              onElegir={setElegido}
              onReintentar={() => setRecargaDelDia((x) => x + 1)}
            />
          )}
        </div>
      )}
    </main>
  );
}

/** Botones de una sola elección (aria-pressed), de 44 px de alto. */
function Opciones<T extends string>({
  etiqueta,
  opciones,
  elegida,
  onElegir,
}: {
  etiqueta: string;
  opciones: { id: T; label: string }[];
  elegida: T;
  onElegir: (id: T) => void;
}) {
  return (
    <div className="ven-opciones" role="group" aria-label={etiqueta}>
      {opciones.map((o) => (
        <button
          key={o.id}
          type="button"
          className="ven-opcion"
          aria-pressed={o.id === elegida}
          onClick={() => onElegir(o.id)}
        >
          {o.label}
        </button>
      ))}
    </div>
  );
}

/** Lo primero que se lee: cuánto ganó. Sin datos (cargando) queda el mismo marco, nunca los números de antes. */
function GananciaDelPeriodo({ datos, periodo }: { datos: VentasDelPeriodo | null; periodo: string }) {
  return (
    <section className="fin-bloque fin-hero ven-hero" aria-labelledby="ven-ganancia-titulo" aria-busy={datos === null}>
      <p id="ven-ganancia-titulo" className="fin-etiqueta">
        Ganancia neta
      </p>
      <div className="ven-hero-linea">
        <p className="fin-cifra ven-cifra">
          {datos ? <MontoConSigno valor={datos.ganancia} /> : <span className="ven-calculando">Calculando…</span>}
        </p>
        <p className="fin-texto">{periodo}</p>
      </div>
      <dl className="ven-totales">
        <div>
          <dt>Vendido</dt>
          <dd>{datos ? formatearMonto(datos.vendido) : "…"}</dd>
        </div>
        <div>
          <dt>Costo</dt>
          <dd>{datos ? formatearMonto(datos.costo) : "…"}</dd>
        </div>
      </dl>
      <p className="fin-nota">No descuenta alquiler ni otros gastos.</p>
      <p className="sr-only" role="status">
        {datos ? `Ganancia neta ${leerMonto(datos.ganancia)}, vendido ${leerMonto(datos.vendido)}.` : "Calculando…"}
      </p>
    </section>
  );
}
