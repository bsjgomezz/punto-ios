"use client";

import { EnlaceEnTexto } from "@/components/enlace-en-texto";
import { useCallback, useEffect, useId, useRef, useState, type ReactNode } from "react";
import { BackLink } from "@/components/back-link";
import { CampoMonto } from "@/components/campo-monto";
import { montoParaCampo, parsearMonto } from "@/features/accesorios/monto";
import { useAuth } from "@/features/auth/auth-provider";
import { SessionBar } from "@/features/auth/session-bar";
import { PERMISO_DEFINIR_PRECIOS, PERMISO_DESHACER_ENTREGAS } from "@/features/auth/permisos";
import { useMe } from "@/features/auth/use-me";
import { nombreCompleto } from "@/features/catalogo/equipo";
import { numeroWhatsapp } from "@/features/clientes/seguimiento";
import { DialogoConfirmacion } from "@/features/cuenta/dialogo-confirmacion";
import { deshacerEntregaDePedido } from "@/features/entregas/api";
import { DeshacerEntrega } from "@/features/entregas/deshacer-entrega";
import { PrecioFijo } from "@/features/precios/precio-fijo";
import { LO_CAMBIA_GESTION, rechazoDePrecio } from "@/features/precios/reglas";
import { METODOS_DE_PAGO, OPCIONES_DE_GARANTIA, formatearMonto } from "@/features/reparaciones/api";
import type { ComprobanteDto } from "@/features/tienda/carrito/api";
import { CelularDePedido } from "@/features/tienda/carrito/celular-de-pedido";
import { conMayuscula, iphonesSinApartar, nombrarSinApartar } from "@/features/tienda/carrito/iphone-sin-apartar";
import { faltaPagar, fechaHoraDeArgentina, motivoDelRechazo } from "@/features/tienda/carrito/pago";
import { VistaDeComprobante } from "@/features/tienda/carrito/vista-de-comprobante";
import { ApiError } from "@/lib/api/client";
import { errorSinTapar, useAlSalir } from "@/lib/pantalla-conservada";
import { linkDeWhatsApp } from "@/lib/whatsapp";
import {
  MEDIOS_DE_PAGO,
  MOTIVO,
  avisoDeIphone,
  cambiarEstadoDePedido,
  confirmarPago,
  metodoDeCobroSugerido,
  nombreDeCanceladoPor,
  nombreDeEntrega,
  nombreDeEstadoPedido,
  nombreDeMedioDePago,
  obtenerComprobanteDePedido,
  obtenerPedido,
  rechazarComprobante,
  registrarDevolucion,
  registrarPago,
  transicionesDePedido,
  transicionesPosibles,
  type DatosDeCambio,
  type EstadoDestino,
  type PedidoPanel,
} from "./api";
import { ChipDePago, useFotosDePedido } from "./pedidos-page";
import { Marca } from "@/components/marca";
import { tituloSinConexion, usePuedeGuardar } from "@/features/pwa/use-puede-guardar";

type Datos = { kind: "listo"; pedido: PedidoPanel } | { kind: "noEncontrado" } | { kind: "sinPermiso" } | { kind: "error" };

type Confirmando = "entregado" | "cancelado" | null;

/** Diálogo de pago abierto. `comprobanteId`: el que estaba en pantalla al abrirlo; al confirmar se manda ese, sin releerlo. */
type DialogoAbierto = { tipo: "confirmar" | "rechazar"; comprobanteId: string } | { tipo: "registrar" | "devolver" };

/** Lo que se manda al confirmar un diálogo de pago. */
type AccionDePago =
  | { tipo: "confirmar"; comprobanteId: string }
  | { tipo: "rechazar"; comprobanteId: string; motivo: string }
  | { tipo: "registrar"; medio: string }
  | { tipo: "devolver" };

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

/** Lo mismo, si el que se guardó fue un intento anterior que se había quedado sin respuesta. */
const YA_ESTABA: Record<EstadoDestino, string> = {
  preparado: "El pedido ya había quedado preparado. No se guardó dos veces.",
  entregado: "El pedido ya había quedado entregado. No se guardó dos veces.",
  cancelado: "El pedido ya había quedado cancelado. No se guardó dos veces.",
};

const MENSAJE_SIN_RESPUESTA =
  "No sabemos si llegó a guardarse. Tocá de nuevo el botón para reintentar: no se guarda dos veces.";

/** Corte de red (también a mitad de la respuesta) o 5xx: el cambio pudo haberse guardado o no. */
const quedoEnDuda = (error: unknown) => !(error instanceof ApiError) || error.status >= 500;

const esDeFichaVieja = (error: unknown) =>
  error instanceof ApiError && error.problem?.codigo !== undefined && ERRORES_DE_FICHA_VIEJA.has(error.problem.codigo);

function mensajeDeError(error: unknown): string {
  if (quedoEnDuda(error)) return MENSAJE_SIN_RESPUESTA;
  const precio = rechazoDePrecio(error);
  if (precio) return `${precio.mensaje} Actualizamos la ficha.`;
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
  if (codigo === "pago_por_revisar") return "Revisá el comprobante antes: confirmá o rechazá el pago.";
  if (error instanceof ApiError && error.problem?.title) return error.problem.title;
  return "No se pudo cambiar el estado. Intentá de nuevo.";
}

