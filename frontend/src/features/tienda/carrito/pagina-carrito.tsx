"use client";

import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { Suspense, useEffect, useId, useRef, useState, type FormEvent, type ReactNode } from "react";
import { useAuth } from "@/features/auth/auth-provider";
import { renovarSiConfirmo } from "@/features/auth/confirmar-email";
import { urlDeFoto } from "@/features/catalogo/api";
import { BotonWhatsApp } from "@/features/catalogo/boton-whatsapp";
import { detalleCorto, formatearPrecio, nombreCompleto, nombreDelEquipo } from "@/features/catalogo/equipo";
import { ErrorALaVista } from "@/features/catalogo/error-a-la-vista";
import { mensajeDeErrorDelPortal } from "@/features/portal/api";
import { formatearMonto } from "@/features/reparaciones/api";
import { ApiError } from "@/lib/api/client";
import { useAlSalir } from "@/lib/pantalla-conservada";
import { linkDeWhatsApp } from "@/lib/whatsapp";
import { urlDeFotoDeAccesorio } from "../api";
import {
  codigoDelError,
  crearPedido,
  obtenerMiPedido,
  obtenerOpcionesDePago,
  type CarritoDto,
  type CelularDeCarritoDto,
  type DatosDelPedido,
  type Entrega,
  type FormaDePago,
  type ItemCarritoDto,
  type OpcionesDePago,
  type PedidoDto,
} from "./api";
import { guardarBorradorDelPedido, leerBorradorDelPedido, olvidarBorradorDelPedido } from "./borrador-del-pedido";
import { MENSAJE_ERROR_CARRITO, useCarrito } from "./carrito-provider";
import { ConfirmarEmail } from "./confirmar-email";
import { CoordinarEntrega, debeCoordinarEntrega } from "./coordinar-entrega";
import { horasDeReserva, necesitaWhatsApp, OPCIONES_POR_DEFECTO, textoDeHoras } from "./pago";
import { PagoPorTransferencia } from "./pago-por-transferencia";

export const RUTA_INGRESAR_DESDE_CARRITO = `/ingresar?volver=${encodeURIComponent("/tienda/carrito")}`;
export const RUTA_MIS_COMPRAS = "/mi-cuenta?pestana=compras";
export const RUTA_MIS_DATOS = "/mi-cuenta?pestana=datos";

/** El pedido por pagar queda en la dirección: al recargar o volver de la app del banco siguen los datos para transferir. */
const rutaDelPedido = (id: string) => `/tienda/carrito?pedido=${encodeURIComponent(id)}`;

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

/** Página `/tienda/carrito`: productos, total, hacer el pedido, la confirmación y el pago (`?pedido=`, en un Suspense). */
export function PaginaCarrito() {
  const { user } = useAuth();
  return (
    <Suspense
      fallback={
        <>
          <h1 className="car-titulo">Tu carrito</h1>
          <CargandoCarrito />
        </>
      }
    >
      {/* Otra persona: empieza de cero, sin el pedido ni la dirección de envío de la anterior. */}
      <CarritoOPedido key={user?.uid} />
    </Suspense>
  );
}

function CargandoCarrito() {
  return (
    <p className="cat-aviso" role="status">
      Cargando tu carrito…
    </p>
  );
}

