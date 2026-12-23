"use client";

import { useEffect, useRef, useState } from "react";
import { BackLink } from "@/components/back-link";
import { CampoMonto } from "@/components/campo-monto";
import { parsearMonto } from "@/features/accesorios/monto";
import { useAuth } from "@/features/auth/auth-provider";
import { SessionBar } from "@/features/auth/session-bar";
import { useMe } from "@/features/auth/use-me";
import type { Pagina } from "@/features/clientes/api";
import { hoyEnArgentina } from "@/features/compras/api";
import { formatearMonto } from "@/features/reparaciones/api";
import { ApiError } from "@/lib/api/client";
import { EnvioUnico, MENSAJE_EN_DUDA, type ConOperacion } from "@/lib/envio-unico";
import { useAlSalir } from "@/lib/pantalla-conservada";
import {
  LIMITES_FINANZAS,
  PERMISOS_FINANZAS,
  anularEgreso,
  codigoDeError,
  formatearDiaAr,
  listarCategoriasDeGasto,
  listarCuentasDeDinero,
  listarEgresos,
  mensajeDeError,
  registrarGasto,
  registrarRetiro,
  registrarTransferencia,
  type CuentaDeDinero,
  type EgresoManual,
  type FiltrosEgresos,
  type TipoEgreso,
} from "./api";
import { DialogoFormulario } from "./dialogo-formulario";
import { Marca } from "@/components/marca";
import { PestanasDeSeccion } from "@/features/panel/pestanas-de-seccion";
import { tituloSinConexion, usePuedeGuardar } from "@/features/pwa/use-puede-guardar";

const TABS: { id: TipoEgreso; label: string }[] = [
  { id: "gastos", label: "Gastos" },
  { id: "retiros", label: "Retiros" },
];

type Resultado =
  | { clave: string; kind: "listo"; pagina: Pagina<EgresoManual> }
  | { clave: string; kind: "sinPermiso" }
  | { clave: string; kind: "error"; mensaje: string };

type Dialogo = "gasto" | "retiro" | "transferencia" | null;

const FILTROS_VACIOS: FiltrosEgresos = { desde: "", hasta: "", cuentaId: "", categoria: "", page: 1 };

