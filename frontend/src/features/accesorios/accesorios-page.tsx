"use client";

import { useRouter } from "next/navigation";
import { useEffect, useMemo, useState, type FormEvent } from "react";
import { BackLink } from "@/components/back-link";
import { useAuth } from "@/features/auth/auth-provider";
import { SessionBar } from "@/features/auth/session-bar";
import { useMe } from "@/features/auth/use-me";
import type { Pagina } from "@/features/clientes/api";
import {
  aProductoResumen,
  copiaVencida,
  descargarStockCompleto,
  filtrarCopia,
  guardarCopiaStock,
  horaDeLaCopia,
  leerCopiaStock,
} from "@/features/pwa/copia-stock";
import { useConexion } from "@/features/pwa/use-conexion";
import { ApiError } from "@/lib/api/client";
import { useAlSalirUnaVez } from "@/lib/pantalla-conservada";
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
import { Marca } from "@/components/marca";
import { AvisoDeFiltro } from "@/features/panel/aviso-de-filtro";
import { PestanasDeSeccion } from "@/features/panel/pestanas-de-seccion";
import { useLlegadaFiltrada } from "@/features/panel/use-llegada-filtrada";

/** Lo que abren "Para hacer hoy" y "Ver también" de Vender (todos: Next pudo haber conservado la pantalla con un filtro). */
const LLEGADAS = ["stockBajo=true", "ver=todos"] as const;

type Resultado =
  | { clave: string; kind: "listo"; pagina: Pagina<ProductoResumen> }
  | { clave: string; kind: "sinPermiso" }
  | { clave: string; kind: "error" }
  /** Falló por red (no es una respuesta del servidor): se muestra la copia guardada, si hay (F12, S35d). */
  | { clave: string; kind: "sinRed" };

/**
 * Accesorios (o Repuestos, según `seccion`): búsqueda, filtros por tipo (solo accesorios), estado y stock bajo, listado
 * paginado y alta de un producto nuevo.
 *
 * Sin conexión (F12, S35d): con conexión, después de cada carga buena se baja en segundo plano el stock entero de la
 * sección (como mucho cada 5 minutos) y se guarda en el equipo. Si la carga falla por red o no hay conexión, se muestra
 * esa copia completa en solo lectura (sin alta, sin fotos, con una búsqueda local) y la hora en que se guardó.
 */
