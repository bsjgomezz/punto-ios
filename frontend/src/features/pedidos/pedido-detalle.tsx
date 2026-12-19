"use client";

import { useEffect, useId, useState } from "react";
import { BackLink } from "@/components/back-link";
import { CampoMonto } from "@/components/campo-monto";
import { montoParaCampo, parsearMonto } from "@/features/accesorios/monto";
import { useAuth } from "@/features/auth/auth-provider";
import { SessionBar } from "@/features/auth/session-bar";
import { useMe } from "@/features/auth/use-me";
import { numeroWhatsapp } from "@/features/clientes/seguimiento";
import { DialogoConfirmacion } from "@/features/cuenta/dialogo-confirmacion";
import { METODOS_DE_PAGO, formatearMonto } from "@/features/reparaciones/api";
import { ApiError } from "@/lib/api/client";
import { linkDeWhatsApp } from "@/lib/whatsapp";
import {
  MOTIVO,
  cambiarEstadoDePedido,
  nombreDeCanceladoPor,
  nombreDeEntrega,
  nombreDeEstadoPedido,
  obtenerPedido,
  transicionesDePedido,
  type DatosDeCambio,
  type EstadoDestino,
  type PedidoPanel,
} from "./api";
import { Marca } from "@/components/marca";
import { tituloSinConexion, usePuedeGuardar } from "@/features/pwa/use-puede-guardar";

type Datos = { kind: "listo"; pedido: PedidoPanel } | { kind: "noEncontrado" } | { kind: "sinPermiso" } | { kind: "error" };

type Confirmando = "entregado" | "cancelado" | null;

const formatoFecha = new Intl.DateTimeFormat("es-AR", { dateStyle: "medium", timeStyle: "short" });

function fecha(iso: string) {
  const f = new Date(iso);
  return Number.isNaN(f.getTime()) ? iso : formatoFecha.format(f);
}

const ETIQUETAS: Record<EstadoDestino, string> = {
  preparado: "Marcar preparado",
  entregado: "Marcar entregado",
  cancelado: "Cancelar pedido",
};

const MENSAJES_OK: Record<EstadoDestino, string> = {
  preparado: "Pedido marcado como preparado.",
  entregado: "Pedido entregado: se registró la venta y se descontó el stock.",
  cancelado: "Pedido cancelado: se liberó el stock reservado.",
};

function mensajeDeError(error: unknown): string {
  if (error instanceof ApiError && error.status === 403) return "Tu rol no permite cambiar el estado del pedido.";
  const codigo = error instanceof ApiError ? error.problem?.codigo : undefined;
  if (codigo === "transicion_invalida") return "Ese cambio ya no es posible: el pedido cambió mientras tanto. Actualizamos la ficha.";
  if (codigo === "stock_insuficiente") {
    return "No hay stock suficiente para entregar el pedido. Revisá el stock de los accesorios: el pedido no cambió.";
  }
  if (codigo === "motivo_requerido") return `Escribí el motivo de la cancelación (entre ${MOTIVO.min} y ${MOTIVO.max} caracteres).`;
  if (codigo === "cobro_requerido") return "Para entregar el pedido anotá el monto cobrado y el método de pago.";
  if (codigo === "monto_invalido") return "El monto cobrado tiene que ser mayor a cero, con hasta 2 decimales.";
  if (codigo === "metodo_pago_invalido") return "Elegí un método de pago de la lista.";
  if (error instanceof ApiError && error.problem?.title) return error.problem.title;
  return "No se pudo cambiar el estado. Intentá de nuevo.";
}

/** Errores que se corrigen dentro del diálogo abierto (motivo o cobro): el diálogo no se cierra. */
const ERRORES_DEL_DIALOGO = new Set(["motivo_requerido", "motivo_invalido", "cobro_requerido", "monto_invalido", "metodo_pago_invalido"]);

