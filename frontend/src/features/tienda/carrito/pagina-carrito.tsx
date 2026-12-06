"use client";

import Link from "next/link";
import { useEffect, useId, useRef, useState, type FormEvent, type ReactNode } from "react";
import { BotonWhatsApp } from "@/features/catalogo/boton-whatsapp";
import { formatearPrecio } from "@/features/catalogo/equipo";
import { mensajeDeErrorDelPortal } from "@/features/portal/api";
import { ApiError } from "@/lib/api/client";
import { linkDeWhatsApp } from "@/lib/whatsapp";
import { urlDeFotoDeAccesorio } from "../api";
import { codigoDelError, crearPedido, type CarritoDto, type ItemCarritoDto, type PedidoDto } from "./api";
import { useCarrito } from "./carrito-provider";

export const RUTA_INGRESAR_DESDE_CARRITO = `/ingresar?volver=${encodeURIComponent("/tienda/carrito")}`;
export const RUTA_MIS_COMPRAS = "/mi-cuenta?pestana=compras";
export const RUTA_MIS_DATOS = "/mi-cuenta?pestana=datos";

export const DIRECCION = { min: 5, max: 200 } as const;
export const NOTA_MAX = 500;

/** "Hola, hice el pedido PED-000012." */
export function mensajeDelPedido(numero: string): string {
  return `Hola, hice el pedido ${numero}.`;
}

/** Nombre de la fila para los botones repetidos: "Funda de silicona MagSafe (iPhone 15 · Lila)". */
export function nombreDeItem(item: Pick<ItemCarritoDto, "productoNombre" | "varianteNombre">): string {
  const producto = item.productoNombre.trim();
  const variante = item.varianteNombre.trim();
  if (!producto) return "producto no disponible";
  return variante ? `${producto} (${variante})` : producto;
}

const bloquea = (item: ItemCarritoDto) => item.problema === "sin_stock" || item.problema === "no_disponible";

function textoDelProblema(item: ItemCarritoDto): string | null {
  if (item.problema === "no_disponible") return "Ya no está disponible";
  if (item.problema === "sin_stock") return "Sin stock";
  if (item.problema === "cantidad_reducida") return `Te dejamos ${item.cantidad}, es lo que hay`;
  return null;
}

/** Página `/tienda/carrito`: productos, total, hacer el pedido y la confirmación. */
export function PaginaCarrito() {
  const carrito = useCarrito();
  const [pedido, setPedido] = useState<PedidoDto | null>(null);

  if (pedido) return <ConfirmacionDePedido pedido={pedido} />;

  const { detalle } = carrito;
  let cuerpo: ReactNode;
  if (detalle.tipo === "cargando") {
    cuerpo = (
      <p className="cat-aviso" role="status">
        Cargando tu carrito…
      </p>
    );
  } else if (detalle.tipo === "error") {
    cuerpo = (
      <div className="cat-aviso" role="alert">
        <p>No pudimos cargar tu carrito. Verificá tu conexión e intentá de nuevo.</p>
        <button type="button" className="btn" onClick={() => void carrito.recargar()}>
          Reintentar
        </button>
      </div>
    );
  } else if (detalle.carrito.items.length === 0) {
    cuerpo = (
      <div className="cat-aviso">
        <h2 className="cat-aviso-titulo car-vacio-titulo">Tu carrito está vacío</h2>
        <Link href="/tienda" className="btn">
          Ver accesorios
        </Link>
      </div>
    );
  } else {
    cuerpo = (
      <div className="car-layout">
        <ListaDelCarrito carrito={detalle.carrito} actualizando={detalle.actualizando} />
        <aside className="car-resumen" aria-labelledby="car-titulo-resumen">
          <h2 id="car-titulo-resumen" className="car-resumen-titulo">
            Resumen
          </h2>
          <p className="car-total">
            <span>Total</span>
            <strong aria-live="polite">{formatearPrecio(detalle.carrito.total)}</strong>
          </p>
          <HacerPedido carrito={detalle.carrito} actualizando={detalle.actualizando} onCreado={setPedido} />
        </aside>
      </div>
    );
  }

  return (
    <>
      <h1 className="car-titulo">Tu carrito</h1>
      {cuerpo}
    </>
  );
}

