"use client";

import Link from "next/link";
import { useCallback, useMemo, useState } from "react";
import { type ConsumoRepuesto, formatearFecha, formatearMonto, listarConsumos } from "./api";
import { MarcoControl, PAGE_SIZE, Paginacion, SkeletonFilas, useConsultaDeControl } from "./comunes";

/** Uso de repuestos (`/control/uso`): qué se gastó en cada reparación y cuánto usó cada técnico. */
export function UsoPage() {
  const [desde, setDesde] = useState("");
  const [hasta, setHasta] = useState("");
  const [page, setPage] = useState(1);
  const consulta = useConsultaDeControl(
    useCallback(
      (token: string) => listarConsumos(token, { desde: desde || undefined, hasta: hasta || undefined, page, pageSize: PAGE_SIZE }),
      [desde, hasta, page],
    ),
  );
  const { datos: consumos, error } = consulta;

  return (
    <MarcoControl
      ruta="/control/uso"
      titulo="Uso de repuestos"
      bajada="Qué repuestos se usaron, en qué orden y quién los puso."
      consulta={consulta}
    >
      <div className="control-panel">
        <div className="toolbar control-filtros">
          <label className="field">
            <span>Desde</span>
            <input type="date" value={desde} onChange={(e) => { setDesde(e.target.value); setPage(1); }} />
          </label>
          <label className="field">
            <span>Hasta</span>
            <input type="date" value={hasta} onChange={(e) => { setHasta(e.target.value); setPage(1); }} />
          </label>
        </div>

        {!consumos && !error && <SkeletonFilas />}
        {consumos &&
          (consumos.items.length === 0 ? (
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
              <Paginacion page={consumos.page} totalPages={consumos.totalPages} onChange={setPage} />
            </>
          ))}
      </div>
    </MarcoControl>
  );
}

function ResumenConsumos({ items, hayMasPaginas }: { items: ConsumoRepuesto[]; hayMasPaginas: boolean }) {
  const grupos = useMemo(() => {
    // total null: ninguno trae el costo (falta `repuestos.ver_costos`). No es cero: no se muestra.
    const mapa = new Map<string, { nombre: string; unidades: number; total: number | null }>();
    for (const it of items) {
      const key = it.tecnicoUsuarioId ?? "__sin__";
      const actual = mapa.get(key) ?? { nombre: it.tecnicoNombre, unidades: 0, total: null };
      actual.unidades += it.cantidad;
      if (it.costoTotal != null) actual.total = (actual.total ?? 0) + it.costoTotal;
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
            {g.total !== null && <strong className="control-num">{formatearMonto(g.total)}</strong>}
          </div>
        ))}
      </div>
    </div>
  );
}