/** Gastos operativos y retiros personales (S32): listados con filtros, carga, anulación y transferencias entre cuentas. */
export function GastosPage() {
  const { user } = useAuth();
  const me = useMe();
  const permisos = me.kind === "listo" ? me.me.permisos : [];
  const puedeVer = permisos.includes(PERMISOS_FINANZAS.ver);
  const puedeGastos = permisos.includes(PERMISOS_FINANZAS.gastos);
  const puedeRetiros = permisos.includes(PERMISOS_FINANZAS.retiros);
  const puedeGuardar = usePuedeGuardar();
  const sinConexion = tituloSinConexion(puedeGuardar);

  // Los retiros personales los ve solo quien los maneja: sin el permiso ni se piden (403).
  const [tabElegida, setTab] = useState<TipoEgreso>("gastos");
  const tab = puedeRetiros ? tabElegida : "gastos";
  const titulo = puedeRetiros ? "Gastos y retiros" : "Gastos";
  const tabsRef = useRef<Array<HTMLButtonElement | null>>([]);
  const [filtros, setFiltros] = useState<Record<TipoEgreso, FiltrosEgresos>>({
    gastos: FILTROS_VACIOS,
    retiros: FILTROS_VACIOS,
  });
  const [recarga, setRecarga] = useState(0);
  const [resultado, setResultado] = useState<Resultado | null>(null);
  const [cuentas, setCuentas] = useState<CuentaDeDinero[]>([]);
  const [categorias, setCategorias] = useState<string[]>([]);
  const [dialogo, setDialogo] = useState<Dialogo>(null);
  const [anulando, setAnulando] = useState<string | null>(null);
  const [mensaje, setMensaje] = useState<string | null>(null);
  useAlSalir(() => setMensaje(null));

  const consulta = filtros[tab];
  const clave = `${tab}|${consulta.desde}|${consulta.hasta}|${consulta.cuentaId}|${tab === "gastos" ? consulta.categoria : ""}|${consulta.page}|${recarga}`;
  const actualizando = resultado?.clave !== clave;

  useEffect(() => {
    if (!user || !puedeVer) return;
    const controller = new AbortController();
    user
      .getIdToken()
      .then((t) => listarEgresos(t, tab, consulta, controller.signal))
      .then((pagina) => setResultado({ clave, kind: "listo", pagina }))
      .catch((e: unknown) => {
        if (controller.signal.aborted) return;
        if (e instanceof ApiError && e.status === 403) return setResultado({ clave, kind: "sinPermiso" });
        setResultado({
          clave,
          kind: "error",
          mensaje: mensajeDeError(e, "No se pudo cargar la lista. Fijate si hay internet y si la compu del local está prendida, y probá de nuevo."),
        });
      });
    return () => controller.abort();
  }, [user, puedeVer, tab, consulta, clave]);

  useEffect(() => {
    if (!user || !puedeVer) return;
    const controller = new AbortController();
    user
      .getIdToken()
      .then((t) => listarCuentasDeDinero(t, controller.signal))
      .then(setCuentas)
      .catch(() => {
        if (!controller.signal.aborted) setCuentas([]);
      });
    return () => controller.abort();
  }, [user, puedeVer]);

  // El catálogo de categorías pide finanzas.gastos: sin él, no hay filtro por categoría.
  useEffect(() => {
    if (!user || !puedeGastos) return;
    const controller = new AbortController();
    user
      .getIdToken()
      .then((t) => listarCategoriasDeGasto(t, controller.signal))
      .then(setCategorias)
      .catch(() => {
        if (!controller.signal.aborted) setCategorias([]);
      });
    return () => controller.abort();
  }, [user, puedeGastos]);

  const filtrar = (cambio: Partial<FiltrosEgresos>) =>
    setFiltros((f) => ({ ...f, [tab]: { ...f[tab], ...cambio, page: cambio.page ?? 1 } }));

  function abrirDialogo(d: Exclude<Dialogo, null>) {
    setMensaje(null);
    setAnulando(null);
    setDialogo(d);
  }

  function listo(texto: string, irA?: TipoEgreso) {
    setDialogo(null);
    setAnulando(null);
    setMensaje(texto);
    if (irA) setTab(irA);
    setRecarga((n) => n + 1);
  }

  function moverTab(actual: number, dir: 1 | -1) {
    const next = (actual + dir + TABS.length) % TABS.length;
    setTab(TABS[next].id);
    setAnulando(null);
    tabsRef.current[next]?.focus();
  }

  const encabezado = (
    <>
      <header className="panel-head">
        <Marca />
        <SessionBar />
      </header>
      <BackLink href="/panel">Volver al panel</BackLink>
      <PestanasDeSeccion ruta="/finanzas/gastos" />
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
  if (!puedeVer || resultado?.kind === "sinPermiso") {
    return (
      <main className="shell shell-wide">
        {encabezado}
        <h1 className="page-title">{titulo}</h1>
        <p className="form-error" role="alert">
          Tu rol no permite ver los gastos{puedeRetiros && " y retiros"}.
        </p>
      </main>
    );
  }

  const activas = cuentas.filter((c) => c.activa);
  const pagina = resultado?.kind === "listo" ? resultado.pagina : null;
  const filtrando =
    consulta.desde !== "" || consulta.hasta !== "" || consulta.cuentaId !== "" || (tab === "gastos" && consulta.categoria !== "");
  const puedeAnular = tab === "gastos" ? puedeGastos : puedeRetiros;
  const singular = tab === "gastos" ? "gasto" : "retiro";

  return (
    <main className="shell shell-wide fin-pagina">
      {encabezado}

      <div className="section-head">
        <h1 className="page-title">{titulo}</h1>
        {(puedeGastos || puedeRetiros) && (
          <div className="form-actions fin-acciones">
            {puedeGastos && (
              <button type="button" className="btn" disabled={!puedeGuardar} title={sinConexion} onClick={() => abrirDialogo("gasto")}>
                Cargar gasto
              </button>
            )}
            {puedeRetiros && (
              <button
                type="button"
                className="btn btn-quiet"
                disabled={!puedeGuardar}
                title={sinConexion}
                onClick={() => abrirDialogo("retiro")}
              >
                Registrar retiro
              </button>
            )}
            {puedeGastos && (
              <button
                type="button"
                className="btn btn-quiet"
                disabled={!puedeGuardar}
                title={sinConexion}
                onClick={() => abrirDialogo("transferencia")}
              >
                Transferir entre cuentas
              </button>
            )}
          </div>
        )}
      </div>
      <p className="hero-lead">
        {puedeRetiros ? "Lo que sale del negocio y lo que retirás para vos, separado por cuenta." : "Lo que sale del negocio, separado por cuenta."}
      </p>

      {dialogo === "gasto" && (
        <FormGasto
          cuentas={activas}
          categorias={categorias}
          onListo={() => listo("Gasto cargado.", "gastos")}
          onVolver={() => setDialogo(null)}
        />
      )}
      {dialogo === "retiro" && (
        <FormRetiro cuentas={activas} onListo={() => listo("Retiro registrado.", "retiros")} onVolver={() => setDialogo(null)} />
      )}
      {dialogo === "transferencia" && (
        <FormTransferencia
          cuentas={activas}
          onListo={(texto) => listo(texto)}
          onVolver={() => setDialogo(null)}
        />
      )}

      {mensaje && (
        <p className="fin-aviso" role="status">
          {mensaje}
        </p>
      )}

      {puedeRetiros && (
        <div className="control-tabs" role="tablist" aria-label="Gastos o retiros">
          {TABS.map((t, i) => (
            <button
              key={t.id}
              ref={(el) => {
                tabsRef.current[i] = el;
              }}
              id={`egresos-tab-${t.id}`}
              role="tab"
              type="button"
              aria-selected={tab === t.id}
              aria-controls="egresos-panel"
              tabIndex={tab === t.id ? 0 : -1}
              className={`control-tab${tab === t.id ? " activa" : ""}`}
              onClick={() => {
                setTab(t.id);
                setAnulando(null);
              }}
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
      )}

      <div
        id="egresos-panel"
        className="control-panel"
        {...(puedeRetiros ? { role: "tabpanel", "aria-labelledby": `egresos-tab-${tab}` } : {})}
      >
        <div className="toolbar control-filtros">
          <div className="field">
            <label htmlFor="filtro-desde-egreso">Desde</label>
            <input
              id="filtro-desde-egreso"
              type="date"
              value={consulta.desde}
              max={consulta.hasta || undefined}
              onChange={(e) => filtrar({ desde: e.target.value })}
            />
          </div>
          <div className="field">
            <label htmlFor="filtro-hasta-egreso">Hasta</label>
            <input
              id="filtro-hasta-egreso"
              type="date"
              value={consulta.hasta}
              min={consulta.desde || undefined}
              onChange={(e) => filtrar({ hasta: e.target.value })}
            />
          </div>
          <div className="field">
            <label htmlFor="filtro-cuenta-egreso">Cuenta</label>
            <select id="filtro-cuenta-egreso" value={consulta.cuentaId} onChange={(e) => filtrar({ cuentaId: e.target.value })}>
              <option value="">Todas las cuentas</option>
              {cuentas.map((c) => (
                <option key={c.id} value={c.id}>
                  {c.nombre}
                  {c.activa ? "" : " (inactiva)"}
                </option>
              ))}
            </select>
          </div>
          {tab === "gastos" && categorias.length > 0 && (
            <div className="field">
              <label htmlFor="filtro-categoria-egreso">Categoría</label>
              <select
                id="filtro-categoria-egreso"
                value={consulta.categoria}
                onChange={(e) => filtrar({ categoria: e.target.value })}
              >
                <option value="">Todas las categorías</option>
                {categorias.map((c) => (
                  <option key={c} value={c}>
                    {c}
                  </option>
                ))}
              </select>
            </div>
          )}
        </div>

        {resultado?.kind === "error" && (
          <div className="form-error" role="alert">
            <p>{resultado.mensaje}</p>
            <button type="button" className="btn btn-quiet" onClick={() => setRecarga((n) => n + 1)}>
              Reintentar
            </button>
          </div>
        )}
        {!resultado && (
          <p className="gate-message" role="status">
            Cargando…
          </p>
        )}

        {pagina && (
          <>
            <p className="list-count" role="status">
              {pagina.totalCount === 0
                ? filtrando
                  ? `Ningún ${singular} coincide con los filtros.`
                  : tab === "gastos"
                    ? "Todavía no hay gastos cargados."
                    : "Todavía no hay retiros registrados."
                : `${pagina.totalCount} ${pagina.totalCount === 1 ? singular : `${singular}s`}`}
            </p>

            <ul className="orden-lista control-lista fin-lista" aria-busy={actualizando}>
              {pagina.items.map((it) => (
                <li key={it.id} className="orden-row control-fila fin-fila fin-egreso-fila" data-anulado={it.anulado || undefined}>
                  <div className="control-fila-fecha">
                    <span>{formatearDiaAr(it.fecha)}</span>
                    <span className="muted">{it.cuentaNombre}</span>
                  </div>
                  <div className="orden-info">
                    <p className="control-fila-principal fin-tachable">{it.categoria}</p>
                    {it.nota && <p className="client-meta fin-tachable">{it.nota}</p>}
                    {it.anulado && (
                      <p className="fin-anulado-motivo">
                        Anulado{it.anuladoEn ? ` el ${formatearDiaAr(it.anuladoEn)}` : ""}: {it.motivoAnulacion ?? "sin motivo"}
                      </p>
                    )}
                  </div>
                  <div className="control-fila-dato">
                    <strong className="control-num fin-tachable">{formatearMonto(it.monto)}</strong>
                    {it.anulado ? (
                      <span className="estado-chip" data-estado="anulada">
                        Anulado
                      </span>
                    ) : (
                      puedeAnular &&
                      anulando !== it.id && (
                        <button
                          type="button"
                          className="btn btn-quiet fin-btn-chico"
                          aria-label={`Anular ${singular} de ${formatearMonto(it.monto)} del ${formatearDiaAr(it.fecha)}`}
                          disabled={!puedeGuardar}
                          title={sinConexion}
                          onClick={() => {
                            setMensaje(null);
                            setDialogo(null);
                            setAnulando(it.id);
                          }}
                        >
                          Anular
                        </button>
                      )
                    )}
                  </div>
                  {anulando === it.id && (
                    <DialogoAnular
                      tipo={tab}
                      item={it}
                      onListo={() => listo(tab === "gastos" ? "Gasto anulado." : "Retiro anulado.")}
                      onYaAnulado={() => setRecarga((n) => n + 1)}
                      onVolver={() => setAnulando(null)}
                    />
                  )}
                </li>
              ))}
            </ul>

            {pagina.totalPages > 1 && (
              <nav className="pager" aria-label={`Páginas de ${tab}`}>
                <button
                  type="button"
                  className="btn btn-quiet"
                  disabled={pagina.page <= 1 || actualizando}
                  onClick={() => filtrar({ page: consulta.page - 1 })}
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
                  onClick={() => filtrar({ page: consulta.page + 1 })}
                >
                  Siguiente
                </button>
              </nav>
            )}
          </>
        )}
      </div>
    </main>
  );
}

/** Valida un monto de egreso: mayor a cero y dentro del máximo. Devuelve el número o un mensaje. */
function validarMonto(texto: string): number | string {
  const monto = parsearMonto(texto);
  if (monto === undefined) return "Escribí el monto.";
  if (Number.isNaN(monto)) return 'Escribí el monto como "40.000" o "1.500,50".';
  if (monto <= 0) return "El monto tiene que ser mayor a cero.";
  if (monto > LIMITES_FINANZAS.montoMax) return "El monto no puede superar $ 99.999.999,99.";
  return monto;
}

function validarNota(texto: string): string | null {
  return texto.trim().length > LIMITES_FINANZAS.notaMax ? `La nota admite hasta ${LIMITES_FINANZAS.notaMax} caracteres.` : null;
}

/** Envía con el token, una sola vez aunque se reintente, y deja el error de la API dentro del diálogo. */
function useEnvio() {
  const { user } = useAuth();
  const [envio] = useState(() => new EnvioUnico());
  const [ocupado, setOcupado] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function enviar<D extends object>(
    accion: (token: string, datos: D & ConOperacion) => Promise<unknown>,
    datos: D,
    generico: string,
  ): Promise<boolean> {
    if (!user) return false;
    setOcupado(true);
    setError(null);
    try {
      const token = await user.getIdToken();
      await envio.enviar(datos, (d) => accion(token, d));
      return true;
    } catch (e) {
      setError(mensajeDeError(e, envio.enDuda ? MENSAJE_EN_DUDA : generico));
      return false;
    } finally {
      setOcupado(false);
    }
  }

  return { ocupado, error, setError, enviar };
}

function CampoFecha({
  id,
  valor,
  onCambio,
  deshabilitado,
}: {
  id: string;
  valor: string;
  onCambio: (v: string) => void;
  deshabilitado: boolean;
}) {
  return (
    <div className="field">
      <label htmlFor={id}>Fecha</label>
      <input
        id={id}
        type="date"
        required
        value={valor}
        max={hoyEnArgentina()}
        disabled={deshabilitado}
        onChange={(e) => onCambio(e.target.value)}
      />
    </div>
  );
}

function SelectorCuenta({
  id,
  etiqueta = "Cuenta",
  cuentas,
  valor,
  onCambio,
  deshabilitado,
  deshabilitada,
}: {
  id: string;
  etiqueta?: string;
  cuentas: CuentaDeDinero[];
  valor: string;
  onCambio: (v: string) => void;
  deshabilitado: boolean;
  /** Cuenta que no se puede elegir (la de origen, en una transferencia). */
  deshabilitada?: string;
}) {
  return (
    <div className="field">
      <label htmlFor={id}>{etiqueta}</label>
      <select id={id} required value={valor} disabled={deshabilitado} onChange={(e) => onCambio(e.target.value)}>
        <option value="">Elegí la cuenta</option>
        {cuentas.map((c) => (
          <option key={c.id} value={c.id} disabled={c.id === deshabilitada}>
            {c.nombre}
            {c.id === deshabilitada ? " (es la de origen)" : ""}
          </option>
        ))}
      </select>
    </div>
  );
}

function CampoNota({
  id,
  etiqueta = "Nota (opcional)",
  valor,
  onCambio,
  deshabilitado,
  placeholder,
}: {
  id: string;
  etiqueta?: string;
  valor: string;
  onCambio: (v: string) => void;
  deshabilitado: boolean;
  placeholder?: string;
}) {
  return (
    <div className="field fin-campo-ancho">
      <label htmlFor={id}>{etiqueta}</label>
      <textarea
        id={id}
        rows={2}
        value={valor}
        maxLength={LIMITES_FINANZAS.notaMax}
        disabled={deshabilitado}
        placeholder={placeholder}
        onChange={(e) => onCambio(e.target.value)}
      />
    </div>
  );
}

function FormGasto({
  cuentas,
  categorias,
  onListo,
  onVolver,
}: {
  cuentas: CuentaDeDinero[];
  categorias: string[];
  onListo: () => void;
  onVolver: () => void;
}) {
  const [fecha, setFecha] = useState(() => hoyEnArgentina());
  const [cuentaId, setCuentaId] = useState("");
  const [categoria, setCategoria] = useState("");
  const [monto, setMonto] = useState("");
  const [nota, setNota] = useState("");
  const { ocupado, error, setError, enviar } = useEnvio();
  const cambio = <T,>(set: (v: T) => void) => (v: T) => {
    setError(null);
    set(v);
  };

  async function guardar() {
    if (!fecha) return setError("Elegí la fecha.");
    if (fecha > hoyEnArgentina()) return setError("La fecha no puede ser futura.");
    if (!cuentaId) return setError("Elegí la cuenta de la que salió la plata.");
    if (!categoria) return setError("Elegí la categoría.");
    const valor = validarMonto(monto);
    if (typeof valor === "string") return setError(valor);
    const errorNota = validarNota(nota);
    if (errorNota) return setError(errorNota);
    const ok = await enviar(
      registrarGasto,
      { fecha, cuentaId, categoria, monto: valor, nota: nota.trim() || null },
      "No se pudo cargar el gasto. Intentá de nuevo.",
    );
    if (ok) onListo();
  }

  return (
    <DialogoFormulario
      titulo="Cargar gasto"
      textoConfirmar="Cargar gasto"
      ocupado={ocupado}
      textoOcupado="Cargando el gasto…"
      error={error}
      onEnviar={() => void guardar()}
      onVolver={onVolver}
      className="fin-dialogo-form-grande"
    >
      <div className="form-grid fin-form-grid">
        <CampoFecha id="gasto-fecha" valor={fecha} onCambio={cambio(setFecha)} deshabilitado={ocupado} />
        <SelectorCuenta id="gasto-cuenta" cuentas={cuentas} valor={cuentaId} onCambio={cambio(setCuentaId)} deshabilitado={ocupado} />
        <div className="field">
          <label htmlFor="gasto-categoria">Categoría</label>
          <select
            id="gasto-categoria"
            required
            value={categoria}
            disabled={ocupado}
            onChange={(e) => cambio(setCategoria)(e.target.value)}
          >
            <option value="">Elegí la categoría</option>
            {categorias.map((c) => (
              <option key={c} value={c}>
                {c}
              </option>
            ))}
          </select>
        </div>
        <CampoMonto id="gasto-monto" etiqueta="Monto" valor={monto} onCambio={cambio(setMonto)} requerido deshabilitado={ocupado} />
        <CampoNota id="gasto-nota" valor={nota} onCambio={cambio(setNota)} deshabilitado={ocupado} placeholder="Ej.: luz de noviembre" />
      </div>
    </DialogoFormulario>
  );
}

function FormRetiro({ cuentas, onListo, onVolver }: { cuentas: CuentaDeDinero[]; onListo: () => void; onVolver: () => void }) {
  const [fecha, setFecha] = useState(() => hoyEnArgentina());
  const [cuentaId, setCuentaId] = useState("");
  const [monto, setMonto] = useState("");
  const [nota, setNota] = useState("");
  const { ocupado, error, setError, enviar } = useEnvio();
  const cambio = <T,>(set: (v: T) => void) => (v: T) => {
    setError(null);
    set(v);
  };

  async function guardar() {
    if (!fecha) return setError("Elegí la fecha.");
    if (fecha > hoyEnArgentina()) return setError("La fecha no puede ser futura.");
    if (!cuentaId) return setError("Elegí la cuenta de la que salió la plata.");
    const valor = validarMonto(monto);
    if (typeof valor === "string") return setError(valor);
    const errorNota = validarNota(nota);
    if (errorNota) return setError(errorNota);
    const ok = await enviar(
      registrarRetiro,
      { fecha, cuentaId, monto: valor, nota: nota.trim() || null },
      "No se pudo registrar el retiro. Intentá de nuevo.",
    );
    if (ok) onListo();
  }

  return (
    <DialogoFormulario
      titulo="Registrar retiro"
      textoConfirmar="Registrar retiro"
      ocupado={ocupado}
      textoOcupado="Registrando el retiro…"
      error={error}
      onEnviar={() => void guardar()}
      onVolver={onVolver}
      className="fin-dialogo-form-grande"
    >
      <p className="monto-ayuda">Los retiros no cuentan como gasto del negocio.</p>
      <div className="form-grid fin-form-grid">
        <CampoFecha id="retiro-fecha" valor={fecha} onCambio={cambio(setFecha)} deshabilitado={ocupado} />
        <SelectorCuenta id="retiro-cuenta" cuentas={cuentas} valor={cuentaId} onCambio={cambio(setCuentaId)} deshabilitado={ocupado} />
        <CampoMonto id="retiro-monto" etiqueta="Monto" valor={monto} onCambio={cambio(setMonto)} requerido deshabilitado={ocupado} />
        <CampoNota id="retiro-nota" valor={nota} onCambio={cambio(setNota)} deshabilitado={ocupado} />
      </div>
    </DialogoFormulario>
  );
}

function FormTransferencia({
  cuentas,
  onListo,
  onVolver,
}: {
  cuentas: CuentaDeDinero[];
  onListo: (texto: string) => void;
  onVolver: () => void;
}) {
  const [origen, setOrigen] = useState("");
  const [destino, setDestino] = useState("");
  const [monto, setMonto] = useState("");
  const [nota, setNota] = useState("");
  const { ocupado, error, setError, enviar } = useEnvio();
  const cambio = <T,>(set: (v: T) => void) => (v: T) => {
    setError(null);
    set(v);
  };

  async function guardar() {
    if (!origen) return setError("Elegí la cuenta de origen.");
    if (!destino) return setError("Elegí la cuenta de destino.");
    if (origen === destino) return setError("La cuenta de origen y la de destino tienen que ser distintas.");
    const valor = validarMonto(monto);
    if (typeof valor === "string") return setError(valor);
    const errorNota = validarNota(nota);
    if (errorNota) return setError(errorNota);
    const ok = await enviar(
      registrarTransferencia,
      { cuentaOrigenId: origen, cuentaDestinoId: destino, monto: valor, nota: nota.trim() || null },
      "No se pudo registrar la transferencia. Intentá de nuevo.",
    );
    if (ok) {
      const de = cuentas.find((c) => c.id === origen)?.nombre ?? "la cuenta de origen";
      const a = cuentas.find((c) => c.id === destino)?.nombre ?? "la de destino";
      onListo(`Transferencia registrada: ${formatearMonto(valor)} de ${de} a ${a}.`);
    }
  }

  return (
    <DialogoFormulario
      titulo="Transferir entre cuentas"
      textoConfirmar="Transferir"
      ocupado={ocupado}
      textoOcupado="Registrando la transferencia…"
      error={error}
      onEnviar={() => void guardar()}
      onVolver={onVolver}
      className="fin-dialogo-form-grande"
    >
      <p className="monto-ayuda">Por ejemplo, cuando depositás efectivo en el banco. No es un gasto: la plata cambia de cuenta.</p>
      <div className="form-grid fin-form-grid">
        <SelectorCuenta
          id="transferencia-origen"
          etiqueta="Desde la cuenta"
          cuentas={cuentas}
          valor={origen}
          onCambio={(v) => {
            setError(null);
            setOrigen(v);
            if (v && v === destino) setDestino("");
          }}
          deshabilitado={ocupado}
        />
        <SelectorCuenta
          id="transferencia-destino"
          etiqueta="A la cuenta"
          cuentas={cuentas}
          valor={destino}
          onCambio={cambio(setDestino)}
          deshabilitado={ocupado}
          deshabilitada={origen || undefined}
        />
        <CampoMonto
          id="transferencia-monto"
          etiqueta="Monto"
          valor={monto}
          onCambio={cambio(setMonto)}
          requerido
          deshabilitado={ocupado}
        />
        <CampoNota id="transferencia-nota" valor={nota} onCambio={cambio(setNota)} deshabilitado={ocupado} />
      </div>
    </DialogoFormulario>
  );
}

function DialogoAnular({
  tipo,
  item,
  onListo,
  onYaAnulado,
  onVolver,
}: {
  tipo: TipoEgreso;
  item: EgresoManual;
  onListo: () => void;
  onYaAnulado: () => void;
  onVolver: () => void;
}) {
  const [motivo, setMotivo] = useState("");
  const { user } = useAuth();
  const [ocupado, setOcupado] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const singular = tipo === "gastos" ? "gasto" : "retiro";

  async function anular() {
    if (!user) return;
    const texto = motivo.trim();
    if (texto.length < LIMITES_FINANZAS.motivoMin || texto.length > LIMITES_FINANZAS.motivoMax) {
      return setError(`El motivo tiene que tener entre ${LIMITES_FINANZAS.motivoMin} y ${LIMITES_FINANZAS.motivoMax} caracteres.`);
    }
    setOcupado(true);
    setError(null);
    try {
      await anularEgreso(await user.getIdToken(), tipo, item.id, texto);
      onListo();
    } catch (e) {
      setError(mensajeDeError(e, `No se pudo anular el ${singular}. Intentá de nuevo.`));
      const codigo = codigoDeError(e);
      if (codigo === "gasto_ya_anulado" || codigo === "retiro_ya_anulado") onYaAnulado();
    } finally {
      setOcupado(false);
    }
  }

  return (
    <DialogoFormulario
      titulo={`Anular el ${singular}`}
      textoConfirmar={`Anular ${singular}`}
      ocupado={ocupado}
      textoOcupado="Anulando…"
      error={error}
      onEnviar={() => void anular()}
      onVolver={onVolver}
      className="fin-dialogo-fila"
    >
      <p>
        {item.categoria} de <strong className="control-num">{formatearMonto(item.monto)}</strong> del{" "}
        {formatearDiaAr(item.fecha)}. No se borra: queda un movimiento contrario por el mismo monto.
      </p>
      <div className="field">
        <label htmlFor={`anular-motivo-${item.id}`}>Motivo</label>
        <textarea
          id={`anular-motivo-${item.id}`}
          rows={2}
          value={motivo}
          minLength={LIMITES_FINANZAS.motivoMin}
          maxLength={LIMITES_FINANZAS.motivoMax}
          required
          disabled={ocupado}
          placeholder="Ej.: se cargó dos veces"
          onChange={(e) => {
            setError(null);
            setMotivo(e.target.value);
          }}
        />
      </div>
    </DialogoFormulario>
  );
}
