"use client";

import Link from "next/link";
import { usePathname, useSearchParams } from "next/navigation";
import { Suspense, useCallback, useEffect, useRef, useState } from "react";
import { BackLink } from "@/components/back-link";
import { Marca } from "@/components/marca";
import { useAuth } from "@/features/auth/auth-provider";
import { PERMISO_DEFINIR_PRECIOS } from "@/features/auth/permisos";
import { usePermisosDeSesion } from "@/features/auth/permisos-de-sesion";
import { SessionBar } from "@/features/auth/session-bar";
import { PestanasDeSeccion } from "@/features/panel/pestanas-de-seccion";
import { formatearMonto } from "@/features/reparaciones/api";
import { animacionesActivas } from "@/lib/animaciones";
import { PERMISOS_MOSTRADOR, PERMISO_VENDER_CELULARES, type CelularParaVender, type VarianteParaVender } from "./api";
import { BarraDeVenta } from "./barra-de-venta";
import { Buscador } from "./buscador";
import { Catalogo } from "./catalogo";
import { Comprobante, mostrarComprobante } from "./comprobante";
import { BotonNuevo, FormularioNuevo, productosQuePuedeCargar, type ProductoNuevo } from "./nuevo-producto";
import { useCatalogo } from "./use-catalogo";
import { AVISO_VENTA_LLENA, useCelularDeLaFicha, type Aviso } from "./use-celular-de-la-ficha";
import { VentaActual } from "./venta-actual";
import { VentaEnlazada } from "./venta-enlazada";
import { agregarAccesorio, agregarCelular, nombreDeCelular, totalDe, type Resultado, type VentaEnCurso } from "./venta-en-curso";
import { cambiarVenta, leerVenta, useVentaEnCurso } from "./venta-guardada";
import { VerTambien } from "./ver-tambien";

const RUTA = "/mostrador";

/**
 * Vender: se busca o se elige lo que se lleva el cliente (celulares y accesorios), se arma "Esta venta" y se cobra una sola
 * vez. Después, el comprobante para imprimir o mandar por WhatsApp.
 * Con `?venta={id}` (desde Ventas) muestra arriba esa venta, sea del día que sea; con `?celular={id}` (desde la ficha)
 * llega con ese celular agregado.
 */
export function MostradorPage() {
  return (
    <Suspense fallback={null}>
      <Vender />
    </Suspense>
  );
}