function CarritoOPedido() {
  const idEnLaDireccion = useSearchParams().get("pedido");
  const [idAnterior, setIdAnterior] = useState(idEnLaDireccion);
  const [pedido, setPedido] = useState<PedidoDto | null>(null);
  const [recienHecho, setRecienHecho] = useState(false);

  // Un pedido coordinado por WhatsApp no queda en la dirección: sin esto, al volver al carrito seguiría la confirmación
  // vieja en vez de lo que se agregó después. El de la dirección se vuelve a leer.
  useAlSalir(() => {
    setPedido(null);
    setRecienHecho(false);
  });

  // Se tocó el carrito del encabezado (o Atrás): el pedido salió de la dirección y se vuelve a ver el carrito.
  if (idEnLaDireccion !== idAnterior) {
    setIdAnterior(idEnLaDireccion);
    if (!idEnLaDireccion) setPedido(null);
  }

  function alCrear(creado: PedidoDto) {
    setRecienHecho(true);
    setPedido(creado);
    if (creado.formaDePago === "transferencia") window.history.replaceState(null, "", rutaDelPedido(creado.id));
  }

  if (pedido && (!idEnLaDireccion || idEnLaDireccion === pedido.id)) {
    return <ConfirmacionDePedido pedido={pedido} enfocar={recienHecho} onPedido={setPedido} />;
  }
  if (idEnLaDireccion) return <PedidoGuardado key={idEnLaDireccion} id={idEnLaDireccion} onPedido={setPedido} />;
  return <Carrito onCreado={alCrear} />;
}

function Carrito({ onCreado }: { onCreado: (pedido: PedidoDto) => void }) {
  const carrito = useCarrito();
  const { detalle } = carrito;
  // Acá y no en la lista: al quitar lo único que había, la lista se desmonta y, si falló, vuelve.
  const [error, setError] = useState<ErrorDeFila | null>(null);
  const filas =
    detalle.tipo === "listo"
      ? [...detalle.carrito.celulares.map((c) => c.celularId), ...detalle.carrito.items.map((i) => i.varianteId)]
      : [];
  let cuerpo: ReactNode;
  if (detalle.tipo === "cargando") {
    cuerpo = <CargandoCarrito />;
  } else if (detalle.tipo === "error") {
    cuerpo = (
      <div className="cat-aviso" role="alert">
        <p>No pudimos cargar tu carrito. Verificá tu conexión e intentá de nuevo.</p>
        <button type="button" className="btn" onClick={() => void carrito.recargar()}>
          Reintentar
        </button>
      </div>
    );
  } else if (detalle.carrito.items.length === 0 && detalle.carrito.celulares.length === 0) {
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
        <ListaDelCarrito
          carrito={detalle.carrito}
          actualizando={detalle.actualizando}
          error={error}
          onError={setError}
        />
        <aside className="car-resumen" aria-labelledby="car-titulo-resumen">
          <h2 id="car-titulo-resumen" className="car-resumen-titulo">
            Resumen
          </h2>
          <p className="car-total">
            <span>Total</span>
            <strong aria-live="polite">{formatearPrecio(detalle.carrito.total)}</strong>
          </p>
          <HacerPedido carrito={detalle.carrito} actualizando={detalle.actualizando} onCreado={onCreado} />
        </aside>
      </div>
    );
  }

  return (
    <>
      <h1 className="car-titulo">Tu carrito</h1>
      {/* Lo que falló ya no tiene fila (tampoco se pudo volver a leer el carrito). */}
      {error && !filas.includes(error.id) && (
        <ErrorALaVista className="car-error" role="alert">
          {error.mensaje}
        </ErrorALaVista>
      )}
      {cuerpo}
    </>
  );
}

/** No se pudo cambiar o quitar un producto; `id`: su variante o su celular. */
type ErrorDeFila = { id: string; mensaje: string };

