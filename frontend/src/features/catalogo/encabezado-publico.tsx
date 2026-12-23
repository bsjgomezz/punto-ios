"use client";

import Link from "next/link";
import { useSyncExternalStore } from "react";
import { cambiarAnimaciones, useAnimaciones } from "@/lib/animaciones";
import { useSesion, type EstadoSesion } from "@/features/auth/use-sesion";
import {
  useCarritoOpcional,
  useUnidadesLocales,
} from "@/features/tienda/carrito/carrito-provider";

/** "Carrito, 1 unidad" / "Carrito, 3 unidades"; sin unidades (o sin saber cuántas), solo "Carrito". */
export function nombreDelCarrito(unidades: number | null): string {
  if (!unidades) return "Carrito";
  return `Carrito, ${unidades} ${unidades === 1 ? "unidad" : "unidades"}`;
}

/**
 * Encabezado de las páginas públicas: marca, accesos según el tipo de sesión y el carrito. En /tienda (con
 * `CarritoProvider`) la sesión y las unidades salen del proveedor; en el resto de las páginas, de la sesión propia y del
 * carrito del navegador (con cuenta de cliente el carrito vive en el servidor: ahí no se muestra la cantidad).
 */
export function EncabezadoPublico() {
  const carrito = useCarritoOpcional();
  return carrito ? (
    <Encabezado estado={carrito.sesion} unidades={carrito.unidades} />
  ) : (
    <EncabezadoSinCarrito />
  );
}

function EncabezadoSinCarrito() {
  const { estado } = useSesion();
  const unidadesLocales = useUnidadesLocales();
  return (
    <Encabezado
      estado={estado}
      unidades={estado === "cliente" || estado === "error" ? null : unidadesLocales}
    />
  );
}

function Encabezado({
  estado,
  unidades,
}: {
  estado: EstadoSesion["estado"];
  unidades: number | null;
}) {
  const ruta = useRutaActual();
  const enCelulares = ruta === "/" || ruta.startsWith("/equipos");
  const enAccesorios =
    ruta === "/tienda" || /^\/tienda\/(?!carrito)/.test(ruta);
  // "error": la sesión está abierta, pero el servidor no contestó. Mi cuenta lo explica y deja reintentar.
  const conCuenta = estado === "cliente" || estado === "error";
  const acceso =
    estado === "personal"
      ? { href: "/panel", texto: "Panel" }
      : conCuenta
        ? { href: "/mi-cuenta", texto: "Mi cuenta" }
        : { href: "/ingresar", texto: "Ingresar" };

  return (
    <header className="cat-encabezado">
      <Link href="/" className="cat-logo">
        <span className="brand-mark" aria-hidden="true" />
        Punto iOS
      </Link>
      <nav aria-label="Principal" className="cat-nav-principal">
        <ul className="cat-nav">
          <li>
            <Link
              href="/"
              className="cat-nav-celulares"
              aria-current={enCelulares ? "page" : undefined}
            >
              <IconoIphone />
              Celulares
            </Link>
          </li>
          <li>
            <Link
              href="/tienda"
              aria-current={enAccesorios ? "page" : undefined}
            >
              Accesorios
            </Link>
          </li>
          <li>
            <Link href="/seguimiento">Seguí tu reparación</Link>
          </li>
          <li>
            <Link href="/reparar">Solicitá tu reparación</Link>
          </li>
          <li>
            <Link href="/plan-canje">Plan canje</Link>
          </li>
        </ul>
      </nav>
      <div className="cat-utilidades">
        <Link
          href="/tienda/carrito"
          className="cat-nav-carrito"
          aria-label={nombreDelCarrito(unidades)}
          title={nombreDelCarrito(unidades)}
        >
          <IconoCarrito />
          {unidades ? (
            <span className="cat-nav-insignia" aria-hidden="true">
              {unidades}
            </span>
          ) : null}
        </Link>
        <BotonAnimaciones />
        <Link href={acceso.href} className="cat-nav-acceso">
          {acceso.texto}
        </Link>
      </div>
    </header>
  );
}

