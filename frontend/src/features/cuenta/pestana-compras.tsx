"use client";

import Link from "next/link";
import { useCallback, useEffect, useId, useRef, useState } from "react";
import { BotonWhatsApp } from "@/features/catalogo/boton-whatsapp";
import { formatearPrecio } from "@/features/catalogo/equipo";
import { ComentarioDe } from "@/features/comentarios/comentar";
import { EntradaSuelta } from "@/features/comentarios/entrada-suelta";
import {
  useFuenteDeLaCuenta,
  useMisComentarios,
  type ComentariosDelCliente,
  type Entrada,
} from "@/features/comentarios/use-mis-comentarios";
import { formatearMonto } from "@/features/reparaciones/api";
import {
  cancelarMiPedido,
  codigoDelError,
  listarMisPedidos,
  obtenerComprobante,
  obtenerFotoDeMiCelular,
  obtenerMiPedido,
  type CelularDePedidoDto,
  type ComprobanteDto,
  type PedidoDto,
  type PedidoResumenDto,
} from "@/features/tienda/carrito/api";
import { AvisoDeIphoneSinApartar } from "@/features/tienda/carrito/aviso-iphone-sin-apartar";
import { CelularDePedido } from "@/features/tienda/carrito/celular-de-pedido";
import { CoordinarEntrega, debeCoordinarEntrega } from "@/features/tienda/carrito/coordinar-entrega";
import { conMayuscula, iphonesSinApartar, nombrarSinApartar } from "@/features/tienda/carrito/iphone-sin-apartar";
import {
  faltaPagar,
  fechaHoraDeArgentina,
  necesitaWhatsApp,
} from "@/features/tienda/carrito/pago";
import { PagoPorTransferencia } from "@/features/tienda/carrito/pago-por-transferencia";
import { VistaDeComprobante } from "@/features/tienda/carrito/vista-de-comprobante";
import { linkDeWhatsApp } from "@/lib/whatsapp";
import { DialogoConfirmacion } from "./dialogo-confirmacion";

const NOMBRE_DE_ESTADO: Record<string, string> = {
  pendiente: "Pendiente",
  preparado: "Preparado",
  entregado: "Entregado",
  cancelado: "Cancelado",
};

export function textoDeEstadoDePedido(estado: string): string {
  return NOMBRE_DE_ESTADO[estado] ?? estado;
}

export function textoDeEntrega(entrega: string): string {
  return entrega === "envio" ? "Envío" : "Retiro en el local";
}

const NOMBRE_DE_ESTADO_DE_PAGO: Record<string, string> = {
  informado: "Pago informado",
  pagado: "Pagado",
  rechazado: "Comprobante rechazado",
  a_devolver: "Te lo devolvemos",
  devuelto: "Devuelto",
};

/** El texto del chip del pago; null si no hay nada que destacar (`sin_pagar`). */
export function textoDeEstadoDePago(estado: string): string | null {
  return NOMBRE_DE_ESTADO_DE_PAGO[estado] ?? null;
}

/**
 * El estado del pago en el detalle. Entregar es cobrar: los pedidos entregados antes de que se guardara el pago figuran
 * `sin_pagar`, pero se cobraron.
 */
function descripcionDelPago(pedido: Pick<PedidoDto, "estado" | "estadoDePago">): string {
  return textoDeEstadoDePago(pedido.estadoDePago) ?? (pedido.estado === "entregado" ? "Pagado" : "Sin pagar");
}

function textoDeDevolucion(pedido: Pick<PedidoDto, "estadoDePago" | "medioDePago" | "devueltoEn">): string | null {
  if (pedido.estadoDePago === "a_devolver") {
    const medio = pedido.medioDePago === "transferencia" ? " por transferencia" : "";
    return `Cancelamos el pedido: te devolvemos lo que pagaste${medio}.`;
  }
  if (pedido.estadoDePago !== "devuelto") return null;
  const cuando = fecha(pedido.devueltoEn);
  return cuando ? `Te devolvimos el pago el ${cuando}.` : "Te devolvimos el pago.";
}

function textoDeComprobante(comprobante: ComprobanteDto): string {
  if (comprobante.estado === "aceptado") return "Aceptado";
  if (comprobante.estado === "pendiente") return "En revisión";
  const motivo = comprobante.motivoRechazo?.trim();
  return motivo ? `Rechazado: ${motivo}` : "Rechazado";
}