function ListaDelCarrito({
  carrito,
  actualizando,
  error,
  onError,
}: {
  carrito: CarritoDto;
  actualizando: boolean;
  error: ErrorDeFila | null;
  onError: (error: ErrorDeFila | null) => void;
}) {
  const { cambiarCantidad, quitarCelular } = useCarrito();
  const errorDe = (id: string) => (error?.id === id ? error.mensaje : null);

  async function guardar(id: string, cambio: Promise<void>) {
    onError(null);
    try {
      await cambio;
    } catch (e) {
      onError({ id, mensaje: e instanceof Error ? e.message : MENSAJE_ERROR_CARRITO });
    }
  }

  return (
    <section className="car-items-seccion" aria-labelledby="car-titulo-items" aria-busy={actualizando || undefined}>
      <h2 id="car-titulo-items" className="sr-only">
        Productos
      </h2>
      <ul className="car-items">
        {carrito.celulares.map((celular) => (
          <FilaDeCelular
            key={celular.celularId}
            celular={celular}
            error={errorDe(celular.celularId)}
            onQuitar={() => void guardar(celular.celularId, quitarCelular(celular.celularId))}
          />
        ))}
        {carrito.items.map((item) => (
          <FilaDelCarrito
            key={item.varianteId}
            item={item}
            error={errorDe(item.varianteId)}
            onCantidad={(n) => void guardar(item.varianteId, cambiarCantidad(item.varianteId, n))}
          />
        ))}
      </ul>
    </section>
  );
}

/** Un iPhone: es una unidad única, así que no lleva cantidad y su precio es el subtotal. */
function FilaDeCelular({
  celular,
  error,
  onQuitar,
}: {
  celular: CelularDeCarritoDto;
  error: string | null;
  onQuitar: () => void;
}) {
  const disponible = celular.problema === null;
  // Vacíos si el equipo ya no se puede nombrar.
  const nombre = nombreDelEquipo(celular) || "iPhone no disponible";
  const detalle = detalleCorto(celular);

  return (
    <li className="car-item" data-problema={celular.problema ?? undefined}>
      <div className="car-item-foto">
        {celular.fotoId ? (
          // eslint-disable-next-line @next/next/no-img-element -- foto pública servida por el backend
          <img src={urlDeFoto(celular.celularId, celular.fotoId)} alt="" loading="lazy" />
        ) : null}
      </div>

      <div className="car-item-info">
        <p className="car-item-nombre">
          {disponible ? <Link href={`/equipos/${encodeURIComponent(celular.celularId)}`}>{nombre}</Link> : nombre}
        </p>
        {detalle && <p className="car-item-variante">{detalle}</p>}
        {!disponible && <p className="car-item-problema">Ya no está disponible: se vendió o se reservó</p>}
      </div>

      <div className="car-item-acciones">
        <button
          type="button"
          className="link-button car-quitar cj-boton"
          aria-label={`Quitar ${nombreCompleto(celular) || nombre}`}
          onClick={onQuitar}
        >
          Quitar
        </button>
        {error && <ErrorALaVista role="alert">{error}</ErrorALaVista>}
      </div>

      {disponible && <p className="car-item-subtotal">{formatearPrecio(celular.precio)}</p>}
    </li>
  );
}

function FilaDelCarrito({
  item,
  error,
  onCantidad,
}: {
  item: ItemCarritoDto;
  error: string | null;
  onCantidad: (cantidad: number) => void;
}) {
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
        {error && <ErrorALaVista role="alert">{error}</ErrorALaVista>}
      </div>

      {!bloqueado && <p className="car-item-subtotal">{formatearPrecio(item.subtotal)}</p>}
    </li>
  );
}

// ---------- Hacer el pedido ----------

type ErrorDelPedido = {
  mensaje: string;
  enlace?: { href: string; texto: string };
  /** iPhones que ya no están disponibles: hay que sacarlos del carrito para seguir. */
  sacar?: string[];
};

/** Para reservar un iPhone hace falta el email confirmado (403). */
const EMAIL_SIN_CONFIRMAR = "email_sin_confirmar";

const ERROR_AL_PEDIR = "No pudimos hacer el pedido. Verificá tu conexión e intentá de nuevo.";

const NOMBRE_DE_CAMPO: Record<string, string> = { nombre: "tu nombre", telefono: "tu teléfono" };

function listaEnCastellano(partes: string[]): string {
  return partes.length <= 1 ? (partes[0] ?? "") : `${partes.slice(0, -1).join(", ")} y ${partes[partes.length - 1]}`;
}

