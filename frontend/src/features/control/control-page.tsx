"use client";

import { useCallback, useEffect, useState } from "react";
import { BackLink } from "@/components/back-link";
import { useAuth } from "@/features/auth/auth-provider";
import { useMe } from "@/features/auth/use-me";
import { SessionBar } from "@/features/auth/session-bar";
import type { Pagina } from "@/features/clientes/api";
import { ApiError } from "@/lib/api/client";
import {
  type ConsumoRepuesto,
  type MovimientoStockControl,
  type TableroControl,
  formatearFecha,
  formatearMonto,
  listarConsumos,
  listarMovimientos,
  nombreEstado,
  obtenerTablero,
  PERMISOS_CONTROL,
} from "./api";

type Tab = "tablero" | "consumos" | "movimientos";

export function ControlPage() {
  const { user } = useAuth();
  const me = useMe();
  const [tab, setTab] = useState<Tab>("tablero");
  const [tablero, setTablero] = useState<TableroControl | null>(null);
  const [consumos, setConsumos] = useState<Pagina<ConsumoRepuesto> | null>(null);
  const [movimientos, setMovimientos] = useState<Pagina<MovimientoStockControl> | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [cargando, setCargando] = useState(false);
  const [desde, setDesde] = useState("");
  const [hasta, setHasta] = useState("");
  const [tipo, setTipo] = useState("");

  const puedeVer = me.kind === "listo" && me.me.permisos.includes(PERMISOS_CONTROL.ver);

  const cargar = useCallback(async (t: Tab) => {
    if (!user) return;
    setCargando(true);
    setError(null);
    try {
      const token = await user.getIdToken();
      if (t === "tablero") setTablero(await obtenerTablero(token));
      if (t === "consumos") setConsumos(await listarConsumos(token, { desde: desde || undefined, hasta: hasta || undefined, page: 1, pageSize: 50 }));
      if (t === "movimientos") setMovimientos(await listarMovimientos(token, { tipo: tipo || undefined, desde: desde || undefined, hasta: hasta || undefined, page: 1, pageSize: 50 }));
    } catch (e) {
      setError(e instanceof ApiError ? e.message : e instanceof Error ? e.message : "No se pudo cargar el control del taller.");
    } finally {
      setCargando(false);
    }
  }, [user, desde, hasta, tipo]);

  useEffect(() => {
    if (!puedeVer) return;
    const t = setTimeout(() => void cargar(tab), 0);
    return () => clearTimeout(t);
  }, [puedeVer, tab, cargar]);

  if (me.kind === "cargando") return <main className="shell shell-wide"><p className="muted">Cargando…</p></main>;
  if (!puedeVer) {
    return (
      <main className="shell shell-wide">
        <BackLink href="/panel">Volver al panel</BackLink>
        <h1 className="page-title">Control del taller</h1>
        <p className="error-banner">No tenés permiso para ver el control del taller.</p>
      </main>
    );
  }

  return (
    <main className="shell shell-wide">
      <header className="panel-head">
        <div>
          <BackLink href="/panel">Volver al panel</BackLink>
          <p className="eyebrow">Gestión</p>
          <h1 className="page-title">Control del taller</h1>
          <p className="hero-lead">Tablero por técnico, uso de repuestos e historial de stock.</p>
        </div>
        <SessionBar />
      </header>

      <div className="actions" style={{ marginBottom: 16 }}>
        <button className={tab === "tablero" ? "button" : "button secondary"} onClick={() => setTab("tablero")}>Tablero</button>
        <button className={tab === "consumos" ? "button" : "button secondary"} onClick={() => setTab("consumos")}>Uso de repuestos</button>
        <button className={tab === "movimientos" ? "button" : "button secondary"} onClick={() => setTab("movimientos")}>Historial de stock</button>
      </div>

      {error && <p className="error-banner" role="alert">{error}</p>}
      {cargando && <p className="muted">Cargando…</p>}

      {tab === "tablero" && tablero && !cargando && (
        <section className="surface">
          <div className="section-head">
            <div>
              <p className="eyebrow">Tablero</p>
              <h2 className="section-title">Trabajo por técnico</h2>
              <p className="muted">Activas: {tablero.totalActivas} · Atrasadas: {tablero.totalAtrasadas}</p>
            </div>
            <button className="button secondary" onClick={() => void cargar("tablero")}>Actualizar</button>
          </div>
          {tablero.tecnicos.length === 0 ? <p className="muted">No hay órdenes activas ni reparaciones completadas en los últimos 90 días.</p> : (
            <div className="table-wrap">
              <table className="data-table">
                <thead>
                  <tr>
                    <th>Técnico</th>
                    <th>Activas</th>
                    <th>Por estado</th>
                    <th>Atrasadas</th>
                    <th>Promedio 30 días</th>
                    <th>Promedio 90 días</th>
                  </tr>
                </thead>
                <tbody>
                  {tablero.tecnicos.map((t) => (
                    <tr key={t.tecnicoUsuarioId ?? "sin-tecnico"}>
                      <td>{t.nombre}</td>
                      <td>{t.totalActivas}</td>
                      <td>{t.porEstado.length === 0 ? "—" : t.porEstado.map((e) => `${nombreEstado(e.estado)}: ${e.cantidad}`).join(" · ")}</td>
                      <td>{t.atrasadas}</td>
                      <td>{t.promedio.muestras30 ? `${t.promedio.dias30} días (${t.promedio.muestras30})` : "—"}</td>
                      <td>{t.promedio.muestras90 ? `${t.promedio.dias90} días (${t.promedio.muestras90})` : "—"}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </section>
      )}

      {tab === "consumos" && !cargando && (
        <section className="surface">
          <div className="section-head">
            <div>
              <p className="eyebrow">Repuestos</p>
              <h2 className="section-title">Uso de repuestos por técnico</h2>
            </div>
            <div className="actions">
              <label className="field" style={{ minWidth: 160 }}><span className="field-label">Desde</span><input className="input" type="date" value={desde} onChange={(e) => setDesde(e.target.value)} /></label>
              <label className="field" style={{ minWidth: 160 }}><span className="field-label">Hasta</span><input className="input" type="date" value={hasta} onChange={(e) => setHasta(e.target.value)} /></label>
              <button className="button secondary" onClick={() => void cargar("consumos")}>Filtrar</button>
            </div>
          </div>
          {!consumos || consumos.items.length === 0 ? <p className="muted">No hay consumos de repuestos para el filtro.</p> : (
            <div className="table-wrap">
              <table className="data-table">
                <thead><tr><th>Fecha</th><th>Técnico</th><th>Orden</th><th>Repuesto</th><th>SKU</th><th>Cant.</th><th>Costo</th><th>Total</th></tr></thead>
                <tbody>
                  {consumos.items.map((c) => (
                    <tr key={c.movimientoId}>
                      <td>{formatearFecha(c.fecha)}</td>
                      <td>{c.tecnicoNombre}</td>
                      <td>{c.numeroOrden ? `#${c.numeroOrden}` : "—"}</td>
                      <td>{c.productoNombre} — {c.varianteNombre}</td>
                      <td>{c.sku}</td>
                      <td>{c.cantidad}</td>
                      <td>{formatearMonto(c.costoUnitario)}</td>
                      <td>{formatearMonto(c.costoTotal)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </section>
      )}

      {tab === "movimientos" && !cargando && (
        <section className="surface">
          <div className="section-head">
            <div>
              <p className="eyebrow">Stock</p>
              <h2 className="section-title">Historial de movimientos</h2>
            </div>
            <div className="actions">
              <label className="field" style={{ minWidth: 160 }}>
                <span className="field-label">Tipo</span>
                <select className="input" value={tipo} onChange={(e) => setTipo(e.target.value)}>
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
              <label className="field" style={{ minWidth: 160 }}><span className="field-label">Desde</span><input className="input" type="date" value={desde} onChange={(e) => setDesde(e.target.value)} /></label>
              <label className="field" style={{ minWidth: 160 }}><span className="field-label">Hasta</span><input className="input" type="date" value={hasta} onChange={(e) => setHasta(e.target.value)} /></label>
              <button className="button secondary" onClick={() => void cargar("movimientos")}>Filtrar</button>
            </div>
          </div>
          {!movimientos || movimientos.items.length === 0 ? <p className="muted">No hay movimientos para el filtro.</p> : (
            <div className="table-wrap">
              <table className="data-table">
                <thead><tr><th>Fecha</th><th>Producto</th><th>Tipo producto</th><th>Movimiento</th><th>Cant.</th><th>Stock</th><th>Motivo</th><th>Usuario</th></tr></thead>
                <tbody>
                  {movimientos.items.map((m) => (
                    <tr key={m.id}>
                      <td>{formatearFecha(m.fecha)}</td>
                      <td>{m.productoNombre} — {m.varianteNombre} <span className="muted">({m.sku})</span></td>
                      <td>{m.tipoProducto}</td>
                      <td>{m.tipoNombre ?? m.tipo}</td>
                      <td>{m.cantidad}</td>
                      <td>{m.stockResultante}</td>
                      <td>{m.motivo ?? "—"}</td>
                      <td>{m.usuarioNombre}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </section>
      )}
    </main>
  );
}
