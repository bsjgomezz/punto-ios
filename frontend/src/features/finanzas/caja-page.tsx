"use client";

import { useCallback, useEffect, useId, useRef, useState, type FormEvent } from "react";
import { BackLink } from "@/components/back-link";
import { CampoMonto } from "@/components/campo-monto";
import { montoParaCampo, parsearMonto } from "@/features/accesorios/monto";
import { useAuth } from "@/features/auth/auth-provider";
import { SessionBar } from "@/features/auth/session-bar";
import { useMe } from "@/features/auth/use-me";
import type { Pagina } from "@/features/clientes/api";
import { formatearMonto } from "@/features/reparaciones/api";
import { ApiError } from "@/lib/api/client";
import {
  LIMITES_FINANZAS,
  PERMISOS_FINANZAS,
  abrirCaja,
  calcularDiferencia,
  cerrarCaja,
  codigoDeError,
  esIngreso,
  formatearDiaAr,
  formatearDiaHora,
  formatearHora,
  listarCajas,
  mensajeDeError,
  nombreDeOrigen,
  obtenerCajaActual,
  signoDiferencia,
  type CajaActual,
  type CajaDiaria,
} from "./api";
import { DialogoFormulario } from "./dialogo-formulario";
import { useNombresDeUsuarios } from "./use-nombres-de-usuarios";
import { Marca } from "@/components/marca";
import { PestanasDeSeccion } from "@/features/panel/pestanas-de-seccion";
import { tituloSinConexion, usePuedeGuardar } from "@/features/pwa/use-puede-guardar";

type Tab = "dia" | "cierres";
const TABS: { id: Tab; label: string }[] = [
  { id: "dia", label: "Caja del día" },
  { id: "cierres", label: "Cierres anteriores" },
];

type EstadoCaja =
  | { kind: "cargando" }
  | { kind: "listo"; actual: CajaActual }
  | { kind: "sinPermiso" }
  | { kind: "error"; mensaje: string };

type EstadoHistorial =
  | { clave: string; kind: "listo"; pagina: Pagina<CajaDiaria> }
  | { clave: string; kind: "error"; mensaje: string };

const ERROR_CARGA = "No se pudo cargar la caja. Verificá que el backend esté corriendo e intentá de nuevo.";