/** Bolsa del carrito (en el celular queda solo el ícono, con la insignia de unidades). */
function IconoCarrito() {
  return (
    <svg
      className="cat-icono-carrito"
      viewBox="0 0 24 24"
      width="20"
      height="20"
      fill="none"
      stroke="currentColor"
      strokeWidth="1.75"
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
      focusable="false"
    >
      <path d="M2.75 3.5h2.1l2.4 11.2a1.5 1.5 0 0 0 1.47 1.18h8.6a1.5 1.5 0 0 0 1.46-1.14l1.6-6.74H6.1" />
      <circle cx="9.5" cy="19.75" r="1.25" />
      <circle cx="17" cy="19.75" r="1.25" />
    </svg>
  );
}

/** Silueta de iPhone (cuerpo redondeado y la isla de arriba): el acceso al catálogo de celulares. */
function IconoIphone() {
  return (
    <svg
      className="cat-icono-iphone"
      viewBox="0 0 16 26"
      width="14"
      height="22"
      aria-hidden="true"
      focusable="false"
    >
      <rect
        x="1"
        y="1"
        width="14"
        height="24"
        rx="3.6"
        fill="none"
        stroke="currentColor"
        strokeWidth="1.6"
      />
      <rect
        x="5.4"
        y="3.1"
        width="5.2"
        height="1.7"
        rx="0.85"
        fill="currentColor"
      />
    </svg>
  );
}

/** Nombre (y título) del botón de animaciones: dice lo que va a hacer al tocarlo. */
export function nombreBotonAnimaciones(activas: boolean): string {
  return activas ? "Apagar animaciones" : "Prender animaciones";
}

/**
 * Prende o apaga las animaciones del sitio (el fondo en movimiento, transiciones y efectos), para equipos con pocos
 * recursos. Se ve en compu y en celular (en pantallas angostas, solo el ícono). La elección queda guardada en el
 * navegador.
 */
function BotonAnimaciones() {
  const activas = useAnimaciones();
  const nombre = nombreBotonAnimaciones(activas);
  return (
    <button
      type="button"
      className="cat-nav-animaciones"
      aria-pressed={activas}
      aria-label={nombre}
      title={nombre}
      onClick={() => cambiarAnimaciones(!activas)}
    >
      {/* Destellos: prendidas; los mismos tachados: apagadas. */}
      <svg
        className="cat-icono-animaciones"
        viewBox="0 0 20 20"
        width="18"
        height="18"
        fill="none"
        stroke="currentColor"
        strokeWidth="1.6"
        strokeLinecap="round"
        strokeLinejoin="round"
        aria-hidden="true"
        focusable="false"
      >
        <path d="M8.5 4.5c.6 3.4 2.6 5.4 6 6-3.4.6-5.4 2.6-6 6-.6-3.4-2.6-5.4-6-6 3.4-.6 5.4-2.6 6-6Z" />
        <path d="M15.5 1.75c.25 1.4 1.1 2.25 2.5 2.5-1.4.25-2.25 1.1-2.5 2.5-.25-1.4-1.1-2.25-2.5-2.5 1.4-.25 2.25-1.1 2.5-2.5Z" />
        {!activas && <path d="M2.5 2.5 17.5 17.5" />}
      </svg>
      <span className="cat-nav-animaciones-texto">Animaciones</span>
    </button>
  );
}

const sinSuscripcion = () => () => {};

/**
 * Ruta actual leída del navegador (vacía en el servidor). No usa `usePathname`: con cacheComponents obligaría a meter el
 * encabezado en un <Suspense> en cada página. El encabezado se vuelve a montar con cada página, así que alcanza.
 */
function useRutaActual(): string {
  return useSyncExternalStore(
    sinSuscripcion,
    () => window.location.pathname,
    () => "",
  );
}
