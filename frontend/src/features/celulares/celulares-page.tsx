"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useState, type FormEvent } from "react";
import { BackLink } from "@/components/back-link";
import { useAuth } from "@/features/auth/auth-provider";
import { SessionBar } from "@/features/auth/session-bar";
import { PERMISO_DEFINIR_PRECIOS } from "@/features/auth/permisos";
import { useMe } from "@/features/auth/use-me";
import type { Pagina } from "@/features/clientes/api";
import { FALTA_EL_PRECIO } from "@/features/precios/reglas";
import { ApiError } from "@/lib/api/client";
import { useAlSalir, useAlSalirUnaVez } from "@/lib/pantalla-conservada";
import {
  ESTADOS_DE_CELULAR,
  cambiarEstadoDeCelular,
  crearCelular,
  listarCelulares,
  nombreDeEstadoCelular,
  type CelularResumen,
  type FiltrosCelulares,
} from "./api";
import { CelularForm } from "./celular-form";
import { ListaCelulares } from "./lista-celulares";
import { listarReservas } from "./reservas-api";
import { Marca } from "@/components/marca";
import { AvisoDeFiltro } from "@/features/panel/aviso-de-filtro";
import { PestanasDeSeccion } from "@/features/panel/pestanas-de-seccion";
import { useLlegadaFiltrada } from "@/features/panel/use-llegada-filtrada";

/** Reservas activas que se leen para mostrar el "vence en X h" de los reservados (el máximo que acepta el backend). */
const RESERVAS_PARA_VENCIMIENTOS = 100;

/** Lo que abren "Para hacer hoy" y "Ver también" de Vender. */
const LLEGADAS: Record<string, { estado?: string; pendiente?: string; aviso?: string; vacio?: string }> = {
  "pendiente=publicar": {
    pendiente: "publicar",
    aviso: "Estás viendo solo los celulares para volver a publicar.",
    vacio: "No hay celulares para volver a publicar.",
  },
  "pendiente=costo": {
    pendiente: "costo",
    aviso: "Estás viendo solo los celulares vendidos sin costo cargado.",
    vacio: "No hay celulares vendidos sin costo cargado.",
  },
  "estado=reservado": {
    estado: "reservado",
    aviso: "Estás viendo solo los celulares reservados.",
    vacio: "No hay celulares reservados.",
  },
  "estado=vendido": {
    estado: "vendido",
    aviso: "Estás viendo solo los celulares vendidos.",
    vacio: "No hay celulares vendidos.",
  },
  "estado=oculto": {
    estado: "oculto",
    aviso: "Estás viendo solo los celulares ocultos.",
    vacio: "No hay celulares ocultos.",
  },
  // Todos: Next pudo haber conservado la pantalla con un filtro.
  "ver=todos": {},
};
const CLAVES_DE_LLEGADA = Object.keys(LLEGADAS);

type Resultado =
  | {
      clave: string;
      kind: "listo";
      pagina: Pagina<CelularResumen>;
      /** Id del celular → vencimiento de su reserva activa. */
      vencimientos: Record<string, string>;
      ahora: number;
    }
  | { clave: string; kind: "sinPermiso" }
  | { clave: string; kind: "error" };

function errorAlPublicar(error: unknown, puedeDefinirPrecio: boolean): string {
  if (error instanceof ApiError && error.status === 403) return "Tu rol no permite cambiar el estado del celular.";
  if (error instanceof ApiError && error.problem?.codigo === "celular_sin_precio") {
    return puedeDefinirPrecio
      ? 'Falta el precio de venta: tocá "Editar", cargá el precio y después publicalo.'
      : `${FALTA_EL_PRECIO} Después lo vas a poder publicar.`;
  }
  if (error instanceof ApiError && error.problem?.title) return error.problem.title;
  return "No se pudo cambiar el estado. Intentá de nuevo.";
}

/**
 * Celulares en venta: búsqueda, filtro por estado, listado paginado y alta de una ficha nueva. Los ocultos por una venta
 * caída se vuelven a publicar desde la misma lista.
 */
