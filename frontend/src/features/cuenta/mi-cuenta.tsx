"use client";

import { useCallback, useEffect, useRef, useState, type KeyboardEvent, type ReactNode } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import type { User } from "firebase/auth";
import { EncabezadoPublico } from "@/features/catalogo/encabezado-publico";
import { PiePublico } from "@/features/catalogo/pie-publico";
import { useAuth } from "@/features/auth/auth-provider";
import { SesionNoVerificada } from "@/features/auth/sesion-no-verificada";
import { useSesion } from "@/features/auth/use-sesion";
import { useParametroPropio } from "@/lib/parametro-propio";
import { CabeceraIdentidad } from "./cabecera-identidad";
import { PestanaCanjes } from "./pestana-canjes";
import { PestanaCompras } from "./pestana-compras";
import { PestanaDatos } from "./pestana-datos";
import { PestanaReparaciones } from "./pestana-reparaciones";
import { codigoDeError, obtenerPerfil, type PerfilDto } from "./api";

type Pestana = "reparaciones" | "compras" | "canjes" | "datos";

const PESTANAS: { id: Pestana; texto: string }[] = [
  { id: "reparaciones", texto: "Reparaciones" },
  { id: "compras", texto: "Compras" },
  { id: "canjes", texto: "Canjes" },
  { id: "datos", texto: "Mis datos" },
];

function pestanaDe(valor: string | null): Pestana {
  return valor === "datos" || valor === "compras" || valor === "canjes" ? valor : "reparaciones";
}

type EstadoPerfil =
  | { tipo: "cargando" }
  | { tipo: "sin-cuenta" }
  | { tipo: "error"; error: unknown }
  | { tipo: "listo"; perfil: PerfilDto };

/** Pantalla de la cuenta del cliente: mismo estilo del catálogo, sin menú ni datos del panel. */
export function MiCuenta() {
  const { estado, sesion, recargar } = useSesion();
  const { user, signOut } = useAuth();
  const router = useRouter();

  useEffect(() => {
    if (estado === "sin-sesion") router.replace("/ingresar?volver=%2Fmi-cuenta");
  }, [estado, router]);

  if (estado === "error") {
    return <SesionNoVerificada onReintentar={recargar} />;
  }

  if ((estado !== "personal" && estado !== "cliente") || !user) {
    return (
      <p className="gate-message" role="status">
        Cargando tu cuenta…
      </p>
    );
  }

  async function cerrarSesion() {
    await signOut();
    router.replace("/");
  }

  return (
    <PaginaCuenta
      key={user.uid}
      user={user}
      esPersonal={estado === "personal"}
      nombreSesion={sesion?.nombre ?? user.displayName ?? null}
      emailSesion={sesion?.tipo === "cliente" ? sesion.email : (user.email ?? "")}
      onCerrarSesion={cerrarSesion}
    />
  );
}

