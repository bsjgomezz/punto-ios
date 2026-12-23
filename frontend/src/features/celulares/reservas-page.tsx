"use client";

import Link from "next/link";
import { useEffect, useId, useRef, useState, type FormEvent, type KeyboardEvent } from "react";
import { BackLink } from "@/components/back-link";
import { useAuth } from "@/features/auth/auth-provider";
import { SessionBar } from "@/features/auth/session-bar";
import { useMe } from "@/features/auth/use-me";
import type { Pagina } from "@/features/clientes/api";
import { formatearMonto, nombreDeMetodoDePago } from "@/features/reparaciones/api";
import { parsearEntero } from "@/features/accesorios/monto";
import { ApiError } from "@/lib/api/client";
import { conservarLoEscrito, useAlSalir } from "@/lib/pantalla-conservada";
import {
  LIMITES_RESERVA,
  guardarAjustesReservas,
  listarReservas,
  listarVentas,
  nombreDeEstadoReserva,
  obtenerAjustesReservas,
  textoDeVencimientoDeReserva,
  type EquipoDeResumen,
  type ReservaResumen,
  type VentaResumen,
} from "./reservas-api";
import { AccionesDeSena } from "./sena-por-decidir";
import { Marca } from "@/components/marca";
import { PestanasDeSeccion } from "@/features/panel/pestanas-de-seccion";
import { tituloSinConexion, usePuedeGuardar } from "@/features/pwa/use-puede-guardar";

type Pestana = "activas" | "por_decidir" | "ventas";

const PESTANAS: { id: Pestana; texto: string }[] = [
  { id: "activas", texto: "Activas" },
  { id: "por_decidir", texto: "Señas por decidir" },
  { id: "ventas", texto: "Ventas" },
];

const formatoFecha = new Intl.DateTimeFormat("es-AR", { dateStyle: "medium", timeStyle: "short" });

function fecha(iso: string) {
  const f = new Date(iso);
  return Number.isNaN(f.getTime()) ? iso : formatoFecha.format(f);
}

const nombreDelEquipo = (e: EquipoDeResumen) => `${e.marca} ${e.modelo} ${e.almacenamiento}`;

type Resultado<T> =
  | { clave: string; kind: "listo"; pagina: Pagina<T>; ahora: number }
  | { clave: string; kind: "sinPermiso" }
  | { clave: string; kind: "error" };

/** Lee una página cada vez que cambia `clave`; `recargar` la vuelve a pedir. */
function usePagina<T>(clave: string, leer: (token: string, signal: AbortSignal) => Promise<Pagina<T>>) {
  const { user } = useAuth();
  const [recarga, setRecarga] = useState(0);
  const [resultado, setResultado] = useState<Resultado<T> | null>(null);
  const leerRef = useRef(leer);
  useEffect(() => {
    leerRef.current = leer;
  }, [leer]);

  const claveCompleta = `${clave}|${recarga}`;

  useEffect(() => {
    if (!user) return;
    const controller = new AbortController();
    user
      .getIdToken()
      .then((t) => leerRef.current(t, controller.signal))
      .then((pagina) => setResultado({ clave: claveCompleta, kind: "listo", pagina, ahora: Date.now() }))
      .catch((error: unknown) => {
        if (controller.signal.aborted) return;
        setResultado({
          clave: claveCompleta,
          kind: error instanceof ApiError && error.status === 403 ? "sinPermiso" : "error",
        });
      });
    return () => controller.abort();
  }, [user, claveCompleta]);

  return { resultado, actualizando: resultado?.clave !== claveCompleta, recargar: () => setRecarga((n) => n + 1) };
}

function Paginador({
  pagina,
  actualizando,
  etiqueta,
  onPagina,
}: {
  pagina: Pagina<unknown>;
  actualizando: boolean;
  etiqueta: string;
  onPagina: (page: number) => void;
}) {
  if (pagina.totalPages <= 1) return null;
  return (
    <nav className="pager" aria-label={etiqueta}>
      <button
        type="button"
        className="btn btn-quiet"
        disabled={pagina.page <= 1 || actualizando}
        onClick={() => onPagina(pagina.page - 1)}
      >
        Anterior
      </button>
      <span>
        Página {pagina.page} de {pagina.totalPages}
      </span>
      <button
        type="button"
        className="btn btn-quiet"
        disabled={pagina.page >= pagina.totalPages || actualizando}
        onClick={() => onPagina(pagina.page + 1)}
      >
        Siguiente
      </button>
    </nav>
  );
}

