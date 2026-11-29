"use client";

import { useEffect, useState } from "react";
import { BackLink } from "@/components/back-link";
import { useAuth } from "@/features/auth/auth-provider";
import { SessionBar } from "@/features/auth/session-bar";
import { useMe } from "@/features/auth/use-me";
import type { CambioDeCampo, RegistroHistorial } from "@/features/clientes/api";
import { ApiError } from "@/lib/api/client";
import {
  MAXIMO_FOTOS,
  actualizarCelular,
  cambiarEstadoDeCelular,
  historialDeCelular,
  nombreDeAccesorio,
  nombreDeEstadoCelular,
  nombreDeEstadoFisico,
  obtenerCelular,
  quitarFotoDeCelular,
  revelarImeiDeCelular,
  subirFotoDeCelular,
  type Celular,
} from "./api";
import { CelularForm } from "./celular-form";
import { MiniaturaCelular } from "./miniatura-celular";

type Datos =
  | { kind: "listo"; celular: Celular; historial: RegistroHistorial[] }
  | { kind: "noEncontrado" }
  | { kind: "sinPermiso" }
  | { kind: "error" };

const ETIQUETAS: Record<string, string> = {
  marca: "Marca",
  modelo: "Modelo",
  almacenamiento: "Almacenamiento",
  color: "Color",
  estado_fisico: "Estado físico",
  salud_bateria: "Salud de batería",
  imei: "IMEI",
  defectos: "Defectos",
  accesorios: "Accesorios",
  otros_accesorios: "Otros accesorios",
};

const ACCIONES: Record<string, string> = {
  creado: "Celular cargado",
  editado: "Datos editados",
  imei_consultado: "IMEI completo consultado",
  foto_agregada: "Foto agregada",
  foto_eliminada: "Foto quitada",
};

const formatoFecha = new Intl.DateTimeFormat("es-AR", { dateStyle: "medium", timeStyle: "short" });

function fecha(iso: string) {
  const f = new Date(iso);
  return Number.isNaN(f.getTime()) ? iso : formatoFecha.format(f);
}

/** Valor de un campo del historial tal como se lee en pantalla (códigos → nombres). */
function valorDeCampo(campo: string, valor: string | null): string {
  if (valor === null) return "vacío";
  if (campo === "estado_fisico") return nombreDeEstadoFisico(valor);
  if (campo === "salud_bateria") return `${valor} %`;
  if (campo === "accesorios") return valor.split(", ").map(nombreDeAccesorio).join(", ");
  return valor;
}

function TituloDeRegistro({ registro }: { registro: RegistroHistorial }) {
  if (registro.accion === "estado_cambiado") {
    const cambio = registro.cambios.find((c) => c.campo === "estado");
    return (
      <strong>
        Estado: {cambio?.anterior ? nombreDeEstadoCelular(cambio.anterior) : "—"} →{" "}
        {cambio?.nuevo ? nombreDeEstadoCelular(cambio.nuevo) : "—"}
      </strong>
    );
  }
  return <strong>{ACCIONES[registro.accion] ?? registro.accion}</strong>;
}

/** Texto del botón de cada transición manual permitida. */
function etiquetaDeTransicion(desde: string, hacia: string): string {
  if (hacia === "disponible") return desde === "oculto" ? "Volver a publicar" : "Publicar";
  if (hacia === "oculto") return "Ocultar";
  if (hacia === "archivado") return "Archivar";
  if (hacia === "borrador") return desde === "archivado" ? "Restaurar" : "Pasar a borrador";
  return nombreDeEstadoCelular(hacia);
}

function mensajeDeError(error: unknown, sinPermiso: string, porDefecto: string): string {
  if (error instanceof ApiError && error.status === 403) return sinPermiso;
  if (error instanceof ApiError && error.problem?.title) return error.problem.title;
  return porDefecto;
}