/** Errores que se corrigen dentro del diálogo abierto (motivo, cobro o garantías): el diálogo no se cierra. */
const ERRORES_DEL_DIALOGO = new Set([
  "motivo_requerido",
  "motivo_invalido",
  "cobro_requerido",
  "monto_invalido",
  "metodo_pago_invalido",
  "garantia_requerida",
  "garantia_invalida",
]);

const MENSAJE_GARANTIA = "Elegí la garantía de cada iPhone.";

const MENSAJES_DE_PAGO: Record<AccionDePago["tipo"], string> = {
  confirmar: "Pago confirmado.",
  rechazar: "Comprobante rechazado: el cliente puede subir otro.",
  registrar: "Pago registrado.",
  devolver: "Devolución registrada.",
};

const PAGO_YA_ESTABA: Record<AccionDePago["tipo"], string> = {
  confirmar: "El pago ya había quedado confirmado. No se guardó dos veces.",
  rechazar: "El comprobante ya había quedado rechazado. No se guardó dos veces.",
  registrar: "El pago ya había quedado registrado. No se guardó dos veces.",
  devolver: "La devolución ya había quedado registrada. No se guardó dos veces.",
};

/** La ficha ya muestra lo que pedía la acción. */
function yaEstabaHecha(pedido: PedidoPanel, accion: AccionDePago): boolean {
  if (accion.tipo === "registrar") return pedido.estadoDePago === "pagado";
  if (accion.tipo === "devolver") return pedido.estadoDePago === "devuelto";
  const revisado = pedido.comprobantes.find((c) => c.id === accion.comprobanteId)?.estado;
  return revisado === (accion.tipo === "confirmar" ? "aceptado" : "rechazado");
}

const MENSAJE_MOTIVO_DEL_RECHAZO = `Escribí el motivo del rechazo (entre ${MOTIVO.min} y ${MOTIVO.max} caracteres).`;
const MENSAJE_MEDIO = "Elegí el medio: transferencia, efectivo u otro.";

/** Como `ERRORES_DEL_DIALOGO`, en los diálogos de pago. */
const ERRORES_DEL_DIALOGO_DE_PAGO: Record<string, string> = {
  motivo_requerido: MENSAJE_MOTIVO_DEL_RECHAZO,
  motivo_invalido: MENSAJE_MOTIVO_DEL_RECHAZO,
  medio_invalido: MENSAJE_MEDIO,
};

/** El pedido cambió desde que se cargó la ficha: además del aviso, se vuelve a leer. */
const ERRORES_DE_FICHA_VIEJA = new Set([
  "precio_no_permitido",
  "transicion_invalida",
  "celular_no_reservado",
  "pago_por_revisar",
  "pago_no_informado",
  "comprobante_desactualizado",
  "pago_ya_registrado",
  "sin_devolucion_pendiente",
]);

function mensajeDeErrorDePago(error: unknown): string {
  if (error instanceof ApiError && error.status === 403) return "Tu rol no permite gestionar los pagos de los pedidos.";
  if (error instanceof ApiError && error.problem?.title) return error.problem.title;
  return "No se pudo guardar el cambio del pago. Intentá de nuevo.";
}

function enviarAccionDePago(token: string, id: string, accion: AccionDePago): Promise<PedidoPanel> {
  if (accion.tipo === "confirmar") return confirmarPago(token, id, accion.comprobanteId);
  if (accion.tipo === "rechazar") return rechazarComprobante(token, id, accion.comprobanteId, accion.motivo);
  if (accion.tipo === "registrar") return registrarPago(token, id, accion.medio);
  return registrarDevolucion(token, id);
}

/** Hasta cuándo puede subir otro comprobante después de un rechazo; `null` si no tiene límite (un preparado no vence). */
const plazoParaSubirOtro = (pedido: PedidoPanel) =>
  pedido.estado === "pendiente" ? fechaHoraDeArgentina(pedido.venceEn) : null;

function mensajeDeRechazo(pedido: PedidoPanel): string {
  if (iphonesSinApartar(pedido)) return "Comprobante rechazado. El cliente no puede subir otro.";
  const plazo = plazoParaSubirOtro(pedido);
  return `Comprobante rechazado: el cliente puede subir otro${plazo ? ` hasta el ${plazo}` : ""}.`;
}

/** El cliente no recibe avisos de la app: se le escribe con el motivo y el plazo. */
function linkParaAvisarElRechazo(pedido: PedidoPanel): string | null {
  const motivo = motivoDelRechazo(pedido);
  const plazo = plazoParaSubirOtro(pedido);
  const sinApartar = iphonesSinApartar(pedido);
  const comoSigue = sinApartar
    ? `${conMayuscula(nombrarSinApartar(pedido, sinApartar, "el iPhone"))} ya no ${sinApartar.cuales.length === 1 ? "está disponible" : "están disponibles"}, así que no hagas otra transferencia. Si querés, vemos otro equipo.`
    : `Podés subir otro${plazo ? ` hasta el ${plazo}` : ""} desde Mi cuenta, en Compras.`;
  return linkDeWhatsApp(
    `Hola ${pedido.cliente.nombre}, te escribimos de Punto iOS por tu pedido ${pedido.numero}: no pudimos confirmar el comprobante${
      motivo ? `: ${motivo}` : ""
    }. ${comoSigue}`,
    numeroWhatsapp(pedido.cliente.telefono),
  );
}

