"use client";

import { useRouter } from "next/navigation";
import { useEffect, useState, type FormEvent } from "react";
import { BackLink } from "@/components/back-link";
import { useAuth } from "@/features/auth/auth-provider";
import { SessionBar } from "@/features/auth/session-bar";
import { useMe } from "@/features/auth/use-me";
import type { Pagina } from "@/features/clientes/api";
import { ApiError } from "@/lib/api/client";
import {
  ESTADOS_DE_ACCESORIO,
  TIPOS_SIN_REPUESTO,
  crearAccesorio,
  listarAccesorios,
  type FiltrosAccesorios,
  type ProductoResumen,
} from "./api";
import { AccesorioForm } from "./accesorio-form";
import { ListaAccesorios } from "./lista-accesorios";
import { SECCION_ACCESORIOS, nombreDeEstadoEnSeccion, type SeccionDeProductos } from "./seccion";

type Resultado =
  | { clave: string; kind: "listo"; pagina: Pagina<ProductoResumen> }
  | { clave: string; kind: "sinPermiso" }
  | { clave: string; kind: "error" };

/**
 * Accesorios (o Repuestos, según `seccion`): búsqueda, filtros por tipo (solo accesorios), estado y stock bajo, listado
 * paginado y alta de un producto nuevo.
 */
export function AccesoriosPage({ seccion = SECCION_ACCESORIOS }: { seccion?: SeccionDeProductos }) {
  const { user } = useAuth();
  const me = useMe();
  const router = useRouter();
  const puedeCargar = me.kind === "listo" && me.me.permisos.includes(seccion.permisos.gestionar);
  const { singular, plural } = seccion;

  const [texto, setTexto] = useState("");
  const [consulta, setConsulta] = useState<FiltrosAccesorios>({ buscar: "", tipo: "", estado: "", stockBajo: false, page: 1 });
  const [resultado, setResultado] = useState<Resultado | null>(null);
  const [token, setToken] = useState<string | null>(null);
  const [cargando, setCargando] = useState(false);

  const clave = `${consulta.buscar}|${consulta.tipo}|${consulta.estado}|${consulta.stockBajo}|${consulta.page}`;
  const actualizando = resultado?.clave !== clave;

  useEffect(() => {
    if (!user) return;
    const controller = new AbortController();

    user
      .getIdToken()
      .then((t) => {
        setToken(t);
        return listarAccesorios(t, consulta, controller.signal, seccion.lecturas);
      })
      .then((pagina) => setResultado({ clave, kind: "listo", pagina }))
      .catch((error: unknown) => {
        if (controller.signal.aborted) return;
        setResultado({ clave, kind: error instanceof ApiError && error.status === 403 ? "sinPermiso" : "error" });
      });

    return () => controller.abort();
  }, [user, consulta, clave, seccion.lecturas]);

  function buscar(evento: FormEvent) {
    evento.preventDefault();
    setConsulta((c) => ({ ...c, buscar: texto, page: 1 }));
  }

  function limpiar() {
    setTexto("");
    setConsulta((c) => ({ ...c, buscar: "", page: 1 }));
  }

  const pagina = resultado?.kind === "listo" ? resultado.pagina : null;
  const filtrando = consulta.buscar !== "" || consulta.tipo !== "" || consulta.estado !== "" || consulta.stockBajo;

  return (
    <main className="shell shell-wide">
      <header className="panel-head">
        <p className="brand">
          <span className="brand-mark" aria-hidden="true" />
          Punto iOS
        </p>
        <SessionBar />
      </header>

      <BackLink href="/panel">Volver al panel</BackLink>

      <div className="section-head">
        <h1 className="page-title">{seccion.titulo}</h1>
        {puedeCargar && !cargando && (
          <button type="button" className="btn" onClick={() => setCargando(true)}>
            Nuevo {singular}
          </button>
        )}
      </div>
      {seccion.lead && <p className="hero-lead">{seccion.lead}</p>}

      {cargando && (
        <AccesorioForm
          titulo={`Nuevo ${singular}`}
          etiquetaGuardar={`Guardar ${singular}`}
          singular={singular}
          tipoFijo={seccion.tipoFijo}
          guardar={(t, datos) => crearAccesorio(t, datos)}
          onGuardado={(producto) => router.push(`${seccion.ruta}/${producto.id}`)}
          onCancelar={() => setCargando(false)}
        />
      )}

      <div className="toolbar">
        <form className="search" role="search" onSubmit={buscar}>
          <label htmlFor={`busqueda-${plural}`} className="sr-only">
            Buscar {plural}
          </label>
          <input
            id={`busqueda-${plural}`}
            type="search"
            value={texto}
            onChange={(e) => setTexto(e.target.value)}
            placeholder="Nombre, marca, modelo o SKU"
          />
          <button type="submit" className="btn btn-quiet">
            Buscar
          </button>
          {consulta.buscar && (
            <button type="button" className="btn btn-quiet" onClick={limpiar}>
              Quitar filtro
            </button>
          )}
        </form>

        {!seccion.tipoFijo && (
          <div className="field">
            <label htmlFor="filtro-tipo-accesorio">Tipo</label>
            <select
              id="filtro-tipo-accesorio"
              value={consulta.tipo}
              onChange={(e) => setConsulta((c) => ({ ...c, tipo: e.target.value, page: 1 }))}
            >
              <option value="">Todos los tipos</option>
              {TIPOS_SIN_REPUESTO.map((t) => (
                <option key={t.codigo} value={t.codigo}>
                  {t.nombre}
                </option>
              ))}
            </select>
          </div>
        )}

        <div className="field">
          <label htmlFor="filtro-estado-accesorio">Estado</label>
          <select
            id="filtro-estado-accesorio"
            value={consulta.estado}
            onChange={(e) => setConsulta((c) => ({ ...c, estado: e.target.value, page: 1 }))}
          >
            <option value="">Todos los estados</option>
            {ESTADOS_DE_ACCESORIO.map((e) => (
              <option key={e.codigo} value={e.codigo}>
                {nombreDeEstadoEnSeccion(seccion, e.codigo)}
              </option>
            ))}
          </select>
        </div>

        <div className="chips">
          <label className="chip">
            <input
              type="checkbox"
              checked={consulta.stockBajo}
              onChange={(e) => setConsulta((c) => ({ ...c, stockBajo: e.target.checked, page: 1 }))}
            />
            <span>Stock bajo</span>
          </label>
        </div>
      </div>

      {resultado?.kind === "sinPermiso" && (
        <p className="form-error" role="alert">
          Tu rol no permite ver los {plural}.
        </p>
      )}
      {resultado?.kind === "error" && (
        <p className="form-error" role="alert">
          No se pudo cargar la lista. Verificá que el backend esté corriendo e intentá de nuevo.
        </p>
      )}
      {!resultado && (
        <p className="gate-message" role="status">
          Cargando {plural}…
        </p>
      )}

      {pagina && (
        <>
          <p className="list-count" role="status">
            {pagina.totalCount === 0
              ? filtrando
                ? `Ningún ${singular} coincide con la búsqueda.`
                : `Todavía no hay ${plural} cargados.`
              : `${pagina.totalCount} ${pagina.totalCount === 1 ? singular : plural}`}
          </p>

          <div aria-busy={actualizando}>
            <ListaAccesorios productos={pagina.items} token={token} seccion={seccion} />
          </div>

          {pagina.totalPages > 1 && (
            <nav className="pager" aria-label={`Páginas de ${plural}`}>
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