const PAGO_EN_CURSO = "Ya nos informaste el pago: para cancelar el pedido escribinos por WhatsApp.";

/** La línea que explica el estado al cliente (S23.10). */
export function descripcionDeEstado(
  pedido: Pick<PedidoDto, "estado" | "entrega" | "canceladoPor" | "motivoCancelacion">,
): string | null {
  if (pedido.estado === "pendiente") return "Recibimos tu pedido";
  if (pedido.estado === "preparado") return pedido.entrega === "envio" ? "Listo para enviar" : "Listo para retirar";
  if (pedido.estado === "cancelado") {
    if (pedido.canceladoPor === "vencimiento") return "Venció la reserva";
    if (pedido.motivoCancelacion?.trim()) return `Motivo: ${pedido.motivoCancelacion.trim()}`;
    return pedido.canceladoPor === "cliente" ? "Lo cancelaste vos" : null;
  }
  return null;
}

const formatoFecha = new Intl.DateTimeFormat("es-AR", { dateStyle: "medium" });

function fecha(iso: string | null, conHora = false): string | null {
  if (!iso) return null;
  const valor = new Date(iso);
  if (Number.isNaN(valor.getTime())) return null;
  // Con hora va en la de Argentina, como el plazo para pagar: los dos se leen juntos.
  return conHora ? fechaHoraDeArgentina(iso) : formatoFecha.format(valor);
}

function textoDeUnidades(cantidad: number): string {
  return `${cantidad} ${cantidad === 1 ? "unidad" : "unidades"}`;
}

function ChipDeEstado({ estado }: { estado: string }) {
  return (
    <span className="estado-chip pedido-estado" data-estado={estado}>
      {textoDeEstadoDePedido(estado)}
    </span>
  );
}

function ChipDePago({ estado }: { estado: string }) {
  const texto = textoDeEstadoDePago(estado);
  if (!texto) return null;
  return (
    <span className="estado-chip pago-estado" data-estado={estado}>
      {texto}
    </span>
  );
}

/** Cómo pedir la foto de un iPhone del pedido, estable entre renders. */
function useFotosDelPedido(pedidoId: string, obtenerToken: () => Promise<string>) {
  return useCallback(
    async (celularId: string, signal: AbortSignal) =>
      obtenerFotoDeMiCelular(await obtenerToken(), pedidoId, celularId, signal),
    [obtenerToken, pedidoId],
  );
}

/** Los iPhones de un pedido en su fila de la lista, a todo el ancho. */
function CelularesDeLaFila({
  pedidoId,
  celulares,
  obtenerToken,
}: {
  pedidoId: string;
  celulares: CelularDePedidoDto[];
  obtenerToken: () => Promise<string>;
}) {
  const cargarFoto = useFotosDelPedido(pedidoId, obtenerToken);
  return (
    <span className="cuenta-compra-entrega" style={{ gridColumn: "1 / -1", display: "grid", gap: "0.5rem" }}>
      {celulares.map((celular) => (
        <CelularDePedido key={celular.celularId} celular={celular} cargarFoto={cargarFoto} />
      ))}
    </span>
  );
}

/** En la fila: el iPhone dejó de estar apartado porque nadie revisó el comprobante. */
function textoSinApartar(pedido: PedidoResumenDto): string | null {
  const sinApartar = iphonesSinApartar(pedido);
  if (!sinApartar) return null;
  const { siguenEnVenta, cuales } = sinApartar;
  const uno = cuales.length === 1;
  const quien = conMayuscula(nombrarSinApartar(pedido, sinApartar, siguenEnVenta ? "el iPhone" : "ese iPhone"));
  if (siguenEnVenta) return `${quien} ${uno ? "dejó de estar apartado" : "dejaron de estar apartados"}`;
  return `${quien} ya no ${uno ? "está disponible" : "están disponibles"}`;
}

/** Compras sin fila en "Tus pedidos", con lo que se puede comentar de cada una. */
function ComprasSueltas({
  titulo,
  mis,
  es,
}: {
  titulo: string;
  mis: ComentariosDelCliente | null;
  es: (entrada: Entrada) => boolean;
}) {
  const id = useId();
  const entradas = mis?.entradas.filter(es) ?? [];
  if (!mis || entradas.length === 0) return null;
  return (
    <section className="cuenta-compras com-sueltas" aria-labelledby={id}>
      <h2 id={id} className="cuenta-seccion-titulo">
        {titulo}
      </h2>
      <ul className="cuenta-compras-lista">
        {entradas.map((entrada) => (
          <EntradaSuelta key={entrada.clave} entrada={entrada} mis={mis} />
        ))}
      </ul>
    </section>
  );
}