/** "por transferencia" solo si se pagó así: un pago en efectivo se devuelve de otra forma. */
const porTransferencia = (pedido: PedidoPanel) => (pedido.medioDePago === "transferencia" ? " por transferencia" : "");

/** Número de cada iPhone (por `celularId`) entre los que se llaman igual en el pedido; los de nombre único no están. */
function numerosDeIguales(celulares: PedidoPanel["celulares"]): Map<string, number> {
  const numeros = new Map<string, number>();
  for (const celular of celulares) {
    const iguales = celulares.filter((c) => nombreCompleto(c) === nombreCompleto(celular));
    if (iguales.length > 1) numeros.set(celular.celularId, iguales.indexOf(celular) + 1);
  }
  return numeros;
}

/** El iPhone que se dejó de apartar porque nadie revisó el comprobante: qué pasó y qué hay que hacer. */
function AvisoDelIphone({ pedido }: { pedido: PedidoPanel }) {
  const sinApartar = iphonesSinApartar(pedido);
  if (!sinApartar) return null;
  const { siguenEnVenta, cuales } = sinApartar;
  const uno = cuales.length === 1;
  const noEsta = `${conMayuscula(nombrarSinApartar(pedido, sinApartar, "ese iPhone"))} ya no ${uno ? "está disponible" : "están disponibles"}.`;
  const cuando = pedido.celularesLiberadosEn ? `El ${fecha(pedido.celularesLiberadosEn)} ` : "";
  const dejo = `${uno ? "dejó de estar apartado" : "dejaron de estar apartados"} porque nadie había revisado el comprobante.`;
  const queHacer: Record<string, string> = {
    pagado: "Ofrecele otro o cancelá el pedido y devolvele la plata.",
    rechazado: "Ofrecele otro o cancelá el pedido. El cliente no puede subir otro comprobante.",
  };
  return (
    <div className="aviso-destacado" role="note" style={{ marginBottom: "1rem" }}>
      {pedido.estadoDePago === "informado" ? (
        <>
          <strong>{avisoDeIphone(pedido)}</strong>
          <br />
          {conMayuscula(cuando + dejo)}{" "}
          {siguenEnVenta
            ? `Confirmá o rechazá el pago: si ${uno ? "sigue" : "siguen"} en venta, se ${uno ? "aparta" : "apartan"} de nuevo para este pedido.`
            : `${noEsta} Si la plata entró, confirmá el pago igual: después ofrecele otro o cancelá el pedido y devolvele la plata.`}
        </>
      ) : (
        <>
          <strong>{noEsta}</strong> {queHacer[pedido.estadoDePago] ?? "Ofrecele otro o cancelá el pedido."}
        </>
      )}
    </div>
  );
}

/** Qué pasa al deshacer la entrega de un pedido. */
function AlDeshacerLaEntrega({ pedido }: { pedido: PedidoPanel }) {
  const iPhones = pedido.celulares.length;
  // Lo que se registró al entregar lleva la misma fecha: si es otra, el pago ya estaba confirmado de antes.
  const pagadoAntes = pedido.estadoDePago === "pagado" && pedido.pagadoEn !== null && pedido.pagadoEn !== pedido.entregadoEn;
  return (
    <>
      <li>
        Lo que cobraste al entregar sale de la cuenta, con la fecha de hoy.
        {pagadoAntes && " El pago, que ya estaba confirmado, sigue confirmado."}
      </li>
      <li>El pedido vuelve a &quot;{nombreDeEstadoPedido("preparado")}&quot;, con todo apartado otra vez.</li>
      {iPhones > 0 && <li>{iPhones === 1 ? "La garantía del iPhone queda anulada." : "Las garantías de los iPhones quedan anuladas."}</li>}
      <li>Al cliente no se le avisa.</li>
    </>
  );
}

