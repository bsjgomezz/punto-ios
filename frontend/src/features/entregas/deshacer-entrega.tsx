"use client";

import { useEffect, useId, useRef, useState, type ReactNode } from "react";
import { EnlaceEnTexto } from "@/components/enlace-en-texto";
import { useAuth } from "@/features/auth/auth-provider";
import { DialogoConfirmacion } from "@/features/cuenta/dialogo-confirmacion";
import { tituloSinConexion, usePuedeGuardar } from "@/features/pwa/use-puede-guardar";
import { ApiError } from "@/lib/api/client";
import { EnvioUnico, MENSAJE_EN_DUDA } from "@/lib/envio-unico";
import { useAlSalir } from "@/lib/pantalla-conservada";
import { MOTIVO_PARA_DESHACER, type DatosParaDeshacer } from "./api";

const FALTA_EL_MOTIVO = `Escribí el motivo (entre ${MOTIVO_PARA_DESHACER.min} y ${MOTIVO_PARA_DESHACER.max} caracteres).`;

/** Nombres de los celulares que nombra un 409. */
function nombresDe(error: ApiError): string {
  const celulares = error.problem?.celulares;
  if (!Array.isArray(celulares)) return "";
  return celulares.map((c: { nombre?: unknown } | null) => c?.nombre).filter((n) => typeof n === "string").join(", ");
}

const textoDe = (error: ApiError, clave: string): string | null => {
  const valor = error.problem?.[clave];
  return typeof valor === "string" && valor !== "" ? valor : null;
};

/** Lo que no se puede arreglar en el diálogo: se cierra, se dice por qué y la ficha se vuelve a leer. */
function porQueNoSePudo(error: ApiError): ReactNode {
  const nombres = nombresDe(error);
  switch (error.problem?.codigo) {
    case "no_esta_entregado":
      return "Ya no figura entregado: puede que otra persona ya lo haya deshecho. Actualizamos la ficha.";
    case "sin_venta":
      return "El celular ya no figura vendido: puede que otra persona ya lo haya deshecho. Actualizamos la ficha.";
    case "entrega_cambio":
      return "Cambió mientras tenías la ficha abierta, así que no se deshizo nada. La actualizamos: fijate cómo quedó.";
    case "operacion_repetida":
      return "Ya había quedado deshecho con el intento anterior. No se hizo dos veces. Actualizamos la ficha.";
    case "venta_de_pedido": {
      const id = textoDe(error, "pedidoId");
      const pedido = `pedido ${textoDe(error, "pedidoNumero") ?? ""}`.trim();
      return (
        <>
          Se vendió con un pedido de la tienda: la entrega se deshace desde ahí.{" "}
          {id && <EnlaceEnTexto href={`/pedidos/${encodeURIComponent(id)}`}>Ir al {pedido}</EnlaceEnTexto>}
        </>
      );
    }
    case "venta_de_mostrador": {
      const id = textoDe(error, "ventaMostradorId");
      return (
        <>
          Se vendió en el mostrador: la venta se anula desde ahí.{" "}
          {id && <EnlaceEnTexto href={`/mostrador?venta=${encodeURIComponent(id)}`}>Ir a la venta</EnlaceEnTexto>}
        </>
      );
    }
    case "celular_recomprado":
      return `No se puede deshacer: después de esta venta el equipo volvió al local y tiene otra ficha${
        nombres && ` (${nombres})`
      }. Si esa ficha se cargó por error, archivala y probá de nuevo.`;
    case "celular_no_vendido":
      return `No se puede deshacer: ya no figura vendido por este pedido${nombres && `: ${nombres}`}. Actualizamos la ficha.`;
    default:
      if (error.status === 404) return "Ya no existe. Actualizamos la ficha.";
      // `stock_maximo` nombra el accesorio.
      return `${error.message} No cambió nada.`;
  }
}

/**
 * Deshacer una entrega o una venta ya cobrada (`entregas.anular`): el botón, el diálogo con el motivo y, en su lugar, cómo salió.
 * Se dibuja siempre que la persona pueda, también si ya no está entregado: así el resultado no se va con la ficha que cambió.
 */
