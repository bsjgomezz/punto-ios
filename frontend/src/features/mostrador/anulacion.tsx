"use client";

import { useState } from "react";
import { useAuth } from "@/features/auth/auth-provider";
import { tituloSinConexion, usePuedeGuardar } from "@/features/pwa/use-puede-guardar";
import { LIMITES_VENTA, anularVenta, type VentaDeMostrador } from "./api";
import { mensajeDeError } from "./mensajes";

type Borrador = { id: string; motivo: string; enviando: boolean; error: string | null };

export type Anulacion = {
  /** Id de la venta que se está por anular; null si ninguna. */
  id: string | null;
  borrador: Borrador | null;
  abrir: (id: string) => void;
  cerrar: () => void;
  escribir: (motivo: string) => void;
  confirmar: () => Promise<void>;
};

/** Anular una venta con su motivo. `onAnulada` recibe la venta ya anulada. */
export function useAnulacion(onAnulada: (venta: VentaDeMostrador) => void): Anulacion {
  const { user } = useAuth();
  const [borrador, setBorrador] = useState<Borrador | null>(null);

  async function confirmar() {
    if (!user || !borrador || borrador.enviando) return;
    const motivo = borrador.motivo.trim();
    if (motivo.length < LIMITES_VENTA.motivoMin) {
      return setBorrador({ ...borrador, error: `Escribí el motivo (al menos ${LIMITES_VENTA.motivoMin} caracteres).` });
    }
    setBorrador({ ...borrador, enviando: true, error: null });
    try {
      const anulada = await anularVenta(await user.getIdToken(), borrador.id, motivo);
      setBorrador(null);
      onAnulada(anulada);
    } catch (error) {
      setBorrador({ ...borrador, enviando: false, error: mensajeDeError(error) });
    }
  }

  return {
    id: borrador?.id ?? null,
    borrador,
    abrir: (id) => setBorrador({ id, motivo: "", enviando: false, error: null }),
    cerrar: () => setBorrador(null),
    escribir: (motivo) => setBorrador((b) => b && { ...b, motivo, error: null }),
    confirmar,
  };
}

const enLista = new Intl.ListFormat("es", { type: "conjunction" });

/** "El iPhone 13 va a quedar en Volver a publicar."; null si la venta no lleva celulares. */
function avisoDeCelulares(venta: VentaDeMostrador): string | null {
  const nombres = (venta.celulares ?? []).map((c) => c.nombre);
  if (nombres.length === 0) return null;
  const lista = enLista.format(nombres.map((n, i) => `${i === 0 ? "El" : "el"} ${n}`));
  return `${lista} ${nombres.length === 1 ? "va" : "van"} a quedar en “Volver a publicar”.`;
}

/** Motivo y confirmación. Se muestra solo si `anulacion` está abierta para esta venta. */
export function FormularioDeAnulacion({ venta, anulacion }: { venta: VentaDeMostrador; anulacion: Anulacion }) {
  const puedeGuardar = usePuedeGuardar();
  const { borrador } = anulacion;
  if (borrador?.id !== venta.id) return null;
  const aviso = avisoDeCelulares(venta);

  return (
    <div className="mostrador-anular no-imprimir">
      {aviso && <p className="mostrador-anular-aviso">{aviso}</p>}
      <div className="field">
        <label htmlFor={`motivo-${venta.id}`}>Motivo de la anulación de {venta.numero}</label>
        <input
          id={`motivo-${venta.id}`}
          value={borrador.motivo}
          maxLength={LIMITES_VENTA.motivoMax}
          disabled={borrador.enviando}
          onChange={(e) => anulacion.escribir(e.target.value)}
        />
      </div>
      {borrador.error && (
        <p className="form-error" role="alert">
          {borrador.error}
        </p>
      )}
      <div className="form-actions">
        <button type="button" className="btn btn-quiet" disabled={borrador.enviando} onClick={anulacion.cerrar}>
          No anular
        </button>
        <button
          type="button"
          className="btn"
          disabled={borrador.enviando || !puedeGuardar}
          title={tituloSinConexion(puedeGuardar)}
          onClick={() => void anulacion.confirmar()}
        >
          {borrador.enviando ? "Anulando…" : venta.items.length > 0 ? "Anular y devolver stock" : "Anular la venta"}
        </button>
      </div>
    </div>
  );
}