/** Ficha de un pedido de la tienda: cliente, entrega, ítems, total, pago, fechas y las acciones según el estado. */
export function PedidoDetalle({ id }: { id: string }) {
  const { user } = useAuth();
  const me = useMe();
  const puedeGestionar = me.kind === "listo" && me.me.permisos.includes("pedidos.gestionar");
  const puedeVerCelulares = me.kind === "listo" && me.me.permisos.includes("celulares.ver");
  /** Sin él se entrega por el total del pedido. */
  const puedeDefinirPrecio = me.kind === "listo" && me.me.permisos.includes(PERMISO_DEFINIR_PRECIOS);
  const puedeDeshacer = me.kind === "listo" && me.me.permisos.includes(PERMISO_DESHACER_ENTREGAS);
  const puedeGuardar = usePuedeGuardar();
  const idMotivo = useId();
  const idMonto = useId();
  const idGarantia = useId();
  const cargarFoto = useFotosDePedido(id);

  const [recarga, setRecarga] = useState(0);
  const [datos, setDatos] = useState<Datos | null>(null);
  const [mensaje, setMensaje] = useState<string | null>(null);
  useAlSalir(() => setMensaje(null));
  const [error, setError] = useState<string | null>(null);
  const [enviando, setEnviando] = useState(false);
  const [confirmando, setConfirmando] = useState<Confirmando>(null);
  const [motivo, setMotivo] = useState("");
  const [errorMotivo, setErrorMotivo] = useState<string | null>(null);
  const [montoTexto, setMontoTexto] = useState("");
  const [metodo, setMetodo] = useState("");
  /** Monto distinto del total que se quiso cobrar: hay que tocar otra vez para confirmarlo. */
  const [montoPorConfirmar, setMontoPorConfirmar] = useState<number | null>(null);
  /** Garantía elegida para cada iPhone, por `celularId`; sin elegir, falta o está vacía. */
  const [garantias, setGarantias] = useState<Record<string, string>>({});
  /** Error del diálogo de entrega: el cobro o las garantías. */
  const [errorCobro, setErrorCobro] = useState<string | null>(null);
  const [dialogoDePago, setDialogoDePago] = useState<DialogoAbierto | null>(null);
  const [errorDePago, setErrorDePago] = useState<string | null>(null);
  /** Se está volviendo a leer la ficha: mientras tanto no se decide sobre lo que se ve. */
  const [recargando, setRecargando] = useState(false);
  /** Un intento se quedó sin respuesta: si al reintentar el servidor dice que el pedido cambió, pudo ser por ese. */
  const enDuda = useRef(false);

  useEffect(() => {
    if (!user) return;
    const controller = new AbortController();

    user
      .getIdToken()
      .then((t) => obtenerPedido(t, id, controller.signal))
      .then((pedido) => {
        setDatos({ kind: "listo", pedido });
        setRecargando(false);
      })
      .catch((e: unknown) => {
        if (controller.signal.aborted) return;
        setRecargando(false);
        if (e instanceof ApiError && e.status === 404) setDatos({ kind: "noEncontrado" });
        else if (e instanceof ApiError && e.status === 403) setDatos({ kind: "sinPermiso" });
        else setDatos(errorSinTapar<Datos>({ kind: "error" }));
      });

    return () => controller.abort();
  }, [user, id, recarga]);

  function recargar() {
    setRecargando(true);
    setRecarga((n) => n + 1);
  }

  /** Deja la ficha que devolvió el backend; si no vino completa, la vuelve a leer. */
  function actualizar(pedido: PedidoPanel | undefined) {
    if (pedido && Array.isArray(pedido.items) && pedido.cliente) setDatos({ kind: "listo", pedido });
    else recargar();
  }

  function limpiarAvisos() {
    setMensaje(null);
    setError(null);
    setErrorDePago(null);
  }

  function abrir(destino: EstadoDestino) {
    limpiarAvisos();
    if (destino === "preparado") {
      void cambiar("preparado");
      return;
    }
    setMotivo("");
    setErrorMotivo(null);
    // El cobro arranca con el total del pedido y, si ya está pagado, con el método de ese pago; si no, sin elegir.
    const actual = datos?.kind === "listo" ? datos.pedido : null;
    setMontoTexto(actual ? montoParaCampo(actual.total) : "");
    setMetodo(actual?.estadoDePago === "pagado" ? metodoDeCobroSugerido(actual.medioDePago) : "");
    setGarantias({});
    setErrorCobro(null);
    setMontoPorConfirmar(null);
    setConfirmando(destino);
  }

  /**
   * Lee cómo quedó el pedido si el rechazo puede deberse a un intento anterior sin respuesta que sí se guardó; si no,
   * `null`. Rechaza si no se pudo leer.
   */
  async function releerSiEstabaEnDuda(e: unknown): Promise<PedidoPanel | null> {
    if (!user || !enDuda.current || !esDeFichaVieja(e)) return null;
    const actual = await obtenerPedido(await user.getIdToken(), id);
    enDuda.current = false;
    setDatos({ kind: "listo", pedido: actual });
    return actual;
  }

  async function cambiar(destino: EstadoDestino, extra?: DatosDeCambio) {
    if (!user) return;
    setEnviando(true);
    try {
      const pedido = await cambiarEstadoDePedido(await user.getIdToken(), id, destino, extra);
      enDuda.current = false;
      setConfirmando(null);
      setMensaje(MENSAJES_OK[destino]);
      actualizar(pedido);
    } catch (rechazo) {
      let e: unknown = rechazo;
      let actual: PedidoPanel | null = null;
      try {
        actual = await releerSiEstabaEnDuda(rechazo);
      } catch (alLeer) {
        e = alLeer;
      }
      if (actual?.estado === destino) {
        setConfirmando(null);
        setMensaje(YA_ESTABA[destino]);
        return;
      }
      const sinRespuesta = quedoEnDuda(e);
      if (sinRespuesta) enDuda.current = true;
      const codigo = e instanceof ApiError ? e.problem?.codigo : undefined;
      if (destino !== "preparado" && (sinRespuesta || (codigo && ERRORES_DEL_DIALOGO.has(codigo)))) {
        // El diálogo sigue abierto, con lo elegido, para corregir o reintentar.
        if (destino === "entregado") setErrorCobro(mensajeDeError(e));
        else setErrorMotivo(mensajeDeError(e));
      } else {
        setConfirmando(null);
        setError(mensajeDeError(e));
        if (!actual && esDeFichaVieja(e)) recargar();
      }
    } finally {
      setEnviando(false);
    }
  }

  function abrirDialogoDePago(dialogo: DialogoAbierto) {
    limpiarAvisos();
    setDialogoDePago(dialogo);
  }

  /** Devuelve el error para corregir en el diálogo, que sigue abierto, o `null` si salió bien o el error va en la sección. */
  async function cambiarPago(accion: AccionDePago): Promise<string | null> {
    if (!user) return null;
    setEnviando(true);
    try {
      const pedido = await enviarAccionDePago(await user.getIdToken(), id, accion);
      enDuda.current = false;
      setDialogoDePago(null);
      const rechazado = accion.tipo === "rechazar" ? pedido : null;
      setMensaje(rechazado ? mensajeDeRechazo(rechazado) : MENSAJES_DE_PAGO[accion.tipo]);
      actualizar(pedido);
    } catch (rechazo) {
      let e: unknown = rechazo;
      let actual: PedidoPanel | null = null;
      try {
        actual = await releerSiEstabaEnDuda(rechazo);
      } catch (alLeer) {
        e = alLeer;
      }
      if (actual && yaEstabaHecha(actual, accion)) {
        setDialogoDePago(null);
        setMensaje(PAGO_YA_ESTABA[accion.tipo]);
        return null;
      }
      if (quedoEnDuda(e)) {
        enDuda.current = true;
        return MENSAJE_SIN_RESPUESTA;
      }
      const codigo = e instanceof ApiError ? e.problem?.codigo : undefined;
      if (codigo && ERRORES_DEL_DIALOGO_DE_PAGO[codigo]) return ERRORES_DEL_DIALOGO_DE_PAGO[codigo];
      setDialogoDePago(null);
      setErrorDePago(mensajeDeErrorDePago(e));
      if (!actual && esDeFichaVieja(e)) recargar();
    } finally {
      setEnviando(false);
    }
    return null;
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
    const monto = puedeDefinirPrecio ? parsearMonto(montoTexto) : pedido?.total;
    if (monto === undefined || Number.isNaN(monto) || monto <= 0) {
      setErrorCobro('Escribí el monto cobrado, mayor a cero, como "40.000" o "1.500,50".');
      return;
    }
    if (!metodo) {
      setErrorCobro("Elegí el método de pago.");
      return;
    }
    if (celulares.some((c) => !garantias[c.celularId])) {
      setErrorCobro(MENSAJE_GARANTIA);
      return;
    }
    setErrorCobro(null);
    if (pedido && monto !== pedido.total && monto !== montoPorConfirmar) {
      setMontoPorConfirmar(monto);
      return;
    }
    void cambiar("entregado", {
      cobro: { montoCobrado: monto, metodoPago: metodo },
      garantias:
        celulares.length > 0
          ? celulares.map(({ celularId }) => ({ celularId, garantia: garantias[celularId] }))
          : undefined,
    });
  }

  const pedido = datos?.kind === "listo" ? datos.pedido : null;
  const celulares = pedido?.celulares ?? [];
  const numeros = numerosDeIguales(celulares);
  const transiciones = pedido ? transicionesPosibles(pedido) : [];
  /** Los que quedan ocultos al cancelar: uno que ya no está apartado para este pedido no se toca. */
  const apartados = celulares.filter((c) => !c.situacion);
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
          No se pudo cargar el pedido. Fijate si hay internet y si la compu del local está prendida, y probá de nuevo.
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

          <AvisoDelIphone pedido={pedido} />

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
                      <EnlaceEnTexto href={whatsapp} target="_blank" rel="noopener noreferrer">
                        Escribir por WhatsApp
                      </EnlaceEnTexto>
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
                  {celulares.map((celular) => {
                    const equipo = (
                      <CelularDePedido celular={celular} cargarFoto={cargarFoto} numero={numeros.get(celular.celularId)} />
                    );
                    return (
                      <tr key={celular.celularId}>
                        <th scope="row" className="variante-nombre">
                          {puedeVerCelulares ? <EnlaceEnTexto href={`/celulares/${celular.celularId}`}>{equipo}</EnlaceEnTexto> : equipo}
                        </th>
                        <td className="num">{formatearMonto(celular.precio)}</td>
                        <td className="num">1</td>
                        <td className="num">{formatearMonto(celular.precio)}</td>
                      </tr>
                    );
                  })}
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

          <SeccionDePago
            pedido={pedido}
            puedeGestionar={puedeGestionar}
            bloqueado={enviando || recargando || confirmando !== null || dialogoDePago !== null || !puedeGuardar}
            titulo={tituloSinConexion(puedeGuardar)}
            error={errorDePago}
            dialogo={dialogoDePago}
            enviando={enviando}
            onAbrir={abrirDialogoDePago}
            onVolver={() => setDialogoDePago(null)}
            onEnviar={cambiarPago}
          />

          <section aria-label="Fechas" className="client-form">
            <h2 className="client-form-title">Fechas</h2>
            <dl className="detail-list">
              <div>
                <dt>Creado</dt>
                <dd>{fecha(pedido.creadoEn)}</dd>
              </div>
              {pedido.estado === "pendiente" && faltaPagar(pedido) && (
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

          {puedeDeshacer && (
            <DeshacerEntrega
              que="entrega"
              visto={pedido.estado === "entregado" ? pedido.entregadoEn : null}
              queVaAPasar={<AlDeshacerLaEntrega pedido={pedido} />}
              onEnviar={(t, d) => deshacerEntregaDePedido(t, id, d)}
              onHecha={(actualizado) => {
                limpiarAvisos();
                actualizar(actualizado);
                return "Entrega deshecha: el pedido quedó preparado, con todo apartado otra vez.";
              }}
              onRecargar={() => {
                limpiarAvisos();
                recargar();
              }}
            />
          )}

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
                      disabled={enviando || recargando || dialogoDePago !== null || !puedeGuardar}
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
                  textoConfirmar={montoPorConfirmar === null ? "Cobrar y entregar" : `Sí, cobrar ${formatearMonto(montoPorConfirmar)}`}
                  ocupado={enviando}
                  textoOcupado="Registrando el cobro y la venta…"
                  onConfirmar={confirmarEntrega}
                  onVolver={() => setConfirmando(null)}
                >
                  <p>
                    {celulares.length > 0
                      ? "Registra la venta, descuenta el stock, marca vendidos los iPhones y anota el cobro en la caja."
                      : "Registra la venta, descuenta el stock y anota el cobro en la caja."}
                  </p>
                  {puedeDefinirPrecio ? (
                    <CampoMonto
                      id={idMonto}
                      etiqueta="Monto cobrado"
                      valor={montoTexto}
                      requerido
                      deshabilitado={enviando}
                      onCambio={(v) => {
                        setErrorCobro(null);
                        setMontoPorConfirmar(null);
                        setMontoTexto(v);
                      }}
                    />
                  ) : (
                    <PrecioFijo
                      etiqueta="Monto cobrado"
                      monto={pedido.total}
                      nota={`Es el total del pedido. ${LO_CAMBIA_GESTION}`}
                    />
                  )}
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
                  {celulares.map((celular) => {
                    const { celularId } = celular;
                    const elegida = garantias[celularId] ?? "";
                    const numero = numeros.get(celularId);
                    return (
                      <div key={celularId} className="field">
                        <label htmlFor={`${idGarantia}-${celularId}`}>
                          Garantía de {nombreCompleto(celular)}
                          {numero !== undefined && ` (${numero})`}
                        </label>
                        <select
                          id={`${idGarantia}-${celularId}`}
                          style={{ minHeight: "2.75rem" }}
                          value={elegida}
                          required
                          disabled={enviando}
                          aria-invalid={errorCobro === MENSAJE_GARANTIA && !elegida ? true : undefined}
                          onChange={(e) => {
                            const garantia = e.target.value;
                            setErrorCobro(null);
                            setGarantias((g) => ({ ...g, [celularId]: garantia }));
                          }}
                        >
                          <option value="">Elegí la garantía</option>
                          {OPCIONES_DE_GARANTIA.map((g) => (
                            <option key={g.codigo} value={g.codigo}>
                              {g.nombre}
                            </option>
                          ))}
                        </select>
                      </div>
                    );
                  })}
                  {errorCobro && (
                    <p className="form-error" role="alert">
                      {errorCobro}
                    </p>
                  )}
                  {montoPorConfirmar !== null && !errorCobro && (
                    <p className="aviso-destacado" role="alert">
                      El pedido es de {formatearMonto(pedido.total)} y vas a cobrar {formatearMonto(montoPorConfirmar)}.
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
                  {apartados.length > 0 && (
                    <p>
                      {apartados.length === 1
                        ? "El iPhone queda oculto, fuera de la tienda, hasta que lo vuelvas a publicar desde su ficha."
                        : "Los iPhones quedan ocultos, fuera de la tienda, hasta que los vuelvas a publicar desde sus fichas."}
                    </p>
                  )}
                  {pedido.estadoDePago === "pagado" && (
                    <p>
                      El pago no se devuelve solo: devolvelo{porTransferencia(pedido)} y después tocá &quot;Marqué la
                      devolución&quot;.
                    </p>
                  )}
                  <div className="field">
                    <label htmlFor={idMotivo}>Motivo</label>
                    <textarea
                      id={idMotivo}
                      value={motivo}
                      maxLength={MOTIVO.max}
                      required
                      aria-invalid={errorMotivo && errorMotivo !== MENSAJE_SIN_RESPUESTA ? true : undefined}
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

function textoDeComprobante(comprobante: ComprobanteDto): string {
  if (comprobante.estado === "aceptado") return "Aceptado";
  if (comprobante.estado === "pendiente") return "En revisión";
  const motivo = comprobante.motivoRechazo?.trim();
  return motivo ? `Rechazado: ${motivo}` : "Rechazado";
}

/** El pago del pedido y sus comprobantes, el más nuevo primero, con las acciones según el estado del pago. */
function SeccionDePago({
  pedido,
  puedeGestionar,
  bloqueado,
  titulo,
  error,
  dialogo,
  enviando,
  onAbrir,
  onVolver,
  onEnviar,
}: {
  pedido: PedidoPanel;
  puedeGestionar: boolean;
  /** No se puede abrir un diálogo: hay otro abierto, algo en curso o no hay conexión. */
  bloqueado: boolean;
  titulo: string | undefined;
  error: string | null;
  dialogo: DialogoAbierto | null;
  enviando: boolean;
  onAbrir: (dialogo: DialogoAbierto) => void;
  onVolver: () => void;
  onEnviar: (accion: AccionDePago) => Promise<string | null>;
}) {
  // Entregar es cobrar: los pedidos entregados antes de que se guardara el pago figuran `sin_pagar`, pero se cobraron.
  const estado = pedido.estado === "entregado" && pedido.estadoDePago === "sin_pagar" ? "pagado" : pedido.estadoDePago;
  const porRevisar = estado === "informado" ? pedido.comprobantes.at(-1) : undefined;
  const puedeRegistrar = puedeGestionar && faltaPagar(pedido) && transicionesDePedido(pedido.estado).length > 0;
  const comprobantes = [...pedido.comprobantes].reverse();
  const avisarRechazo = puedeRegistrar && estado === "rechazado" ? linkParaAvisarElRechazo(pedido) : null;
  /** Comprobante sobre el que se está decidiendo: el diálogo va debajo de ese, aunque mientras tanto llegue otro. */
  const revisando = dialogo && "comprobanteId" in dialogo ? dialogo.comprobanteId : null;
  const abierto = dialogo && (
    <DialogoDePago pedido={pedido} dialogo={dialogo} enviando={enviando} onEnviar={onEnviar} onVolver={onVolver} />
  );

  const boton = (texto: string, destino: DialogoAbierto, secundario = false) => (
    <button
      type="button"
      className={secundario ? "btn btn-quiet cj-boton" : "btn cj-boton"}
      disabled={bloqueado}
      title={titulo}
      onClick={() => onAbrir(destino)}
    >
      {texto}
    </button>
  );

  return (
    <section aria-label="Pago" className="client-form">
      <h2 className="client-form-title">Pago</h2>
      <dl className="detail-list">
        <div>
          <dt>Forma de pago</dt>
          <dd>{pedido.formaDePago === "transferencia" ? "Transferencia" : "Coordinar por WhatsApp"}</dd>
        </div>
        <div>
          <dt>Estado del pago</dt>
          <dd>{estado === "sin_pagar" ? "Sin pagar" : <ChipDePago estado={estado} />}</dd>
        </div>
        {pedido.medioDePago && (
          <div>
            <dt>Medio</dt>
            <dd>{nombreDeMedioDePago(pedido.medioDePago)}</dd>
          </div>
        )}
        {pedido.pagadoEn && (
          <div>
            <dt>Pagado</dt>
            <dd>{fecha(pedido.pagadoEn)}</dd>
          </div>
        )}
        {pedido.devueltoEn && (
          <div>
            <dt>Devuelto</dt>
            <dd>{fecha(pedido.devueltoEn)}</dd>
          </div>
        )}
        {/* Quién y cuánto, pegado al comprobante: es lo que se compara con el banco. */}
        {porRevisar && (
          <div>
            <dt>Cliente</dt>
            <dd>{pedido.cliente.nombre}</dd>
          </div>
        )}
        <div>
          <dt>Monto</dt>
          <dd>
            <strong>{formatearMonto(pedido.total)}</strong>
          </dd>
        </div>
      </dl>

      {error && (
        <p className="form-error" role="alert">
          {error}
        </p>
      )}

      {comprobantes.length > 0 && (
        <>
          <h3 className="ficha-subtitulo">Comprobantes</h3>
          <ul className="history-list" aria-label="Comprobantes">
            {comprobantes.map((c) => (
              <ComprobanteDePedido key={c.id} pedidoId={pedido.id} comprobante={c}>
                {puedeGestionar && c === porRevisar && !revisando && (
                  <div className="form-actions" style={{ marginTop: "0.9rem" }}>
                    {boton("Confirmar pago", { tipo: "confirmar", comprobanteId: c.id })}
                    {boton("Rechazar comprobante", { tipo: "rechazar", comprobanteId: c.id }, true)}
                  </div>
                )}
                {c.id === revisando && abierto}
              </ComprobanteDePedido>
            ))}
          </ul>
        </>
      )}

      {puedeRegistrar && dialogo?.tipo !== "registrar" && (
        <div className="form-actions">
          {avisarRechazo && (
            <a href={avisarRechazo} target="_blank" rel="noopener noreferrer" className="btn cj-boton">
              Avisarle por WhatsApp
            </a>
          )}
          {boton("Marcar como pagado", { tipo: "registrar" }, avisarRechazo !== null)}
        </div>
      )}
      {puedeGestionar && estado === "a_devolver" && (
        <>
          <p className="dup-warning" role="note">
            Devolvé el pago{porTransferencia(pedido)} y después tocá &quot;Marqué la devolución&quot;.
          </p>
          {dialogo?.tipo !== "devolver" && (
            <div className="form-actions">{boton("Marqué la devolución", { tipo: "devolver" })}</div>
          )}
        </>
      )}
      {!revisando && abierto}
    </section>
  );
}

/** Fecha, estado (con el motivo del rechazo) y archivo de un comprobante; `children`: sus acciones. */
function ComprobanteDePedido({
  pedidoId,
  comprobante,
  children,
}: {
  pedidoId: string;
  comprobante: ComprobanteDto;
  children?: ReactNode;
}) {
  const { user } = useAuth();
  const { id } = comprobante;
  const cargar = useCallback(
    async (signal: AbortSignal) => {
      if (!user) throw new Error("Sin sesión");
      return obtenerComprobanteDePedido(await user.getIdToken(), pedidoId, id, signal);
    },
    [user, pedidoId, id],
  );
  return (
    <li className="history-item">
      <p className="history-head">
        <span>{fecha(comprobante.subidoEn)}</span>
        <span className="client-meta texto-largo"> · {textoDeComprobante(comprobante)}</span>
      </p>
      <VistaDeComprobante comprobante={comprobante} cargar={cargar} />
      {children}
    </li>
  );
}

/** El diálogo de cada acción sobre el pago. Se monta al abrirlo, así que el motivo y el medio arrancan vacíos. */
function DialogoDePago({
  pedido,
  dialogo,
  enviando,
  onEnviar,
  onVolver,
}: {
  pedido: PedidoPanel;
  dialogo: DialogoAbierto;
  enviando: boolean;
  onEnviar: (accion: AccionDePago) => Promise<string | null>;
  onVolver: () => void;
}) {
  const idMotivo = useId();
  const idMedio = useId();
  const [motivo, setMotivo] = useState("");
  const [medio, setMedio] = useState("");
  const [error, setError] = useState<string | null>(null);

  async function enviar(accion: AccionDePago) {
    setError(null);
    setError(await onEnviar(accion));
  }

  const aviso = error && (
    <p className="form-error" role="alert">
      {error}
    </p>
  );
  const sinApartar = iphonesSinApartar(pedido);
  const comunes = { ocupado: enviando, textoOcupado: "Guardando…", onVolver };

  if (dialogo.tipo === "confirmar") {
    return (
      <DialogoConfirmacion
        {...comunes}
        titulo={`¿Confirmás el pago de ${formatearMonto(pedido.total)}?`}
        textoConfirmar="Sí, confirmar el pago"
        onConfirmar={() => void enviar({ tipo: "confirmar", comprobanteId: dialogo.comprobanteId })}
      >
        <p>Revisá que la transferencia esté acreditada en la cuenta.</p>
        {sinApartar &&
          (sinApartar.siguenEnVenta ? (
            <p>Al confirmar, el iPhone se aparta de nuevo para este pedido si sigue en venta.</p>
          ) : (
            <p>El iPhone ya no está disponible: después vas a tener que ofrecerle otro o devolverle la plata.</p>
          ))}
        {aviso}
      </DialogoConfirmacion>
    );
  }

  if (dialogo.tipo === "rechazar") {
    return (
      <DialogoConfirmacion
        {...comunes}
        titulo="¿Rechazar el comprobante?"
        textoConfirmar="Sí, rechazar el comprobante"
        onConfirmar={() => {
          const texto = motivo.trim();
          if (texto.length < MOTIVO.min || texto.length > MOTIVO.max) setError(MENSAJE_MOTIVO_DEL_RECHAZO);
          else void enviar({ tipo: "rechazar", comprobanteId: dialogo.comprobanteId, motivo: texto });
        }}
      >
        <p>El cliente va a ver el motivo.</p>
        {sinApartar && !sinApartar.siguenEnVenta ? (
          <p>El iPhone ya no está disponible: no va a poder subir otro.</p>
        ) : (
          pedido.estado === "pendiente" && <p>Va a tener por lo menos 2 horas para subir otro.</p>
        )}
        <div className="field">
          <label htmlFor={idMotivo}>Motivo</label>
          <textarea
            id={idMotivo}
            value={motivo}
            maxLength={MOTIVO.max}
            required
            disabled={enviando}
            aria-invalid={error && error !== MENSAJE_SIN_RESPUESTA ? true : undefined}
            onChange={(e) => {
              setError(null);
              setMotivo(e.target.value);
            }}
          />
        </div>
        {aviso}
      </DialogoConfirmacion>
    );
  }

  if (dialogo.tipo === "registrar") {
    return (
      <DialogoConfirmacion
        {...comunes}
        titulo={`¿Marcar como pagado el pedido ${pedido.numero}?`}
        textoConfirmar="Marcar pagado"
        onConfirmar={() => {
          if (!medio) setError(MENSAJE_MEDIO);
          else void enviar({ tipo: "registrar", medio });
        }}
      >
        {sinApartar && <p>El iPhone ya no está disponible: marcalo solo si la plata ya entró.</p>}
        <div className="field">
          <label htmlFor={idMedio}>Medio</label>
          <select
            id={idMedio}
            style={{ minHeight: "2.75rem" }}
            value={medio}
            required
            disabled={enviando}
            aria-invalid={error && error !== MENSAJE_SIN_RESPUESTA ? true : undefined}
            onChange={(e) => {
              setError(null);
              setMedio(e.target.value);
            }}
          >
            <option value="">Elegí el medio</option>
            {MEDIOS_DE_PAGO.map((m) => (
              <option key={m.codigo} value={m.codigo}>
                {m.nombre}
              </option>
            ))}
          </select>
        </div>
        {aviso}
      </DialogoConfirmacion>
    );
  }

  return (
    <DialogoConfirmacion
      {...comunes}
      titulo="¿Ya devolviste el pago?"
      textoConfirmar="Sí, ya lo devolví"
      onConfirmar={() => void enviar({ tipo: "devolver" })}
    >
      {aviso}
    </DialogoConfirmacion>
  );
}