function Vender() {
  const { user } = useAuth();
  const permisos = usePermisosDeSesion() ?? [];
  const vendeCelulares = permisos.includes(PERMISO_VENDER_CELULARES);
  const puedeDefinirPrecio = permisos.includes(PERMISO_DEFINIR_PRECIOS);
  const venta = useVentaEnCurso(user?.uid);

  // Una pantalla que Next conserva oculta ve la dirección de otra.
  const enEstaPantalla = usePathname() === RUTA;
  const parametros = useSearchParams();
  const idEnlazado = enEstaPantalla ? parametros.get("venta") : null;
  const idDeCelular = enEstaPantalla ? parametros.get("celular") : null;

  const [q, setQ] = useState("");
  const [recarga, setRecarga] = useState(0);
  const [aviso, setAviso] = useState<Aviso | null>(null);
  const [nuevo, setNuevo] = useState<ProductoNuevo | null>(null);
  const recargar = () => setRecarga((n) => n + 1);
  const catalogo = useCatalogo(user, vendeCelulares, q, recarga);

  const buscador = useRef<HTMLInputElement>(null);
  const seccionDeVenta = useRef<HTMLElement>(null);
  const tituloDeVenta = useRef<HTMLHeadingElement>(null);
  const tituloDelComprobante = useRef<HTMLHeadingElement>(null);
  /** El último comprobante que ya se le mostró: al volver a la pantalla no se acerca otra vez. */
  const comprobanteVisto = useRef(venta.comprobante?.id);

  const alLlegarElCelular = useCallback((resultado: Aviso) => {
    setAviso(resultado);
    window.history.replaceState(null, "", RUTA);
  }, []);
  const llegada = useCelularDeLaFicha({ user, id: idDeCelular, cobrando: venta.cobrando, onListo: alLlegarElCelular });

  // Al entrar se puede escribir o escanear enseguida. No en el teléfono: el teclado taparía la lista. Ni con una venta para ver.
  const conVentaParaVer = idEnlazado !== null;
  useEffect(() => {
    if (conVentaParaVer || window.matchMedia?.("(pointer: coarse)").matches) return;
    buscador.current?.focus({ preventScroll: true });
  }, [conVentaParaVer]);

  // Cobrar está al final de la pantalla y el comprobante arriba.
  const comprobante = conVentaParaVer ? null : venta.comprobante;
  useEffect(() => {
    if (!comprobante || comprobante.id === comprobanteVisto.current) return;
    comprobanteVisto.current = comprobante.id;
    mostrarComprobante(tituloDelComprobante.current);
  }, [comprobante]);

  // Next conserva la pantalla: al volver de una ficha no tienen que quedar avisos viejos.
  useEffect(() => () => setAviso(null), []);

  /** Saca `?venta=` de la dirección: se deja de ver esa venta y al recargar no vuelve. */
  function quitarEnlazada() {
    if (idEnlazado !== null) window.history.replaceState(null, "", RUTA);
  }

  function nuevaVenta() {
    quitarEnlazada();
    if (user) cambiarVenta(user.uid, (v) => ({ ...v, comprobante: null }));
    buscador.current?.focus();
  }

  function agregar(nombre: string, sumar: (v: VentaEnCurso) => { venta: VentaEnCurso; resultado: Resultado }) {
    if (!user || leerVenta(user.uid).cobrando) return;
    const { venta: nueva, resultado } = sumar(leerVenta(user.uid));
    cambiarVenta(user.uid, () => nueva);
    setAviso(
      resultado === "agregado"
        ? { tipo: "silencioso", texto: `Agregado: ${nombre}. Total ${formatearMonto(totalDe(nueva))}.` }
        : { tipo: "error", texto: resultado === "llena" ? AVISO_VENTA_LLENA : `No quedan más de ${nombre}.` },
    );
  }
  const agregarUnCelular = (c: CelularParaVender) => agregar(nombreDeCelular(c), (v) => agregarCelular(v, c));
  const agregarUnAccesorio = (a: VarianteParaVender) =>
    agregar(`${a.productoNombre} · ${a.varianteNombre}`, (v) => agregarAccesorio(v, a));

  function verVenta() {
    tituloDeVenta.current?.focus({ preventScroll: true });
    seccionDeVenta.current?.scrollIntoView?.({ block: "start", behavior: animacionesActivas() ? "smooth" : "auto" });
  }

  return (
    <main className="shell shell-wide mostrador">
      <header className="panel-head no-imprimir">
        <Marca />
        <SessionBar />
      </header>

      <div className="vender">
        <div className="vender-elegir">
          <div className="no-imprimir">
            <BackLink href="/panel">Volver al panel</BackLink>
            <PestanasDeSeccion ruta="/mostrador" />
            <h1 className="page-title vender-titulo">Vender</h1>
          </div>

          {idEnlazado !== null ? (
            <VentaEnlazada
              key={idEnlazado}
              user={user}
              id={idEnlazado}
              puedeAnular={permisos.includes(PERMISOS_MOSTRADOR.anular)}
              onNueva={nuevaVenta}
              onAnulada={recargar}
            />
          ) : (
            comprobante && (
              <Comprobante
                venta={comprobante}
                tituloRef={tituloDelComprobante}
                cerrar={{ texto: "Nueva venta", onCerrar: nuevaVenta }}
              />
            )
          )}

          <div className="vender-productos no-imprimir">
            {nuevo ? (
              <FormularioNuevo producto={nuevo} puedeDefinirPrecio={puedeDefinirPrecio} onCerrar={() => setNuevo(null)} />
            ) : (
              <section aria-label="Elegir productos">
                <Buscador
                  user={user}
                  q={q}
                  onBuscar={setQ}
                  onEscaneado={agregarUnAccesorio}
                  deshabilitado={venta.cobrando}
                  campoRef={buscador}
                >
                  <BotonNuevo opciones={productosQuePuedeCargar(permisos)} onElegir={setNuevo} />
                </Buscador>

                {llegada.buscando && (
                  <p className="gate-message" role="status">
                    Agregando el celular…
                  </p>
                )}
                {llegada.reintentar && (
                  <p className="form-error vender-aviso" role="alert">
                    No se pudo agregar el celular. Verificá la conexión.{" "}
                    <button type="button" className="btn btn-quiet" onClick={llegada.reintentar}>
                      Reintentar
                    </button>
                  </p>
                )}
                {aviso && <AvisoCorto aviso={aviso} />}

                <Catalogo
                  catalogo={catalogo}
                  q={q}
                  venta={venta}
                  verCelulares={permisos.includes("celulares.ver")}
                  verAccesorios={permisos.includes("accesorios.ver")}
                  onAgregarCelular={agregarUnCelular}
                  onAgregarAccesorio={agregarUnAccesorio}
                  onReintentar={recargar}
                />
              </section>
            )}
            <VerTambien permisos={permisos} />
          </div>
        </div>

        {user && (
          <>
            {!nuevo && <BarraDeVenta venta={venta} seccionRef={seccionDeVenta} onVer={verVenta} />}
            <VentaActual
              user={user}
              venta={venta}
              puedeDescontar={permisos.includes(PERMISOS_MOSTRADOR.descuento)}
              puedeDefinirPrecio={puedeDefinirPrecio}
              tituloRef={tituloDeVenta}
              seccionRef={seccionDeVenta}
              onCobrada={() => {
                setAviso(null);
                quitarEnlazada();
                recargar();
              }}
            />
          </>
        )}
      </div>
    </main>
  );
}

function AvisoCorto({ aviso: { tipo, texto, enlace } }: { aviso: Aviso }) {
  if (tipo === "silencioso") {
    return (
      <p className="sr-only" role="status">
        {texto}
      </p>
    );
  }
  return (
    <p
      className={tipo === "ok" ? "identity vender-aviso" : "form-error vender-aviso"}
      data-state={tipo === "ok" ? "ok" : undefined}
      role={tipo === "ok" ? "status" : "alert"}
    >
      {texto}
      {enlace && (
        <>
          {" "}
          <Link href={enlace.href} className="btn btn-quiet">
            {enlace.texto}
          </Link>
        </>
      )}
    </p>
  );
}
