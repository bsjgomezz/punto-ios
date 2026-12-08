"use client";

import { useEffect, useState } from "react";
import { BackLink } from "@/components/back-link";
import { useAuth } from "@/features/auth/auth-provider";
import { SessionBar } from "@/features/auth/session-bar";
import { useMe } from "@/features/auth/use-me";
import { DialogoConfirmacion } from "@/features/cuenta/dialogo-confirmacion";
import { ApiError } from "@/lib/api/client";
import {
  actualizarAccesorio,
  cambiarEstadoDeAccesorio,
  nombreDeEstadoAccesorio,
  obtenerAccesorio,
  transicionesDesde,
  type Producto,
} from "./api";
import { AccesorioForm } from "./accesorio-form";
import { FotosAccesorio } from "./fotos-accesorio";
import { VariantesAccesorio } from "./variantes";

type Datos = { kind: "listo"; producto: Producto } | { kind: "noEncontrado" } | { kind: "sinPermiso" } | { kind: "error" };

const formatoFecha = new Intl.DateTimeFormat("es-AR", { dateStyle: "medium", timeStyle: "short" });

function fecha(iso: string) {
  const f = new Date(iso);
  return Number.isNaN(f.getTime()) ? iso : formatoFecha.format(f);
}

/** Texto del botón de cada transición manual permitida. */
function etiquetaDeTransicion(desde: string, hacia: string): string {
  if (hacia === "publicado") return desde === "oculto" ? "Volver a publicar" : "Publicar";
  if (hacia === "oculto") return "Ocultar";
  if (hacia === "archivado") return "Archivar";
  return nombreDeEstadoAccesorio(hacia);
}

function mensajeDeErrorDeEstado(error: unknown): string {
  if (error instanceof ApiError && error.status === 403) return "Tu rol no permite cambiar el estado del accesorio.";
  const codigo = error instanceof ApiError ? error.problem?.codigo : undefined;
  if (codigo === "faltan_fotos") return 'Falta al menos una foto: agregala en "Fotos" y después publicalo.';
  if (codigo === "faltan_variantes") {
    return 'Falta al menos una variante activa con precio: agregala en "Variantes" y después publicalo.';
  }
  if (codigo === "transicion_invalida") return "Ese cambio de estado ya no es posible: el accesorio cambió mientras tanto. Actualizamos la ficha.";
  if (error instanceof ApiError && error.problem?.title) return error.problem.title;
  return "No se pudo cambiar el estado. Intentá de nuevo.";
}