/** Caja diaria del efectivo (F11): abrir con el inicial, ver lo esperado en vivo, cerrar contando e historial. */
export function CajaPage() {
  const { user } = useAuth();
  const puedeGuardar = usePuedeGuardar();
  const me = useMe();
  const nombre = useNombresDeUsuarios(me);
  const puedeOperar = me.kind === "listo" && me.me.permisos.includes(PERMISOS_FINANZAS.caja);

  const [tab, setTab] = useState<Tab>("dia");
  const tabsRef = useRef<Array<HTMLButtonElement | null>>([]);
  const [recarga, setRecarga] = useState(0);
  const [estado, setEstado] = useState<EstadoCaja>({ kind: "cargando" });
  const [aviso, setAviso] = useState<string | null>(null);

  // Abrir
  const [efectivoInicial, setEfectivoInicial] = useState("");
  const [abriendo, setAbriendo] = useState(false);
  const [errorAbrir, setErrorAbrir] = useState<string | null>(null);

  // Cerrar
  const [cerrando, setCerrando] = useState(false);
  const [contado, setContado] = useState("");
  const [nota, setNota] = useState("");
  const [enviandoCierre, setEnviandoCierre] = useState(false);
  const [errorCierre, setErrorCierre] = useState<string | null>(null);
  /** Esperado que devolvió el backend al rechazar el cierre (llegó un cobro mientras se contaba). */
  const [esperadoServidor, setEsperadoServidor] = useState<number | null>(null);
  const [resumenCierre, setResumenCierre] = useState<CajaDiaria | null>(null);

  // Historial
  const [pageHistorial, setPageHistorial] = useState(1);
  const [recargaHistorial, setRecargaHistorial] = useState(0);
  const [historial, setHistorial] = useState<EstadoHistorial | null>(null);
  const claveHistorial = `${pageHistorial}|${recargaHistorial}`;

  useEffect(() => {
    if (!user || !puedeOperar) return;
    const controller = new AbortController();
    user
      .getIdToken()
      .then((t) => obtenerCajaActual(t, controller.signal))
      .then((actual) => {
        setEstado({ kind: "listo", actual });
        if (!actual.abierta) setEfectivoInicial(montoParaCampo(actual.sugerenciaEfectivoInicial));
      })
      .catch((e: unknown) => {
        if (controller.signal.aborted) return;
        if (e instanceof ApiError && e.status === 403) return setEstado({ kind: "sinPermiso" });
        setEstado({ kind: "error", mensaje: ERROR_CARGA });
      });
    return () => controller.abort();
  }, [user, puedeOperar, recarga]);

  useEffect(() => {
    if (!user || !puedeOperar || tab !== "cierres") return;
    const controller = new AbortController();
    const clave = claveHistorial;
    user
      .getIdToken()
      .then((t) => listarCajas(t, pageHistorial, controller.signal))
      .then((pagina) => setHistorial({ clave, kind: "listo", pagina }))
      .catch((e: unknown) => {
        if (controller.signal.aborted) return;
        setHistorial({ clave, kind: "error", mensaje: mensajeDeError(e, "No se pudieron cargar los cierres anteriores.") });
      });
    return () => controller.abort();
  }, [user, puedeOperar, tab, pageHistorial, claveHistorial]);

  const recargar = useCallback(() => setRecarga((n) => n + 1), []);

  async function abrir(event: FormEvent) {
    event.preventDefault();
    if (!user || abriendo || !puedeGuardar) return;
    const monto = parsearMonto(efectivoInicial);
    if (monto === undefined || Number.isNaN(monto) || monto < 0 || monto > LIMITES_FINANZAS.montoMax) {
      return setErrorAbrir('Escribí el efectivo con el que arrancás, como "40.000" o "0".');
    }
    setAbriendo(true);
    setErrorAbrir(null);
    setAviso(null);
    try {
      await abrirCaja(await user.getIdToken(), monto);
      setResumenCierre(null);
      setAviso("Caja abierta.");
      setRecargaHistorial((n) => n + 1);
      recargar();
    } catch (e) {
      if (codigoDeError(e) === "caja_ya_abierta") {
        setAviso("Otra persona ya abrió la caja: te mostramos la que está abierta.");
        recargar();
      } else {
        setErrorAbrir(mensajeDeError(e, "No se pudo abrir la caja. Intentá de nuevo."));
      }
    } finally {
      setAbriendo(false);
    }
  }

  function empezarCierre() {
    setAviso(null);
    setErrorCierre(null);
    setEsperadoServidor(null);
    setContado("");
    setNota("");
    setCerrando(true);
  }

  async function cerrar(caja: CajaDiaria, esperado: number) {
    if (!user) return;
    const monto = parsearMonto(contado);
    if (monto === undefined || Number.isNaN(monto) || monto < 0 || monto > LIMITES_FINANZAS.montoMax) {
      return setErrorCierre('Escribí el efectivo que contaste, como "40.000" o "0".');
    }
    const texto = nota.trim();
    const hayDiferencia = signoDiferencia(calcularDiferencia(monto, esperado)) !== "coincide";
    if (hayDiferencia && texto.length === 0) {
      return setErrorCierre("Hay diferencia entre lo contado y lo esperado: escribí una nota.");
    }
    if (texto.length > 0 && (texto.length < LIMITES_FINANZAS.notaMin || texto.length > LIMITES_FINANZAS.notaMax)) {
      return setErrorCierre(`La nota tiene que tener entre ${LIMITES_FINANZAS.notaMin} y ${LIMITES_FINANZAS.notaMax} caracteres.`);
    }
    setEnviandoCierre(true);
    setErrorCierre(null);
    try {
      const cerrada = await cerrarCaja(await user.getIdToken(), {
        cajaId: caja.id,
        efectivoContado: monto,
        nota: texto.length > 0 ? texto : null,
      });
      setCerrando(false);
      setResumenCierre(cerrada);
      setRecargaHistorial((n) => n + 1);
      recargar();
    } catch (e) {
      const codigo = codigoDeError(e);
      if (codigo === "caja_ya_cerrada" || codigo === "caja_no_abierta") {
        setCerrando(false);
        setAviso("La caja ya estaba cerrada: la cerró otra persona.");
        setRecargaHistorial((n) => n + 1);
        recargar();
        return;
      }
      const esperadoDelServidor = e instanceof ApiError ? e.problem?.esperado : undefined;
      if (codigo === "nota_obligatoria" && typeof esperadoDelServidor === "number") setEsperadoServidor(esperadoDelServidor);
      setErrorCierre(mensajeDeError(e, "No se pudo cerrar la caja. Intentá de nuevo."));
    } finally {
      setEnviandoCierre(false);
    }
  }

  function moverTab(actual: number, dir: 1 | -1) {
    const next = (actual + dir + TABS.length) % TABS.length;
    setTab(TABS[next].id);
    tabsRef.current[next]?.focus();
  }

  const encabezado = (
    <>
      <header className="panel-head">
        <Marca />
        <SessionBar />
      </header>
      <BackLink href="/panel">Volver al panel</BackLink>
      <PestanasDeSeccion ruta="/caja" />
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
  if (!puedeOperar || estado.kind === "sinPermiso") {
    return (
      <main className="shell shell-wide">
        {encabezado}
        <h1 className="page-title">Caja</h1>
        <p className="form-error" role="alert">
          Tu rol no permite operar la caja.
        </p>
      </main>
    );
  }

  const actual = estado.kind === "listo" ? estado.actual : null;
  const caja = actual?.abierta ? actual.caja : null;

  return (
    <main className="shell shell-wide fin-pagina">
      {encabezado}

      <h1 className="page-title">Caja</h1>
      <p className="hero-lead">El efectivo del día: abrí la caja, mirá lo que entra y sale, y cerrala contando.</p>

      <div className="control-tabs" role="tablist" aria-label="Secciones de la caja">
        {TABS.map((t, i) => (
          <button
            key={t.id}
            ref={(el) => {
              tabsRef.current[i] = el;
            }}
            id={`caja-tab-${t.id}`}
            role="tab"
            type="button"
            aria-selected={tab === t.id}
            aria-controls={`caja-panel-${t.id}`}
            tabIndex={tab === t.id ? 0 : -1}
            className={`control-tab${tab === t.id ? " activa" : ""}`}
            onClick={() => setTab(t.id)}
            onKeyDown={(e) => {
              if (e.key === "ArrowRight") {
                e.preventDefault();
                moverTab(i, 1);
              }
              if (e.key === "ArrowLeft") {
                e.preventDefault();
                moverTab(i, -1);
              }
            }}
          >
            {t.label}
          </button>
        ))}
      </div>

      <div id="caja-panel-dia" role="tabpanel" aria-labelledby="caja-tab-dia" hidden={tab !== "dia"} className="control-panel">
        {aviso && (
          <p className="fin-aviso" role="status">
            {aviso}
          </p>
        )}

        {estado.kind === "error" && (
          <div className="form-error" role="alert">
            <p>{estado.mensaje}</p>
            <button type="button" className="btn btn-quiet" onClick={recargar}>
              Reintentar
            </button>
          </div>
        )}
        {estado.kind === "cargando" && (
          <p className="gate-message" role="status">
            Cargando la caja…
          </p>
        )}

        {resumenCierre && <ResumenCierre caja={resumenCierre} />}

        {actual && !caja && (
          <CajaCerrada
            sugerencia={actual.sugerenciaEfectivoInicial}
            valor={efectivoInicial}
            onCambio={(v) => {
              setErrorAbrir(null);
              setEfectivoInicial(v);
            }}
            ocupado={abriendo}
            error={errorAbrir}
            onAbrir={abrir}
          />
        )}

        {actual && caja && (
          <>
            <section className="client-form fin-caja" aria-labelledby="caja-esperado-etiqueta">
              <div className="fin-caja-head">
                <div className="fin-caja-cifra">
                  <p className="fin-etiqueta" id="caja-esperado-etiqueta">
                    Efectivo esperado
                  </p>
                  <p className="fin-cifra control-num">{formatearMonto(caja.esperado)}</p>
                  <p className="client-meta">
                    Abierta por {nombre(caja.abiertaPorUsuarioId)} · <span className="fin-nowrap">{formatearDiaHora(caja.abiertaEn)}</span>
                  </p>
                </div>
                {!cerrando && (
                  <button
                    type="button"
                    className="btn"
                    disabled={!puedeGuardar}
                    title={tituloSinConexion(puedeGuardar)}
                    onClick={empezarCierre}
                  >
                    Cerrar caja
                  </button>
                )}
              </div>

              <dl className="fin-desglose" aria-label="Cómo se calcula el esperado">
                <div>
                  <dt>Inicial</dt>
                  <dd className="control-num">{formatearMonto(caja.efectivoInicial)}</dd>
                </div>
                <div>
                  <dt>Ingresos</dt>
                  <dd className="control-num fin-ingreso">+ {formatearMonto(caja.ingresos)}</dd>
                </div>
                <div>
                  <dt>Egresos</dt>
                  <dd className="control-num fin-egreso">− {formatearMonto(caja.egresos)}</dd>
                </div>
              </dl>

              {cerrando && (
                <DialogoCierre
                  esperado={esperadoServidor ?? caja.esperado}
                  contado={contado}
                  nota={nota}
                  ocupado={enviandoCierre}
                  error={errorCierre}
                  onContado={(v) => {
                    setErrorCierre(null);
                    setContado(v);
                  }}
                  onNota={(v) => {
                    setErrorCierre(null);
                    setNota(v);
                  }}
                  onEnviar={() => void cerrar(caja, esperadoServidor ?? caja.esperado)}
                  onVolver={() => setCerrando(false)}
                />
              )}
            </section>

            <section className="fin-movs" aria-labelledby="caja-movs-titulo">
              <div className="section-head">
                <h2 className="client-form-title" id="caja-movs-titulo">
                  Movimientos de la caja
                </h2>
                <p className="list-count">
                  {actual.cantidadDeMovimientos === 0
                    ? "Sin movimientos todavía"
                    : actual.cantidadDeMovimientos > actual.movimientos.length
                      ? `Los últimos ${actual.movimientos.length} de ${actual.cantidadDeMovimientos}`
                      : `${actual.cantidadDeMovimientos} ${actual.cantidadDeMovimientos === 1 ? "movimiento" : "movimientos"}`}
                </p>
              </div>
              {actual.movimientos.length === 0 ? (
                <p className="muted">Los cobros y pagos en efectivo van a aparecer acá.</p>
              ) : (
                <ul className="orden-lista control-lista fin-lista">
                  {actual.movimientos.map((m) => {
                    const suma = esIngreso(m);
                    return (
                      <li key={m.id} className="orden-row control-fila fin-fila">
                        <span className="control-fila-fecha control-num">{formatearHora(m.fecha)}</span>
                        <div className="orden-info">
                          <p className="control-fila-principal">{m.descripcion || m.categoria}</p>
                          <p className="client-meta">
                            {nombreDeOrigen(m.origen)}
                            {m.descripcion && m.categoria && m.categoria !== nombreDeOrigen(m.origen) ? ` · ${m.categoria}` : ""}
                          </p>
                        </div>
                        <span className={`control-num control-cantidad fin-monto ${suma ? "es-suma" : "es-resta"}`}>
                          <span className="sr-only">{suma ? "Ingreso" : "Egreso"} </span>
                          {suma ? "+" : "−"} {formatearMonto(m.monto)}
                        </span>
                      </li>
                    );
                  })}
                </ul>
              )}
            </section>
          </>
        )}
      </div>

      <div
        id="caja-panel-cierres"
        role="tabpanel"
        aria-labelledby="caja-tab-cierres"
        hidden={tab !== "cierres"}
        className="control-panel"
      >
        {tab === "cierres" && (
          <Historial
            estado={historial}
            actualizando={historial?.clave !== claveHistorial}
            nombre={nombre}
            onPagina={setPageHistorial}
          />
        )}
      </div>
    </main>
  );
}

function CajaCerrada({
  sugerencia,
  valor,
  onCambio,
  ocupado,
  error,
  onAbrir,
}: {
  sugerencia: number | null;
  valor: string;
  onCambio: (v: string) => void;
  ocupado: boolean;
  error: string | null;
  onAbrir: (e: FormEvent) => void;
}) {
  const idTitulo = useId();
  const puedeGuardar = usePuedeGuardar();
  return (
    <section className="client-form fin-caja fin-caja-cerrada" aria-labelledby={idTitulo}>
      <h2 className="client-form-title" id={idTitulo}>
        La caja está cerrada
      </h2>
      <p className="muted fin-texto">
        Contá el efectivo con el que arrancás y abrí la caja. Los cobros en efectivo se registran igual, pero quedan
        fuera de la caja hasta que la abras.
      </p>
      <form onSubmit={onAbrir} noValidate className="fin-abrir">
        <CampoMonto
          id="caja-efectivo-inicial"
          etiqueta="Efectivo inicial"
          valor={valor}
          onCambio={onCambio}
          requerido
          deshabilitado={ocupado}
          descripcion={
            sugerencia !== null ? `En el último cierre se contaron ${formatearMonto(sugerencia)}.` : undefined
          }
        />
        {error && (
          <p className="form-error" role="alert">
            {error}
          </p>
        )}
        <div className="form-actions">
          <button type="submit" className="btn" disabled={ocupado || !puedeGuardar} title={tituloSinConexion(puedeGuardar)}>
            {ocupado ? "Abriendo…" : "Abrir caja"}
          </button>
        </div>
      </form>
    </section>
  );
}

function DialogoCierre({
  esperado,
  contado,
  nota,
  ocupado,
  error,
  onContado,
  onNota,
  onEnviar,
  onVolver,
}: {
  esperado: number;
  contado: string;
  nota: string;
  ocupado: boolean;
  error: string | null;
  onContado: (v: string) => void;
  onNota: (v: string) => void;
  onEnviar: () => void;
  onVolver: () => void;
}) {
  const idAyudaNota = useId();
  const monto = parsearMonto(contado);
  const valido = monto !== undefined && !Number.isNaN(monto);
  const diferencia = valido ? calcularDiferencia(monto, esperado) : null;
  const signo = diferencia === null ? null : signoDiferencia(diferencia);
  const notaObligatoria = signo === "sobrante" || signo === "faltante";

  return (
    <DialogoFormulario
      titulo="Cerrar la caja"
      textoConfirmar="Cerrar caja"
      ocupado={ocupado}
      textoOcupado="Cerrando la caja…"
      error={error}
      onEnviar={onEnviar}
      onVolver={onVolver}
    >
      <p>
        Esperado: <strong className="control-num">{formatearMonto(esperado)}</strong>
      </p>
      <CampoMonto
        id="caja-efectivo-contado"
        etiqueta="Efectivo contado"
        valor={contado}
        onCambio={onContado}
        requerido
        deshabilitado={ocupado}
      />
      <p className="fin-diferencia-viva" aria-live="polite">
        {diferencia === null || signo === null ? (
          <span className="muted">Escribí lo que contaste para ver la diferencia.</span>
        ) : (
          <>
            Diferencia: <Diferencia diferencia={diferencia} />
          </>
        )}
      </p>
      <div className="field">
        <label htmlFor="caja-nota-cierre">{notaObligatoria ? "Nota (obligatoria)" : "Nota (opcional)"}</label>
        <textarea
          id="caja-nota-cierre"
          rows={2}
          value={nota}
          maxLength={LIMITES_FINANZAS.notaMax}
          required={notaObligatoria}
          aria-required={notaObligatoria}
          aria-describedby={notaObligatoria ? idAyudaNota : undefined}
          disabled={ocupado}
          placeholder={notaObligatoria ? "Ej.: faltó el vuelto de una venta" : undefined}
          onChange={(e) => onNota(e.target.value)}
        />
        {notaObligatoria && (
          <p id={idAyudaNota} className="monto-ayuda">
            Hay diferencia: contá qué pasó, entre {LIMITES_FINANZAS.notaMin} y {LIMITES_FINANZAS.notaMax} caracteres.
          </p>
        )}
      </div>
    </DialogoFormulario>
  );
}

/** "Sobrante de $ 500" en verde, "Faltante de $ 500" en rojo, "Coincide" neutro. */
export function Diferencia({ diferencia, corta = false }: { diferencia: number; corta?: boolean }) {
  const signo = signoDiferencia(diferencia);
  const texto =
    signo === "coincide"
      ? "Coincide"
      : `${signo === "sobrante" ? "Sobrante" : "Faltante"}${corta ? " " : " de "}${formatearMonto(Math.abs(diferencia))}`;
  return (
    <span className="fin-dif control-num" data-signo={signo}>
      {texto}
    </span>
  );
}

function ResumenCierre({ caja }: { caja: CajaDiaria }) {
  const idTitulo = useId();
  return (
    <section className="client-form fin-resumen" aria-labelledby={idTitulo}>
      <h2 className="client-form-title" id={idTitulo}>
        Caja cerrada
      </h2>
      <p className="sr-only" role="status">
        Caja cerrada.
      </p>
      <dl className="fin-desglose">
        <div>
          <dt>Esperado</dt>
          <dd className="control-num">{formatearMonto(caja.esperado)}</dd>
        </div>
        <div>
          <dt>Contado</dt>
          <dd className="control-num">{caja.efectivoContado === null ? "—" : formatearMonto(caja.efectivoContado)}</dd>
        </div>
        <div>
          <dt>Diferencia</dt>
          <dd>
            <Diferencia diferencia={caja.diferencia ?? 0} />
          </dd>
        </div>
      </dl>
      {caja.notaCierre && <p className="client-meta fin-texto">Nota: {caja.notaCierre}</p>}
    </section>
  );
}

function Historial({
  estado,
  actualizando,
  nombre,
  onPagina,
}: {
  estado: EstadoHistorial | null;
  actualizando: boolean;
  nombre: (id: string | null | undefined) => string;
  onPagina: (p: number) => void;
}) {
  if (!estado) {
    return (
      <p className="gate-message" role="status">
        Cargando los cierres…
      </p>
    );
  }
  if (estado.kind === "error") {
    return (
      <p className="form-error" role="alert">
        {estado.mensaje}
      </p>
    );
  }
  const { pagina } = estado;
  if (pagina.totalCount === 0) return <p className="muted">Todavía no se abrió ninguna caja.</p>;

  return (
    <>
      <div className="tabla-variantes-marco fin-tabla-marco">
        <table className="tabla-variantes fin-tabla" aria-busy={actualizando}>
          <caption className="sr-only">Cierres de caja, el más nuevo primero</caption>
          <thead>
            <tr>
              <th scope="col">Fecha</th>
              <th scope="col">Quién</th>
              <th scope="col" className="num">
                Inicial
              </th>
              <th scope="col" className="num">
                Esperado
              </th>
              <th scope="col" className="num">
                Contado
              </th>
              <th scope="col">Diferencia</th>
              <th scope="col">Nota</th>
            </tr>
          </thead>
          <tbody>
            {pagina.items.map((c) => {
              const abierta = c.estado === "abierta";
              return (
                <tr key={c.id}>
                  <td className="fin-td-fecha">
                    <span className="fin-celda-doble">
                      <span>{formatearDiaAr(c.abiertaEn)}</span>
                      <span className="client-meta control-num">
                        {formatearHora(c.abiertaEn)}
                        {c.cerradaEn ? ` a ${formatearHora(c.cerradaEn)}` : ""}
                      </span>
                    </span>
                  </td>
                  <td className="fin-td-quien">
                    <span className="fin-celda-doble">
                      <span>Abrió {nombre(c.abiertaPorUsuarioId)}</span>
                      {!abierta && <span className="client-meta">Cerró {nombre(c.cerradaPorUsuarioId)}</span>}
                    </span>
                  </td>
                  <td className="num" data-etiqueta="Inicial">
                    {formatearMonto(c.efectivoInicial)}
                  </td>
                  <td className="num" data-etiqueta="Esperado">
                    {formatearMonto(c.esperado)}
                  </td>
                  <td className="num" data-etiqueta="Contado">
                    {c.efectivoContado === null ? "—" : formatearMonto(c.efectivoContado)}
                  </td>
                  <td className="fin-td-dif">
                    {abierta ? (
                      <span className="estado-chip" data-estado="abierta">
                        Abierta
                      </span>
                    ) : (
                      <Diferencia diferencia={c.diferencia ?? 0} corta />
                    )}
                  </td>
                  <td className="fin-celda-nota" data-vacia={c.notaCierre ? undefined : true}>
                    {c.notaCierre ?? <span className="muted">—</span>}
                  </td>
                </tr>
              );
            })}
          </tbody>
        </table>
      </div>
      {pagina.totalPages > 1 && (
        <nav className="pager" aria-label="Páginas de cierres">
          <button
            type="button"
            className="btn btn-quiet"
            disabled={pagina.page <= 1 || actualizando}
            onClick={() => onPagina(pagina.page - 1)}
          >
            Anterior
          </button>
          <span className="control-num">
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
      )}
    </>
  );
}
