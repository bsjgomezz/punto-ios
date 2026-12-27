"use client";

import { SeccionTesteo } from "@/features/testeo/seccion-testeo";
import { useCallback, useEffect, useId, useState, type FormEvent } from "react";
import { EnlaceEnTexto } from "@/components/enlace-en-texto";
import { BackLink } from "@/components/back-link";
import { CampoMonto } from "@/components/campo-monto";
import { Marca } from "@/components/marca";
import { parsearMonto } from "@/features/accesorios/monto";
import { useAuth } from "@/features/auth/auth-provider";
import { SessionBar } from "@/features/auth/session-bar";
import { PERMISO_DEFINIR_PRECIOS } from "@/features/auth/permisos";
import { useMe } from "@/features/auth/use-me";
import { numeroWhatsapp } from "@/features/clientes/seguimiento";
import { DialogoConfirmacion } from "@/features/cuenta/dialogo-confirmacion";
import { tituloSinConexion, usePuedeGuardar } from "@/features/pwa/use-puede-guardar";
import { formatearMonto } from "@/features/reparaciones/api";
import { ApiError } from "@/lib/api/client";
import { errorSinTapar, useAlSalir } from "@/lib/pantalla-conservada";
import { linkDeWhatsApp } from "@/lib/whatsapp";
import {
  cerrarCanje,
  codigoDeError,
  enviarOferta,
  obtenerCanje,
  obtenerImagenDeCanje,
  type CanjePanel,
  type EstadoDeCanje,
  type MotivoDeCierre,
  type OfertaDeCanje,
} from "../api";
import { ImagenPrivada } from "../imagen-privada";
import { formatearPlazo, hoyEnArgentina, mensajeDeOferta, nombreDeEstadoDeCanje, sumarDias } from "../textos";

type Datos = { kind: "listo"; canje: CanjePanel } | { kind: "noEncontrado" } | { kind: "sinPermiso" } | { kind: "error" };

type Oferta = { monto: number; nota: string | null; plazoHasta: string };

/** Mismos límites que el backend (`SolicitudDeCanje`). */
const NOTA_MAX = 500;
const DIAS_MAXIMOS_DE_PLAZO = 30;
const DIAS_DE_PLAZO_SUGERIDOS = 3;

/** Una oferta (la primera o una nueva) solo desde estos estados; cerrar, desde cualquiera no final. */
const ESTADOS_PARA_OFERTAR: EstadoDeCanje[] = ["nueva", "cotizada", "rechazada"];
const ESTADOS_PARA_CERRAR: EstadoDeCanje[] = ["nueva", "cotizada", "aceptada", "rechazada"];

const MOTIVOS: { valor: MotivoDeCierre; nombre: string }[] = [
  { valor: "concretada", nombre: "Canje concretado" },
  { valor: "sin_acuerdo", nombre: "Se cayó la negociación" },
];

const LA_PONE_GESTION = "Las ofertas las pone Gestión.";

const MENSAJE_PLAZO = `Elegí un plazo desde hoy hasta dentro de ${DIAS_MAXIMOS_DE_PLAZO} días.`;
const MENSAJE_MOTIVO = "Elegí si el canje se concretó o se cayó la negociación.";

/** Errores que se corrigen en el formulario de la oferta o en el diálogo de cierre: siguen abiertos. */
const ERRORES_DE_CAMPO: Record<string, string> = {
  monto_invalido: "El monto tiene que ser mayor a cero, con hasta 2 decimales.",
  plazo_invalido: MENSAJE_PLAZO,
  nota_invalida: `La nota admite hasta ${NOTA_MAX} caracteres.`,
  motivo_invalido: MENSAJE_MOTIVO,
};

const MENSAJE_DESACTUALIZADA = "Ese cambio ya no es posible: la solicitud cambió mientras tanto. Actualizamos la ficha.";

function mensajeDeError(error: unknown, generico: string): string {
  const codigo = codigoDeError(error);
  if (codigo && ERRORES_DE_CAMPO[codigo]) return ERRORES_DE_CAMPO[codigo];
  if (codigo === "precio_no_permitido") return LA_PONE_GESTION;
  if (error instanceof ApiError && error.status === 403) return "Tu rol no permite gestionar canjes.";
  if (codigo === "transicion_invalida") return MENSAJE_DESACTUALIZADA;
  if (error instanceof ApiError && error.problem?.title) return error.problem.title;
  return generico;
}