export function AccesoriosPage({ seccion = SECCION_ACCESORIOS }: { seccion?: SeccionDeProductos }) {
  const { user } = useAuth();
  const me = useMe();
  const router = useRouter();
  const conexion = useConexion();
  const { singular, plural } = seccion;

  const [texto, setTexto] = useState("");
  const [consulta, setConsulta] = useState<FiltrosAccesorios>({ buscar: "", tipo: "", estado: "", stockBajo: false, page: 1 });
  const [resultado, setResultado] = useState<Resultado | null>(null);
  const [token, setToken] = useState<string | null>(null);
  const [cargando, setCargando] = useState(false);
  const alSalir = useAlSalirUnaVez();

  const { filtro, soltar } = useLlegadaFiltrada(seccion.ruta, LLEGADAS, (llegada) => {
    setTexto("");
    setConsulta({ buscar: "", tipo: "", estado: "", stockBajo: llegada === "stockBajo=true", page: 1 });
  });
  const soloStockBajo = filtro === "stockBajo=true";

  const clave = `${consulta.buscar}|${consulta.tipo}|${consulta.estado}|${consulta.stockBajo}|${consulta.page}`;
  const actualizando = resultado?.clave !== clave;
  const uid = user?.uid ?? null;

  /*
   * Copia guardada de la sección, leída al quedar sin conexión. Nunca durante el prerender ni al hidratar: ahí la
   * conexión vale "en-linea" y todavía no hay resultado, así que `localStorage` solo se lee en el navegador.
   */
  const sinConexion = conexion !== "en-linea" || resultado?.kind === "sinRed";
  const copia = useMemo(
    () => (sinConexion && uid ? leerCopiaStock(uid, seccion.clave) : null),
    [sinConexion, uid, seccion.clave],
  );

  const puedeCargar = !sinConexion && me.kind === "listo" && me.me.permisos.includes(seccion.permisos.gestionar);
  const [textoLocal, setTextoLocal] = useState("");
  const filasLocales = useMemo(() => (copia ? filtrarCopia(copia.filas, textoLocal) : []), [copia, textoLocal]);

  /*
   * Copia completa en segundo plano: después de una carga buena (con cualquier filtro), si la copia falta o tiene 5
   * minutos o más, se bajan todas las páginas de la lista sin filtros. Se corta al desmontar o al perder la conexión.
   */
  const cargaBuena = resultado?.kind === "listo";
  useEffect(() => {
    if (!cargaBuena || !token || !uid || conexion !== "en-linea") return;
    if (!copiaVencida(uid, seccion.clave)) return;
    const controller = new AbortController();
    descargarStockCompleto(token, seccion.lecturas, controller.signal)
      .then((productos) => {
        if (!controller.signal.aborted) guardarCopiaStock(uid, seccion.clave, productos);
      })
      .catch(() => {
        // Sin copia nueva: queda la anterior y se reintenta en la próxima carga buena.
      });
    return () => controller.abort();
  }, [cargaBuena, token, uid, conexion, seccion.clave, seccion.lecturas]);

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
        if (!(error instanceof ApiError)) {
          setResultado({ clave, kind: "sinRed" });
          return;
        }
        setResultado({ clave, kind: error.status === 403 ? "sinPermiso" : "error" });
      });

    return () => controller.abort();
    // `conexion`: al volver la conexión se vuelve a pedir la lista, sin recargar.
  }, [user, consulta, clave, seccion.lecturas, conexion]);

  function buscar(evento: FormEvent) {
    evento.preventDefault();
    setConsulta((c) => ({ ...c, buscar: texto, page: 1 }));
  }

  function limpiar() {
    setTexto("");
    setConsulta((c) => ({ ...c, buscar: "", page: 1 }));
  }

  function verTodo() {
    setTexto("");
    setConsulta({ buscar: "", tipo: "", estado: "", stockBajo: false, page: 1 });
    soltar();
  }

  function filtrarPorStockBajo(stockBajo: boolean) {
    setConsulta((c) => ({ ...c, stockBajo, page: 1 }));
    soltar();
  }

  const pagina = resultado?.kind === "listo" ? resultado.pagina : null;
  const filtraAlgoMas = consulta.buscar !== "" || consulta.tipo !== "" || consulta.estado !== "";
  const filtrando = filtraAlgoMas || consulta.stockBajo;

  // Con el formulario de alta abierto no se cambia de vista: se perdería lo escrito (su Guardar queda desactivado).
  if (sinConexion && !cargando) {
    return (
      <main className="shell shell-wide">
        <header className="panel-head">
          <Marca />
          <SessionBar />
        </header>

        <BackLink href="/panel">Volver al panel</BackLink>
        <PestanasDeSeccion ruta={seccion.ruta} />

        <div className="section-head">
          <h1 className="page-title">{seccion.titulo}</h1>
        </div>

        {copia ? (
          <>
            <p className="aviso-copia-stock" role="status">
              Sin conexión: mostrando el stock guardado a las {horaDeLaCopia(copia.guardadoEn)}.
            </p>
            {copia.filas.length > 0 && (
              <div className="toolbar">
                <div className="search" role="search">
                  <label htmlFor={`busqueda-local-${plural}`} className="sr-only">
                    Buscar en los {plural} guardados
                  </label>
                  <input
                    id={`busqueda-local-${plural}`}
                    type="search"
                    value={textoLocal}
                    onChange={(e) => setTextoLocal(e.target.value)}
                    placeholder="Nombre o marca"
                  />
                </div>
              </div>
            )}
            <p className="list-count">
              {filasLocales.length === 0
                ? copia.filas.length === 0
                  ? `Todavía no hay ${plural} cargados.`
                  : `Ningún ${singular} coincide con la búsqueda.`
                : `${filasLocales.length} ${filasLocales.length === 1 ? singular : plural}`}
            </p>
            {/* Sin token: las fotos se piden al servidor, así que sin conexión se ven como recuadros vacíos. */}
            <ListaAccesorios productos={filasLocales.map(aProductoResumen)} token={null} seccion={seccion} />
          </>
        ) : (
          <p className="aviso-copia-stock" role="status">
            Todavía no hay stock guardado en este equipo. Abrí esta pantalla una vez con internet.
          </p>
        )}
      </main>
    );
  }

  return (
    <main className="shell shell-wide">
      <header className="panel-head">
        <Marca />
        <SessionBar />
      </header>

      <BackLink href="/panel">Volver al panel</BackLink>
      <PestanasDeSeccion ruta={seccion.ruta} />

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
          onGuardado={(producto) => {
            alSalir(() => setCargando(false));
            router.push(`${seccion.ruta}/${producto.id}`);
          }}
          onCancelar={() => setCargando(false)}
        />
      )}

      {soloStockBajo && (
        <AvisoDeFiltro
          texto={`Estás viendo solo los ${plural} con stock bajo.`}
          verTodo={`Ver todos los ${plural}`}
          onVerTodo={verTodo}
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
              onChange={(e) => filtrarPorStockBajo(e.target.checked)}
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
          No se pudo cargar la lista. Fijate si hay internet y si la compu del local está prendida, y probá de nuevo.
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
              ? soloStockBajo && !filtraAlgoMas
                ? `No hay ${plural} con stock bajo.`
                : filtrando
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
