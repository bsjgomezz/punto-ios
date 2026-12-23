"use client";

import { useEffect, useState } from "react";
import { VolverDeLaFicha } from "@/features/mostrador/volver-de-la-ficha";
import { useAuth } from "@/features/auth/auth-provider";
import { SessionBar } from "@/features/auth/session-bar";
import { PERMISO_DEFINIR_PRECIOS } from "@/features/auth/permisos";
import { useMe } from "@/features/auth/use-me";
import { DialogoConfirmacion } from "@/features/cuenta/dialogo-confirmacion";
import { ApiError } from "@/lib/api/client";
import { errorSinTapar, useAlSalir } from "@/lib/pantalla-conservada";
import {
  actualizarAccesorio,
  cambiarEstadoDeAccesorio,
  obtenerAccesorio,
  PERMISO_STOCK_MINIMO,
  transicionesDesde,
  type Producto,
} from "./api";
import { AccesorioForm } from "./accesorio-form";
import { FotosAccesorio } from "./fotos-accesorio";
import {
  SECCION_ACCESORIOS,
  accionesDe,
  etiquetaDeTransicion,
  nombreDeEstadoEnSeccion,
  type SeccionDeProductos,
} from "./seccion";
import { VariantesAccesorio } from "./variantes";
import { Marca } from "@/components/marca";
import { tituloSinConexion, usePuedeGuardar } from "@/features/pwa/use-puede-guardar";

type Datos =
  | { kind: "listo"; producto: Producto }
  | { kind: "noEncontrado" }
  | { kind: "sinPermiso" }
  | { kind: "error" };

const formatoFecha = new Intl.DateTimeFormat("es-AR", {
  dateStyle: "medium",
  timeStyle: "short",
});

function fecha(iso: string) {
  const f = new Date(iso);
  return Number.isNaN(f.getTime()) ? iso : formatoFecha.format(f);
}

function mensajeDeErrorDeEstado(
  error: unknown,
  singular: string,
  publicalo: string,
): string {
  if (error instanceof ApiError && error.status === 403)
    return `Tu rol no permite cambiar el estado del ${singular}.`;
  const codigo = error instanceof ApiError ? error.problem?.codigo : undefined;
  if (codigo === "faltan_fotos")
    return `Falta al menos una foto: agregala en "Fotos" y después ${publicalo}.`;
  if (codigo === "faltan_variantes") {
    return `Falta al menos una variante activa con precio: agregala en "Variantes" y después ${publicalo}.`;
  }
  if (codigo === "transicion_invalida") {
    return `Ese cambio de estado ya no es posible: el ${singular} cambió mientras tanto. Actualizamos la ficha.`;
  }
  if (error instanceof ApiError && error.problem?.title)
    return error.problem.title;
  return "No se pudo cambiar el estado. Intentá de nuevo.";
}

/**
 * Ficha de un accesorio (o de un repuesto, según `seccion`): datos con las fotos al lado de los modelos, variantes con
 * su stock y, al final, el estado.
 */