const formatoFecha = new Intl.DateTimeFormat("es-AR", { dateStyle: "medium", timeStyle: "short" });

function fecha(iso: string) {
  const f = new Date(iso);
  return Number.isNaN(f.getTime()) ? iso : formatoFecha.format(f);
}

function textoDeRespuesta(oferta: OfertaDeCanje): string {
  if (oferta.respuesta === "aceptada") return "Aceptada";
  if (oferta.respuesta === "rechazada") return "Rechazada";
  return "Sin respuesta";
}

const nombreDeMotivo = (motivo: MotivoDeCierre) => MOTIVOS.find((m) => m.valor === motivo)?.nombre ?? motivo;

/** Ficha de una solicitud de canje: cliente, equipo ofrecido, imágenes, ofertas, y la oferta y el cierre según el estado. */
export function CanjeDetalle({ id }: { id: string }) {
  const { user } = useAuth();
  const me = useMe();
  const puedeGestionar = me.kind === "listo" && me.me.permisos.includes("canjes.gestionar");
  const puedeDefinirPrecio = me.kind === "listo" && me.me.permisos.includes(PERMISO_DEFINIR_PRECIOS);
  const puedeGuardar = usePuedeGuardar();
  const idNotaCierre = useId();

  const [recarga, setRecarga] = useState(0);
  const [datos, setDatos] = useState<Datos | null>(null);
  const [mensaje, setMensaje] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [cerrando, setCerrando] = useState(false);
  const [enviandoCierre, setEnviandoCierre] = useState(false);
  const [motivo, setMotivo] = useState<MotivoDeCierre | null>(null);
  const [notaCierre, setNotaCierre] = useState("");
  const [errorCierre, setErrorCierre] = useState<string | null>(null);
  const [copiado, setCopiado] = useState<"ok" | "error" | null>(null);
  useAlSalir(() => {
    setMensaje(null);
    setCopiado(null);
  });

  useEffect(() => {
    if (!user) return;
    const controller = new AbortController();

    user
      .getIdToken()
      .then((t) => obtenerCanje(t, id, controller.signal))
      .then((canje) => setDatos({ kind: "listo", canje }))
      .catch((e: unknown) => {
        if (controller.signal.aborted) return;
        if (e instanceof ApiError && e.status === 404) setDatos({ kind: "noEncontrado" });
        else if (e instanceof ApiError && e.status === 403) setDatos({ kind: "sinPermiso" });
        else setDatos(errorSinTapar<Datos>({ kind: "error" }));
      });

    return () => controller.abort();
  }, [user, id, recarga]);

  const recargar = () => setRecarga((n) => n + 1);

  /** Deja la ficha que devolvió el backend; si no vino completa, la vuelve a leer. */
  function actualizar(canje: CanjePanel | undefined) {
    if (canje && Array.isArray(canje.ofertas) && canje.cliente) setDatos({ kind: "listo", canje });
    else recargar();
  }

  /** Devuelve el error para mostrar en el formulario, o `null` si salió bien o el error va arriba. */
  async function ofertar(oferta: Oferta): Promise<string | null> {
    if (!user) return null;
    setMensaje(null);
    setError(null);
    try {
      actualizar(await enviarOferta(await user.getIdToken(), id, oferta));
      setMensaje("Oferta enviada. Avisale al cliente por WhatsApp.");
      return null;
    } catch (e) {
      if (codigoDeError(e) === "transicion_invalida") {
        setError(MENSAJE_DESACTUALIZADA);
        recargar();
        return null;
      }
      return mensajeDeError(e, "No se pudo enviar la oferta. Intentá de nuevo.");
    }
  }

  function abrirCierre() {
    setMensaje(null);
    setError(null);
    setMotivo(null);
    setNotaCierre("");
    setErrorCierre(null);
    setCerrando(true);
  }

  async function confirmarCierre() {
    if (!user) return;
    if (!motivo) {
      setErrorCierre(MENSAJE_MOTIVO);
      return;
    }
    setErrorCierre(null);
    setEnviandoCierre(true);
    try {
      actualizar(await cerrarCanje(await user.getIdToken(), id, { motivo, nota: notaCierre.trim() || null }));
      setCerrando(false);
      setMensaje("Solicitud cerrada.");
    } catch (e) {
      const codigo = codigoDeError(e);
      if (codigo && ERRORES_DE_CAMPO[codigo]) {
        // El diálogo sigue abierto para corregir el motivo o la nota.
        setErrorCierre(mensajeDeError(e, ""));
      } else {
        setCerrando(false);
        setError(mensajeDeError(e, "No se pudo cerrar la solicitud. Intentá de nuevo."));
        if (codigo === "transicion_invalida") recargar();
      }
    } finally {
      setEnviandoCierre(false);
    }
  }

  async function copiarImei(imei: string) {
    try {
      await navigator.clipboard.writeText(imei);
      setCopiado("ok");
    } catch {
      setCopiado("error");
    }
  }

  const canje = datos?.kind === "listo" ? datos.canje : null;
  const vigente = canje?.ofertaVigente ?? null;
  // La oferta se repite por WhatsApp solo mientras espera respuesta y está en plazo.
  const ofertaEnPlazo = canje?.estado === "cotizada" && vigente !== null && !canje.plazoFinalizado;
  const numero = canje ? numeroWhatsapp(canje.cliente.telefono) : null;
  const whatsapp =
    canje && numero
      ? linkDeWhatsApp(
          ofertaEnPlazo
            ? mensajeDeOferta(canje, `${typeof window === "undefined" ? "" : window.location.origin}/mi-cuenta?pestana=canjes`)
            : `Hola ${canje.cliente.nombre}, te escribimos de Punto iOS por tu solicitud de canje ${canje.numero}.`,
          numero,
        )
      : null;
  const captura = canje?.imagenes.filter((i) => i.tipo === "historial") ?? [];
  const fotos = canje?.imagenes.filter((i) => i.tipo === "foto") ?? [];
  // Al cancelar la solicitud el cliente, el servidor borra sus fotos: no es que falten.
  const imagenesBorradas = canje?.estado === "cancelada" && canje.imagenes.length === 0;
  const ofertas = canje ? [...canje.ofertas].sort((a, b) => b.numero - a.numero) : [];
  const admiteOferta = puedeGestionar && canje !== null && ESTADOS_PARA_OFERTAR.includes(canje.estado);
  const puedeCerrar = puedeGestionar && canje !== null && ESTADOS_PARA_CERRAR.includes(canje.estado);
  const tituloOferta = canje?.estado === "nueva" ? "Cargar oferta" : "Mandar oferta nueva";

  return (
    <main className="shell shell-wide">
      <header className="panel-head">
        <Marca />
        <SessionBar />
      </header>

      <BackLink href="/canjes">Volver a canjes</BackLink>

      {datos?.kind === "noEncontrado" && (
        <p className="form-error" role="alert">
          No se encontró la solicitud de canje.
        </p>
      )}
      {datos?.kind === "sinPermiso" && (
        <p className="form-error" role="alert">
          Tu rol no permite ver los canjes.
        </p>
      )}
      {datos?.kind === "error" && (
        <p className="form-error" role="alert">
          No se pudo cargar la solicitud. Fijate si hay internet y si la compu del local está prendida, y probá de nuevo.
        </p>
      )}
      {!datos && (
        <p className="gate-message" role="status">
          Cargando solicitud…
        </p>
      )}

      {canje && (
        <>
          <div className="section-head">
            <h1 className="page-title">Canje {canje.numero}</h1>
            <span className="estado-chip canje-estado" data-estado={canje.estado}>
              {nombreDeEstadoDeCanje(canje.estado)}
            </span>
          </div>

          {mensaje && (
            <p className="identity" data-state="ok" role="status">
              {mensaje}
            </p>
          )}

          <section aria-label="Cliente" className="client-form">
            <h2 className="client-form-title">Cliente</h2>
            <dl className="detail-list">
              <div>
                <dt>Nombre</dt>
                <dd>{canje.cliente.nombre}</dd>
              </div>
              <div>
                <dt>Teléfono</dt>
                <dd>
                  {canje.cliente.telefono}
                  {whatsapp ? (
                    <>
                      {" · "}
                      <EnlaceEnTexto href={whatsapp} target="_blank" rel="noopener noreferrer">
                        Avisar por WhatsApp
                      </EnlaceEnTexto>
                    </>
                  ) : (
                    <span className="aviso-fecha">El teléfono del cliente no sirve para WhatsApp.</span>
                  )}
                </dd>
              </div>
            </dl>
          </section>

          <section aria-label="Equipo ofrecido" className="client-form">
            <h2 className="client-form-title">Equipo ofrecido</h2>
            <dl className="detail-list">
              <div>
                <dt>Modelo</dt>
                <dd>{canje.modeloNombre}</dd>
              </div>
              <div>
                <dt>Almacenamiento</dt>
                <dd>{canje.almacenamiento}</dd>
              </div>
              <div>
                <dt>Batería</dt>
                <dd>{canje.porcentajeBateria} %</dd>
              </div>
              <div>
                <dt>IMEI</dt>
                <dd>
                  <span>{canje.imei}</span>{" "}
                  <button
                    type="button"
                    className="btn btn-quiet btn-small"
                    aria-label="Copiar IMEI"
                    onClick={() => void copiarImei(canje.imei)}
                  >
                    Copiar
                  </button>
                  {copiado && (
                    <span className="client-meta" role="status">
                      {" "}
                      {copiado === "ok" ? "IMEI copiado." : "No se pudo copiar: seleccioná el número y copialo a mano."}
                    </span>
                  )}
                </dd>
              </div>
              {canje.sinHistorialDePiezas && (
                <div>
                  <dt>Historial de piezas</dt>
                  <dd>El cliente indicó que no le aparece el historial de piezas y servicios.</dd>
                </div>
              )}
              <div>
                <dt>Comentario</dt>
                <dd className="texto-largo">{canje.comentario?.trim() ? canje.comentario : "—"}</dd>
              </div>
            </dl>
          </section>

          <section aria-label="iPhone que le interesa" className="client-form">
            <h2 className="client-form-title">iPhone que le interesa</h2>
            <p>{canje.celularInteresNombre ?? "No eligió"}</p>
          </section>

          <SeccionTesteo ficha="canjes" id={canje.id} puedeTestear={puedeGestionar} />

          <section aria-label="Imágenes" className="client-form">
            <h2 className="client-form-title">Imágenes</h2>
            {imagenesBorradas ? (
              <p className="client-meta">El cliente canceló la solicitud y sus fotos se borraron.</p>
            ) : (
              <>
                <h3 className="ficha-subtitulo">Historial de piezas y servicios</h3>
                {captura.length > 0 ? (
                  <div className="fotos-galeria">
                    {captura.map((i) => (
                      <ImagenDelCanje key={i.id} canjeId={canje.id} imagenId={i.id} alt="Captura del historial de piezas y servicios" />
                    ))}
                  </div>
                ) : (
                  <p className="client-meta">
                    {canje.sinHistorialDePiezas ? "Sin captura: al cliente no le aparece la sección." : "Sin captura."}
                  </p>
                )}
                <h3 className="ficha-subtitulo">Fotos del equipo</h3>
                {fotos.length > 0 ? (
                  <div className="fotos-galeria">
                    {fotos.map((i, indice) => (
                      <ImagenDelCanje key={i.id} canjeId={canje.id} imagenId={i.id} alt={`Foto ${indice + 1} del equipo`} />
                    ))}
                  </div>
                ) : (
                  <p className="client-meta">El cliente no subió fotos.</p>
                )}
              </>
            )}
          </section>

          <section aria-label="Ofertas" className="client-form">
            <h2 className="client-form-title">Ofertas</h2>
            {ofertas.length > 0 ? (
              <ol className="history-list">
                {ofertas.map((o) => (
                  <li key={o.numero} className="history-item">
                    <p className="history-head">
                      <span>
                        Oferta {o.numero}: <strong>{formatearMonto(o.monto)}</strong>
                      </span>
                      <span className="client-meta">
                        {" "}
                        · hasta el {formatearPlazo(o.plazoHasta)} · {textoDeRespuesta(o)}
                        {canje.plazoFinalizado && o.numero === vigente?.numero && (
                          <>
                            {" · "}
                            <span className="pedido-vence" data-vencido>
                              Plazo finalizado
                            </span>
                          </>
                        )}
                        {" · "}
                        enviada el {fecha(o.creadaEn)}
                      </span>
                    </p>
                    {o.nota?.trim() && <p className="client-meta texto-largo">{o.nota}</p>}
                  </li>
                ))}
              </ol>
            ) : (
              <p className="client-meta">Todavía no se le mandó una oferta.</p>
            )}
          </section>

          <section aria-label="Fechas" className="client-form">
            <h2 className="client-form-title">Fechas</h2>
            <dl className="detail-list">
              <div>
                <dt>Creada</dt>
                <dd>{fecha(canje.creadaEn)}</dd>
              </div>
              <div>
                <dt>Último cambio</dt>
                <dd>{fecha(canje.actualizadaEn)}</dd>
              </div>
              {canje.cerradaEn && (
                <div>
                  <dt>Cerrada</dt>
                  <dd>
                    {fecha(canje.cerradaEn)}
                    {canje.motivoCierre && ` · ${nombreDeMotivo(canje.motivoCierre)}`}
                    {canje.notaCierre && <span className="aviso-fecha texto-largo">Nota: {canje.notaCierre}</span>}
                  </dd>
                </div>
              )}
              {canje.canceladaEn && (
                <div>
                  <dt>Cancelada</dt>
                  <dd>{fecha(canje.canceladaEn)} · por el cliente</dd>
                </div>
              )}
            </dl>
          </section>

          {admiteOferta && !puedeDefinirPrecio && <p className="list-count">{LA_PONE_GESTION}</p>}
          {admiteOferta && puedeDefinirPrecio && (
            <FormularioDeOferta key={tituloOferta} titulo={tituloOferta} puedeGuardar={puedeGuardar} onEnviar={ofertar} />
          )}

          {puedeCerrar && (
            <section aria-label="Acciones de la solicitud" className="client-form">
              <h2 className="client-form-title">Acciones</h2>
              {cerrando ? (
                <DialogoConfirmacion
                  titulo={`¿Cerrar la solicitud ${canje.numero}?`}
                  textoConfirmar="Cerrar solicitud"
                  ocupado={enviandoCierre}
                  textoOcupado="Cerrando la solicitud…"
                  onConfirmar={() => void confirmarCierre()}
                  onVolver={() => setCerrando(false)}
                >
                  <fieldset className="field buscador-cliente" disabled={enviandoCierre}>
                    <legend>Motivo</legend>
                    <div className="opciones-equipo">
                      {MOTIVOS.map((m) => (
                        <label key={m.valor} className="opcion">
                          <input
                            type="radio"
                            name="canje-motivo-cierre"
                            value={m.valor}
                            checked={motivo === m.valor}
                            onChange={() => {
                              setErrorCierre(null);
                              setMotivo(m.valor);
                            }}
                          />
                          <span>{m.nombre}</span>
                        </label>
                      ))}
                    </div>
                  </fieldset>
                  <div className="field">
                    <label htmlFor={idNotaCierre}>Nota (opcional)</label>
                    <textarea
                      id={idNotaCierre}
                      value={notaCierre}
                      maxLength={NOTA_MAX}
                      disabled={enviandoCierre}
                      onChange={(e) => {
                        setErrorCierre(null);
                        setNotaCierre(e.target.value);
                      }}
                    />
                  </div>
                  {errorCierre && (
                    <p className="form-error" role="alert">
                      {errorCierre}
                    </p>
                  )}
                </DialogoConfirmacion>
              ) : (
                <div className="form-actions">
                  <button
                    type="button"
                    className="btn btn-quiet"
                    disabled={!puedeGuardar}
                    title={tituloSinConexion(puedeGuardar)}
                    onClick={abrirCierre}
                  >
                    Cerrar solicitud
                  </button>
                </div>
              )}
            </section>
          )}
          {error && (
            <p className="form-error" role="alert">
              {error}
            </p>
          )}
        </>
      )}
    </main>
  );
}