export function CelularesPage() {
  const { user } = useAuth();
  const me = useMe();
  const router = useRouter();
  const puedeCargar = me.kind === "listo" && me.me.permisos.includes("celulares.gestionar");
  const puedeDefinirPrecio = me.kind === "listo" && me.me.permisos.includes(PERMISO_DEFINIR_PRECIOS);

  const [texto, setTexto] = useState("");
  const [consulta, setConsulta] = useState<FiltrosCelulares>({ q: "", estado: "", page: 1 });
  const [resultado, setResultado] = useState<Resultado | null>(null);
  const [token, setToken] = useState<string | null>(null);
  const [cargando, setCargando] = useState(false);
  const alSalir = useAlSalirUnaVez();
  const [recarga, setRecarga] = useState(0);
  const [publicando, setPublicando] = useState(false);
  const [mensaje, setMensaje] = useState<string | null>(null);
  const [errorPublicar, setErrorPublicar] = useState<{ id: string; mensaje: string } | null>(null);

  const { filtro, soltar } = useLlegadaFiltrada("/celulares", CLAVES_DE_LLEGADA, (llegada) => {
    setTexto("");
    const { estado = "", pendiente } = LLEGADAS[llegada];
    setConsulta({ q: "", estado, pendiente, page: 1 });
  });

  const clave = `${consulta.q}|${consulta.estado}|${consulta.pendiente ?? ""}|${consulta.page}|${recarga}`;
  const actualizando = resultado?.clave !== clave;

  useEffect(() => {
    if (!user) return;
    const controller = new AbortController();

    user
      .getIdToken()
      .then(async (t) => {
        setToken(t);
        const pagina = await listarCelulares(t, consulta, controller.signal);
        // Con reservados en la página se leen las reservas activas para su vencimiento; si fallan, el chip va sin él.
        const vencimientos: Record<string, string> = {};
        if (pagina.items.some((c) => c.estado === "reservado")) {
          try {
            const reservas = await listarReservas(
              t,
              { estado: "activas", page: 1, pageSize: RESERVAS_PARA_VENCIMIENTOS },
              controller.signal,
            );
            for (const r of reservas.items) if (r.celularId && r.venceEn) vencimientos[r.celularId] = r.venceEn;
          } catch (error) {
            if (controller.signal.aborted) throw error;
          }
        }
        return { pagina, vencimientos };
      })
      .then(({ pagina, vencimientos }) => setResultado({ clave, kind: "listo", pagina, vencimientos, ahora: Date.now() }))
      .catch((error: unknown) => {
        if (controller.signal.aborted) return;
        setResultado({ clave, kind: error instanceof ApiError && error.status === 403 ? "sinPermiso" : "error" });
      });

    return () => controller.abort();
  }, [user, consulta, clave]);

  // Next conserva esta pantalla (con su estado) al ir a la ficha: al volver no tienen que quedar avisos viejos.
  useAlSalir(() => {
    setMensaje(null);
    setErrorPublicar(null);
  });

  async function publicar(celular: CelularResumen) {
    if (!user) return;
    setMensaje(null);
    setErrorPublicar(null);
    setPublicando(true);
    try {
      const actualizado = await cambiarEstadoDeCelular(await user.getIdToken(), celular.id, "disponible");
      setMensaje(
        `${celular.marca} ${celular.modelo} ${celular.almacenamiento}: estado actualizado a ${nombreDeEstadoCelular(actualizado.estado)}.`,
      );
      setRecarga((n) => n + 1);
    } catch (error) {
      setErrorPublicar({ id: celular.id, mensaje: errorAlPublicar(error, puedeDefinirPrecio) });
      // Un 409 puede ser que otra persona ya lo cambió: se vuelve a leer la lista.
      if (error instanceof ApiError && error.status === 409) setRecarga((n) => n + 1);
    } finally {
      setPublicando(false);
    }
  }

  function buscar(evento: FormEvent) {
    evento.preventDefault();
    setConsulta((c) => ({ ...c, q: texto, page: 1 }));
  }

  function limpiar() {
    setTexto("");
    setConsulta((c) => ({ ...c, q: "", page: 1 }));
  }

  function verTodo() {
    setTexto("");
    setConsulta({ q: "", estado: "", page: 1 });
    soltar();
  }

  function filtrarPorEstado(estado: string) {
    setConsulta((c) => ({ ...c, estado, pendiente: undefined, page: 1 }));
    soltar();
  }

  const pagina = resultado?.kind === "listo" ? resultado.pagina : null;
  const filtrando = consulta.q !== "" || consulta.estado !== "";
  const { aviso, vacio } = filtro ? LLEGADAS[filtro] : {};

  return (
    <main className="shell shell-wide">
      <header className="panel-head">
        <Marca />
        <SessionBar />
      </header>

      <BackLink href="/panel">Volver al panel</BackLink>
      <PestanasDeSeccion ruta="/celulares" />

      <div className="section-head">
        <h1 className="page-title">Celulares</h1>
        <div className="form-actions">
          <Link href="/celulares/reservas" className="btn btn-quiet">
            Reservas y ventas
          </Link>
          {puedeCargar && !cargando && (
            <button type="button" className="btn" onClick={() => setCargando(true)}>
              Cargar celular
            </button>
          )}
        </div>
      </div>

      {cargando && (
        <CelularForm
          titulo="Cargar celular"
          etiquetaGuardar="Guardar celular"
          puedeDefinirPrecio={puedeDefinirPrecio}
          guardar={(t, datos, imei) => crearCelular(t, { ...datos, imei })}
          onGuardado={(celular) => {
            alSalir(() => setCargando(false));
            router.push(`/celulares/${celular.id}`);
          }}
          onCancelar={() => setCargando(false)}
        />
      )}

      {aviso && <AvisoDeFiltro texto={aviso} verTodo="Ver todos los celulares" onVerTodo={verTodo} />}

      <div className="toolbar">
        <form className="search" role="search" onSubmit={buscar}>
          <label htmlFor="busqueda-celulares" className="sr-only">
            Buscar celulares
          </label>
          <input
            id="busqueda-celulares"
            type="search"
            value={texto}
            onChange={(e) => setTexto(e.target.value)}
            placeholder="Modelo, marca, color o últimos 4 del IMEI"
          />
          <button type="submit" className="btn btn-quiet">
            Buscar
          </button>
          {consulta.q && (
            <button type="button" className="btn btn-quiet" onClick={limpiar}>
              Quitar filtro
            </button>
          )}
        </form>

        <div className="field">
          <label htmlFor="filtro-estado-celular">Estado</label>
          <select
            id="filtro-estado-celular"
            value={consulta.estado}
            onChange={(e) => filtrarPorEstado(e.target.value)}
          >
            <option value="">Todos los estados</option>
            {ESTADOS_DE_CELULAR.map((e) => (
              <option key={e.codigo} value={e.codigo}>
                {e.nombre}
              </option>
            ))}
          </select>
        </div>
      </div>

      {mensaje && (
        <p className="identity" data-state="ok" role="status">
          {mensaje}
        </p>
      )}

      {resultado?.kind === "sinPermiso" && (
        <p className="form-error" role="alert">
          {filtro === "pendiente=costo"
            ? "Tu rol no permite ver los costos de los celulares."
            : "Tu rol no permite ver los celulares en venta."}
        </p>
      )}
      {resultado?.kind === "error" && (
        <p className="form-error" role="alert">
          No se pudo cargar la lista. Fijate si hay internet y si la compu del local está prendida, y probá de nuevo.
        </p>
      )}
      {!resultado && (
        <p className="gate-message" role="status">
          Cargando celulares…
        </p>
      )}

      {pagina && (
        <>
          <p className="list-count" role="status">
            {pagina.totalCount === 0
              ? vacio && consulta.q === ""
                ? vacio
                : filtrando
                  ? "Ningún celular coincide con la búsqueda."
                  : "Todavía no hay celulares cargados."
              : `${pagina.totalCount} ${pagina.totalCount === 1 ? "celular" : "celulares"}`}
          </p>

          <div aria-busy={actualizando}>
            <ListaCelulares
              celulares={pagina.items}
              token={token}
              vencimientos={resultado?.kind === "listo" ? resultado.vencimientos : {}}
              ahora={resultado?.kind === "listo" ? resultado.ahora : 0}
              puedeGestionar={puedeCargar}
              ocupado={publicando || actualizando}
              errorAlPublicar={errorPublicar}
              onPublicar={(c) => void publicar(c)}
            />
          </div>

          {pagina.totalPages > 1 && (
            <nav className="pager" aria-label="Páginas de celulares">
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