function EstadoDeCarga({ resultado, cargando }: { resultado: Resultado<unknown> | null; cargando: string }) {
  if (!resultado) {
    return (
      <p className="gate-message" role="status">
        {cargando}
      </p>
    );
  }
  if (resultado.kind === "sinPermiso") {
    return (
      <p className="form-error" role="alert">
        Tu rol no permite ver las reservas ni las ventas de celulares.
      </p>
    );
  }
  if (resultado.kind === "error") {
    return (
      <p className="form-error" role="alert">
        No se pudo cargar la lista. Fijate si hay internet y si la compu del local está prendida, y probá de nuevo.
      </p>
    );
  }
  return null;
}

const cantidad = (n: number, singular: string, plural: string) => `${n} ${n === 1 ? singular : plural}`;

/** Reservas activas, la que vence primero arriba. */
function PanelActivas() {
  const [page, setPage] = useState(1);
  const { resultado, actualizando } = usePagina<ReservaResumen>(`activas|${page}`, (t, signal) =>
    listarReservas(t, { estado: "activas", page }, signal),
  );
  const pagina = resultado?.kind === "listo" ? resultado.pagina : null;
  const ahora = resultado?.kind === "listo" ? resultado.ahora : 0;

  return (
    <>
      <EstadoDeCarga resultado={resultado} cargando="Cargando reservas…" />
      {pagina && (
        <>
          <p className="list-count" role="status">
            {pagina.totalCount === 0 ? "No hay reservas activas." : cantidad(pagina.totalCount, "reserva activa", "reservas activas")}
          </p>
          <ul className="client-list" aria-busy={actualizando}>
            {pagina.items.map((r) => {
              const vence = textoDeVencimientoDeReserva(r.venceEn, ahora);
              return (
                <li key={r.id}>
                  <Link className="orden-row pedido-row" href={`/celulares/${r.celularId}`}>
                    <span className="orden-row-cuerpo">
                      <span className="client-name">
                        {nombreDelEquipo(r)}
                        {r.color && <span className="client-meta"> · {r.color}</span>}
                      </span>{" "}
                      <span className="client-meta">
                        {r.cliente.nombre} · Seña {formatearMonto(r.montoSena)} de {formatearMonto(r.precioAcordado)}
                      </span>
                    </span>{" "}
                    <span className="estado-chip" data-estado="reservado">
                      {vence ?? fecha(r.venceEn)}
                    </span>
                  </Link>
                </li>
              );
            })}
          </ul>
          <Paginador pagina={pagina} actualizando={actualizando} etiqueta="Páginas de reservas activas" onPagina={setPage} />
        </>
      )}
    </>
  );
}

/** Reservas vencidas o canceladas cuya seña falta decidir (devuelta o retenida). */
function PanelPorDecidir({ puedeVender }: { puedeVender: boolean }) {
  const [page, setPage] = useState(1);
  const [mensaje, setMensaje] = useState<string | null>(null);
  useAlSalir(() => setMensaje(null));
  const { resultado, actualizando, recargar } = usePagina<ReservaResumen>(`por_decidir|${page}`, (t, signal) =>
    listarReservas(t, { estado: "por_decidir", page }, signal),
  );
  const pagina = resultado?.kind === "listo" ? resultado.pagina : null;

  return (
    <>
      {mensaje && (
        <p className="identity" data-state="ok" role="status">
          {mensaje}
        </p>
      )}
      <EstadoDeCarga resultado={resultado} cargando="Cargando señas por decidir…" />
      {pagina && (
        <>
          <p className="list-count" role="status">
            {pagina.totalCount === 0 ? "No hay señas por decidir." : cantidad(pagina.totalCount, "seña por decidir", "señas por decidir")}
          </p>
          <ul className="client-list" aria-busy={actualizando}>
            {pagina.items.map((r) => (
              <li key={r.id} className="sena-por-decidir-fila">
                <p>
                  <Link href={`/celulares/${r.celularId}`} className="client-name">
                    {nombreDelEquipo(r)}
                  </Link>{" "}
                  <span className="client-meta">
                    · {r.cliente.nombre} · {nombreDeEstadoReserva(r.estado)}
                    {r.estado === "vencida" ? ` el ${fecha(r.venceEn)}` : ""}
                  </span>
                </p>
                <p>
                  Seña de {formatearMonto(r.montoSena)} ({nombreDeMetodoDePago(r.metodoPagoSena)})
                  {r.motivoCancelacion && <span className="client-meta texto-largo"> · Motivo: {r.motivoCancelacion}</span>}
                </p>
                {puedeVender && (
                  <AccionesDeSena
                    reserva={r}
                    onDecidida={(texto) => {
                      setMensaje(`${texto} ${nombreDelEquipo(r)} de ${r.cliente.nombre}.`);
                      recargar();
                    }}
                    onRecargar={recargar}
                  />
                )}
              </li>
            ))}
          </ul>
          <Paginador pagina={pagina} actualizando={actualizando} etiqueta="Páginas de señas por decidir" onPagina={setPage} />
        </>
      )}
    </>
  );
}