/** Monto en pesos, nota opcional y plazo (de hoy a 30 días, 3 de entrada). Los errores quedan en el formulario. */
function FormularioDeOferta({
  titulo,
  puedeGuardar,
  onEnviar,
}: {
  titulo: string;
  puedeGuardar: boolean;
  onEnviar: (oferta: Oferta) => Promise<string | null>;
}) {
  const idMonto = useId();
  const idNota = useId();
  const idPlazo = useId();
  const hoy = hoyEnArgentina();
  const maximo = sumarDias(hoy, DIAS_MAXIMOS_DE_PLAZO);

  const [montoTexto, setMontoTexto] = useState("");
  const [nota, setNota] = useState("");
  const [plazo, setPlazo] = useState(() => sumarDias(hoy, DIAS_DE_PLAZO_SUGERIDOS));
  const [enviando, setEnviando] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function enviar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    if (enviando || !puedeGuardar) return;
    const monto = parsearMonto(montoTexto);
    if (monto === undefined || Number.isNaN(monto)) {
      setError('Escribí el monto de la oferta, como "450.000" o "1.500,50".');
      return;
    }
    if (monto <= 0) {
      setError(ERRORES_DE_CAMPO.monto_invalido);
      return;
    }
    if (!plazo || plazo < hoy || plazo > maximo) {
      setError(MENSAJE_PLAZO);
      return;
    }
    setError(null);
    setEnviando(true);
    try {
      const mensaje = await onEnviar({ monto, nota: nota.trim() || null, plazoHasta: plazo });
      if (mensaje) setError(mensaje);
      else {
        setMontoTexto("");
        setNota("");
        setPlazo(sumarDias(hoyEnArgentina(), DIAS_DE_PLAZO_SUGERIDOS));
      }
    } finally {
      setEnviando(false);
    }
  }

  return (
    <form className="client-form" aria-label={titulo} onSubmit={(e) => void enviar(e)} noValidate>
      <h2 className="client-form-title">{titulo}</h2>
      <div className="form-grid">
        <CampoMonto
          id={idMonto}
          etiqueta="Monto (en pesos)"
          valor={montoTexto}
          requerido
          deshabilitado={enviando}
          onCambio={(v) => {
            setError(null);
            setMontoTexto(v);
          }}
        />
        <div className="field">
          <label htmlFor={idPlazo}>Plazo</label>
          <input
            id={idPlazo}
            type="date"
            value={plazo}
            min={hoy}
            max={maximo}
            required
            disabled={enviando}
            onChange={(e) => {
              setError(null);
              setPlazo(e.target.value);
            }}
          />
        </div>
      </div>
      <div className="field">
        <label htmlFor={idNota}>Nota para el cliente (opcional)</label>
        <textarea
          id={idNota}
          value={nota}
          maxLength={NOTA_MAX}
          disabled={enviando}
          onChange={(e) => {
            setError(null);
            setNota(e.target.value);
          }}
        />
      </div>
      {error && (
        <p className="form-error" role="alert">
          {error}
        </p>
      )}
      <div className="form-actions">
        <button type="submit" className="btn" disabled={enviando || !puedeGuardar} title={tituloSinConexion(puedeGuardar)}>
          {enviando ? "Enviando…" : "Enviar oferta"}
        </button>
      </div>
    </form>
  );
}

/** Imagen privada del canje (captura o foto), que se abre en grande. */
function ImagenDelCanje({ canjeId, imagenId, alt }: { canjeId: string; imagenId: string; alt: string }) {
  const { user } = useAuth();
  const cargar = useCallback(
    async (signal: AbortSignal) => {
      if (!user) throw new Error("Sin sesión");
      return obtenerImagenDeCanje(await user.getIdToken(), canjeId, imagenId, signal);
    },
    [user, canjeId, imagenId],
  );
  return <ImagenPrivada cargar={cargar} alt={alt} ampliable />;
}
