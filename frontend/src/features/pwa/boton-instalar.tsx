"use client";

import { useEffect, useId, useLayoutEffect, useRef, useState, type KeyboardEvent as EventoTeclado } from "react";
import { createPortal } from "react-dom";
import { useEnModoApp, useInstalacion } from "./instalacion";

export type Equipo = "iphone" | "android" | "computadora";

const PESTANAS: { id: Equipo; texto: string }[] = [
  { id: "iphone", texto: "iPhone" },
  { id: "android", texto: "Android" },
  { id: "computadora", texto: "Computadora" },
];

/** Equipo del usuario según el navegador. El iPad moderno se presenta como Mac, pero tiene pantalla táctil. */
export function equipoDelNavegador(userAgent: string, puntosTactiles = 0): Equipo {
  if (/iPhone|iPad|iPod/i.test(userAgent)) return "iphone";
  if (/Macintosh/i.test(userAgent) && puntosTactiles > 1) return "iphone";
  if (/Android/i.test(userAgent)) return "android";
  return "computadora";
}

/**
 * Botón "Instalar app" que va junto a la marca (F12, S35e). Abre un paso a paso para iPhone, Android y computadora y,
 * si el navegador lo ofrece, un botón para instalar directo. No aparece si ya se abrió como app instalada.
 */
export function BotonInstalar() {
  const enModoApp = useEnModoApp();
  const { instalada } = useInstalacion();
  const [abierto, setAbierto] = useState(false);
  const boton = useRef<HTMLButtonElement>(null);

  if (enModoApp || instalada) return null;

  function cerrar() {
    setAbierto(false);
    boton.current?.focus();
  }

  return (
    <>
      <button
        ref={boton}
        type="button"
        className="boton-instalar"
        aria-haspopup="dialog"
        aria-expanded={abierto}
        onClick={() => setAbierto(true)}
      >
        <svg aria-hidden="true" viewBox="0 0 20 20" width="16" height="16" fill="none">
          <path
            d="M10 3v9.5m0 0-3.75-3.75M10 12.5l3.75-3.75M4 14.5v1A1.5 1.5 0 0 0 5.5 17h9a1.5 1.5 0 0 0 1.5-1.5v-1"
            stroke="currentColor"
            strokeWidth="1.8"
            strokeLinecap="round"
            strokeLinejoin="round"
          />
        </svg>
        Instalar app
      </button>
      {abierto ? createPortal(<DialogoInstalar onCerrar={cerrar} />, document.body) : null}
    </>
  );
}

/**
 * Mismo patrón que `DialogoConfirmacion` (cuenta): al abrir, el foco entra; Tab y Shift+Tab no salen; Escape cierra.
 * Va sobre la pantalla (con fondo oscuro) porque se abre desde el encabezado.
 */
function DialogoInstalar({ onCerrar }: { onCerrar: () => void }) {
  const { puedeInstalarAhora, instalar } = useInstalacion();
  const [equipo, setEquipo] = useState<Equipo>(() =>
    equipoDelNavegador(window.navigator.userAgent, window.navigator.maxTouchPoints ?? 0),
  );
  const dialogo = useRef<HTMLDivElement>(null);
  const pestanas = useRef<(HTMLButtonElement | null)[]>([]);
  const idTitulo = useId();
  const idBase = useId();
  const onCerrarRef = useRef(onCerrar);
  // Layout: la ref queda al día en el mismo commit, antes de que llegue un Escape.
  useLayoutEffect(() => {
    onCerrarRef.current = onCerrar;
  }, [onCerrar]);

  useEffect(() => {
    dialogo.current?.querySelector<HTMLElement>("button:not([disabled])")?.focus();
    function alTeclear(event: KeyboardEvent) {
      if (event.key === "Escape") {
        event.preventDefault();
        onCerrarRef.current();
        return;
      }
      if (event.key !== "Tab" || !dialogo.current) return;
      const focusables = Array.from(
        dialogo.current.querySelectorAll<HTMLElement>(
          'button:not([disabled]), a[href], input:not([disabled]), select:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex="-1"])',
        ),
      );
      if (focusables.length === 0) {
        event.preventDefault();
        dialogo.current.focus();
        return;
      }
      const primero = focusables[0];
      const ultimo = focusables[focusables.length - 1];
      const activo = document.activeElement;
      if (!dialogo.current.contains(activo)) {
        event.preventDefault();
        primero.focus();
      } else if (event.shiftKey && activo === primero) {
        event.preventDefault();
        ultimo.focus();
      } else if (!event.shiftKey && activo === ultimo) {
        event.preventDefault();
        primero.focus();
      }
    }
    document.addEventListener("keydown", alTeclear);
    return () => document.removeEventListener("keydown", alTeclear);
  }, []);

  async function instalarAhora() {
    const respuesta = await instalar();
    if (respuesta === "accepted") onCerrarRef.current();
  }

  function moverPestana(event: EventoTeclado<HTMLButtonElement>, indice: number) {
    let destino: number | null = null;
    if (event.key === "ArrowRight") destino = (indice + 1) % PESTANAS.length;
    else if (event.key === "ArrowLeft") destino = (indice - 1 + PESTANAS.length) % PESTANAS.length;
    else if (event.key === "Home") destino = 0;
    else if (event.key === "End") destino = PESTANAS.length - 1;
    if (destino === null) return;
    event.preventDefault();
    setEquipo(PESTANAS[destino].id);
    pestanas.current[destino]?.focus();
  }

  return (
    <div className="instalar-fondo" onClick={(event) => event.target === event.currentTarget && onCerrar()}>
      <div
        ref={dialogo}
        className="instalar-dialogo"
        role="dialog"
        aria-modal="true"
        aria-labelledby={idTitulo}
        tabIndex={-1}
      >
        {/* eslint-disable-next-line @next/next/no-img-element -- ícono fijo de 64 px, next/image no aporta nada */}
        <img src="/icons/icon-192.png" alt="" width={64} height={64} className="instalar-icono" />
        <h2 id={idTitulo} className="instalar-titulo">
          Instalar Punto iOS
        </h2>
        <p className="instalar-bajada">Queda en tu pantalla de inicio y se abre como una app.</p>

        {puedeInstalarAhora ? (
          <button type="button" className="btn instalar-ahora" onClick={instalarAhora}>
            Instalar ahora
          </button>
        ) : null}

        <div className="instalar-pestanas" role="tablist" aria-label="Tu equipo">
          {PESTANAS.map((p, i) => (
            <button
              key={p.id}
              ref={(el) => {
                pestanas.current[i] = el;
              }}
              id={`${idBase}-pestana-${p.id}`}
              type="button"
              role="tab"
              className="instalar-pestana"
              aria-selected={equipo === p.id}
              aria-controls={`${idBase}-panel`}
              tabIndex={equipo === p.id ? 0 : -1}
              onClick={() => setEquipo(p.id)}
              onKeyDown={(event) => moverPestana(event, i)}
            >
              {p.texto}
            </button>
          ))}
        </div>

        <div
          id={`${idBase}-panel`}
          role="tabpanel"
          aria-labelledby={`${idBase}-pestana-${equipo}`}
          className="instalar-panel"
        >
          <PasosInstalacion equipo={equipo} />
        </div>

        <div className="instalar-acciones">
          <button type="button" className="btn btn-quiet" onClick={onCerrar}>
            Cerrar
          </button>
        </div>
      </div>
    </div>
  );
}