/** Ventas, la más nueva primero, con filtro opcional por fecha. Ganancia solo con `celulares.ver_costos`. */
function PanelVentas({ puedeVerCostos }: { puedeVerCostos: boolean }) {
  const idDesde = useId();
  const idHasta = useId();
  const [filtros, setFiltros] = useState({ desde: "", hasta: "", page: 1 });
  const { resultado, actualizando } = usePagina<VentaResumen>(`ventas|${filtros.desde}|${filtros.hasta}|${filtros.page}`, (t, signal) =>
    listarVentas(t, filtros, signal),
  );
  const pagina = resultado?.kind === "listo" ? resultado.pagina : null;

  return (
    <>
      <div className="toolbar">
        <div className="field">
          <label htmlFor={idDesde}>Desde</label>
          <input
            id={idDesde}
            type="date"
            value={filtros.desde}
            onChange={(e) => setFiltros((f) => ({ ...f, desde: e.target.value, page: 1 }))}
          />
        </div>
        <div className="field">
          <label htmlFor={idHasta}>Hasta</label>
          <input
            id={idHasta}
            type="date"
            value={filtros.hasta}
            onChange={(e) => setFiltros((f) => ({ ...f, hasta: e.target.value, page: 1 }))}
          />
        </div>
      </div>
      <EstadoDeCarga resultado={resultado} cargando="Cargando ventas…" />
      {pagina && (
        <>
          <p className="list-count" role="status">
            {pagina.totalCount === 0 ? "No hay ventas para mostrar." : cantidad(pagina.totalCount, "venta", "ventas")}
          </p>
          <ul className="client-list" aria-busy={actualizando}>
            {pagina.items.map((v) => (
              <li key={v.id}>
                <Link className="orden-row pedido-row" href={`/celulares/${v.celularId}`}>
                  <span className="orden-row-cuerpo">
                    <span className="client-name">
                      {nombreDelEquipo(v)}
                      {v.color && <span className="client-meta"> · {v.color}</span>}
                    </span>{" "}
                    <span className="client-meta">
                      {v.cliente?.nombre ?? (v.pedido ? `Pedido ${v.pedido.numero}` : "Consumidor final")} · {fecha(v.vendidaEn)}
                      {puedeVerCostos && v.ganancia !== undefined && v.ganancia !== null && (
                        <> · Ganancia {formatearMonto(v.ganancia)}</>
                      )}
                    </span>
                  </span>{" "}
                  <span className="client-name">{formatearMonto(v.precioFinal)}</span>
                </Link>
              </li>
            ))}
          </ul>
          <Paginador
            pagina={pagina}
            actualizando={actualizando}
            etiqueta="Páginas de ventas"
            onPagina={(page) => setFiltros((f) => ({ ...f, page }))}
          />
        </>
      )}
    </>
  );
}

type ErroresAjustes = { porcentajeSena?: string; horasDeReserva?: string; general?: string };

const MENSAJE_PORCENTAJE = `Escribí un porcentaje entero entre ${LIMITES_RESERVA.porcentajeMin} y ${LIMITES_RESERVA.porcentajeMax}.`;
const MENSAJE_HORAS = `Escribí una cantidad entera de horas entre ${LIMITES_RESERVA.horasMin} y ${LIMITES_RESERVA.horasMax} (30 días).`;

/** Errores por campo de un 400 del backend (`errors` de ProblemDetails, con las claves en cualquier mayúscula). */
function erroresDelBackend(error: unknown): ErroresAjustes {
  if (!(error instanceof ApiError)) return { general: "No se pudieron guardar los ajustes. Intentá de nuevo." };
  if (error.status === 403) return { general: "Tu rol no permite cambiar los ajustes de reservas." };
  const resultado: ErroresAjustes = {};
  const errores = error.problem?.errors;
  if (error.status === 400 && errores && typeof errores === "object" && !Array.isArray(errores)) {
    for (const clave of Object.keys(errores)) {
      const campo = clave.toLowerCase();
      if (campo.includes("porcentaje")) resultado.porcentajeSena = MENSAJE_PORCENTAJE;
      else if (campo.includes("horas")) resultado.horasDeReserva = MENSAJE_HORAS;
    }
  }
  if (!resultado.porcentajeSena && !resultado.horasDeReserva) {
    resultado.general = error.problem?.title ?? "No se pudieron guardar los ajustes. Intentá de nuevo.";
  }
  return resultado;
}

