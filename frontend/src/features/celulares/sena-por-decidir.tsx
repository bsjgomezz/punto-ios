"use client";

import { useState } from "react";
import { useAuth } from "@/features/auth/auth-provider";
import { DialogoConfirmacion } from "@/features/cuenta/dialogo-confirmacion";
import { formatearMonto } from "@/features/reparaciones/api";
import { decidirSena, errorDeReserva, type Reserva } from "./reservas-api";

type Destino = "devuelta" | "retenida";

const MENSAJES_OK: Record<Destino, string> = {
  devuelta: "Seña marcada como devuelta.",
  retenida: "Seña marcada como retenida.",
};

/**
 * Botones "Seña devuelta" y "Seña retenida" de una reserva vencida o cancelada (seña por decidir). Se decide una sola
 * vez, así que cada uno pide confirmación. `onDecidida` recibe el mensaje para mostrar; `onRecargar`, si la reserva
 * cambió mientras tanto (por ejemplo, otra persona ya la decidió).
 */
export function AccionesDeSena({
  reserva,
  onDecidida,
  onRecargar,
}: {
  reserva: Pick<Reserva, "id" | "montoSena">;
  onDecidida: (mensaje: string) => void;
  onRecargar: () => void;
}) {
  const { user } = useAuth();
  const [confirmando, setConfirmando] = useState<Destino | null>(null);
  const [enviando, setEnviando] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function decidir(destino: Destino) {
    if (!user) return;
    setEnviando(true);
    try {
      await decidirSena(await user.getIdToken(), reserva.id, destino);
      setConfirmando(null);
      onDecidida(MENSAJES_OK[destino]);
    } catch (e) {
      const resultado = errorDeReserva(e, "No se pudo guardar qué pasó con la seña. Intentá de nuevo.");
      setConfirmando(null);
      setError(resultado.mensaje);
      if (resultado.recargar) onRecargar();
    } finally {
      setEnviando(false);
    }
  }

  const monto = formatearMonto(reserva.montoSena);

  return (
    <>
      {confirmando ? (
        <DialogoConfirmacion
          titulo={`¿Marcar la seña de ${monto} como ${confirmando}?`}
          textoConfirmar={confirmando === "devuelta" ? "Sí, marcar devuelta" : "Sí, marcar retenida"}
          ocupado={enviando}
          textoOcupado="Guardando…"
          onConfirmar={() => void decidir(confirmando)}
          onVolver={() => setConfirmando(null)}
        >
          <p>Queda registrado y no se puede cambiar después.</p>
        </DialogoConfirmacion>
      ) : (
        <div className="form-actions">
          <button
            type="button"
            className="btn"
            onClick={() => {
              setError(null);
              setConfirmando("devuelta");
            }}
          >
            Seña devuelta
          </button>
          <button
            type="button"
            className="btn btn-quiet"
            onClick={() => {
              setError(null);
              setConfirmando("retenida");
            }}
          >
            Seña retenida
          </button>
        </div>
      )}
      {error && (
        <p className="form-error" role="alert">
          {error}
        </p>
      )}
    </>
  );
}