function ListaDelCarrito({ carrito, actualizando }: { carrito: CarritoDto; actualizando: boolean }) {
  const { cambiarCantidad } = useCarrito();
  const [error, setError] = useState<string | null>(null);

  async function cambiar(varianteId: string, cantidad: number) {
    setError(null);
    try {
      await cambiarCantidad(varianteId, cantidad);
    } catch (e) {
      setError(e instanceof Error ? e.message : "No pudimos actualizar el carrito.");
    }
  }

  return (
    <section className="car-items-seccion" aria-labelledby="car-titulo-items" aria-busy={actualizando || undefined}>
      <h2 id="car-titulo-items" className="sr-only">
        Productos
      </h2>
      {error && (
        <p className="form-error car-error" role="alert">
          {error}
        </p>
      )}
      <ul className="car-items">
        {carrito.items.map((item) => (
          <FilaDelCarrito key={item.varianteId} item={item} onCantidad={(n) => void cambiar(item.varianteId, n)} />
        ))}
      </ul>
    </section>
  );
}

function FilaDelCarrito({ item, onCantidad }: { item: ItemCarritoDto; onCantidad: (cantidad: number) => void }) {
  const idCantidad = useId();
  const nombre = nombreDeItem(item);
  const problema = textoDelProblema(item);
  const bloqueado = bloquea(item);
  const maximo = Math.min(10, Math.max(item.cantidadMaxima, item.cantidad, 1));

  return (
    <li className="car-item" data-problema={item.problema ?? undefined}>
      <div className="car-item-foto">
        {item.fotoId ? (
          // eslint-disable-next-line @next/next/no-img-element -- foto pública servida por el backend
          <img src={urlDeFotoDeAccesorio(item.productoId, item.fotoId)} alt="" loading="lazy" />
        ) : null}
      </div>

      <div className="car-item-info">
        <p className="car-item-nombre">
          {item.productoNombre && item.problema !== "no_disponible" ? (
            <Link href={`/tienda/${encodeURIComponent(item.productoId)}`}>{item.productoNombre}</Link>
          ) : (
            item.productoNombre || "Producto no disponible"
          )}
        </p>
        {item.varianteNombre && <p className="car-item-variante">{item.varianteNombre}</p>}
        {!bloqueado && <p className="car-item-precio">{formatearPrecio(item.precio)} c/u</p>}
        {problema && <p className="car-item-problema">{problema}</p>}
      </div>

      <div className="car-item-acciones">
        {!bloqueado && (
          <div className="car-cantidad">
            <label htmlFor={idCantidad}>Cantidad</label>
            <select
              id={idCantidad}
              aria-label={`Cantidad de ${nombre}`}
              value={item.cantidad}
              onChange={(e) => onCantidad(Number(e.target.value))}
            >
              {Array.from({ length: maximo }, (_, i) => i + 1).map((n) => (
                <option key={n} value={n}>
                  {n}
                </option>
              ))}
            </select>
          </div>
        )}
        <button
          type="button"
          className="link-button car-quitar"
          aria-label={`Quitar ${nombre}`}
          onClick={() => onCantidad(0)}
        >
          Quitar
        </button>
      </div>

      {!bloqueado && <p className="car-item-subtotal">{formatearPrecio(item.subtotal)}</p>}
    </li>
  );
}

// ---------- Hacer el pedido ----------

type ErrorDelPedido = { mensaje: string; enlace?: { href: string; texto: string } };

const NOMBRE_DE_CAMPO: Record<string, string> = { nombre: "tu nombre", telefono: "tu teléfono" };

function listaEnCastellano(partes: string[]): string {
  return partes.length <= 1 ? (partes[0] ?? "") : `${partes.slice(0, -1).join(", ")} y ${partes[partes.length - 1]}`;
}