/** Qué decir ante cada error de `POST /mi-cuenta/pedidos`, y si hay que volver a leer el carrito. */
export function errorDelPedido(error: unknown): ErrorDelPedido & { recargar: boolean } {
  const codigo = codigoDelError(error);
  const problema = error instanceof ApiError && codigo ? error.problem : null;
  const titulo = typeof problema?.title === "string" && problema.title.trim() ? problema.title : ERROR_AL_PEDIR;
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
  if (codigo === "celulares_no_disponibles") {
    const celulares: unknown[] = Array.isArray(problema?.celulares) ? problema.celulares : [];
    const sacar = celulares
      .map((c) => (c as { celularId?: unknown } | null)?.celularId)
      .filter((id): id is string => typeof id === "string");
    return { mensaje: titulo, sacar, recargar: true };
  }
  if (codigo === "demasiados_celulares") {
    return { mensaje: titulo, enlace: { href: RUTA_MIS_COMPRAS, texto: "Ver mis compras" }, recargar: false };
  }
  if (codigo === "carrito_desactualizado") {
    return { mensaje: "Tu carrito cambió en otro dispositivo. Revisalo y confirmá de nuevo.", recargar: true };
  }
  // El tope por día lo explica el servidor (y ofrece WhatsApp): "probá en 1.320 minutos" no se entiende.
  if (codigo === "demasiados_pedidos_de_celulares") return { mensaje: titulo, recargar: false };
  if (error instanceof ApiError && error.status === 429) return { mensaje: mensajeDeErrorDelPortal(error), recargar: false };
  return { mensaje: titulo, recargar: false };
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
  const { sesion } = useCarrito();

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
  const { user } = useAuth();
  const { obtenerToken, cambiarCantidad, quitarCelular, recargar, vaciarTrasPedido } = useCarrito();
  /** Lo que quedó escrito en otra pestaña antes de ir a confirmar el email. */
  const [borrador] = useState(() => (user?.uid ? leerBorradorDelPedido(user.uid) : null));
  const [entrega, setEntrega] = useState<Entrega>(borrador?.entrega ?? "retiro");
  const [direccion, setDireccion] = useState(borrador?.direccion ?? "");
  const [nota, setNota] = useState(borrador?.nota ?? "");
  const [errorDireccion, setErrorDireccion] = useState<string | null>(null);
  /** `alSacar`: no se pudieron sacar los iPhones de `sacar`. */
  const [error, setError] = useState<(ErrorDelPedido & { alSacar?: boolean }) | null>(null);
  const [enviando, setEnviando] = useState(false);
  /** null mientras se cargan: sin saber cómo se puede pagar no se confirma. */
  const [opciones, setOpciones] = useState<OpcionesDePago | null>(null);
  const [versionOpciones, setVersionOpciones] = useState(0);
  const [pagoElegido, setPagoElegido] = useState<FormaDePago>(borrador?.pago ?? "transferencia");
  /**
   * `exigido`: el servidor pidió confirmar el email al reservar, aunque acá figure confirmado. `listo`: se confirmó recién
   * (Firebase cambia el mismo `user`, así que React no se entera).
   */
  const [emailConfirmado, setEmailConfirmado] = useState<"exigido" | "listo" | null>(null);
  const avisoDeEmail = useRef<HTMLParagraphElement>(null);
  const faltaConfirmarEmail =
    carrito.celulares.length > 0 &&
    user !== null &&
    (emailConfirmado === "exigido" || (emailConfirmado === null && user.emailVerified === false));
  const formaDePago: FormaDePago = opciones?.transferenciaDisponible ? pagoElegido : "whatsapp";
  const idDireccion = useId();
  const idNota = useId();
  const idErrorDireccion = useId();
  const hayBloqueantes = carrito.items.some(bloquea) || carrito.celulares.some((c) => c.problema !== null);
  const porSacar = (error?.sacar ?? []).filter((id) => carrito.celulares.some((c) => c.celularId === id));
  // Si ya los quitó desde la lista, "Sacalo del carrito para seguir" no va más.
  const errorVigente = error?.sacar?.length && porSacar.length === 0 && !error.alSacar ? null : error;

  // Si no se pueden leer, el pedido se hace igual y se coordina por WhatsApp.
  useEffect(() => {
    const control = new AbortController();
    obtenerToken()
      .then((token) => obtenerOpcionesDePago(token, control.signal))
      .then(
        (leidas) => {
          if (!control.signal.aborted) setOpciones(leidas);
        },
        () => {
          if (!control.signal.aborted) setOpciones(OPCIONES_POR_DEFECTO);
        },
      );
    return () => control.abort();
  }, [obtenerToken, versionOpciones]);

  // El enlace del correo abre el carrito en otra pestaña: lo escrito tiene que estar también allá.
  const uid = user?.uid;
  useEffect(() => {
    if (!faltaConfirmarEmail || !uid || (entrega === "retiro" && !direccion && !nota)) return;
    guardarBorradorDelPedido(uid, { entrega, direccion, nota, pago: pagoElegido });
  }, [faltaConfirmarEmail, uid, entrega, direccion, nota, pagoElegido]);

  useEffect(() => {
    if (emailConfirmado === "listo") avisoDeEmail.current?.focus();
  }, [emailConfirmado]);

  /** Con el email confirmado hace un rato, el token puede ser de antes: se renueva y se prueba una vez más. */
  async function pedir(datos: DatosDelPedido): Promise<PedidoDto> {
    try {
      return await crearPedido(await obtenerToken(), datos);
    } catch (e) {
      // Un 403 no reservó nada: volver a mandarlo no hace dos pedidos.
      if (codigoDelError(e) !== EMAIL_SIN_CONFIRMAR || !user || !(await renovarSiConfirmo(user).catch(() => false))) throw e;
      return crearPedido(await obtenerToken(), datos);
    }
  }

  async function confirmar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    if (enviando || actualizando || hayBloqueantes || !opciones) return;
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
      const pedido = await pedir({
        entrega,
        direccion: entrega === "envio" ? direccionLimpia : null,
        nota: nota.trim() || null,
        totalVisto: carrito.total,
        formaDePago,
        celularesVistos: carrito.celulares.map((c) => c.celularId),
      });
      olvidarBorradorDelPedido();
      vaciarTrasPedido();
      onCreado(pedido);
    } catch (e) {
      // Si acá figura confirmado y el servidor insiste, pedírselo otra vez no lleva a nada: se muestra lo que dice.
      if (codigoDelError(e) === EMAIL_SIN_CONFIRMAR && user?.emailVerified !== true && carrito.celulares.length > 0) {
        setEnviando(false);
        setEmailConfirmado("exigido");
        return;
      }
      const problema = errorDelPedido(e);
      setError(problema);
      setEnviando(false);
      if (codigoDelError(e) === "transferencia_no_disponible") {
        // El local quitó sus datos mientras tanto: queda WhatsApp y se vuelven a leer las opciones.
        setPagoElegido("whatsapp");
        setOpciones({ ...opciones, transferenciaDisponible: false });
        setVersionOpciones((n) => n + 1);
      }
      if (problema.recargar) await recargar();
    }
  }

  async function sacarDelCarrito(ids: string[]) {
    setError(null);
    try {
      await Promise.all(ids.map((id) => quitarCelular(id)));
    } catch (e) {
      setError({ mensaje: e instanceof Error ? e.message : MENSAJE_ERROR_CARRITO, sacar: ids, alSacar: true });
    }
  }

  if (faltaConfirmarEmail) {
    return (
      <ConfirmarEmail user={user} enfocar={emailConfirmado === "exigido"} onConfirmado={() => setEmailConfirmado("listo")} />
    );
  }

  return (
    <form className="car-form" onSubmit={confirmar} noValidate>
      {emailConfirmado === "listo" && (
        <p ref={avisoDeEmail} tabIndex={-1} className="car-nota car-nota-destacada" role="status">
          Listo, tu email está confirmado. Revisá los datos y confirmá el pedido.
        </p>
      )}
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

      {opciones?.transferenciaDisponible && (
        <fieldset className="car-entrega">
          <legend>Pago</legend>
          <label className="car-opcion">
            <input
              type="radio"
              name="pago"
              value="transferencia"
              checked={formaDePago === "transferencia"}
              onChange={() => setPagoElegido("transferencia")}
            />
            <span>
              Pagar por transferencia
              <span className="car-opcion-nota">Te mostramos los datos para transferir y subís el comprobante.</span>
            </span>
          </label>
          <label className="car-opcion">
            <input
              type="radio"
              name="pago"
              value="whatsapp"
              checked={formaDePago === "whatsapp"}
              onChange={() => setPagoElegido("whatsapp")}
            />
            <span>
              Coordinar por WhatsApp
              <span className="car-opcion-nota">Te escribimos para coordinar el pago y la entrega.</span>
            </span>
          </label>
        </fieldset>
      )}

      {opciones ? (
        <p className="car-nota">
          {formaDePago === "transferencia"
            ? `Reservamos el stock ${textoDeHoras(opciones.horasDeReserva)}: si no subís el comprobante antes, el pedido se cancela.`
            : `No se paga ahora: te escribimos para coordinar el pago y la entrega. Reservamos el stock ${textoDeHoras(opciones.horasDeReserva)}.`}
        </p>
      ) : (
        <p className="car-nota" role="status">
          Cargando las formas de pago…
        </p>
      )}

      {hayBloqueantes && (
        <p className="car-nota car-nota-destacada">Quitá los productos que no están disponibles para seguir.</p>
      )}

      {errorVigente && (
        <div className={`form-error car-error${porSacar.length > 0 ? " cj-bloqueo" : ""}`} role="alert">
          <p>{errorVigente.mensaje}</p>
          {errorVigente.enlace && (
            <Link href={errorVigente.enlace.href} className="car-error-enlace">
              {errorVigente.enlace.texto}
            </Link>
          )}
          {porSacar.length > 0 && (
            <button type="button" className="btn btn-quiet cj-boton" onClick={() => void sacarDelCarrito(porSacar)}>
              Sacar del carrito
            </button>
          )}
        </div>
      )}

      <button
        type="submit"
        className="btn car-confirmar"
        disabled={enviando || actualizando || hayBloqueantes || !opciones}
      >
        {enviando ? "Confirmando…" : opciones ? "Confirmar pedido" : "Cargando…"}
      </button>
    </form>
  );
}

