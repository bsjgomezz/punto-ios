"use client";

import Link from "next/link";
import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { BackLink } from "@/components/back-link";
import { useAuth } from "@/features/auth/auth-provider";
import { useMe } from "@/features/auth/use-me";
import { SessionBar } from "@/features/auth/session-bar";
import { BotonInstalar } from "@/features/pwa/boton-instalar";
import type { Pagina } from "@/features/clientes/api";
import { ApiError } from "@/lib/api/client";
import {
  COLOR_ESTADO,
  type ConsumoRepuesto,
  type MovimientoStockControl,
  ORDEN_ESTADOS,
  PERMISOS_CONTROL,
  type TableroControl,
  type TecnicoTablero,
  esMovimientoSuma,
  formatearFecha,
  formatearMonto,
  listarConsumos,
  listarMovimientos,
  nombreEstado,
  nombreTipoMovimiento,
  nombreTipoProducto,
  obtenerTablero,
} from "./api";

type Tab = "tablero" | "consumos" | "movimientos";
const TABS: { id: Tab; label: string }[] = [
  { id: "tablero", label: "Tablero" },
  { id: "consumos", label: "Uso de repuestos" },
  { id: "movimientos", label: "Historial de stock" },
];
const PAGE_SIZE = 20;

function claveConsumos(desde: string, hasta: string, page: number) {
  return `${desde}|${hasta}|${page}`;
}
function claveMovimientos(tipo: string, desde: string, hasta: string, page: number) {
  return `${tipo}|${desde}|${hasta}|${page}`;
}