function PaginaCuenta({
  user,
  esPersonal,
  nombreSesion,
  emailSesion,
  onCerrarSesion,
}: {
  user: User;
  esPersonal: boolean;
  nombreSesion: string | null;
  emailSesion: string;
  onCerrarSesion: () => void;
}) {
  // Next conserva la pantalla: al llegar por otro enlace ("Ver mis compras") hay que seguir la dirección.
  const pedida = pestanaDe(useParametroPropio("/mi-cuenta", "pestana"));
  const [pestana, setPestana] = useState<Pestana>(pedida);
  const [aplicada, setAplicada] = useState<Pestana>(pedida);
  if (pedida !== aplicada) {
    setAplicada(pedida);
    setPestana(pedida);
  }
  const [estado, setEstado] = useState<EstadoPerfil>({ tipo: "cargando" });
  const [intento, setIntento] = useState(0);

  const obtenerToken = useCallback(() => user.getIdToken(), [user]);

  useEffect(() => {
    const control = new AbortController();
    obtenerToken()
      .then((token) => obtenerPerfil(token, control.signal))
      .then(
        (perfil) => {
          if (!control.signal.aborted) setEstado({ tipo: "listo", perfil });
        },
        (error: unknown) => {
          if (control.signal.aborted) return;
          if (codigoDeError(error) === "cuenta_inexistente") return setEstado({ tipo: "sin-cuenta" });
          // Al volver a la pantalla se lee de nuevo: si falla, queda la cuenta que ya estaba, con lo escrito.
          setEstado((previo) => (previo.tipo === "listo" ? previo : { tipo: "error", error }));
        },
      );
    return () => control.abort();
  }, [obtenerToken, intento]);

  /** La pestaña elegida queda en la dirección: recargar o volver la abre, y cualquier enlace a otra se nota. */
  function elegirPestana(id: Pestana) {
    setPestana(id);
    window.history.replaceState(null, "", `/mi-cuenta?pestana=${id}`);
  }

  const fijarPerfil = useCallback((perfil: PerfilDto) => setEstado({ tipo: "listo", perfil }), []);

  /** Relee el perfil sin pasar por "Cargando" (p. ej. si la cuenta se desvinculó desde otro lado). */
  const refrescarPerfil = useCallback(() => {
    obtenerToken()
      .then((token) => obtenerPerfil(token))
      .then(fijarPerfil, () => undefined);
  }, [obtenerToken, fijarPerfil]);

  function reintentar() {
    setEstado({ tipo: "cargando" });
    setIntento((n) => n + 1);
  }

  let cuerpo: ReactNode;
  if (estado.tipo === "cargando") {
    cuerpo = (
      <p className="gate-message" role="status">
        Cargando tu cuenta…
      </p>
    );
  } else if (estado.tipo === "error") {
    cuerpo = (
      <>
        <p className="form-error cuenta-error-carga" role="alert">
          No pudimos cargar tu cuenta. Verificá tu conexión e intentá de nuevo.
        </p>
        <p className="hero-actions">
          <button type="button" className="btn" onClick={reintentar}>
            Reintentar
          </button>
        </p>
      </>
    );
  } else if (estado.tipo === "sin-cuenta") {
    // Sin cuenta de cliente (p. ej. personal del local): solo el saludo y los accesos del pie.
    cuerpo = (
      <CabeceraIdentidad
        perfil={{
          email: emailSesion,
          nombre: nombreSesion,
          apellido: null,
          localidad: null,
          provinciaNombre: null,
          tieneFoto: false,
          fotoVersion: null,
        }}
        linea={emailSesion}
      />
    );
  } else {
    cuerpo = (
      <CuentaConPerfil
        perfil={estado.perfil}
        pestana={pestana}
        onPestana={elegirPestana}
        obtenerToken={obtenerToken}
        onPerfil={fijarPerfil}
        onSinVincular={refrescarPerfil}
      />
    );
  }

  return (
    <div className="cat-pagina">
      <EncabezadoPublico />
      <main className="cat-principal cuenta-principal">
        {cuerpo}
        <div className="cuenta-pie">
          {esPersonal ? (
            <Link href="/panel" className="btn">
              Ir al panel
            </Link>
          ) : null}
          <button type="button" className="btn btn-quiet" onClick={onCerrarSesion}>
            Cerrar sesión
          </button>
        </div>
      </main>
      <PiePublico />
    </div>
  );
}