// ---------- Confirmación y pago ----------

/** El pedido de `?pedido=`: se vuelve a leer de la cuenta (se recargó la página o se volvió a entrar). */
function PedidoGuardado({ id, onPedido }: { id: string; onPedido: (pedido: PedidoDto) => void }) {
  const { sesion, recargarSesion, obtenerToken } = useCarrito();
  const [estado, setEstado] = useState<"cargando" | "error" | "inexistente">("cargando");
  const [intento, setIntento] = useState(0);

  useEffect(() => {
    if (sesion !== "cliente") return;
    const control = new AbortController();
    obtenerToken()
      .then((token) => obtenerMiPedido(token, id, control.signal))
      .then(
        (pedido) => {
          if (!control.signal.aborted) onPedido(pedido);
        },
        (e: unknown) => {
          if (!control.signal.aborted) setEstado(e instanceof ApiError && e.status === 404 ? "inexistente" : "error");
        },
      );
    return () => control.abort();
  }, [sesion, obtenerToken, id, intento, onPedido]);

  if (sesion === "sin-sesion") {
    return (
      <div className="cat-aviso">
        <p>Para ver tu pedido ingresá a tu cuenta.</p>
        <Link href={`/ingresar?volver=${encodeURIComponent(rutaDelPedido(id))}`} className="btn cj-boton">
          Ingresar
        </Link>
      </div>
    );
  }
  if (sesion === "personal" || estado === "inexistente") {
    return (
      <div className="cat-aviso">
        <p role="alert">No encontramos ese pedido.</p>
        <Link href={RUTA_MIS_COMPRAS} className="btn cj-boton">
          Ver mis compras
        </Link>
      </div>
    );
  }
  if (sesion === "error" || estado === "error") {
    return (
      <div className="cat-aviso" role="alert">
        <p>No pudimos cargar tu pedido. Verificá tu conexión e intentá de nuevo.</p>
        <button
          type="button"
          className="btn cj-boton"
          onClick={() => {
            if (sesion === "error") return recargarSesion();
            setEstado("cargando");
            setIntento((n) => n + 1);
          }}
        >
          Reintentar
        </button>
      </div>
    );
  }
  return (
    <p className="cat-aviso" role="status">
      Cargando tu pedido…
    </p>
  );
}

