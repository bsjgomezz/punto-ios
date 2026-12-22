"use client";

import { useCallback, useState } from "react";
import {
  esMovimientoSuma,
  formatearFecha,
  listarMovimientos,
  nombreTipoMovimiento,
  nombreTipoProducto,
} from "./api";
import { MarcoControl, PAGE_SIZE, Paginacion, SkeletonFilas, useConsultaDeControl } from "./comunes";

/** Movimientos de stock (`/control/movimientos`): cada entrada y salida de accesorios y repuestos, con su motivo. */
export function MovimientosPage() {
  const [tipo, setTipo] = useState("");
  const [desde, setDesde] = useState("");
  const [hasta, setHasta] = useState("");
  const [page, setPage] = useState(1);
  const consulta = useConsultaDeControl(
    useCallback(
      (token: string) =>
        listarMovimientos(token, {
          tipo: tipo || undefined,
          desde: desde || undefined,
          hasta: hasta || undefined,
          page,
          pageSize: PAGE_SIZE,
        }),
      [tipo, desde, hasta, page],
    ),
  );
  const { datos: movimientos, error } = consulta;

  return (
    <MarcoControl
      ruta="/control/movimientos"
      titulo="Movimientos de stock"
      bajada="Lo que entró y salió del stock, cuándo y por qué."
      consulta={consulta}
    >
      <div className="control-panel">
        <div className="toolbar control-filtros">
          <label className="field">
            <span>Tipo</span>
            <select value={tipo} onChange={(e) => { setTipo(e.target.value); setPage(1); }}>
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
            <input type="date" value={desde} onChange={(e) => { setDesde(e.target.value); setPage(1); }} />
          </label>
          <label className="field">
            <span>Hasta</span>
            <input type="date" value={hasta} onChange={(e) => { setHasta(e.target.value); setPage(1); }} />
          </label>
        </div>

        {!movimientos && !error && <SkeletonFilas />}
        {movimientos &&
          (movimientos.items.length === 0 ? (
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
              <Paginacion page={movimientos.page} totalPages={movimientos.totalPages} onChange={setPage} />
            </>
          ))}
      </div>
    </MarcoControl>
  );
}