/** Qué decir ante cada error de `POST /mi-cuenta/pedidos`, y si hay que volver a leer el carrito. */
export function errorDelPedido(error: unknown): ErrorDelPedido & { recargar: boolean } {
  const codigo = codigoDelError(error);
  if (codigo === "perfil_incompleto") {
    const campos = error instanceof ApiError && Array.isArray(error.problem?.campos) ? error.problem.campos : [];
    const faltan = campos.map((c) => NOMBRE_DE_CAMPO[String(c)] ?? null).filter((c): c is string => c !== null);
    return {
      mensaje: `Para hacer el pedido necesitamos ${listaEnCastellano(faltan.length > 0 ? faltan : ["tu nombre", "tu teléfono"])}.`,
      enlace: { href: RUTA_MIS_DATOS, texto: "Completar mis datos" },
      recargar: false,
    };
  }
  if (codigo === "precios_cambiaron") {
    return { mensaje: "Cambiaron algunos precios. Revisá el total y confirmá de nuevo.", recargar: true };
  }
  if (codigo === "sin_stock_suficiente") {
    return {
      mensaje: "Algunos productos ya no tienen stock suficiente. Actualizamos tu carrito: revisalo y confirmá de nuevo.",
      recargar: true,
    };
  }
  if (codigo === "carrito_vacio") return { mensaje: "Tu carrito está vacío.", recargar: true };
  if (codigo === "demasiados_pedidos") {
    return {
      mensaje: "Ya tenés 3 pedidos en curso. Cuando los entreguemos o los canceles vas a poder hacer otro.",
      enlace: { href: RUTA_MIS_COMPRAS, texto: "Ver mis compras" },
      recargar: false,
    };
  }
  if (error instanceof ApiError && error.status === 429) return { mensaje: mensajeDeErrorDelPortal(error), recargar: false };
  const titulo = error instanceof ApiError && codigo ? error.problem?.title : null;
  return {
    mensaje:
      typeof titulo === "string" && titulo.trim()
        ? titulo
        : "No pudimos hacer el pedido. Verificá tu conexión e intentá de nuevo.",
    recargar: false,
  };
}

function HacerPedido({
  carrito,
  actualizando,
  onCreado,
}: {
  carrito: CarritoDto;
  actualizando: boolean;
  onCreado: (pedido: PedidoDto) => void;
}) {
  const valor = useCarrito();
  const { sesion } = valor;

  let contenido: ReactNode;
  if (sesion === "cargando") {
    contenido = (
      <p className="car-nota" role="status">
        Verificando tu sesión…
      </p>
    );
  } else if (sesion === "sin-sesion") {
    contenido = (
      <>
        <p className="car-nota">Para hacer el pedido ingresá o creá tu cuenta.</p>
        <Link href={RUTA_INGRESAR_DESDE_CARRITO} className="btn car-accion">
          Ingresar o crear cuenta
        </Link>
      </>
    );
  } else if (sesion === "personal") {
    contenido = <p className="car-nota car-nota-destacada">Las cuentas del personal no hacen pedidos.</p>;
  } else if (sesion === "error") {
    contenido = (
      <>
        <p className="form-error" role="alert">
          No pudimos verificar tu cuenta. Probá de nuevo en unos minutos.
        </p>
        <button type="button" className="btn btn-quiet car-accion" onClick={valor.recargarSesion}>
          Reintentar
        </button>
      </>
    );
  } else {
    contenido = <FormularioDePedido carrito={carrito} actualizando={actualizando} onCreado={onCreado} />;
  }

  return (
    <section className="car-pedido" aria-labelledby="car-titulo-pedido">
      <h2 id="car-titulo-pedido" className="car-pedido-titulo">
        Hacer el pedido
      </h2>
      {contenido}
    </section>
  );
}