/** Ficha de un accesorio: datos con las fotos al lado de los modelos, variantes con su stock y, al final, el estado. */
export function AccesorioDetalle({ id }: { id: string }) {
  const { user } = useAuth();
  const me = useMe();
  const permisos = me.kind === "listo" ? me.me.permisos : [];
  const puedeGestionar = permisos.includes("accesorios.gestionar");
  const puedeMoverStock = permisos.includes("accesorios.stock");
  const puedeVerCostos = permisos.includes("accesorios.ver_costos");

  const [recarga, setRecarga] = useState(0);
  const [datos, setDatos] = useState<Datos | null>(null);
  const [token, setToken] = useState<string | null>(null);
  const [editando, setEditando] = useState(false);
  const [mensaje, setMensaje] = useState<string | null>(null);
  const [cambiandoEstado, setCambiandoEstado] = useState(false);
  const [errorEstado, setErrorEstado] = useState<string | null>(null);
  const [confirmandoArchivar, setConfirmandoArchivar] = useState(false);

  useEffect(() => {
    if (!user) return;
    const controller = new AbortController();

    user
      .getIdToken()
      .then((t) => {
        setToken(t);
        return obtenerAccesorio(t, id, controller.signal);
      })
      .then((producto) => setDatos({ kind: "listo", producto }))
      .catch((error: unknown) => {
        if (controller.signal.aborted) return;
        if (error instanceof ApiError && error.status === 404) setDatos({ kind: "noEncontrado" });
        else if (error instanceof ApiError && error.status === 403) setDatos({ kind: "sinPermiso" });
        else setDatos({ kind: "error" });
      });

    return () => controller.abort();
  }, [user, id, recarga]);

  const recargar = () => setRecarga((n) => n + 1);

  /** Muestra la ficha que devolvió el backend; si no vino completa, la vuelve a pedir. */
  function aplicar(producto: Producto | undefined) {
    if (producto && Array.isArray(producto.variantes) && Array.isArray(producto.fotos)) setDatos({ kind: "listo", producto });
    else recargar();
  }

  async function cambiarEstado(estado: string) {
    if (!user) return;
    setErrorEstado(null);
    setMensaje(null);
    setCambiandoEstado(true);
    try {
      await cambiarEstadoDeAccesorio(await user.getIdToken(), id, estado);
      setConfirmandoArchivar(false);
      setMensaje(`Estado actualizado: ${nombreDeEstadoAccesorio(estado)}.`);
      recargar();
    } catch (error) {
      setConfirmandoArchivar(false);
      setErrorEstado(mensajeDeErrorDeEstado(error));
      if (error instanceof ApiError && error.problem?.codigo === "transicion_invalida") recargar();
    } finally {
      setCambiandoEstado(false);
    }
  }

  const producto = datos?.kind === "listo" ? datos.producto : null;
  const archivado = producto?.estado === "archivado";
  const transiciones = producto ? transicionesDesde(producto.estado) : [];
  // Un repuesto no se ve en la tienda: publicarlo no exige foto (S29a).
  const exigeFoto = producto?.tipo !== "repuesto";
  const faltanFotos = (producto?.fotos.length ?? 0) === 0;
  const faltanVariantes = !producto?.variantes.some((v) => v.activa && v.precio > 0);

  const fotos = producto ? (
    <FotosAccesorio
      productoId={id}
      fotos={producto.fotos}
      token={token}
      editable={puedeGestionar && !archivado}
      exigeFoto={exigeFoto}
      onCambio={recargar}
      onOrdenadas={(fotosOrdenadas) =>
        setDatos((actual) =>
          actual?.kind === "listo" ? { ...actual, producto: { ...actual.producto, fotos: fotosOrdenadas } } : actual,
        )
      }
    />
  ) : null;

  return (
    <main className="shell shell-wide">
      <header className="panel-head">
        <p className="brand">
          <span className="brand-mark" aria-hidden="true" />
          Punto iOS
        </p>
        <SessionBar />
      </header>

      <BackLink href="/accesorios">Volver a accesorios</BackLink>

      {datos?.kind === "noEncontrado" && (
        <p className="form-error" role="alert">
          No se encontró el accesorio.
        </p>
      )}
      {datos?.kind === "sinPermiso" && (
        <p className="form-error" role="alert">
          Tu rol no permite ver los accesorios.
        </p>
      )}
      {datos?.kind === "error" && (
        <p className="form-error" role="alert">
          No se pudo cargar el accesorio. Verificá que el backend esté corriendo e intentá de nuevo.
        </p>
      )}
      {!datos && (
        <p className="gate-message" role="status">
          Cargando accesorio…
        </p>
      )}

      {producto && (
        <>
          <div className="section-head">
            <h1 className="page-title">{producto.nombre}</h1>
            <span className="estado-chip" data-estado={producto.estado}>
              {nombreDeEstadoAccesorio(producto.estado)}
            </span>
          </div>

          {mensaje && (
            <p className="identity" data-state="ok" role="status">
              {mensaje}
            </p>
          )}

          {editando ? (
            <AccesorioForm
              titulo="Editar accesorio"
              etiquetaGuardar="Guardar cambios"
              inicial={producto}
              guardar={(t, d) => actualizarAccesorio(t, id, d)}
              onGuardado={(actualizado) => {
                setEditando(false);
                setMensaje(`Cambios guardados: ${actualizado.nombre ?? producto.nombre}.`);
                aplicar(actualizado);
              }}
              onCancelar={() => setEditando(false)}
              junto={fotos}
            />
          ) : (
            <section aria-label="Datos del accesorio" className="client-form">
              <div className="section-head">
                <h2 className="client-form-title">Datos</h2>
                {puedeGestionar && !archivado && (
                  <button
                    type="button"
                    className="btn btn-quiet"
                    onClick={() => {
                      setMensaje(null);
                      setEditando(true);
                    }}
                  >
                    Editar datos
                  </button>
                )}
              </div>
              <dl className="detail-list ficha-datos">
                <div>
                  <dt>Tipo</dt>
                  <dd>{producto.tipoNombre}</dd>
                </div>
                <div>
                  <dt>Marca</dt>
                  <dd>{producto.marca ?? "—"}</dd>
                </div>
                <div>
                  <dt>Descripción</dt>
                  <dd className="texto-largo">{producto.descripcion ?? "—"}</dd>
                </div>
                <div>
                  <dt>Cargado</dt>
                  <dd>{fecha(producto.creadoEn)}</dd>
                </div>
              </dl>
              <div className="ficha-par">
                <div className="field">
                  <h3 className="ficha-subtitulo">Modelos compatibles</h3>
                  {producto.modelosCompatibles.length > 0 ? (
                    <ul className="chips" aria-label="Modelos compatibles">
                      {producto.modelosCompatibles.map((m) => (
                        <li key={m} className="chip">
                          <span>{m}</span>
                        </li>
                      ))}
                    </ul>
                  ) : (
                    <p className="client-meta">Universal (cualquier iPhone)</p>
                  )}
                </div>
                {fotos}
              </div>
              {puedeGestionar && archivado && <p className="list-count">Un accesorio archivado no se puede editar.</p>}
            </section>
          )}

          <VariantesAccesorio
            producto={producto}
            puedeGestionar={puedeGestionar && !archivado}
            puedeMoverStock={puedeMoverStock && !archivado}
            puedeVerCostos={puedeVerCostos}
            onProducto={aplicar}
            onRecargar={recargar}
          />

          <section aria-label="Estado del accesorio" className="client-form">
            <h2 className="client-form-title">Estado</h2>
            {transiciones.includes("publicado") && (
              <ul className="requisitos" aria-label="Para publicarlo">
                {exigeFoto && (
                  <li data-ok={!faltanFotos || undefined}>
                    {faltanFotos ? "Falta al menos una foto" : "Tiene foto"}
                  </li>
                )}
                <li data-ok={!faltanVariantes || undefined}>
                  {faltanVariantes ? "Falta una variante activa con precio" : "Tiene una variante activa con precio"}
                </li>
              </ul>
            )}
            {archivado ? (
              <p className="list-count">Archivado: es definitivo, ya no se puede publicar ni editar.</p>
            ) : (
              puedeGestionar &&
              !confirmandoArchivar && (
                <div className="form-actions">
                  {transiciones.map((hacia) => (
                    <button
                      key={hacia}
                      type="button"
                      className={hacia === "publicado" ? "btn" : "btn btn-quiet"}
                      disabled={cambiandoEstado}
                      onClick={() => {
                        if (hacia === "archivado") {
                          setErrorEstado(null);
                          setMensaje(null);
                          setConfirmandoArchivar(true);
                        } else void cambiarEstado(hacia);
                      }}
                    >
                      {etiquetaDeTransicion(producto.estado, hacia)}
                    </button>
                  ))}
                </div>
              )
            )}
            {confirmandoArchivar && (
              <DialogoConfirmacion
                titulo={`¿Archivar ${producto.nombre}?`}
                textoConfirmar="Sí, archivar"
                ocupado={cambiandoEstado}
                textoOcupado="Archivando…"
                onConfirmar={() => void cambiarEstado("archivado")}
                onVolver={() => setConfirmandoArchivar(false)}
              >
                <p>Deja de verse en la tienda y no se puede deshacer: después no se puede publicar ni editar.</p>
              </DialogoConfirmacion>
            )}
            {errorEstado && (
              <p className="form-error" role="alert">
                {errorEstado}
              </p>
            )}
          </section>
        </>
      )}
    </main>
  );
}
