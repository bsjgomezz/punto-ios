"use client";

import { useCallback, useEffect, useEffectEvent, useRef, useState } from "react";
import type { User } from "firebase/auth";
import {
  describirErrorDelCorreo,
  ESPERA_ENTRE_CORREOS_S,
  mandarCorreoDeConfirmacion,
  renovarSiConfirmo,
} from "@/features/auth/confirmar-email";
import { ErrorALaVista } from "@/features/catalogo/error-a-la-vista";

const RUTA_DEL_CARRITO = "/tienda/carrito";
/** Al volver a la pestaña se pregunta solo, pero no en cada ida y vuelta. */
const PAUSA_ENTRE_CONSULTAS_MS = 5_000;

const TODAVIA_NO =
  "Todavía no figura confirmado. Abrí el enlace del correo y después tocá de nuevo “Ya lo confirmé”.";

/**
 * Paso previo para reservar un iPhone: confirmar el email. El correo salió al crear la cuenta; acá se puede pedir otro. Al volver
 * del correo se fija solo si ya está, y si no, con "Ya lo confirmé". `enfocar`: apareció al querer confirmar el pedido.
 */
export function ConfirmarEmail({ user, enfocar, onConfirmado }: { user: User; enfocar: boolean; onConfirmado: () => void }) {
  const titulo = useRef<HTMLHeadingElement>(null);
  const [ocupado, setOcupado] = useState<"mandar" | "revisar" | null>(null);
  const [mandado, setMandado] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [espera, setEspera] = useState(0);
  const ultimaConsulta = useRef(0);

  useEffect(() => {
    if (enfocar) titulo.current?.focus();
  }, [enfocar]);

  // La cuenta regresiva para pedir otro correo.
  const esperando = espera > 0;
  useEffect(() => {
    if (!esperando) return;
    const id = setInterval(() => setEspera((s) => Math.max(0, s - 1)), 1000);
    return () => clearInterval(id);
  }, [esperando]);

  /** Sin avisar nada si todavía no está o si falla: nadie tocó un botón. */
  const revisarSolo = useCallback(async (): Promise<boolean> => {
    if (Date.now() - ultimaConsulta.current < PAUSA_ENTRE_CONSULTAS_MS) return false;
    ultimaConsulta.current = Date.now();
    return renovarSiConfirmo(user).catch(() => false);
  }, [user]);

  const seguir = useEffectEvent(onConfirmado);
  useEffect(() => {
    let vigente = true;
    async function alVolver() {
      if (document.visibilityState !== "visible") return;
      if ((await revisarSolo()) && vigente) seguir();
    }
    void alVolver();
    document.addEventListener("visibilitychange", alVolver);
    window.addEventListener("focus", alVolver);
    return () => {
      vigente = false;
      document.removeEventListener("visibilitychange", alVolver);
      window.removeEventListener("focus", alVolver);
    };
  }, [revisarSolo]);

  async function yaLoConfirme() {
    setError(null);
    setOcupado("revisar");
    try {
      if (await renovarSiConfirmo(user)) return onConfirmado();
      setError(TODAVIA_NO);
    } catch (e) {
      setError(describirErrorDelCorreo(e, "No pudimos revisar tu email. Probá de nuevo."));
    } finally {
      setOcupado(null);
    }
  }

  async function mandarDeNuevo() {
    setError(null);
    setMandado(false);
    setOcupado("mandar");
    try {
      await mandarCorreoDeConfirmacion(user, RUTA_DEL_CARRITO);
      setMandado(true);
      setEspera(ESPERA_ENTRE_CORREOS_S);
    } catch (e) {
      setError(describirErrorDelCorreo(e));
    } finally {
      setOcupado(null);
    }
  }

  return (
    <div className="car-form">
      <h3 ref={titulo} tabIndex={-1} className="car-paso-titulo">
        Confirmá tu email para reservar el iPhone
      </h3>
      <p className="car-nota">
        Te mandamos un correo a <strong className="car-email">{user.email}</strong>. Abrí el enlace que trae y volvé acá: tu
        carrito te espera.
      </p>
      <p className="car-nota">Si no lo ves, buscalo en no deseados (spam).</p>
      {/* La región ya está en la página cuando llega el aviso: así los lectores de pantalla lo leen. */}
      <div role="status">
        {mandado && <p className="car-nota car-nota-destacada">Listo, te mandamos otro. Puede tardar unos minutos.</p>}
      </div>
      {error && (
        <ErrorALaVista className="car-error" role="alert">
          {error}
        </ErrorALaVista>
      )}
      <button type="button" className="btn car-confirmar" disabled={ocupado !== null} onClick={() => void yaLoConfirme()}>
        {ocupado === "revisar" ? "Revisando…" : "Ya lo confirmé"}
      </button>
      <button
        type="button"
        className="btn btn-quiet car-accion cj-boton"
        disabled={ocupado !== null || esperando}
        onClick={() => void mandarDeNuevo()}
      >
        {ocupado === "mandar"
          ? "Mandando…"
          : esperando
            ? `Mandar de nuevo en ${espera} s`
            : "Mandar el correo de nuevo"}
      </button>
    </div>
  );
}