const esDelLocal = (entrada: Entrada) => entrada.tipo === "venta" || entrada.tipo === "celular";

type EstadoLista =
  | { tipo: "cargando" }
  | { tipo: "error" }
  | { tipo: "listo"; pedidos: PedidoResumenDto[]; pagina: number; totalPaginas: number };

/** Pestaña "Compras" de Mi cuenta: los pedidos de la tienda, el más nuevo primero; al abrir uno, su detalle. */
export function PestanaCompras({ obtenerToken }: { obtenerToken: () => Promise<string> }) {
  const [lista, setLista] = useState<EstadoLista>({ tipo: "cargando" });
  const [intento, setIntento] = useState(0);
  const [cargandoMas, setCargandoMas] = useState(false);
  const [errorMas, setErrorMas] = useState(false);
  const [abierto, setAbierto] = useState<string | null>(null);
  const [volverA, setVolverA] = useState<string | null>(null);
  const mis = useMisComentarios(useFuenteDeLaCuenta(obtenerToken));

  useEffect(() => {
    const control = new AbortController();
    obtenerToken()
      .then((token) => listarMisPedidos(token, 1, control.signal))
      .then(
        (pagina) => {
          if (!control.signal.aborted) {
            setLista({ tipo: "listo", pedidos: pagina.items, pagina: pagina.page, totalPaginas: pagina.totalPages });
          }
        },
        () => {
          if (!control.signal.aborted) setLista({ tipo: "error" });
        },
      );
    return () => control.abort();
  }, [obtenerToken, intento]);

  // Al volver del detalle, el foco vuelve a la fila que se abrió.
  useEffect(() => {
    if (!abierto && volverA) document.getElementById(`cuenta-compra-${volverA}`)?.focus();
  }, [abierto, volverA]);

  async function verMas() {
    if (lista.tipo !== "listo" || cargandoMas) return;
    setCargandoMas(true);
    setErrorMas(false);
    try {
      const pagina = await listarMisPedidos(await obtenerToken(), lista.pagina + 1);
      setLista((previa) =>
        previa.tipo === "listo"
          ? {
              tipo: "listo",
              pedidos: [...previa.pedidos, ...pagina.items.filter((p) => !previa.pedidos.some((q) => q.id === p.id))],
              pagina: pagina.page,
              totalPaginas: pagina.totalPages,
            }
          : previa,
      );
    } catch {
      setErrorMas(true);
    } finally {
      setCargandoMas(false);
    }
  }

  /** El detalle cambió (se canceló, se informó el pago o se volvió a leer): la fila de la lista se actualiza sin volver a pedirla. */
  function actualizarResumen(pedido: PedidoDto) {
    setLista((previa) =>
      previa.tipo === "listo"
        ? {
            ...previa,
            pedidos: previa.pedidos.map((p) =>
              p.id === pedido.id
                ? {
                    ...p,
                    estado: pedido.estado,
                    formaDePago: pedido.formaDePago,
                    estadoDePago: pedido.estadoDePago,
                    celulares: pedido.celulares ?? p.celulares,
                    celularesLiberadosEn: pedido.celularesLiberadosEn,
                  }
                : p,
            ),
          }
        : previa,
    );
  }

  if (abierto) {
    return (
      <DetalleDeCompra
        id={abierto}
        obtenerToken={obtenerToken}
        onVolver={() => {
          setVolverA(abierto);
          setAbierto(null);
        }}
        onCambio={actualizarResumen}
      />
    );
  }

  if (lista.tipo === "cargando") {
    return (
      <p className="cuenta-texto" role="status">
        Cargando tus compras…
      </p>
    );
  }

  if (lista.tipo === "error") {
    return (
      <>
        <p className="form-error cuenta-error-carga" role="alert">
          No pudimos cargar tus compras. Verificá tu conexión e intentá de nuevo.
        </p>
        <p className="hero-actions">
          <button
            type="button"
            className="btn"
            onClick={() => {
              setLista({ tipo: "cargando" });
              setIntento((n) => n + 1);
            }}
          >
            Reintentar
          </button>
        </p>
      </>
    );
  }

  const comprasEnElLocal = <ComprasSueltas titulo="Compras en el local" mis={mis} es={esDelLocal} />;

  if (lista.pedidos.length === 0) {
    return (
      <>
        <div className="cuenta-vacio">
          <p className="cuenta-vacio-titulo">
            {mis?.entradas.some(esDelLocal) ? "Todavía no hiciste pedidos en la web." : "Todavía no hiciste compras."}
          </p>
          <p className="cuenta-texto">Cuando hagas un pedido en la tienda, lo vas a ver acá.</p>
          <Link href="/tienda" className="cuenta-enlace">
            Ver accesorios
          </Link>
        </div>
        {comprasEnElLocal}
      </>
    );
  }

  const pedidos = (
    <section className="cuenta-compras" aria-labelledby="cuenta-compras-titulo">
      <h2 id="cuenta-compras-titulo" className="cuenta-seccion-titulo">
        Tus pedidos
      </h2>
      <ul className="cuenta-compras-lista">
        {lista.pedidos.map((pedido) => (
          <li key={pedido.id}>
            <button
              type="button"
              id={`cuenta-compra-${pedido.id}`}
              className="cuenta-compra"
              onClick={() => {
                setVolverA(null);
                setAbierto(pedido.id);
              }}
            >
              <span className="cuenta-compra-principal">
                <span className="cuenta-compra-numero">{pedido.numero}</span>
                <span className="cuenta-compra-fecha">{fecha(pedido.creadoEn)}</span>
              </span>
              {/* Uno debajo del otro: en el celular no entran los dos al lado del número. */}
              <span style={{ display: "grid", justifyItems: "end", gap: "0.35rem" }}>
                <ChipDeEstado estado={pedido.estado} />
                <ChipDePago estado={pedido.estadoDePago} />
              </span>
              {pedido.celulares && pedido.celulares.length > 0 && (
                <CelularesDeLaFila pedidoId={pedido.id} celulares={pedido.celulares} obtenerToken={obtenerToken} />
              )}
              {textoSinApartar(pedido) && (
                <span className="cuenta-compra-entrega pedido-vence" style={{ gridColumn: "1 / -1" }} data-vencido>
                  {textoSinApartar(pedido)}
                </span>
              )}
              <span className="cuenta-compra-entrega">
                {textoDeEntrega(pedido.entrega)} · {textoDeUnidades(pedido.cantidadDeUnidades)}
              </span>
              <span className="cuenta-compra-total">{formatearPrecio(pedido.total)}</span>
            </button>
            <ComentarioDe mis={mis} es={(e) => e.tipo === "pedido" && e.id === pedido.id} />
          </li>
        ))}
      </ul>
      {lista.pagina < lista.totalPaginas && (
        <p className="hero-actions">
          <button type="button" className="btn btn-quiet" onClick={verMas} disabled={cargandoMas}>
            {cargandoMas ? "Cargando…" : "Ver más"}
          </button>
        </p>
      )}
      {errorMas && (
        <p className="form-error" role="alert">
          No pudimos cargar más compras. Probá de nuevo.
        </p>
      )}
    </section>
  );
  const faltanPaginas = lista.pagina < lista.totalPaginas;

  return (
    <>
      {pedidos}
      {/* Con todas las páginas a la vista, un pedido que no esté en la lista se puede comentar igual. */}
      {!faltanPaginas && (
        <ComprasSueltas
          titulo="Otros pedidos"
          mis={mis}
          es={(e) => e.tipo === "pedido" && !lista.pedidos.some((p) => p.id === e.id)}
        />
      )}
      {comprasEnElLocal}
    </>
  );
}