export function DeshacerEntrega<T>({
  que,
  visto,
  queVaAPasar,
  onEnviar,
  onHecha,
  onRecargar,
}: {
  que: "entrega" | "venta";
  /** Cuándo se entregó o vendió, tal cual vino; null si no hay nada que deshacer acá. */
  visto: string | null;
  /** En pocas líneas: la plata, cómo queda y la garantía. */
  queVaAPasar: ReactNode;
  onEnviar: (token: string, datos: DatosParaDeshacer) => Promise<T>;
  /** Muestra lo que devolvió el servidor; lo que devuelve es el aviso de que salió bien. */
  onHecha: (respuesta: T) => string;
  onRecargar: () => void;
}) {
  const { user } = useAuth();
  const puedeGuardar = usePuedeGuardar();
  const idMotivo = useId();
  const [envio] = useState(() => new EnvioUnico());
  const [abierto, setAbierto] = useState(false);
  const [motivo, setMotivo] = useState("");
  const [enviando, setEnviando] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [resultado, setResultado] = useState<{ bien: boolean; texto: ReactNode; de: string | null } | null>(null);
  useAlSalir(() => setResultado(null));
  const boton = useRef<HTMLButtonElement>(null);
  const aviso = useRef<HTMLParagraphElement>(null);

  // Al cerrarse el diálogo, el foco queda en el aviso de cómo salió o, si se volvió sin hacer nada, en el botón.
  const estabaAbierto = useRef(false);
  useEffect(() => {
    if (estabaAbierto.current && !abierto) (aviso.current ?? boton.current)?.focus();
    estabaAbierto.current = abierto;
  }, [abierto]);

  function terminar(bien: boolean, texto: ReactNode) {
    setAbierto(false);
    setMotivo("");
    setResultado({ bien, texto, de: visto });
  }

  async function deshacer() {
    if (!user || visto === null) return;
    const texto = motivo.trim();
    if (texto.length < MOTIVO_PARA_DESHACER.min || texto.length > MOTIVO_PARA_DESHACER.max) return setError(FALTA_EL_MOTIVO);
    setError(null);
    setEnviando(true);
    try {
      const token = await user.getIdToken();
      const respuesta = await envio.enviar({ motivo: texto, visto }, (datos) => onEnviar(token, datos));
      terminar(true, onHecha(respuesta));
    } catch (e) {
      if (e instanceof ApiError && (e.status === 404 || e.status === 409)) {
        terminar(e.problem?.codigo === "operacion_repetida", porQueNoSePudo(e));
        onRecargar();
      } else if (e instanceof ApiError && e.status === 403) {
        setError("Tu rol no permite deshacer entregas ni ventas ya cobradas.");
      } else if (e instanceof ApiError && e.status < 500) {
        const delMotivo = e.problem?.codigo === "motivo_requerido" || e.problem?.codigo === "motivo_invalido";
        setError(delMotivo ? FALTA_EL_MOTIVO : e.message);
      } else {
        setError(MENSAJE_EN_DUDA);
      }
    } finally {
      setEnviando(false);
    }
  }

  // Si después se volvió a entregar, "quedó deshecha" ya no viene al caso.
  const mostrar = resultado?.bien && visto !== null && visto !== resultado.de ? null : resultado;
  if (visto === null && !mostrar) return null;

  return (
    <div className="deshacer-entrega">
      {visto !== null && !abierto && (
        <button
          ref={boton}
          type="button"
          className="btn btn-quiet"
          disabled={!puedeGuardar}
          title={tituloSinConexion(puedeGuardar)}
          onClick={() => {
            setResultado(null);
            setError(null);
            setAbierto(true);
          }}
        >
          Deshacer {que}
        </button>
      )}
      {visto !== null && abierto && (
        <DialogoConfirmacion
          titulo={`¿Deshacer la ${que}?`}
          textoConfirmar={`Sí, deshacer la ${que}`}
          ocupado={enviando}
          textoOcupado="Deshaciendo…"
          onConfirmar={() => void deshacer()}
          onVolver={() => setAbierto(false)}
        >
          <ul>{queVaAPasar}</ul>
          <div className="field">
            <label htmlFor={idMotivo}>Motivo</label>
            <textarea
              id={idMotivo}
              value={motivo}
              maxLength={MOTIVO_PARA_DESHACER.max}
              rows={2}
              required
              disabled={enviando}
              data-foco-inicial
              aria-invalid={error === FALTA_EL_MOTIVO || undefined}
              onChange={(e) => {
                setError(null);
                setMotivo(e.target.value);
              }}
            />
          </div>
          {error && (
            <p className="form-error" role="alert">
              {error}
            </p>
          )}
        </DialogoConfirmacion>
      )}
      {mostrar && (
        <p
          ref={aviso}
          tabIndex={-1}
          className={mostrar.bien ? "identity" : "form-error"}
          data-state={mostrar.bien ? "ok" : undefined}
          role={mostrar.bien ? "status" : "alert"}
        >
          {mostrar.texto}
        </p>
      )}
    </div>
  );
}
