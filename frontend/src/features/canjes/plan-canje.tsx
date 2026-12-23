"use client";

import Link from "next/link";
import { useCallback, useEffect, useRef, useState } from "react";
import type { User } from "firebase/auth";
import { useAuth } from "@/features/auth/auth-provider";
import { useSesion } from "@/features/auth/use-sesion";
import { BotonWhatsApp } from "@/features/catalogo/boton-whatsapp";
import { obtenerPerfil, type PerfilDto } from "@/features/cuenta/api";
import { useAlSalir } from "@/lib/pantalla-conservada";
import { useParametroPropio } from "@/lib/parametro-propio";
import { linkDeWhatsApp } from "@/lib/whatsapp";
import { listarMisCanjes, obtenerModelos, type Canje, type EstadoDeCanje, type ModeloDeIphone } from "./api";
import { BLOQUEOS, FormularioCanje, type Bloqueo } from "./formulario-canje";

/** Las que cuentan para el máximo de 3 por cuenta. */
const ABIERTAS: EstadoDeCanje[] = ["nueva", "cotizada", "aceptada"];
const MAXIMO_ABIERTAS = 3;

type Carga =
  | { tipo: "cargando" }
  | { tipo: "error" }
  | { tipo: "listo"; perfil: PerfilDto; modelos: ModeloDeIphone[]; abiertas: number };

/**
 * Plan canje (`/plan-canje?equipo={celularId}`): según la sesión, invita a ingresar, avisa al personal o muestra el
 * formulario de cotización del cliente.
 */
export function PlanCanje() {
  const equipo = useParametroPropio("/plan-canje", "equipo");
  const { estado, recargar } = useSesion();
  const { user } = useAuth();

  if (estado === "sin-sesion") {
    const volver = equipo ? `/plan-canje?${new URLSearchParams({ equipo })}` : "/plan-canje";
    return (
      <div className="cat-aviso cj-estado">
        <p>Para pedir la cotización ingresá o creá tu cuenta.</p>
        <Link href={`/ingresar?volver=${encodeURIComponent(volver)}`} className="btn cj-boton">
          Ingresar o crear cuenta
        </Link>
      </div>
    );
  }

  if (estado === "personal") {
    return (
      <div className="cat-aviso cj-estado">
        <p>Las cuentas del personal no piden canjes.</p>
      </div>
    );
  }

  if (estado === "error") {
    return (
      <div className="cat-aviso cj-estado" role="alert">
        <p>No pudimos verificar tu cuenta. Probá de nuevo en unos minutos.</p>
        <button type="button" className="btn cj-boton" onClick={recargar}>
          Reintentar
        </button>
      </div>
    );
  }

  if (estado !== "cliente" || !user) {
    return (
      <p className="cat-aviso cj-estado" role="status">
        Cargando…
      </p>
    );
  }

  return <CanjeDelCliente key={user.uid} user={user} equipo={equipo} />;
}

function CanjeDelCliente({ user, equipo }: { user: User; equipo: string | null }) {
  const [carga, setCarga] = useState<Carga>({ tipo: "cargando" });
  const [intento, setIntento] = useState(0);
  const [creada, setCreada] = useState<Canje | null>(null);
  const obtenerToken = useCallback(() => user.getIdToken(), [user]);
  // Next conserva la pantalla: al volver, el "Recibimos tu solicitud" de antes no deja pedir otra.
  useAlSalir(() => setCreada(null));

  // Perfil, modelos y canjes abiertos, en paralelo. Se vuelve a pedir al volver a la pantalla: si falla, queda el formulario
  // con lo escrito.
  useEffect(() => {
    const control = new AbortController();
    obtenerToken()
      .then((token) =>
        Promise.all([
          obtenerPerfil(token, control.signal),
          obtenerModelos(control.signal),
          listarMisCanjes(token, 1, control.signal),
        ]),
      )
      .then(
        ([perfil, modelos, canjes]) => {
          if (control.signal.aborted) return;
          const abiertas = canjes.items.filter((c) => ABIERTAS.includes(c.estado)).length;
          setCarga({ tipo: "listo", perfil, modelos, abiertas });
        },
        () => {
          if (!control.signal.aborted) setCarga((previa) => (previa.tipo === "listo" ? previa : { tipo: "error" }));
        },
      );
    return () => control.abort();
  }, [obtenerToken, intento]);

  if (creada) return <SolicitudRecibida canje={creada} />;

  if (carga.tipo === "cargando") {
    return (
      <p className="cat-aviso cj-estado" role="status">
        Cargando…
      </p>
    );
  }

  if (carga.tipo === "error") {
    return (
      <div className="cat-aviso cj-estado" role="alert">
        <p>No pudimos cargar el formulario. Verificá tu conexión e intentá de nuevo.</p>
        <button
          type="button"
          className="btn cj-boton"
          onClick={() => {
            setCarga({ tipo: "cargando" });
            setIntento((n) => n + 1);
          }}
        >
          Reintentar
        </button>
      </div>
    );
  }

  const { perfil, modelos, abiertas } = carga;
  if (!perfil.nombre?.trim() || !perfil.telefono?.trim()) return <AvisoDeBloqueo motivo="perfil" />;
  if (abiertas >= MAXIMO_ABIERTAS) return <AvisoDeBloqueo motivo="demasiadas" />;

  return <FormularioCanje modelos={modelos} equipoInicial={equipo} obtenerToken={obtenerToken} onCreada={setCreada} />;
}

function AvisoDeBloqueo({ motivo }: { motivo: Bloqueo }) {
  const { texto, enlace, href } = BLOQUEOS[motivo];
  return (
    <div className="cat-aviso cj-estado">
      <p>{texto}</p>
      <Link href={href} className="btn cj-boton">
        {enlace}
      </Link>
    </div>
  );
}

/** Confirmación: el número de la solicitud, el acceso a Mis canjes para seguirla y el WhatsApp del local. El foco va al título. */
function SolicitudRecibida({ canje }: { canje: Canje }) {
  const titulo = useRef<HTMLHeadingElement>(null);
  useEffect(() => {
    titulo.current?.focus();
  }, []);
  const whatsapp = linkDeWhatsApp(`Hola, hice la solicitud de canje ${canje.numero}.`);

  return (
    <div className="cat-aviso cj-estado cj-exito">
      <h2 className="cat-aviso-titulo" ref={titulo} tabIndex={-1}>
        Recibimos tu solicitud <span className="cat-titular-numero">{canje.numero}</span>
      </h2>
      {/* Corto y destacado: muchos clientes no leen y después no saben dónde seguir su canje. */}
      <div className="cj-destino">
        <p className="cj-destino-titulo">Seguí tu canje desde Mis canjes</p>
        <p>Ahí ves en qué estado está y la oferta que te mandemos, para aceptarla o rechazarla.</p>
        <div className="cj-acciones">
          <Link href="/mi-cuenta?pestana=canjes" className="btn cj-boton">
            Ir a Mis canjes
          </Link>
          {whatsapp && <BotonWhatsApp href={whatsapp} texto="Escribinos por WhatsApp" grande />}
        </div>
      </div>
      <p>Para volver más tarde: entrá a Mi cuenta y tocá la pestaña Canjes.</p>
    </div>
  );
}