export function AccesorioDetalle({
  id,
  seccion = SECCION_ACCESORIOS,
}: {
  id: string;
  seccion?: SeccionDeProductos;
}) {
  const { user } = useAuth();
  const me = useMe();
  const puedeGuardar = usePuedeGuardar();
  const permisos = me.kind === "listo" ? me.me.permisos : [];
  const puedeGestionar = permisos.includes(seccion.permisos.gestionar);
  const puedeMoverStock = permisos.includes(seccion.permisos.stock);
  const puedeVerCostos = permisos.includes(seccion.permisos.verCostos);
  // El stock mínimo lo configuran Administrador, Admin2 y Gestión; el resto solo ve el aviso de stock bajo.
  const puedeStockMinimo = permisos.includes(PERMISO_STOCK_MINIMO);
  const { singular, plural } = seccion;

  const [recarga, setRecarga] = useState(0);
  const [datos, setDatos] = useState<Datos | null>(null);
  const [token, setToken] = useState<string | null>(null);
  const [editando, setEditando] = useState(false);
  const [mensaje, setMensaje] = useState<string | null>(null);
  useAlSalir(() => setMensaje(null));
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
        return obtenerAccesorio(t, id, controller.signal, seccion.lecturas);
      })
      .then((producto) => setDatos({ kind: "listo", producto }))
      .catch((error: unknown) => {
        if (controller.signal.aborted) return;
        if (error instanceof ApiError && error.status === 404)
          setDatos({ kind: "noEncontrado" });
        else if (error instanceof ApiError && error.status === 403)
          setDatos({ kind: "sinPermiso" });
        else setDatos(errorSinTapar<Datos>({ kind: "error" }));
      });

    return () => controller.abort();
  }, [user, id, recarga, seccion.lecturas]);

  const recargar = () => setRecarga((n) => n + 1);

  /** Muestra la ficha que devolvió el backend; si no vino completa, la vuelve a pedir. */
  function aplicar(producto: Producto | undefined) {
    if (
      producto &&
      Array.isArray(producto.variantes) &&
      Array.isArray(producto.fotos)
    )
      setDatos({ kind: "listo", producto });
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
      setMensaje(
        `Estado actualizado: ${nombreDeEstadoEnSeccion(seccion, estado)}.`,
      );
      recargar();
    } catch (error) {
      setConfirmandoArchivar(false);
      setErrorEstado(
        mensajeDeErrorDeEstado(error, singular, accionesDe(seccion).publicalo),
      );
      if (
        error instanceof ApiError &&
        error.problem?.codigo === "transicion_invalida"
      )
        recargar();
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
  const faltanVariantes = !producto?.variantes.some(
    (v) => v.activa && v.precio > 0,
  );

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
          actual?.kind === "listo"
            ? {
                ...actual,
                producto: { ...actual.producto, fotos: fotosOrdenadas },
              }
            : actual,
        )
      }
    />
  ) : null;

  return (
    <main className="shell shell-wide">
      <header className="panel-head">
        <Marca />
        <SessionBar />
      </header>

      <VolverDeLaFicha href={seccion.ruta}>Volver a {plural}</VolverDeLaFicha>

      {datos?.kind === "noEncontrado" && (
        <p className="form-error" role="alert">
          No se encontró el {singular}.
        </p>
      )}
      {datos?.kind === "sinPermiso" && (
        <p className="form-error" role="alert">
          Tu rol no permite ver los {plural}.
        </p>
      )}
      {datos?.kind === "error" && (
        <p className="form-error" role="alert">
          No se pudo cargar el {singular}. Verificá que el backend esté
          corriendo e intentá de nuevo.
        </p>
      )}
      {!datos && (
        <p className="gate-message" role="status">
          Cargando {singular}…
        </p>
      )}

      {producto && (
        <>
          <div className="section-head">
            <h1 className="page-title">{producto.nombre}</h1>
            <span className="estado-chip" data-estado={producto.estado}>
              {nombreDeEstadoEnSeccion(seccion, producto.estado)}
            </span>
          </div>

          {mensaje && (
            <p className="identity" data-state="ok" role="status">
              {mensaje}
            </p>
          )}

          {editando ? (
            <AccesorioForm
              titulo={`Editar ${singular}`}
              etiquetaGuardar="Guardar cambios"
              singular={singular}
              tipoFijo={seccion.tipoFijo}
              inicial={producto}
              guardar={(t, d) => actualizarAccesorio(t, id, d)}
              onGuardado={(actualizado) => {
                setEditando(false);
                setMensaje(
                  `Cambios guardados: ${actualizado.nombre ?? producto.nombre}.`,
                );
                aplicar(actualizado);
              }}
              onCancelar={() => setEditando(false)}
              junto={fotos}
            />
          ) : (
            <section
              aria-label={`Datos del ${singular}`}
              className="client-form"
            >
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
                {!seccion.tipoFijo && (
                  <div>
                    <dt>Tipo</dt>
                    <dd>{producto.tipoNombre}</dd>
                  </div>
                )}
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
              {puedeGestionar && archivado && (
                <p className="list-count">
                  Un {singular} archivado no se puede editar.
                </p>
              )}
            </section>
          )}

          <VariantesAccesorio
            producto={producto}
            puedeGestionar={puedeGestionar && !archivado}
            puedeDefinirPrecio={permisos.includes(PERMISO_DEFINIR_PRECIOS)}
            puedeMoverStock={puedeMoverStock && !archivado}
            puedeVerCostos={puedeVerCostos}
            puedeStockMinimo={puedeStockMinimo}
            singular={singular}
            lecturas={seccion.lecturas}
            onProducto={aplicar}
            onRecargar={recargar}
          />

          <section
            aria-label={`Estado del ${singular}`}
            className="client-form"
          >
            <h2 className="client-form-title">Estado</h2>
            {transiciones.includes("publicado") && (
              <ul
                className="requisitos"
                aria-label={accionesDe(seccion).paraPublicarlo}
              >
                {exigeFoto && (
                  <li data-ok={!faltanFotos || undefined}>
                    {faltanFotos ? "Falta al menos una foto" : "Tiene foto"}
                  </li>
                )}
                <li data-ok={!faltanVariantes || undefined}>
                  {faltanVariantes
                    ? "Falta una variante activa con precio"
                    : "Tiene una variante activa con precio"}
                </li>
              </ul>
            )}
            {archivado ? (
              <p className="list-count">
                Archivado: es definitivo, ya no se puede publicar ni editar.
              </p>
            ) : (
              puedeGestionar &&
              !confirmandoArchivar && (
                <div className="form-actions">
                  {transiciones.map((hacia) => (
                    <button
                      key={hacia}
                      type="button"
                      className={
                        hacia === "publicado" ? "btn" : "btn btn-quiet"
                      }
                      disabled={cambiandoEstado || !puedeGuardar}
                      title={tituloSinConexion(puedeGuardar)}
                      onClick={() => {
                        if (hacia === "archivado") {
                          setErrorEstado(null);
                          setMensaje(null);
                          setConfirmandoArchivar(true);
                        } else void cambiarEstado(hacia);
                      }}
                    >
                      {etiquetaDeTransicion(seccion, producto.estado, hacia)}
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
                <p>{seccion.textoArchivar}</p>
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
