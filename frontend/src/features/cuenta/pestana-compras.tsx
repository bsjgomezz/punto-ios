"use client";

import Link from "next/link";
import { useEffect, useId, useRef, useState } from "react";
import { BotonWhatsApp } from "@/features/catalogo/boton-whatsapp";
import { formatearPrecio } from "@/features/catalogo/equipo";
import {
  cancelarMiPedido,
  codigoDelError,
  listarMisPedidos,
  obtenerMiPedido,
  type PedidoDto,
  type PedidoResumenDto,
} from "@/features/tienda/carrito/api";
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

/** La línea que explica el estado al cliente (S23.10). */
export function descripcionDeEstado(
  pedido: Pick<PedidoDto, "estado" | "entrega" | "canceladoPor" | "motivoCancelacion">,
): string | null {
  if (pedido.estado === "pendiente") return "Recibimos tu pedido";
  if (pedido.estado === "preparado") return pedido.entrega === "envio" ? "Listo para enviar" : "Listo para retirar";
  if (pedido.estado === "cancelado") {
    if (pedido.canceladoPor === "vencimiento") return "Venció la reserva de 48 horas";
    if (pedido.motivoCancelacion?.trim()) return `Motivo: ${pedido.motivoCancelacion.trim()}`;
    return pedido.canceladoPor === "cliente" ? "Lo cancelaste vos" : null;
  }
  return null;
}

const formatoFecha = new Intl.DateTimeFormat("es-AR", { dateStyle: "medium" });
const formatoFechaHora = new Intl.DateTimeFormat("es-AR", { dateStyle: "medium", timeStyle: "short" });

function fecha(iso: string | null, conHora = false): string | null {
  if (!iso) return null;
  const valor = new Date(iso);
  if (Number.isNaN(valor.getTime())) return null;
  return (conHora ? formatoFechaHora : formatoFecha).format(valor);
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

  /** El detalle cambió (p. ej. se canceló): la fila de la lista se actualiza sin volver a pedirla. */
  function actualizarResumen(pedido: PedidoDto) {
    setLista((previa) =>
      previa.tipo === "listo"
        ? { ...previa, pedidos: previa.pedidos.map((p) => (p.id === pedido.id ? { ...p, estado: pedido.estado } : p)) }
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

  if (lista.pedidos.length === 0) {
    return (
      <div className="cuenta-vacio">
        <p className="cuenta-vacio-titulo">Todavía no hiciste compras.</p>
        <p className="cuenta-texto">Cuando hagas un pedido en la tienda, lo vas a ver acá.</p>
        <Link href="/tienda" className="cuenta-enlace">
          Ver accesorios
        </Link>
      </div>
    );
  }

  return (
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
              <ChipDeEstado estado={pedido.estado} />
              <span className="cuenta-compra-entrega">
                {textoDeEntrega(pedido.entrega)} · {textoDeUnidades(pedido.cantidadDeUnidades)}
              </span>
              <span className="cuenta-compra-total">{formatearPrecio(pedido.total)}</span>
            </button>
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
  const titulo = useRef<HTMLHeadingElement>(null);
  const idMotivo = useId();

  useEffect(() => {
    const control = new AbortController();
    obtenerToken()
      .then((token) => obtenerMiPedido(token, id, control.signal))
      .then(
        (pedido) => {
          if (!control.signal.aborted) setEstado({ tipo: "listo", pedido });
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

  async function cancelar() {
    if (estado.tipo !== "listo" || cancelando) return;
    setCancelando(true);
    setError(null);
    try {
      const pedido = await cancelarMiPedido(await obtenerToken(), estado.pedido.id, motivo.trim() || null);
      setEstado({ tipo: "listo", pedido });
      onCambio(pedido);
      setConfirmando(false);
      setMotivo("");
    } catch (e) {
      setConfirmando(false);
      if (codigoDelError(e) === "transicion_invalida") {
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
    <button type="button" className="btn btn-quiet btn-small cuenta-compra-volver" onClick={onVolver}>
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
  const whatsapp = linkDeWhatsApp(`Hola, te escribo por el pedido ${pedido.numero}.`);
  const fechas: [string, string | null][] = [
    ["Hecho", fecha(pedido.creadoEn, true)],
    ["Reserva hasta", pedido.estado === "pendiente" ? fecha(pedido.venceEn, true) : null],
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

      <ul className="cuenta-compra-items" aria-label="Productos">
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
          <span className="cuenta-compra-item-subtotal">{formatearPrecio(pedido.total)}</span>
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

      {error && (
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
            />
          )}
          {pedido.estado === "pendiente" && (
            <button type="button" className="btn btn-quiet" onClick={() => setConfirmando(true)}>
              Cancelar pedido
            </button>
          )}
        </div>
      )}
    </article>
  );
}