function FormularioDePedido({
  carrito,
  actualizando,
  onCreado,
}: {
  carrito: CarritoDto;
  actualizando: boolean;
  onCreado: (pedido: PedidoDto) => void;
}) {
  const { obtenerToken, cambiarCantidad, recargar, vaciarTrasPedido } = useCarrito();
  const [entrega, setEntrega] = useState<"retiro" | "envio">("retiro");
  const [direccion, setDireccion] = useState("");
  const [nota, setNota] = useState("");
  const [errorDireccion, setErrorDireccion] = useState<string | null>(null);
  const [error, setError] = useState<ErrorDelPedido | null>(null);
  const [enviando, setEnviando] = useState(false);
  const idDireccion = useId();
  const idNota = useId();
  const idErrorDireccion = useId();
  const hayBloqueantes = carrito.items.some(bloquea);

  async function confirmar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    if (enviando || actualizando || hayBloqueantes) return;
    const direccionLimpia = direccion.trim();
    if (entrega === "envio" && (direccionLimpia.length < DIRECCION.min || direccionLimpia.length > DIRECCION.max)) {
      setErrorDireccion(`Escribí la dirección de envío (entre ${DIRECCION.min} y ${DIRECCION.max} caracteres).`);
      return;
    }
    setErrorDireccion(null);
    setError(null);
    setEnviando(true);
    try {
      // Si el servidor bajó cantidades, primero se guardan las que se ven, para que el pedido sea lo que se muestra.
      const reducido = carrito.items.find((item) => item.problema === "cantidad_reducida");
      if (reducido) await cambiarCantidad(reducido.varianteId, reducido.cantidad);
      const token = await obtenerToken();
      const pedido = await crearPedido(token, {
        entrega,
        direccion: entrega === "envio" ? direccionLimpia : null,
        nota: nota.trim() || null,
        totalVisto: carrito.total,
      });
      vaciarTrasPedido();
      onCreado(pedido);
    } catch (e) {
      const problema = errorDelPedido(e);
      setError(problema);
      setEnviando(false);
      if (problema.recargar) await recargar();
    }
  }

  return (
    <form className="car-form" onSubmit={confirmar} noValidate>
      <fieldset className="car-entrega">
        <legend>Entrega</legend>
        <label className="car-opcion">
          <input
            type="radio"
            name="entrega"
            value="retiro"
            checked={entrega === "retiro"}
            onChange={() => setEntrega("retiro")}
          />
          <span>Retiro en el local</span>
        </label>
        <label className="car-opcion">
          <input
            type="radio"
            name="entrega"
            value="envio"
            checked={entrega === "envio"}
            onChange={() => setEntrega("envio")}
          />
          <span>
            Envío
            <span className="car-opcion-nota">El costo del envío lo coordinamos por WhatsApp.</span>
          </span>
        </label>
      </fieldset>

      {entrega === "envio" && (
        <div className="field">
          <label htmlFor={idDireccion}>Dirección de envío</label>
          <input
            id={idDireccion}
            name="direccion"
            autoComplete="street-address"
            maxLength={DIRECCION.max}
            value={direccion}
            onChange={(e) => setDireccion(e.target.value)}
            aria-invalid={errorDireccion ? true : undefined}
            aria-describedby={errorDireccion ? idErrorDireccion : undefined}
          />
          {errorDireccion && (
            <p id={idErrorDireccion} className="form-error">
              {errorDireccion}
            </p>
          )}
        </div>
      )}

      <div className="field">
        <label htmlFor={idNota}>Nota (opcional)</label>
        <textarea
          id={idNota}
          name="nota"
          rows={3}
          maxLength={NOTA_MAX}
          value={nota}
          onChange={(e) => setNota(e.target.value)}
        />
      </div>

      <p className="car-nota">
        No se paga ahora: te escribimos para coordinar el pago y la entrega. Reservamos el stock 48 horas.
      </p>

      {hayBloqueantes && (
        <p className="car-nota car-nota-destacada">Quitá los productos que no están disponibles para seguir.</p>
      )}

      {error && (
        <div className="form-error car-error" role="alert">
          <p>{error.mensaje}</p>
          {error.enlace && (
            <Link href={error.enlace.href} className="car-error-enlace">
              {error.enlace.texto}
            </Link>
          )}
        </div>
      )}

      <button type="submit" className="btn car-confirmar" disabled={enviando || actualizando || hayBloqueantes}>
        {enviando ? "Confirmando…" : "Confirmar pedido"}
      </button>
    </form>
  );
}

// ---------- Confirmación ----------

function ConfirmacionDePedido({ pedido }: { pedido: PedidoDto }) {
  const titulo = useRef<HTMLHeadingElement>(null);
  const whatsapp = linkDeWhatsApp(mensajeDelPedido(pedido.numero));

  useEffect(() => {
    titulo.current?.focus();
  }, []);

  return (
    <section className="cat-aviso car-confirmacion" aria-labelledby="car-titulo-confirmacion">
      <h1 id="car-titulo-confirmacion" ref={titulo} tabIndex={-1} className="cat-aviso-titulo car-confirmacion-titulo">
        Recibimos tu pedido {pedido.numero}
      </h1>
      <p className="car-confirmacion-total">
        Total <strong>{formatearPrecio(pedido.total)}</strong>
      </p>
      <div className="car-confirmacion-pasos">
        <h2 className="car-confirmacion-subtitulo">Qué sigue</h2>
        <p>
          Te escribimos por WhatsApp para coordinar el pago y la entrega
          {pedido.entrega === "envio" ? ", y el costo del envío" : ""}. Reservamos el stock 48 horas.
        </p>
      </div>
      <div className="car-confirmacion-acciones">
        {whatsapp && (
          <BotonWhatsApp
            href={whatsapp}
            texto="Escribinos por WhatsApp"
            etiqueta={`Escribinos por WhatsApp por el pedido ${pedido.numero}`}
          />
        )}
        <Link href={RUTA_MIS_COMPRAS} className="btn btn-quiet">
          Ver mis compras
        </Link>
      </div>
    </section>
  );
}