export function ControlPage() {
  const { user } = useAuth();
  const me = useMe();
  const [tab, setTab] = useState<Tab>("tablero");
  const [tablero, setTablero] = useState<TableroControl | null>(null);
  const [consumos, setConsumos] = useState<Pagina<ConsumoRepuesto> | null>(null);
  const [movimientos, setMovimientos] = useState<Pagina<MovimientoStockControl> | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [cargando, setCargando] = useState(false);
  const [desdeConsumos, setDesdeConsumos] = useState("");
  const [hastaConsumos, setHastaConsumos] = useState("");
  const [desdeMovs, setDesdeMovs] = useState("");
  const [hastaMovs, setHastaMovs] = useState("");
  const [tipo, setTipo] = useState("");
  const [pageConsumos, setPageConsumos] = useState(1);
  const [pageMovs, setPageMovs] = useState(1);
  const loaded = useRef<{ tablero: boolean; consumos: string | null; movimientos: string | null }>({
    tablero: false,
    consumos: null,
    movimientos: null,
  });
  const tabsRef = useRef<Array<HTMLButtonElement | null>>([]);

  const puedeVer = me.kind === "listo" && me.me.permisos.includes(PERMISOS_CONTROL.ver);

  const cargarTablero = useCallback(async () => {
    if (!user) return;
    setCargando(true);
    setError(null);
    try {
      const token = await user.getIdToken();
      setTablero(await obtenerTablero(token));
      loaded.current.tablero = true;
    } catch (e) {
      setError(mensajeError(e));
    } finally {
      setCargando(false);
    }
  }, [user]);

  const cargarConsumos = useCallback(async (d: string, h: string, p: number) => {
    if (!user) return;
    setCargando(true);
    setError(null);
    try {
      const token = await user.getIdToken();
      setConsumos(
        await listarConsumos(token, {
          desde: d || undefined,
          hasta: h || undefined,
          page: p,
          pageSize: PAGE_SIZE,
        }),
      );
      loaded.current.consumos = claveConsumos(d, h, p);
    } catch (e) {
      setError(mensajeError(e));
    } finally {
      setCargando(false);
    }
  }, [user]);

  const cargarMovimientos = useCallback(async (t: string, d: string, h: string, p: number) => {
    if (!user) return;
    setCargando(true);
    setError(null);
    try {
      const token = await user.getIdToken();
      setMovimientos(
        await listarMovimientos(token, {
          tipo: t || undefined,
          desde: d || undefined,
          hasta: h || undefined,
          page: p,
          pageSize: PAGE_SIZE,
        }),
      );
      loaded.current.movimientos = claveMovimientos(t, d, h, p);
    } catch (e) {
      setError(mensajeError(e));
    } finally {
      setCargando(false);
    }
  }, [user]);

  useEffect(() => {
    if (!puedeVer || tab !== "tablero" || loaded.current.tablero) return;
    void cargarTablero();
  }, [puedeVer, tab, cargarTablero]);

  useEffect(() => {
    if (!puedeVer || tab !== "consumos") return;
    const clave = claveConsumos(desdeConsumos, hastaConsumos, pageConsumos);
    if (loaded.current.consumos === clave) return;
    void cargarConsumos(desdeConsumos, hastaConsumos, pageConsumos);
  }, [puedeVer, tab, desdeConsumos, hastaConsumos, pageConsumos, cargarConsumos]);

  useEffect(() => {
    if (!puedeVer || tab !== "movimientos") return;
    const clave = claveMovimientos(tipo, desdeMovs, hastaMovs, pageMovs);
    if (loaded.current.movimientos === clave) return;
    void cargarMovimientos(tipo, desdeMovs, hastaMovs, pageMovs);
  }, [puedeVer, tab, tipo, desdeMovs, hastaMovs, pageMovs, cargarMovimientos]);

  function reintentar() {
    setError(null);
    if (tab === "tablero") {
      loaded.current.tablero = false;
      void cargarTablero();
    } else if (tab === "consumos") {
      loaded.current.consumos = null;
      void cargarConsumos(desdeConsumos, hastaConsumos, pageConsumos);
    } else {
      loaded.current.movimientos = null;
      void cargarMovimientos(tipo, desdeMovs, hastaMovs, pageMovs);
    }
  }

  function moverTab(actual: number, dir: 1 | -1) {
    const next = (actual + dir + TABS.length) % TABS.length;
    setTab(TABS[next].id);
    tabsRef.current[next]?.focus();
  }

  if (me.kind === "cargando") return <main className="shell shell-wide"><p className="muted">Cargando…</p></main>;
  if (!puedeVer) {
    return (
      <main className="shell shell-wide">
        <BackLink href="/panel">Volver al panel</BackLink>
        <h1 className="page-title">Control del taller</h1>
        <p className="form-error" role="alert">No tenés permiso para ver el control del taller.</p>
      </main>
    );
  }

  return (
    <main className="shell shell-wide">
      <header className="panel-head">
        <div className="marca">
          <div className="punto-mark">
            <span className="punto-logo" aria-hidden="true">
              <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8">
                <path d="M12 3a7 7 0 0 0-4 12.74V21l4-2 4 2v-5.26A7 7 0 0 0 12 3Z" />
                <circle cx="12" cy="10" r="2.8" />
              </svg>
            </span>
            <div className="punto-copy">
              <span className="brand">Punto iOS</span>
              <span className="punto-sub">Control</span>
            </div>
          </div>
          <BotonInstalar />
        </div>
        <SessionBar />
      </header>

      <BackLink href="/panel">Volver al panel</BackLink>
      <div>
        <h1 className="page-title">Control del taller</h1>
        <p className="hero-lead">Cómo viene el trabajo de cada técnico y adónde va el stock.</p>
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
      </div>

      <div className="control-tabs" role="tablist" aria-label="Secciones de control del taller">
        {TABS.map((t, i) => (
          <button
            key={t.id}
            ref={(el) => { tabsRef.current[i] = el; }}
            id={`control-tab-${t.id}`}
            role="tab"
            type="button"
            aria-selected={tab === t.id}
            aria-controls={`control-panel-${t.id}`}
            tabIndex={tab === t.id ? 0 : -1}
            className={`control-tab${tab === t.id ? " activa" : ""}`}
            onClick={() => setTab(t.id)}
            onKeyDown={(e) => {
              if (e.key === "ArrowRight") { e.preventDefault(); moverTab(i, 1); }
              if (e.key === "ArrowLeft") { e.preventDefault(); moverTab(i, -1); }
            }}
          >
            {t.label}
          </button>
        ))}
      </div>

      {error && (
        <div className="form-error" role="alert">
          <p>{error}</p>
          <button type="button" className="btn btn-quiet" onClick={reintentar}>Reintentar</button>
        </div>
      )}

      <div
        id="control-panel-tablero"
        role="tabpanel"
        aria-labelledby="control-tab-tablero"
        hidden={tab !== "tablero"}
        className="control-panel"
      >
        {tab === "tablero" && cargando && <SkeletonTarjetas />}
        {tab === "tablero" && !cargando && !error && tablero && (
          tablero.tecnicos.length === 0 ? (
            <p className="muted">No hay órdenes activas ni reparaciones terminadas en los últimos 90 días.</p>
          ) : (
            <div className="control-grid">
              {ordenarTecnicos(tablero.tecnicos).map((t) => (
                <TarjetaTecnico key={t.tecnicoUsuarioId ?? "sin-tecnico"} tecnico={t} />
              ))}
            </div>
          )
        )}
      </div>

      <div
        id="control-panel-consumos"
        role="tabpanel"
        aria-labelledby="control-tab-consumos"
        hidden={tab !== "consumos"}
        className="control-panel"
      >
        {tab === "consumos" && (
          <>
            <div className="toolbar control-filtros">
              <label className="field">
                <span>Desde</span>
                <input type="date" value={desdeConsumos} onChange={(e) => { setDesdeConsumos(e.target.value); setPageConsumos(1); }} />
              </label>
              <label className="field">
                <span>Hasta</span>
                <input type="date" value={hastaConsumos} onChange={(e) => { setHastaConsumos(e.target.value); setPageConsumos(1); }} />
              </label>
            </div>

            {cargando && <SkeletonFilas />}
            {!cargando && !error && consumos && (
              consumos.items.length === 0 ? (
                <p className="muted">No hay consumos de repuestos para el filtro.</p>
              ) : (
                <>
                  <ResumenConsumos items={consumos.items} hayMasPaginas={consumos.totalPages > 1} />
                  <ul className="orden-lista control-lista">
                    {consumos.items.map((c) => (
                      <li key={c.movimientoId} className="orden-row control-fila">
                        <div className="control-fila-fecha">
                          <Link className="orden-numero" href={`/reparaciones/${c.ordenId}`}>Orden {c.numeroOrden}</Link>
                          <span className="muted control-num">{formatearFecha(c.fecha)}</span>
                        </div>
                        <div className="orden-info">
                          <p className="control-fila-principal">{c.productoNombre} · {c.varianteNombre} <span className="muted">({c.sku})</span></p>
                          <p className="client-meta">{c.tecnicoNombre}</p>
                        </div>
                        <div className="control-fila-dato">
                          <span className="control-num">{c.cantidad} × {formatearMonto(c.costoUnitario)}</span>
                          <strong className="control-num">{formatearMonto(c.costoTotal)}</strong>
                        </div>
                      </li>
                    ))}
                  </ul>
                  <Paginacion page={consumos.page} totalPages={consumos.totalPages} onChange={setPageConsumos} />
                </>
              )
            )}
          </>
        )}
      </div>

      <div
        id="control-panel-movimientos"
        role="tabpanel"
        aria-labelledby="control-tab-movimientos"
        hidden={tab !== "movimientos"}
        className="control-panel"
      >
        {tab === "movimientos" && (
          <>
            <div className="toolbar control-filtros">
              <label className="field">
                <span>Tipo</span>
                <select value={tipo} onChange={(e) => { setTipo(e.target.value); setPageMovs(1); }}>
                  <option value="">Todos</option>
                  <option value="ingreso">Ingreso</option>
                  <option value="ajuste_positivo">Ajuste positivo</option>
                  <option value="ajuste_negativo">Ajuste negativo</option>
                  <option value="devolucion">Devolución</option>
                  <option value="venta">Venta</option>
                  <option value="compra">Compra</option>
                  <option value="anulacion_compra">Anulación de compra</option>
                  <option value="consumo_reparacion">Consumo en reparación</option>
                </select>
              </label>
              <label className="field">
                <span>Desde</span>
                <input type="date" value={desdeMovs} onChange={(e) => { setDesdeMovs(e.target.value); setPageMovs(1); }} />
              </label>
              <label className="field">
                <span>Hasta</span>
                <input type="date" value={hastaMovs} onChange={(e) => { setHastaMovs(e.target.value); setPageMovs(1); }} />
              </label>
            </div>

            {cargando && <SkeletonFilas />}
            {!cargando && !error && movimientos && (
              movimientos.items.length === 0 ? (
                <p className="muted">No hay movimientos para el filtro.</p>
              ) : (
                <>
                  <ul className="orden-lista control-lista">
                    {movimientos.items.map((m) => {
                      const suma = esMovimientoSuma(m.tipo);
                      const signo = suma ? "+" : "−";
                      return (
                        <li key={m.id} className="orden-row control-fila control-fila-mov">
                          <div className="control-fila-fecha">
                            <span className="control-num">{formatearFecha(m.fecha)}</span>
                          </div>
                          <div className="orden-info">
                            <p className="control-fila-principal">
                              {m.productoNombre} · {m.varianteNombre} <span className="muted">({m.sku})</span>{" "}
                              <span className={`control-chip-tipo control-chip-tipo-${m.tipoProducto}`}>{nombreTipoProducto(m.tipoProducto)}</span>
                            </p>
                            <p className="client-meta">{m.motivo ?? "Sin motivo"} · {m.usuarioNombre}</p>
                          </div>
                          <div className="control-fila-dato">
                            <span className={`control-chip-mov ${suma ? "es-suma" : "es-resta"}`}>{nombreTipoMovimiento(m.tipo)}</span>
                            <span className={`control-num control-cantidad ${suma ? "es-suma" : "es-resta"}`}>{signo}{Math.abs(m.cantidad)}</span>
                            <span className="muted control-num">queda {m.stockResultante}</span>
                          </div>
                        </li>
                      );
                    })}
                  </ul>
                  <Paginacion page={movimientos.page} totalPages={movimientos.totalPages} onChange={setPageMovs} />
                </>
              )
            )}
          </>
        )}
      </div>
    </main>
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

function ResumenConsumos({ items, hayMasPaginas }: { items: ConsumoRepuesto[]; hayMasPaginas: boolean }) {
  const grupos = useMemo(() => {
    const mapa = new Map<string, { nombre: string; unidades: number; total: number }>();
    for (const it of items) {
      const key = it.tecnicoUsuarioId ?? "__sin__";
      const actual = mapa.get(key) ?? { nombre: it.tecnicoNombre, unidades: 0, total: 0 };
      actual.unidades += it.cantidad;
      actual.total += it.costoTotal ?? 0;
      mapa.set(key, actual);
    }
    return Array.from(mapa.values()).sort((a, b) => b.unidades - a.unidades || a.nombre.localeCompare(b.nombre, "es"));
  }, [items]);

  return (
    <div className="control-resumen-consumos">
      <p className="muted control-resumen-nota">
        Resumen por técnico{hayMasPaginas ? " (en esta página)" : ""}.
      </p>
      <div className="control-resumen-cards">
        {grupos.map((g) => (
          <div key={g.nombre} className="control-resumen-card">
            <span className="control-resumen-nombre">{g.nombre}</span>
            <span className="control-num">{g.unidades} {g.unidades === 1 ? "unidad" : "unidades"}</span>
            <strong className="control-num">{formatearMonto(g.total)}</strong>
          </div>
        ))}
      </div>
    </div>
  );
}

function Paginacion({ page, totalPages, onChange }: { page: number; totalPages: number; onChange: (p: number) => void }) {
  if (totalPages <= 1) return null;
  return (
    <nav className="pager" aria-label="Paginación">
      <button type="button" className="btn btn-quiet" onClick={() => onChange(page - 1)} disabled={page <= 1}>
        Anterior
      </button>
      <span className="control-num">Página {page} de {totalPages}</span>
      <button type="button" className="btn btn-quiet" onClick={() => onChange(page + 1)} disabled={page >= totalPages}>
        Siguiente
      </button>
    </nav>
  );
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

function SkeletonFilas() {
  return (
    <ul className="orden-lista control-lista" aria-hidden="true">
      {[0, 1, 2, 3, 4].map((i) => (
        <li key={i} className="orden-row control-fila control-skeleton">
          <div className="control-skel-line" />
          <div className="control-skel-line control-skel-line-lg" />
          <div className="control-skel-line" />
        </li>
      ))}
    </ul>
  );
}

function mensajeError(e: unknown) {
  if (e instanceof ApiError) return e.message;
  if (e instanceof Error) return e.message;
  return "No se pudo cargar el control del taller.";
}