function CuentaConPerfil({
  perfil,
  pestana,
  onPestana,
  obtenerToken,
  onPerfil,
  onSinVincular,
}: {
  perfil: PerfilDto;
  pestana: Pestana;
  onPestana: (pestana: Pestana) => void;
  obtenerToken: () => Promise<string>;
  onPerfil: (perfil: PerfilDto) => void;
  onSinVincular: () => void;
}) {
  const botones = useRef<Partial<Record<Pestana, HTMLButtonElement | null>>>({});
  const faltanDatos = !perfil.apellido?.trim();
  // Las compras y los canjes se piden recién la primera vez que se abre su pestaña; después quedan montadas como las otras.
  const [comprasVisitada, setComprasVisitada] = useState(pestana === "compras");
  const [canjesVisitada, setCanjesVisitada] = useState(pestana === "canjes");
  if (pestana === "compras" && !comprasVisitada) setComprasVisitada(true);
  if (pestana === "canjes" && !canjesVisitada) setCanjesVisitada(true);

  function elegir(id: Pestana, enfocar: boolean) {
    onPestana(id);
    if (enfocar) botones.current[id]?.focus();
  }

  function alTeclear(evento: KeyboardEvent<HTMLDivElement>) {
    const actual = PESTANAS.findIndex((p) => p.id === pestana);
    let siguiente: number | null = null;
    if (evento.key === "ArrowRight") siguiente = (actual + 1) % PESTANAS.length;
    else if (evento.key === "ArrowLeft") siguiente = (actual - 1 + PESTANAS.length) % PESTANAS.length;
    else if (evento.key === "Home") siguiente = 0;
    else if (evento.key === "End") siguiente = PESTANAS.length - 1;
    if (siguiente === null) return;
    evento.preventDefault();
    elegir(PESTANAS[siguiente].id, true);
  }

  return (
    <>
      <CabeceraIdentidad perfil={perfil} linea="Cuenta de cliente" foto={{ obtenerToken, onPerfil }} />

      {faltanDatos ? (
        <div className="cuenta-aviso">
          <p>Completá tus datos para que podamos ubicarte rápido.</p>
          <button type="button" className="btn btn-quiet btn-small" onClick={() => elegir("datos", true)}>
            Completar mis datos
          </button>
        </div>
      ) : null}

      <div className="cuenta-pestanas" role="tablist" aria-label="Tu cuenta" onKeyDown={alTeclear}>
        {PESTANAS.map(({ id, texto }) => {
          const activa = pestana === id;
          return (
            <button
              key={id}
              ref={(el) => {
                botones.current[id] = el;
              }}
              type="button"
              role="tab"
              id={`cuenta-pestana-${id}`}
              aria-selected={activa}
              aria-controls={`cuenta-panel-${id}`}
              tabIndex={activa ? 0 : -1}
              className="cuenta-pestana"
              onClick={() => elegir(id, false)}
            >
              {texto}
            </button>
          );
        })}
      </div>

      {/* Los paneles quedan montados (ocultos) para no perder lo escrito ni volver a consultar al cambiar. */}
      <div
        role="tabpanel"
        id="cuenta-panel-reparaciones"
        aria-labelledby="cuenta-pestana-reparaciones"
        hidden={pestana !== "reparaciones"}
        tabIndex={0}
        className="cuenta-panel"
      >
        <PestanaReparaciones
          perfil={perfil}
          obtenerToken={obtenerToken}
          onPerfil={onPerfil}
          onSinVincular={onSinVincular}
        />
      </div>
      <div
        role="tabpanel"
        id="cuenta-panel-compras"
        aria-labelledby="cuenta-pestana-compras"
        hidden={pestana !== "compras"}
        tabIndex={0}
        className="cuenta-panel"
      >
        {comprasVisitada ? <PestanaCompras obtenerToken={obtenerToken} /> : null}
      </div>
      <div
        role="tabpanel"
        id="cuenta-panel-canjes"
        aria-labelledby="cuenta-pestana-canjes"
        hidden={pestana !== "canjes"}
        tabIndex={0}
        className="cuenta-panel"
      >
        {canjesVisitada ? <PestanaCanjes obtenerToken={obtenerToken} /> : null}
      </div>
      <div
        role="tabpanel"
        id="cuenta-panel-datos"
        aria-labelledby="cuenta-pestana-datos"
        hidden={pestana !== "datos"}
        tabIndex={0}
        className="cuenta-panel"
      >
        <PestanaDatos perfil={perfil} obtenerToken={obtenerToken} onPerfil={onPerfil} />
      </div>
    </>
  );
}