function ComprobanteDelPedido({
  pedidoId,
  comprobante,
  obtenerToken,
}: {
  pedidoId: string;
  comprobante: ComprobanteDto;
  obtenerToken: () => Promise<string>;
}) {
  const { id } = comprobante;
  const cargar = useCallback(
    async (signal: AbortSignal) => obtenerComprobante(await obtenerToken(), pedidoId, id, signal),
    [obtenerToken, pedidoId, id],
  );
  return (
    <li className="cuenta-compra-item" style={{ gridTemplateColumns: "minmax(0, 1fr) auto", alignItems: "center" }}>
      <span className="cuenta-compra-item-nombre">
        {fecha(comprobante.subidoEn, true)}
        <span className="cuenta-compra-item-variante">{textoDeComprobante(comprobante)}</span>
      </span>
      <VistaDeComprobante comprobante={comprobante} cargar={cargar} />
    </li>
  );
}

type EstadoDetalle = { tipo: "cargando" } | { tipo: "error"; noExiste: boolean } | { tipo: "listo"; pedido: PedidoDto };

function DetalleDeCompra({
  id,
  obtenerToken,
  onVolver,
  onCambio,
}: {
  id: string;
  obtenerToken: () => Promise<string>;
  onVolver: () => void;
  onCambio: (pedido: PedidoDto) => void;
}) {
  const [estado, setEstado] = useState<EstadoDetalle>({ tipo: "cargando" });
  const [intento, setIntento] = useState(0);
  const [confirmando, setConfirmando] = useState(false);
  const [cancelando, setCancelando] = useState(false);
  const [motivo, setMotivo] = useState("");
  const [error, setError] = useState<string | null>(null);
  /** Pedido coordinado por WhatsApp: el cliente eligió pagarlo por transferencia. */
  const [quiereTransferir, setQuiereTransferir] = useState(false);
  const titulo = useRef<HTMLHeadingElement>(null);
  const pantallaDePago = useRef<HTMLDivElement>(null);
  const idMotivo = useId();
  const idPago = useId();
  const cargarFoto = useFotosDelPedido(id, obtenerToken);
  const onCambioRef = useRef(onCambio);
  useEffect(() => {
    onCambioRef.current = onCambio;
  }, [onCambio]);

  useEffect(() => {
    const control = new AbortController();
    obtenerToken()
      .then((token) => obtenerMiPedido(token, id, control.signal))
      .then(
        (pedido) => {
          if (control.signal.aborted) return;
          setEstado({ tipo: "listo", pedido });
          onCambioRef.current(pedido);
        },
        (e: unknown) => {
          if (!control.signal.aborted) {
            setEstado({ tipo: "error", noExiste: codigoDelError(e) === "pedido_inexistente" });
          }
        },
      );
    return () => control.abort();
  }, [obtenerToken, id, intento]);

  const listo = estado.tipo === "listo";
  useEffect(() => {
    if (listo) titulo.current?.focus();
  }, [listo]);

  // Al desplegar los datos desaparece el botón que se tocó: el foco pasa al título de la pantalla de pago.
  useEffect(() => {
    if (quiereTransferir) pantallaDePago.current?.querySelector<HTMLElement>("h2")?.focus();
  }, [quiereTransferir]);

  function actualizar(pedido: PedidoDto) {
    setEstado({ tipo: "listo", pedido });
    onCambio(pedido);
  }

  async function cancelar() {
    if (estado.tipo !== "listo" || cancelando) return;
    setCancelando(true);
    setError(null);
    try {
      const pedido = await cancelarMiPedido(await obtenerToken(), estado.pedido.id, motivo.trim() || null);
      actualizar(pedido);
      setConfirmando(false);
      setMotivo("");
    } catch (e) {
      setConfirmando(false);
      const codigo = codigoDelError(e);
      if (codigo === "pago_en_curso") {
        setError(PAGO_EN_CURSO);
        setIntento((n) => n + 1);
      } else if (codigo === "transicion_invalida") {
        setError("Este pedido ya no se puede cancelar desde acá. Si necesitás cambiar algo, escribinos por WhatsApp.");
        setIntento((n) => n + 1);
      } else {
        setError("No pudimos cancelar el pedido. Verificá tu conexión e intentá de nuevo.");
      }
    } finally {
      setCancelando(false);
    }
  }

  const volver = (
    <button type="button" className="btn btn-quiet btn-small cj-boton cuenta-compra-volver" onClick={onVolver}>
      Volver a mis compras
    </button>
  );

  if (estado.tipo === "cargando") {
    return (
      <>
        {volver}
        <p className="cuenta-texto" role="status">
          Cargando el pedido…
        </p>
      </>
    );
  }

  if (estado.tipo === "error") {
    return (
      <>
        {volver}
        <p className="form-error cuenta-error-carga" role="alert">
          {estado.noExiste
            ? "No encontramos ese pedido."
            : "No pudimos cargar el pedido. Verificá tu conexión e intentá de nuevo."}
        </p>
        {!estado.noExiste && (
          <p className="hero-actions">
            <button
              type="button"
              className="btn"
              onClick={() => {
                setEstado({ tipo: "cargando" });
                setIntento((n) => n + 1);
              }}
            >
              Reintentar
            </button>
          </p>
        )}
      </>
    );
  }

  const { pedido } = estado;
  const descripcion = descripcionDeEstado(pedido);
  const devolucion = textoDeDevolucion(pedido);
  const porTransferencia = pedido.formaDePago === "transferencia";
  const pagoEnCurso = pedido.estadoDePago === "informado" || pedido.estadoDePago === "pagado";
  // Con un iPhone que ya no está apartado manda ese aviso: no se le pide pagar ni coordinar nada.
  const sinApartar = iphonesSinApartar(pedido);
  // La pantalla de pago sigue a la vista con el comprobante en revisión, y si venció o el local quitó sus datos.
  const muestraPago =
    !sinApartar &&
    pedido.estado !== "entregado" &&
    (porTransferencia || quiereTransferir) &&
    (pedido.estadoDePago === "informado" || Boolean(pedido.datosParaTransferir) || necesitaWhatsApp(pedido));
  const coordina = debeCoordinarEntrega(pedido);
  // Coordinar la entrega, el aviso del iPhone o la pantalla de pago (cuando no se puede transferir) ya ofrecen WhatsApp: no se
  // repite abajo.
  const whatsapp =
    coordina || sinApartar || (muestraPago && necesitaWhatsApp(pedido))
      ? null
      : linkDeWhatsApp(`Hola, te escribo por el pedido ${pedido.numero}.`);
  const explicaPagoEnCurso = pedido.estado === "pendiente" && pagoEnCurso;
  const fechas: [string, string | null][] = [
    ["Hecho", fecha(pedido.creadoEn, true)],
    ["Reserva hasta", pedido.estado === "pendiente" && faltaPagar(pedido) && !sinApartar ? fecha(pedido.venceEn, true) : null],
    ["Preparado", fecha(pedido.preparadoEn, true)],
    ["Entregado", fecha(pedido.entregadoEn, true)],
    ["Cancelado", fecha(pedido.canceladoEn, true)],
  ];

  return (
    <article className="cuenta-compra-detalle" aria-labelledby="cuenta-compra-titulo">
      {volver}
      <header className="cuenta-compra-cabecera">
        <h2 id="cuenta-compra-titulo" ref={titulo} tabIndex={-1} className="cuenta-seccion-titulo">
          Pedido {pedido.numero}
        </h2>
        <ChipDeEstado estado={pedido.estado} />
      </header>
      {descripcion && <p className="cuenta-compra-descripcion">{descripcion}</p>}
      {coordina && (
        <div className="cat-aviso cj-exito">
          <CoordinarEntrega pedido={pedido} />
        </div>
      )}
      {sinApartar && (
        <div className="cat-aviso cj-exito">
          <AvisoDeIphoneSinApartar pedido={pedido} sinApartar={sinApartar} />
        </div>
      )}

      <ul className="cuenta-compra-items" aria-label="Productos">
        {(pedido.celulares ?? []).map((celular) => (
          <li key={celular.celularId} className="cuenta-compra-item" style={{ alignItems: "center" }}>
            <CelularDePedido celular={celular} cargarFoto={cargarFoto} ampliable />
            <span className="cuenta-compra-item-cantidad">1 × {formatearPrecio(celular.precio)}</span>
            <span className="cuenta-compra-item-subtotal">{formatearPrecio(celular.precio)}</span>
          </li>
        ))}
        {pedido.items.map((item) => (
          <li key={item.varianteId} className="cuenta-compra-item">
            <span className="cuenta-compra-item-nombre">
              {item.productoNombre}
              {item.varianteNombre && <span className="cuenta-compra-item-variante">{item.varianteNombre}</span>}
            </span>
            <span className="cuenta-compra-item-cantidad">
              {item.cantidad} × {formatearPrecio(item.precioUnitario)}
            </span>
            <span className="cuenta-compra-item-subtotal">{formatearPrecio(item.subtotal)}</span>
          </li>
        ))}
        <li className="cuenta-compra-item cuenta-compra-item-total">
          <span>Total</span>
          <span className="cuenta-compra-item-subtotal">
            {porTransferencia || muestraPago ? formatearMonto(pedido.total) : formatearPrecio(pedido.total)}
          </span>
        </li>
      </ul>

      <dl className="cuenta-compra-datos">
        <div>
          <dt>Entrega</dt>
          <dd>
            {textoDeEntrega(pedido.entrega)}
            {pedido.entrega === "envio" && pedido.direccion ? `: ${pedido.direccion}` : ""}
          </dd>
        </div>
        {pedido.nota?.trim() ? (
          <div>
            <dt>Nota</dt>
            <dd>{pedido.nota}</dd>
          </div>
        ) : null}
        {fechas
          .filter((par): par is [string, string] => par[1] !== null)
          .map(([etiqueta, valor]) => (
            <div key={etiqueta}>
              <dt>{etiqueta}</dt>
              <dd>{valor}</dd>
            </div>
          ))}
      </dl>

      <section className="cuenta-compra-detalle" style={{ marginTop: "1.75rem" }} aria-labelledby={idPago}>
        <h3 id={idPago} className="cuenta-seccion-titulo">
          Pago
        </h3>
        <dl className="cuenta-compra-datos">
          <div>
            <dt>Forma de pago</dt>
            <dd>{porTransferencia ? "Transferencia" : "A coordinar por WhatsApp"}</dd>
          </div>
          <div>
            <dt>Estado del pago</dt>
            <dd>{descripcionDelPago(pedido)}</dd>
          </div>
        </dl>
        {devolucion && <p className="cuenta-compra-descripcion">{devolucion}</p>}
        {pedido.comprobantes.length > 0 && (
          <ul className="cuenta-compra-items" aria-label="Comprobantes">
            {pedido.comprobantes.map((comprobante) => (
              <ComprobanteDelPedido
                key={comprobante.id}
                pedidoId={pedido.id}
                comprobante={comprobante}
                obtenerToken={obtenerToken}
              />
            ))}
          </ul>
        )}
        {muestraPago ? (
          <div ref={pantallaDePago} style={{ marginTop: "1.25rem" }}>
            <PagoPorTransferencia pedido={pedido} obtenerToken={obtenerToken} onPedido={actualizar} />
          </div>
        ) : (
          pedido.datosParaTransferir && (
            <div className="cuenta-compra-acciones">
              <button type="button" className="btn btn-quiet cj-boton" onClick={() => setQuiereTransferir(true)}>
                Pagar por transferencia
              </button>
            </div>
          )
        )}
      </section>

      {explicaPagoEnCurso && (
        <p className="cuenta-compra-descripcion" style={{ marginTop: "1.5rem" }}>
          {PAGO_EN_CURSO}
        </p>
      )}
      {error && !(explicaPagoEnCurso && error === PAGO_EN_CURSO) && (
        <p className="form-error" role="alert">
          {error}
        </p>
      )}

      {confirmando ? (
        <DialogoConfirmacion
          titulo={`¿Cancelar el pedido ${pedido.numero}?`}
          textoConfirmar="Sí, cancelar el pedido"
          ocupado={cancelando}
          textoOcupado="Cancelando el pedido…"
          onConfirmar={cancelar}
          onVolver={() => setConfirmando(false)}
        >
          <p>Liberamos los productos que te reservamos.</p>
          <div className="field cuenta-compra-motivo">
            <label htmlFor={idMotivo}>Motivo (opcional)</label>
            <textarea
              id={idMotivo}
              rows={2}
              maxLength={200}
              value={motivo}
              onChange={(e) => setMotivo(e.target.value)}
            />
          </div>
        </DialogoConfirmacion>
      ) : (
        <div className="cuenta-compra-acciones">
          {whatsapp && (
            <BotonWhatsApp
              href={whatsapp}
              texto="Escribinos por WhatsApp"
              etiqueta={`Escribinos por WhatsApp por el pedido ${pedido.numero}`}
              grande
            />
          )}
          {pedido.estado === "pendiente" && !pagoEnCurso && (
            <button type="button" className="btn btn-quiet cj-boton" onClick={() => setConfirmando(true)}>
              Cancelar pedido
            </button>
          )}
        </div>
      )}
    </article>
  );
}