function PasosInstalacion({ equipo }: { equipo: Equipo }) {
  if (equipo === "iphone") {
    return (
      <ol className="instalar-pasos">
        <li>
          Abrí esta página en <strong>Safari</strong> (si estás en Instagram o WhatsApp, tocá ⋯ y{" "}
          <strong>“Abrir en Safari”</strong>).
        </li>
        <li>
          Tocá el botón <strong>Compartir</strong> <IconoCompartir /> (el cuadrado con la flecha hacia arriba).
        </li>
        <li>
          Bajá y tocá <strong>“Agregar a inicio”</strong>.
        </li>
        <li>
          Tocá <strong>“Agregar”</strong>. El ícono aparece en tu pantalla de inicio.
        </li>
      </ol>
    );
  }
  if (equipo === "android") {
    return (
      <ol className="instalar-pasos">
        <li>
          Abrí esta página en <strong>Chrome</strong>.
        </li>
        <li>
          Tocá los tres puntos <IconoMenu /> arriba a la derecha.
        </li>
        <li>
          Tocá <strong>“Instalar app”</strong> (o <strong>“Agregar a la pantalla principal”</strong>).
        </li>
        <li>
          Confirmá con <strong>“Instalar”</strong>.
        </li>
      </ol>
    );
  }
  return (
    <ol className="instalar-pasos">
      <li>
        Abrí esta página en <strong>Chrome</strong> o <strong>Edge</strong>.
      </li>
      <li>
        En la barra de direcciones, a la derecha, hacé clic en el ícono de instalar (una pantalla con una flecha).
      </li>
      <li>
        Hacé clic en <strong>“Instalar”</strong>. La app queda en el escritorio y en el menú de inicio.
      </li>
    </ol>
  );
}

/** Botón Compartir de Safari: cuadrado abierto arriba con una flecha hacia arriba. */
function IconoCompartir() {
  return (
    <svg className="instalar-glifo" aria-hidden="true" viewBox="0 0 20 20" width="18" height="18" fill="none">
      <path
        d="M7 7.5H5.5A1.5 1.5 0 0 0 4 9v7.5A1.5 1.5 0 0 0 5.5 18h9a1.5 1.5 0 0 0 1.5-1.5V9a1.5 1.5 0 0 0-1.5-1.5H13M10 12V2.5m0 0L7 5.5m3-3 3 3"
        stroke="currentColor"
        strokeWidth="1.6"
        strokeLinecap="round"
        strokeLinejoin="round"
      />
    </svg>
  );
}

/** Menú de Chrome en Android: tres puntos en vertical. */
function IconoMenu() {
  return (
    <svg className="instalar-glifo" aria-hidden="true" viewBox="0 0 20 20" width="18" height="18" fill="currentColor">
      <circle cx="10" cy="4.5" r="1.7" />
      <circle cx="10" cy="10" r="1.7" />
      <circle cx="10" cy="15.5" r="1.7" />
    </svg>
  );
}