/** Porcentaje de seña y horas de reserva por defecto del local (pide `celulares.vender` y `celulares.ver_costos`). */
function AjustesDeReservas() {
  const { user } = useAuth();
  const puedeGuardar = usePuedeGuardar();
  const idPorcentaje = useId();
  const idHoras = useId();
  const idErrorPorcentaje = useId();
  const idErrorHoras = useId();
  const [carga, setCarga] = useState<"cargando" | "listo" | "error">("cargando");
  const [{ porcentaje, horas }, setValores] = useState({ porcentaje: "", horas: "" });
  /** Lo último que mandó el servidor: lo que difiera es lo que se escribió sin guardar, y al volver a la pantalla queda. */
  const delServidor = useRef<{ porcentaje: string; horas: string } | null>(null);
  const [errores, setErrores] = useState<ErroresAjustes>({});
  const [guardando, setGuardando] = useState(false);
  const [mensaje, setMensaje] = useState<string | null>(null);

  useEffect(() => {
    if (!user) return;
    const controller = new AbortController();
    user
      .getIdToken()
      .then((t) => obtenerAjustesReservas(t, controller.signal))
      .then((ajustes) => {
        const anterior = delServidor.current;
        const nuevos = { porcentaje: String(ajustes.porcentajeSena), horas: String(ajustes.horasDeReserva) };
        delServidor.current = nuevos;
        setValores((escrito) => conservarLoEscrito(escrito, anterior, nuevos));
        setCarga("listo");
      })
      .catch(() => {
        if (!controller.signal.aborted) setCarga((previa) => (previa === "listo" ? previa : "error"));
      });
    return () => controller.abort();
  }, [user]);
  useAlSalir(() => setMensaje(null));

  async function guardar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    if (!user) return;
    setMensaje(null);
    const porcentajeSena = parsearEntero(porcentaje);
    const horasDeReserva = parsearEntero(horas);
    const nuevos: ErroresAjustes = {};
    if (Number.isNaN(porcentajeSena) || porcentajeSena < LIMITES_RESERVA.porcentajeMin || porcentajeSena > LIMITES_RESERVA.porcentajeMax) {
      nuevos.porcentajeSena = MENSAJE_PORCENTAJE;
    }
    if (Number.isNaN(horasDeReserva) || horasDeReserva < LIMITES_RESERVA.horasMin || horasDeReserva > LIMITES_RESERVA.horasMax) {
      nuevos.horasDeReserva = MENSAJE_HORAS;
    }
    setErrores(nuevos);
    if (nuevos.porcentajeSena || nuevos.horasDeReserva) return;
    setGuardando(true);
    try {
      const guardados = await guardarAjustesReservas(await user.getIdToken(), { porcentajeSena, horasDeReserva });
      delServidor.current = { porcentaje: String(guardados.porcentajeSena), horas: String(guardados.horasDeReserva) };
      setValores(delServidor.current);
      setMensaje(`Ajustes guardados: seña del ${guardados.porcentajeSena} % y reservas de ${guardados.horasDeReserva} h.`);
    } catch (e) {
      setErrores(erroresDelBackend(e));
    } finally {
      setGuardando(false);
    }
  }

  return (
    <section aria-label="Ajustes de reservas" className="client-form">
      <h2 className="client-form-title">Ajustes de reservas</h2>
      <p className="client-meta">Valores con los que arranca cada reserva nueva; en cada una se pueden cambiar.</p>
      {carga === "cargando" && (
        <p className="gate-message" role="status">
          Cargando ajustes…
        </p>
      )}
      {carga === "error" && (
        <p className="form-error" role="alert">
          No se pudieron cargar los ajustes de reservas. Intentá de nuevo.
        </p>
      )}
      {carga === "listo" && (
        <form onSubmit={(e) => void guardar(e)} noValidate className="ajustes-reservas-form">
          <div className="form-grid">
            <div className="field">
              <label htmlFor={idPorcentaje}>Seña (% del precio)</label>
              <input
                id={idPorcentaje}
                type="number"
                inputMode="numeric"
                min={LIMITES_RESERVA.porcentajeMin}
                max={LIMITES_RESERVA.porcentajeMax}
                step={1}
                value={porcentaje}
                disabled={guardando}
                aria-invalid={errores.porcentajeSena ? true : undefined}
                aria-describedby={errores.porcentajeSena ? idErrorPorcentaje : undefined}
                onChange={(e) => setValores((v) => ({ ...v, porcentaje: e.target.value }))}
              />
              {errores.porcentajeSena && (
                <p id={idErrorPorcentaje} className="monto-ayuda" data-error>
                  {errores.porcentajeSena}
                </p>
              )}
            </div>
            <div className="field">
              <label htmlFor={idHoras}>Duración de la reserva (horas)</label>
              <input
                id={idHoras}
                type="number"
                inputMode="numeric"
                min={LIMITES_RESERVA.horasMin}
                max={LIMITES_RESERVA.horasMax}
                step={1}
                value={horas}
                disabled={guardando}
                aria-invalid={errores.horasDeReserva ? true : undefined}
                aria-describedby={errores.horasDeReserva ? idErrorHoras : undefined}
                onChange={(e) => setValores((v) => ({ ...v, horas: e.target.value }))}
              />
              {errores.horasDeReserva && (
                <p id={idErrorHoras} className="monto-ayuda" data-error>
                  {errores.horasDeReserva}
                </p>
              )}
            </div>
          </div>
          {errores.general && (
            <p className="form-error" role="alert">
              {errores.general}
            </p>
          )}
          {mensaje && (
            <p className="identity" data-state="ok" role="status">
              {mensaje}
            </p>
          )}
          <div className="form-actions">
            <button type="submit" className="btn" disabled={guardando || !puedeGuardar} title={tituloSinConexion(puedeGuardar)}>
              {guardando ? "Guardando…" : "Guardar ajustes"}
            </button>
          </div>
        </form>
      )}
    </section>
  );
}