/** Ficha de un celular en venta: datos, IMEI (completo solo con permiso), fotos, estado, edición e historial. */
export function CelularDetalle({ id }: { id: string }) {
  const { user } = useAuth();
  const me = useMe();
  const permisos = me.kind === "listo" ? me.me.permisos : [];
  const puedeGestionar = permisos.includes("celulares.gestionar");
  const puedeVerImei = permisos.includes("celulares.ver_imei");

  const [recarga, setRecarga] = useState(0);
  const [datos, setDatos] = useState<Datos | null>(null);
  const [token, setToken] = useState<string | null>(null);
  const [editando, setEditando] = useState(false);
  const [mensaje, setMensaje] = useState<string | null>(null);
  const [imei, setImei] = useState<string | null>(null);
  const [errorImei, setErrorImei] = useState<string | null>(null);
  const [cambiandoEstado, setCambiandoEstado] = useState(false);
  const [errorEstado, setErrorEstado] = useState<string | null>(null);
  const [subiendo, setSubiendo] = useState(false);
  const [errorFotos, setErrorFotos] = useState<string | null>(null);
  const [confirmandoQuitar, setConfirmandoQuitar] = useState<string | null>(null);
  const [quitando, setQuitando] = useState(false);

  useEffect(() => {
    if (!user) return;
    const controller = new AbortController();

    user
      .getIdToken()
      .then((t) => {
        setToken(t);
        return Promise.all([obtenerCelular(t, id, controller.signal), historialDeCelular(t, id, controller.signal)]);
      })
      .then(([celular, historial]) => setDatos({ kind: "listo", celular, historial: historial.items }))
      .catch((error: unknown) => {
        if (controller.signal.aborted) return;
        if (error instanceof ApiError && error.status === 404) setDatos({ kind: "noEncontrado" });
        else if (error instanceof ApiError && error.status === 403) setDatos({ kind: "sinPermiso" });
        else setDatos({ kind: "error" });
      });

    return () => controller.abort();
  }, [user, id, recarga]);

  const recargar = () => setRecarga((n) => n + 1);

  async function verImei() {
    if (!user) return;
    setErrorImei(null);
    try {
      const { imei: completo } = await revelarImeiDeCelular(await user.getIdToken(), id);
      setImei(completo);
      recargar(); // la consulta queda en el historial
    } catch (error) {
      setErrorImei(mensajeDeError(error, "Tu rol no permite ver el IMEI completo.", "No se pudo obtener el IMEI. Intentá de nuevo."));
    }
  }

  async function cambiarEstado(nuevoEstado: string) {
    if (!user) return;
    setErrorEstado(null);
    setMensaje(null);
    setCambiandoEstado(true);
    try {
      const actualizado = await cambiarEstadoDeCelular(await user.getIdToken(), id, nuevoEstado);
      setMensaje(`Estado actualizado: ${nombreDeEstadoCelular(actualizado.estado)}.`);
      recargar();
    } catch (error) {
      setErrorEstado(
        mensajeDeError(error, "Tu rol no permite cambiar el estado del celular.", "No se pudo cambiar el estado. Intentá de nuevo."),
      );
    } finally {
      setCambiandoEstado(false);
    }
  }

  async function subirFotos(archivos: FileList | null) {
    if (!archivos || archivos.length === 0 || !user) return;
    setErrorFotos(null);
    setSubiendo(true);
    try {
      const t = await user.getIdToken();
      for (const archivo of Array.from(archivos)) {
        await subirFotoDeCelular(t, id, archivo);
      }
    } catch (error) {
      setErrorFotos(mensajeDeError(error, "Tu rol no permite cargar fotos.", "No se pudo subir alguna foto. Probá de nuevo."));
    } finally {
      setSubiendo(false);
      recargar();
    }
  }

  async function quitarFoto(fotoId: string) {
    if (!user) return;
    setErrorFotos(null);
    setQuitando(true);
    try {
      await quitarFotoDeCelular(await user.getIdToken(), id, fotoId);
      setConfirmandoQuitar(null);
      recargar();
    } catch (error) {
      setErrorFotos(mensajeDeError(error, "Tu rol no permite quitar fotos.", "No se pudo quitar la foto. Intentá de nuevo."));
    } finally {
      setQuitando(false);
    }
  }

  function alGuardar(actualizado: Celular) {
    setEditando(false);
    setImei(null);
    setMensaje(`Cambios guardados: ${actualizado.marca} ${actualizado.modelo}.`);
    recargar();
  }

  const celular = datos?.kind === "listo" ? datos.celular : null;
  const historial = datos?.kind === "listo" ? datos.historial : [];
  const cantidadFotos = celular?.fotos.length ?? 0;

  return (
    <main className="shell shell-wide">
      <header className="panel-head">
        <p className="brand">
          <span className="brand-mark" aria-hidden="true" />
          Punto iOS
        </p>
        <SessionBar />
      </header>

      <BackLink href="/celulares">Volver a celulares</BackLink>

      {datos?.kind === "noEncontrado" && (
        <p className="form-error" role="alert">
          No se encontró el celular.
        </p>
      )}
      {datos?.kind === "sinPermiso" && (
        <p className="form-error" role="alert">
          Tu rol no permite ver los celulares en venta.
        </p>
      )}
      {datos?.kind === "error" && (
        <p className="form-error" role="alert">
          No se pudo cargar el celular. Verificá que el backend esté corriendo e intentá de nuevo.
        </p>
      )}
      {!datos && (
        <p className="gate-message" role="status">
          Cargando celular…
        </p>
      )}

      {celular && (
        <>
          <div className="section-head">
            <h1 className="page-title">
              {celular.marca} {celular.modelo} {celular.almacenamiento}
            </h1>
            <span className="estado-chip" data-estado={celular.estado}>
              {nombreDeEstadoCelular(celular.estado)}
            </span>
          </div>

          {mensaje && (
            <p className="identity" data-state="ok" role="status">
              {mensaje}
            </p>
          )}

          {editando ? (
            <CelularForm
              titulo="Editar celular"
              etiquetaGuardar="Guardar cambios"
              inicial={celular}
              guardar={(t, d, nuevoImei) =>
                actualizarCelular(t, id, { ...d, actualizarImei: nuevoImei !== "", imei: nuevoImei || undefined })
              }
              onGuardado={alGuardar}
              onCancelar={() => setEditando(false)}
            />
          ) : (
            <section aria-label="Datos del celular">
              <dl className="detail-list">
                <div>
                  <dt>Color</dt>
                  <dd>{celular.color ?? "—"}</dd>
                </div>
                <div>
                  <dt>Estado físico</dt>
                  <dd>{nombreDeEstadoFisico(celular.estadoFisico)}</dd>
                </div>
                <div>
                  <dt>Salud de batería</dt>
                  <dd>{celular.saludBateria === null ? "—" : `${celular.saludBateria} %`}</dd>
                </div>
                <div>
                  <dt>IMEI</dt>
                  <dd>
                    <span className="device-imei">
                      <code aria-label={imei ? "IMEI completo" : "IMEI enmascarado"}>{imei ?? celular.imeiEnmascarado}</code>
                      {puedeVerImei &&
                        (imei ? (
                          <button type="button" className="btn btn-quiet btn-small" onClick={() => setImei(null)}>
                            Ocultar
                          </button>
                        ) : (
                          <button type="button" className="btn btn-quiet btn-small" onClick={() => void verImei()}>
                            Ver IMEI
                          </button>
                        ))}
                    </span>
                  </dd>
                </div>
                <div>
                  <dt>Defectos</dt>
                  <dd className="texto-largo">{celular.defectos ?? "—"}</dd>
                </div>
                <div>
                  <dt>Accesorios</dt>
                  <dd>
                    {[...celular.accesorios.map(nombreDeAccesorio), ...(celular.otrosAccesorios ? [celular.otrosAccesorios] : [])].join(
                      ", ",
                    ) || "Ninguno"}
                  </dd>
                </div>
                <div>
                  <dt>Cargado</dt>
                  <dd>{fecha(celular.creadoEn)}</dd>
                </div>
              </dl>
              {errorImei && (
                <p className="form-error" role="alert">
                  {errorImei}
                </p>
              )}
              {puedeGestionar &&
                (celular.editable ? (
                  <button
                    type="button"
                    className="btn"
                    onClick={() => {
                      setMensaje(null);
                      setEditando(true);
                    }}
                  >
                    Editar datos
                  </button>
                ) : (
                  <p className="list-count">
                    Un celular en estado &quot;{nombreDeEstadoCelular(celular.estado)}&quot; no se puede editar.
                  </p>
                ))}
            </section>
          )}

          <section aria-label="Estado del celular" className="history">
            <h2 className="client-form-title">Estado</h2>
            {celular.estadosDisponibles.length === 0 ? (
              <p className="list-count">
                {nombreDeEstadoCelular(celular.estado)}: el estado lo maneja el sistema con las reservas y ventas.
              </p>
            ) : (
              puedeGestionar && (
                <div className="form-actions">
                  {celular.estadosDisponibles.map((hacia) => (
                    <button
                      key={hacia}
                      type="button"
                      className={hacia === "disponible" ? "btn" : "btn btn-quiet"}
                      disabled={cambiandoEstado}
                      onClick={() => void cambiarEstado(hacia)}
                    >
                      {etiquetaDeTransicion(celular.estado, hacia)}
                    </button>
                  ))}
                </div>
              )
            )}
            {celular.estado === "borrador" && cantidadFotos === 0 && (
              <p className="list-count">Para publicarlo hace falta al menos una foto.</p>
            )}
            {errorEstado && (
              <p className="form-error" role="alert">
                {errorEstado}
              </p>
            )}
          </section>

          <section aria-label="Fotos del celular" className="history">
            <h2 className="client-form-title">Fotos</h2>
            <p className="list-count">
              {cantidadFotos} de {MAXIMO_FOTOS} fotos{cantidadFotos > 0 ? " · la primera es la portada" : ""}
            </p>
            {cantidadFotos > 0 && token && (
              <div className="fotos-galeria">
                {celular.fotos.map((foto, indice) => (
                  <div key={foto.id}>
                    <MiniaturaCelular
                      token={token}
                      celularId={id}
                      fotoId={foto.id}
                      alt={indice === 0 ? "Portada del celular" : `Foto ${indice + 1} del celular`}
                      ampliable
                    />
                    {puedeGestionar &&
                      celular.editable &&
                      (confirmandoQuitar === foto.id ? (
                        <>
                          <button
                            type="button"
                            className="btn btn-quiet btn-small"
                            disabled={quitando}
                            onClick={() => void quitarFoto(foto.id)}
                          >
                            Sí, quitar
                          </button>
                          <button type="button" className="btn btn-quiet btn-small" onClick={() => setConfirmandoQuitar(null)}>
                            No
                          </button>
                        </>
                      ) : (
                        <button
                          type="button"
                          className="btn btn-quiet btn-small"
                          onClick={() => setConfirmandoQuitar(foto.id)}
                          aria-label={`Quitar la foto ${indice + 1}`}
                        >
                          Quitar
                        </button>
                      ))}
                  </div>
                ))}
              </div>
            )}
            {puedeGestionar && celular.editable && cantidadFotos < MAXIMO_FOTOS && (
              <label className="btn btn-quiet fotos-boton">
                {subiendo ? "Subiendo…" : "Agregar fotos"}
                <input
                  type="file"
                  accept="image/jpeg,image/png,image/webp"
                  multiple
                  disabled={subiendo}
                  onChange={(e) => {
                    void subirFotos(e.target.files);
                    e.target.value = "";
                  }}
                  style={{ display: "none" }}
                />
              </label>
            )}
            {errorFotos && (
              <p className="form-error" role="alert">
                {errorFotos}
              </p>
            )}
          </section>

          <section aria-label="Historial del celular" className="history">
            <h2 className="client-form-title">Historial</h2>
            {historial.length === 0 ? (
              <p className="list-count">Sin movimientos registrados.</p>
            ) : (
              <ol className="history-list">
                {historial.map((r) => (
                  <li key={r.id} className="history-item">
                    <p className="history-head">
                      <TituloDeRegistro registro={r} />
                      <span className="client-meta">
                        {r.usuario ? ` por ${r.usuario}` : ""} · {fecha(r.fecha)}
                      </span>
                    </p>
                    {r.accion === "editado" && r.cambios.length > 0 && (
                      <ul className="history-changes">
                        {r.cambios.map((c: CambioDeCampo) => (
                          <li key={c.campo}>
                            <span className="client-meta">{ETIQUETAS[c.campo] ?? c.campo}:</span>{" "}
                            <del>{valorDeCampo(c.campo, c.anterior)}</del> → <ins>{valorDeCampo(c.campo, c.nuevo)}</ins>
                          </li>
                        ))}
                      </ul>
                    )}
                  </li>
                ))}
              </ol>
            )}
          </section>
        </>
      )}
    </main>
  );
}
