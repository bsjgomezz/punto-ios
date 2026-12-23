"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { BackLink } from "@/components/back-link";
import { useAuth } from "@/features/auth/auth-provider";
import { SessionBar } from "@/features/auth/session-bar";
import { useMe } from "@/features/auth/use-me";
import type { Pagina } from "@/features/clientes/api";
import { PROVEEDORES_PARA_ELEGIR, listarProveedores, type ProveedorCompleto } from "@/features/proveedores/api";
import { formatearMonto } from "@/features/reparaciones/api";
import { ApiError } from "@/lib/api/client";
import {
  ESTADOS_DE_COMPRA,
  formatearDia,
  listarCompras,
  nombreDeEstadoCompra,
  type CompraResumen,
  type FiltrosCompras,
} from "./api";
import { Marca } from "@/components/marca";
import { PestanasDeSeccion } from "@/features/panel/pestanas-de-seccion";

type Resultado =
  | { clave: string; kind: "listo"; pagina: Pagina<CompraResumen> }
  | { clave: string; kind: "sinPermiso" }
  | { clave: string; kind: "error"; mensaje: string };

/** Compras a proveedores: filtros por proveedor, fechas y estado, listado paginado y acceso a registrar una nueva. */
export function ComprasPage() {
  const { user } = useAuth();
  const me = useMe();
  const puedeRegistrar = me.kind === "listo" && me.me.permisos.includes("compras.gestionar");

  const [consulta, setConsulta] = useState<FiltrosCompras>({ proveedorId: "", desde: "", hasta: "", estado: "", page: 1 });
  const [resultado, setResultado] = useState<Resultado | null>(null);
  const [proveedores, setProveedores] = useState<ProveedorCompleto[]>([]);

  const clave = `${consulta.proveedorId}|${consulta.desde}|${consulta.hasta}|${consulta.estado}|${consulta.page}`;
  const actualizando = resultado?.clave !== clave;

  useEffect(() => {
    if (!user) return;
    const controller = new AbortController();
    user
      .getIdToken()
      .then((t) => listarCompras(t, consulta, controller.signal))
      .then((pagina) => setResultado({ clave, kind: "listo", pagina }))
      .catch((e: unknown) => {
        if (controller.signal.aborted) return;
        if (e instanceof ApiError && e.status === 403) return setResultado({ clave, kind: "sinPermiso" });
        const mensaje =
          e instanceof ApiError && e.status === 400 && e.problem?.title
            ? e.problem.title
            : "No se pudo cargar la lista. Fijate si hay internet y si la compu del local está prendida, y probá de nuevo.";
        setResultado({ clave, kind: "error", mensaje });
      });
    return () => controller.abort();
  }, [user, consulta, clave]);

  // Proveedores para el filtro (también los dados de baja: pueden tener compras viejas).
  useEffect(() => {
    if (!user) return;
    const controller = new AbortController();
    user
      .getIdToken()
      .then((t) =>
        listarProveedores(t, { buscar: "", incluirInactivos: true, page: 1, pageSize: PROVEEDORES_PARA_ELEGIR }, controller.signal),
      )
      .then((pagina) => setProveedores(pagina.items))
      .catch(() => {
        if (!controller.signal.aborted) setProveedores([]);
      });
    return () => controller.abort();
  }, [user]);

  const pagina = resultado?.kind === "listo" ? resultado.pagina : null;
  const filtrando = consulta.proveedorId !== "" || consulta.desde !== "" || consulta.hasta !== "" || consulta.estado !== "";
  const filtrar = (cambio: Partial<FiltrosCompras>) => setConsulta((c) => ({ ...c, ...cambio, page: 1 }));

  return (
    <main className="shell shell-wide">
      <header className="panel-head">
        <Marca />
        <SessionBar />
      </header>

      <BackLink href="/panel">Volver al panel</BackLink>
      <PestanasDeSeccion ruta="/compras" />

      <div className="section-head">
        <h1 className="page-title">Compras</h1>
        {puedeRegistrar && (
          <Link href="/compras/nueva" className="btn">
            Registrar compra
          </Link>
        )}
      </div>

      <div className="toolbar">
        <div className="field">
          <label htmlFor="filtro-proveedor-compra">Proveedor</label>
          <select id="filtro-proveedor-compra" value={consulta.proveedorId} onChange={(e) => filtrar({ proveedorId: e.target.value })}>
            <option value="">Todos los proveedores</option>
            {proveedores.map((p) => (
              <option key={p.id} value={p.id}>
                {p.nombre}
                {p.activo ? "" : " (dado de baja)"}
              </option>
            ))}
          </select>
        </div>
        <div className="field">
          <label htmlFor="filtro-desde-compra">Desde</label>
          <input
            id="filtro-desde-compra"
            type="date"
            value={consulta.desde}
            max={consulta.hasta || undefined}
            onChange={(e) => filtrar({ desde: e.target.value })}
          />
        </div>
        <div className="field">
          <label htmlFor="filtro-hasta-compra">Hasta</label>
          <input
            id="filtro-hasta-compra"
            type="date"
            value={consulta.hasta}
            min={consulta.desde || undefined}
            onChange={(e) => filtrar({ hasta: e.target.value })}
          />
        </div>
        <div className="field">
          <label htmlFor="filtro-estado-compra">Estado</label>
          <select id="filtro-estado-compra" value={consulta.estado} onChange={(e) => filtrar({ estado: e.target.value })}>
            <option value="">Todos los estados</option>
            {ESTADOS_DE_COMPRA.map((e) => (
              <option key={e.codigo} value={e.codigo}>
                {e.nombre}
              </option>
            ))}
          </select>
        </div>
      </div>

      {resultado?.kind === "sinPermiso" && (
        <p className="form-error" role="alert">
          Tu rol no permite ver las compras.
        </p>
      )}
      {resultado?.kind === "error" && (
        <p className="form-error" role="alert">
          {resultado.mensaje}
        </p>
      )}
      {!resultado && (
        <p className="gate-message" role="status">
          Cargando compras…
        </p>
      )}

      {pagina && (
        <>
          <p className="list-count" role="status">
            {pagina.totalCount === 0
              ? filtrando
                ? "Ninguna compra coincide con los filtros."
                : "Todavía no hay compras registradas."
              : `${pagina.totalCount} ${pagina.totalCount === 1 ? "compra" : "compras"}`}
          </p>

          <ul className="client-list" aria-busy={actualizando}>
            {pagina.items.map((c) => (
              <li key={c.id}>
                <Link className="orden-row compra-row" href={`/compras/${c.id}`}>
                  <span className="orden-row-numero">
                    <span className="sr-only">Compra</span> {c.numero}
                  </span>{" "}
                  <span className="orden-row-cuerpo">
                    <span className="client-name">
                      {c.proveedorNombre}{" "}
                      <span className="client-meta">
                        · {formatearDia(c.fecha)}
                        {c.comprobante && ` · ${c.comprobante}`}
                      </span>
                    </span>
                  </span>{" "}
                  <span className="compra-row-total">{formatearMonto(c.total)}</span>{" "}
                  <span className="estado-chip" data-estado={c.estado}>
                    {nombreDeEstadoCompra(c.estado)}
                  </span>
                </Link>
              </li>
            ))}
          </ul>

          {pagina.totalPages > 1 && (
            <nav className="pager" aria-label="Páginas de compras">
              <button
                type="button"
                className="btn btn-quiet"
                disabled={pagina.page <= 1 || actualizando}
                onClick={() => setConsulta((c) => ({ ...c, page: c.page - 1 }))}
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
                onClick={() => setConsulta((c) => ({ ...c, page: c.page + 1 }))}
              >
                Siguiente
              </button>
            </nav>
          )}
        </>
      )}
    </main>
  );
}