function ConfirmacionDePedido({
  pedido,
  enfocar,
  onPedido,
}: {
  pedido: PedidoDto;
  /** Recién hecho: el foco va al título. Al volver a entrar no se mueve. */
  enfocar: boolean;
  onPedido: (pedido: PedidoDto) => void;
}) {
  const { obtenerToken } = useCarrito();
  const titulo = useRef<HTMLHeadingElement>(null);
  const porTransferencia = pedido.formaDePago === "transferencia";
  const coordina = debeCoordinarEntrega(pedido);
  // Coordinar la entrega o la pantalla de pago (cuando no se puede transferir) ya ofrecen WhatsApp: no se repite abajo.
  const whatsapp =
    coordina || (porTransferencia && necesitaWhatsApp(pedido)) ? null : linkDeWhatsApp(mensajeDelPedido(pedido.numero));

  useEffect(() => {
    if (enfocar) titulo.current?.focus();
  }, [enfocar]);

  return (
    <section className="cat-aviso car-confirmacion" aria-labelledby="car-titulo-confirmacion">
      <h1 id="car-titulo-confirmacion" ref={titulo} tabIndex={-1} className="cat-aviso-titulo car-confirmacion-titulo">
        {pedido.estado === "cancelado" ? "Pedido" : "Recibimos tu pedido"} {pedido.numero}
      </h1>
      {coordina && <CoordinarEntrega pedido={pedido} />}
      <p className="car-confirmacion-total">
        Total <strong>{porTransferencia ? formatearMonto(pedido.total) : formatearPrecio(pedido.total)}</strong>
      </p>
      {porTransferencia ? (
        <PagoPorTransferencia pedido={pedido} obtenerToken={obtenerToken} onPedido={onPedido} />
      ) : (
        // Ya pagado no hay pago que coordinar ni reserva que venza: lo que sigue está arriba.
        !coordina && (
          <div className="car-confirmacion-pasos">
            <h2 className="car-confirmacion-subtitulo">Qué sigue</h2>
            <p>
              Te escribimos por WhatsApp para coordinar el pago y la entrega
              {pedido.entrega === "envio" ? ", y el costo del envío" : ""}. Reservamos el stock{" "}
              {textoDeHoras(horasDeReserva(pedido))}.
            </p>
          </div>
        )
      )}
      <div className="car-confirmacion-acciones">
        {whatsapp && (
          <BotonWhatsApp
            href={whatsapp}
            texto="Escribinos por WhatsApp"
            etiqueta={`Escribinos por WhatsApp por el pedido ${pedido.numero}`}
            grande
          />
        )}
        <Link href={RUTA_MIS_COMPRAS} className="btn btn-quiet cj-boton">
          Ver mis compras
        </Link>
      </div>
    </section>
  );
}