/** Ficha de un pedido de la tienda: cliente, entrega, ítems, total, fechas y las acciones según el estado. */
export function PedidoDetalle({ id }: { id: string }) {
  const { user } = useAuth();
  const me = useMe();
  const puedeGestionar = me.kind === "listo" && me.me.permisos.includes("pedidos.gestionar");
  const puedeGuardar = usePuedeGuardar();
  const idMotivo = useId();
  const idMonto = useId();

  const [recarga, setRecarga] = useState(0);
  const [datos, setDatos] = useState<Datos | null>(null);
  const [mensaje, setMensaje] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [enviando, setEnviando] = useState(false);
  const [confirmando, setConfirmando] = useState<Confirmando>(null);
  const [motivo, setMotivo] = useState("");
  const [errorMotivo, setErrorMotivo] = useState<string | null>(null);
  const [montoTexto, setMontoTexto] = useState("");
  const [metodo, setMetodo] = useState("");
  const [errorCobro, setErrorCobro] = useState<string | null>(null);

  useEffect(() => {
    if (!user) return;
    const controller = new AbortController();

    user
      .getIdToken()
      .then((t) => obtenerPedido(t, id, controller.signal))
      .then((pedido) => setDatos({ kind: "listo", pedido }))
      .catch((e: unknown) => {
        if (controller.signal.aborted) return;
        if (e instanceof ApiError && e.status === 404) setDatos({ kind: "noEncontrado" });
        else if (e instanceof ApiError && e.status === 403) setDatos({ kind: "sinPermiso" });
        else setDatos({ kind: "error" });
      });

    return () => controller.abort();
  }, [user, id, recarga]);

  const recargar = () => setRecarga((n) => n + 1);

  function abrir(destino: EstadoDestino) {
    setMensaje(null);
    setError(null);
    if (destino === "preparado") {
      void cambiar("preparado");
      return;
    }
    setMotivo("");
    setErrorMotivo(null);
    // El cobro arranca con el total del pedido y sin método elegido.
    setMontoTexto(datos?.kind === "listo" ? montoParaCampo(datos.pedido.total) : "");
    setMetodo("");
    setErrorCobro(null);
    setConfirmando(destino);
  }

  async function cambiar(destino: EstadoDestino, extra?: DatosDeCambio) {
    if (!user) return;
    setEnviando(true);
    try {
      const pedido = await cambiarEstadoDePedido(await user.getIdToken(), id, destino, extra);
      setConfirmando(null);
      setMensaje(MENSAJES_OK[destino]);
      if (pedido && Array.isArray(pedido.items) && pedido.cliente) setDatos({ kind: "listo", pedido });
      else recargar();
    } catch (e) {
      const codigo = e instanceof ApiError ? e.problem?.codigo : undefined;
      if (codigo && ERRORES_DEL_DIALOGO.has(codigo)) {
        // El diálogo sigue abierto para corregir el motivo o el cobro.
        if (destino === "entregado") setErrorCobro(mensajeDeError(e));
        else setErrorMotivo(mensajeDeError(e));
      } else {
        setConfirmando(null);
        setError(mensajeDeError(e));
        if (codigo === "transicion_invalida") recargar();
      }
    } finally {
      setEnviando(false);
    }
  }

  function confirmarCancelacion() {
    const texto = motivo.trim();
    if (texto.length < MOTIVO.min || texto.length > MOTIVO.max) {
      setErrorMotivo(`Escribí el motivo de la cancelación (entre ${MOTIVO.min} y ${MOTIVO.max} caracteres).`);
      return;
    }
    setErrorMotivo(null);
    void cambiar("cancelado", { motivo: texto });
  }

  function confirmarEntrega() {
    const monto = parsearMonto(montoTexto);
    if (monto === undefined || Number.isNaN(monto) || monto <= 0) {
      setErrorCobro('Escribí el monto cobrado, mayor a cero, como "40.000" o "1.500,50".');
      return;
    }
    if (!metodo) {
      setErrorCobro("Elegí el método de pago.");
      return;
    }
    setErrorCobro(null);
    void cambiar("entregado", { cobro: { montoCobrado: monto, metodoPago: metodo } });
  }

  const pedido = datos?.kind === "listo" ? datos.pedido : null;
  const transiciones = pedido ? transicionesDePedido(pedido.estado) : [];
  const whatsapp = pedido
    ? linkDeWhatsApp(
        `Hola ${pedido.cliente.nombre}, te escribimos de Punto iOS por tu pedido ${pedido.numero}.`,
        numeroWhatsapp(pedido.cliente.telefono),
      )
    : null;
  const lugar = pedido ? [pedido.cliente.localidad, pedido.cliente.provincia].filter(Boolean).join(", ") : "";

  return (
    <main className="shell shell-wide">
      <header className="panel-head">
        <Marca />
        <SessionBar />
      </header>

      <BackLink href="/pedidos">Volver a pedidos</BackLink>

      {datos?.kind === "noEncontrado" && (
        <p className="form-error" role="alert">
          No se encontró el pedido.
        </p>
      )}
      {datos?.kind === "sinPermiso" && (
        <p className="form-error" role="alert">
          Tu rol no permite ver los pedidos.
        </p>
      )}
      {datos?.kind === "error" && (
        <p className="form-error" role="alert">
          No se pudo cargar el pedido. Verificá que el backend esté corriendo e intentá de nuevo.
        </p>
      )}
      {!datos && (
        <p className="gate-message" role="status">
          Cargando pedido…
        </p>
      )}

      {pedido && (
        <>
          <div className="section-head">
            <h1 className="page-title">Pedido {pedido.numero}</h1>
            <span className="estado-chip pedido-estado" data-estado={pedido.estado}>
              {nombreDeEstadoPedido(pedido.estado)}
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
                <dd>{pedido.cliente.nombre}</dd>
              </div>
              <div>
                <dt>Teléfono</dt>
                <dd>
                  {pedido.cliente.telefono}
                  {whatsapp && (
                    <>
                      {" · "}
                      <a href={whatsapp} target="_blank" rel="noopener noreferrer">
                        Escribir por WhatsApp
                      </a>
                    </>
                  )}
                </dd>
              </div>
              <div>
                <dt>Localidad</dt>
                <dd>{lugar || "—"}</dd>
              </div>
              <div>
                <dt>Email</dt>
                <dd>{pedido.cliente.email ?? "—"}</dd>
              </div>
            </dl>
          </section>

          <section aria-label="Entrega" className="client-form">
            <h2 className="client-form-title">Entrega</h2>
            <dl className="detail-list">
              <div>
                <dt>Forma</dt>
                <dd>{nombreDeEntrega(pedido.entrega)}</dd>
              </div>
              {pedido.entrega === "envio" && (
                <div>
                  <dt>Dirección</dt>
                  <dd>{pedido.direccion ?? "—"}</dd>
                </div>
              )}
              <div>
                <dt>Nota</dt>
                <dd className="texto-largo">{pedido.nota ?? "—"}</dd>
              </div>
            </dl>
          </section>

          <section aria-label="Ítems del pedido" className="client-form">
            <h2 className="client-form-title">Ítems</h2>
            <div className="tabla-variantes-marco">
              <table className="tabla-variantes">
                <caption className="sr-only">Ítems del pedido {pedido.numero}</caption>
                <thead>
                  <tr>
                    <th scope="col">Producto</th>
                    <th scope="col" className="num">
                      Precio
                    </th>
                    <th scope="col" className="num">
                      Cantidad
                    </th>
                    <th scope="col" className="num">
                      Subtotal
                    </th>
                  </tr>
                </thead>
                <tbody>
                  {pedido.items.map((item) => (
                    <tr key={item.varianteId}>
                      <th scope="row" className="variante-nombre">
                        <span>{item.productoNombre}</span>{" "}
                        <span className="variante-meta">{item.varianteNombre}</span>
                      </th>
                      <td className="num">{formatearMonto(item.precioUnitario)}</td>
                      <td className="num">{item.cantidad}</td>
                      <td className="num">{formatearMonto(item.subtotal)}</td>
                    </tr>
                  ))}
                </tbody>
                <tfoot>
                  <tr>
                    <th scope="row" colSpan={3}>
                      Total
                    </th>
                    <td className="num">
                      <strong>{formatearMonto(pedido.total)}</strong>
                    </td>
                  </tr>
                </tfoot>
              </table>
            </div>
          </section>

          <section aria-label="Fechas" className="client-form">
            <h2 className="client-form-title">Fechas</h2>
            <dl className="detail-list">
              <div>
                <dt>Creado</dt>
                <dd>{fecha(pedido.creadoEn)}</dd>
              </div>
              {pedido.estado === "pendiente" && (
                <div>
                  <dt>Reserva hasta</dt>
                  <dd>{fecha(pedido.venceEn)}</dd>
                </div>
              )}
              {pedido.preparadoEn && (
                <div>
                  <dt>Preparado</dt>
                  <dd>{fecha(pedido.preparadoEn)}</dd>
                </div>
              )}
              {pedido.entregadoEn && (
                <div>
                  <dt>Entregado</dt>
                  <dd>{fecha(pedido.entregadoEn)}</dd>
                </div>
              )}
              {pedido.canceladoEn && (
                <div>
                  <dt>Cancelado</dt>
                  <dd>
                    {fecha(pedido.canceladoEn)}
                    {pedido.canceladoPor && ` · ${nombreDeCanceladoPor(pedido.canceladoPor)}`}
                    {pedido.motivoCancelacion && (
                      <span className="aviso-fecha texto-largo">Motivo: {pedido.motivoCancelacion}</span>
                    )}
                  </dd>
                </div>
              )}
            </dl>
          </section>

          {puedeGestionar && transiciones.length > 0 && (
            <section aria-label="Acciones del pedido" className="client-form">
              <h2 className="client-form-title">Acciones</h2>
              {!confirmando && (
                <div className="form-actions">
                  {transiciones.map((destino) => (
                    <button
                      key={destino}
                      type="button"
                      className={destino === "cancelado" ? "btn btn-quiet" : "btn"}
                      disabled={enviando || !puedeGuardar}
                      title={tituloSinConexion(puedeGuardar)}
                      onClick={() => abrir(destino)}
                    >
                      {ETIQUETAS[destino]}
                    </button>
                  ))}
                </div>
              )}
              {confirmando === "entregado" && (
                <DialogoConfirmacion
                  titulo={`Cobrar y entregar el pedido ${pedido.numero}`}
                  textoConfirmar="Cobrar y entregar"
                  ocupado={enviando}
                  textoOcupado="Registrando el cobro y la venta…"
                  onConfirmar={confirmarEntrega}
                  onVolver={() => setConfirmando(null)}
                >
                  <p>Registra la venta, descuenta el stock y anota el cobro en la caja.</p>
                  <CampoMonto
                    id={idMonto}
                    etiqueta="Monto cobrado"
                    valor={montoTexto}
                    requerido
                    deshabilitado={enviando}
                    onCambio={(v) => {
                      setErrorCobro(null);
                      setMontoTexto(v);
                    }}
                  />
                  <fieldset className="field buscador-cliente" disabled={enviando}>
                    <legend>Método de pago</legend>
                    <div className="opciones-equipo">
                      {METODOS_DE_PAGO.map((m) => (
                        <label key={m.codigo} className="opcion">
                          <input
                            type="radio"
                            name="pedido-metodo-pago"
                            value={m.codigo}
                            checked={metodo === m.codigo}
                            onChange={() => {
                              setErrorCobro(null);
                              setMetodo(m.codigo);
                            }}
                          />
                          <span>{m.nombre}</span>
                        </label>
                      ))}
                    </div>
                  </fieldset>
                  {errorCobro && (
                    <p className="form-error" role="alert">
                      {errorCobro}
                    </p>
                  )}
                </DialogoConfirmacion>
              )}
              {confirmando === "cancelado" && (
                <DialogoConfirmacion
                  titulo={`¿Cancelar el pedido ${pedido.numero}?`}
                  textoConfirmar="Sí, cancelar pedido"
                  ocupado={enviando}
                  textoOcupado="Cancelando…"
                  onConfirmar={confirmarCancelacion}
                  onVolver={() => setConfirmando(null)}
                >
                  <p>Se libera el stock reservado y no se puede deshacer.</p>
                  <div className="field">
                    <label htmlFor={idMotivo}>Motivo</label>
                    <textarea
                      id={idMotivo}
                      value={motivo}
                      maxLength={MOTIVO.max}
                      required
                      aria-invalid={errorMotivo ? true : undefined}
                      onChange={(e) => setMotivo(e.target.value)}
                    />
                  </div>
                  {errorMotivo && (
                    <p className="form-error" role="alert">
                      {errorMotivo}
                    </p>
                  )}
                </DialogoConfirmacion>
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