/**
 * Reservas y ventas de celulares: pestañas "Activas" (vence primero), "Señas por decidir" y "Ventas"; y, con
 * `celulares.vender` y `celulares.ver_costos`, la tarjeta de ajustes de reservas.
 */
export function ReservasPage() {
  const me = useMe();
  const permisos = me.kind === "listo" ? me.me.permisos : [];
  const puedeVender = permisos.includes("celulares.vender");
  const puedeVerCostos = permisos.includes("celulares.ver_costos");

  const [pestana, setPestana] = useState<Pestana>("activas");
  const botones = useRef<Partial<Record<Pestana, HTMLButtonElement | null>>>({});

  function elegir(id: Pestana, enfocar: boolean) {
    setPestana(id);
    if (enfocar) botones.current[id]?.focus();
  }

  function alTeclear(evento: KeyboardEvent<HTMLDivElement>) {
    const actual = PESTANAS.findIndex((p) => p.id === pestana);
    let siguiente: number | null = null;
    if (evento.key === "ArrowRight") siguiente = (actual + 1) % PESTANAS.length;
    else if (evento.key === "ArrowLeft") siguiente = (actual - 1 + PESTANAS.length) % PESTANAS.length;
    else if (evento.key === "Home") siguiente = 0;
    else if (evento.key === "End") siguiente = PESTANAS.length - 1;
    if (siguiente === null) return;
    evento.preventDefault();
    elegir(PESTANAS[siguiente].id, true);
  }

  return (
    <main className="shell shell-wide">
      <header className="panel-head">
        <Marca />
        <SessionBar />
      </header>

      <BackLink href="/panel">Volver al panel</BackLink>
      <PestanasDeSeccion ruta="/celulares/reservas" />

      <div className="section-head">
        <h1 className="page-title">Reservas y ventas</h1>
      </div>

      <div className="reservas-pestanas" role="tablist" aria-label="Reservas y ventas" onKeyDown={alTeclear}>
        {PESTANAS.map(({ id, texto }) => {
          const activa = pestana === id;
          return (
            <button
              key={id}
              ref={(el) => {
                botones.current[id] = el;
              }}
              type="button"
              role="tab"
              id={`reservas-pestana-${id}`}
              aria-selected={activa}
              aria-controls={`reservas-panel-${id}`}
              tabIndex={activa ? 0 : -1}
              className="reservas-pestana"
              onClick={() => elegir(id, false)}
            >
              {texto}
            </button>
          );
        })}
      </div>

      <div
        role="tabpanel"
        id={`reservas-panel-${pestana}`}
        aria-labelledby={`reservas-pestana-${pestana}`}
        tabIndex={0}
        className="reservas-panel"
      >
        {pestana === "activas" && <PanelActivas />}
        {pestana === "por_decidir" && <PanelPorDecidir puedeVender={puedeVender} />}
        {pestana === "ventas" && <PanelVentas puedeVerCostos={puedeVerCostos} />}
      </div>

      {puedeVender && puedeVerCostos && <AjustesDeReservas />}
    </main>
  );
}
