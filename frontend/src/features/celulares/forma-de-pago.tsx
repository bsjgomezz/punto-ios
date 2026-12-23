"use client";

import { useId, useState } from "react";
import { CampoMonto } from "@/components/campo-monto";
import { montoParaCampo, parsearMonto } from "@/features/accesorios/monto";
import { DialogoConfirmacion } from "@/features/cuenta/dialogo-confirmacion";
import { formatearMonto } from "@/features/reparaciones/api";
import { FORMAS_DE_PAGO_DEL_COSTO, type DatosDePagoDelCosto, type FormaDePagoDelCosto, type PagoDelCosto } from "./api";

/** Lo que se va eligiendo. `monto` null = no se tocó: es todo el costo, también si el costo cambia. */
export type PagoElegido = { forma: FormaDePagoDelCosto | null; monto: string | null };

export const PAGO_SIN_ELEGIR: PagoElegido = { forma: null, monto: null };

/** Para corregir uno guardado: si se había puesto todo el costo, sigue siendo todo el costo. */
export const pagoGuardado = (pago: PagoDelCosto | null | undefined, costo: number | null): PagoElegido =>
  pago
    ? { forma: pago.formaDePago, monto: pago.formaDePago === "sin_plata" || pago.montoPagado === costo ? null : montoParaCampo(pago.montoPagado) }
    : PAGO_SIN_ELEGIR;

/** Lo que se manda, o por qué todavía no se puede. `costo`: el que se está cargando. */
export function leerPago({ forma, monto }: PagoElegido, costo: number): DatosDePagoDelCosto | { error: string } {
  if (forma === null) return { error: "Elegí cómo lo pagaste." };
  if (forma === "sin_plata") return { formaDePago: forma, montoPagado: 0 };
  if (costo === 0) return { error: 'Si no costó nada, elegí "No puse plata (canje)".' };
  const pagado = monto === null ? costo : parsearMonto(monto);
  if (pagado === undefined || Number.isNaN(pagado) || pagado <= 0) {
    return { error: 'Escribí cuánta plata pusiste, como "40.000" o "1.500,50".' };
  }
  if (pagado > costo) return { error: `La plata que pusiste no puede ser más que el costo (${formatearMonto(costo)}).` };
  return { formaDePago: forma, montoPagado: pagado };
}

/** "¿Cómo lo pagaste?" y "¿Cuánta plata pusiste?". `costo` null o NaN: todavía no se escribió bien. */
export function CamposDePago({
  pago,
  costo,
  onCambio,
  deshabilitado,
  formas = FORMAS_DE_PAGO_DEL_COSTO,
  enfocar = false,
}: {
  pago: PagoElegido;
  costo: number | null;
  onCambio: (pago: PagoElegido) => void;
  deshabilitado: boolean;
  formas?: typeof FORMAS_DE_PAGO_DEL_COSTO;
  /** En un diálogo: el foco entra en la primera opción. */
  enfocar?: boolean;
}) {
  const id = useId();
  const pendiente = pago.forma === "pendiente";
  return (
    <>
      <fieldset className="field buscador-cliente forma-de-pago" disabled={deshabilitado}>
        <legend>¿Cómo lo pagaste?</legend>
        <div className="opciones-equipo">
          {formas.map((f, i) => (
            <label key={f.codigo} className="opcion">
              <input
                type="radio"
                name={`${id}-forma`}
                value={f.codigo}
                checked={pago.forma === f.codigo}
                data-foco-inicial={(enfocar && i === 0) || undefined}
                onChange={() => onCambio({ ...pago, forma: f.codigo })}
              />
              <span>{f.nombre}</span>
            </label>
          ))}
        </div>
      </fieldset>
      {pago.forma !== null && pago.forma !== "sin_plata" && (
        <CampoMonto
          id={`${id}-monto`}
          etiqueta={pendiente ? "¿Cuánta plata vas a poner?" : "¿Cuánta plata pusiste?"}
          valor={pago.monto ?? (costo === null || Number.isNaN(costo) ? "" : montoParaCampo(costo))}
          deshabilitado={deshabilitado}
          onCambio={(monto) => onCambio({ ...pago, monto })}
          descripcion="Si entregaste otro equipo en parte de pago, poné solo la diferencia."
        />
      )}
    </>
  );
}

const PAGADO = FORMAS_DE_PAGO_DEL_COSTO.filter((f) => f.codigo === "efectivo" || f.codigo === "transferencia");

/**
 * Marcar pagado algo que se debía, o corregir cómo se pagó, sin tocar el costo. `onEnviar` devuelve el error para mostrar acá, o
 * null si salió bien.
 */
export function DialogoDePagoDelCosto({
  que,
  costo,
  pago,
  modo,
  onEnviar,
  onVolver,
}: {
  /** "el equipo" o "Batería". */
  que: string;
  costo: number;
  pago: PagoDelCosto | null;
  modo: "marcar" | "corregir";
  onEnviar: (datos: DatosDePagoDelCosto) => Promise<string | null>;
  onVolver: () => void;
}) {
  const marcar = modo === "marcar";
  const [elegido, setElegido] = useState<PagoElegido>(() => {
    const guardado = pagoGuardado(pago, costo);
    return marcar ? { ...guardado, forma: null } : guardado;
  });
  const [enviando, setEnviando] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const habiaSalido = pago !== null && pago.pagadoEn !== null;

  async function confirmar() {
    const datos = leerPago(elegido, costo);
    if ("error" in datos) return setError(datos.error);
    setError(null);
    setEnviando(true);
    const fallo = await onEnviar(datos);
    // Si salió bien, el diálogo ya se cerró.
    if (fallo) {
      setError(fallo);
      setEnviando(false);
    }
  }

  return (
    <DialogoConfirmacion
      titulo={marcar ? `Marcar como pagado: ${que}` : `Cómo se pagó: ${que}`}
      textoConfirmar={marcar ? "Marcar como pagado" : "Guardar"}
      ocupado={enviando}
      textoOcupado="Guardando…"
      onConfirmar={() => void confirmar()}
      onVolver={onVolver}
    >
      <p>
        {habiaSalido
          ? "Lo que habías anotado vuelve a la cuenta y sale lo nuevo, con la fecha de hoy."
          : "La plata sale de la cuenta con la fecha de hoy."}{" "}
        El costo no cambia.
      </p>
      <CamposDePago
        pago={elegido}
        costo={costo}
        formas={marcar ? PAGADO : undefined}
        enfocar
        deshabilitado={enviando}
        onCambio={(p) => {
          setError(null);
          setElegido(p);
        }}
      />
      {error && (
        <p className="form-error" role="alert">
          {error}
        </p>
      )}
    </DialogoConfirmacion>
  );
}

/** Cómo se pagó, en una línea. `undefined` (servidor anterior): nada. */
export function TextoDePago({ pago, costo, fecha }: { pago: PagoDelCosto | null; costo: number; fecha: (iso: string) => string }) {
  if (pago === null) return <span className="client-meta">Sin dato de cómo se pagó</span>;
  const monto = formatearMonto(pago.montoPagado);
  if (pago.formaDePago === "pendiente") {
    return (
      <>
        <span className="stock-aviso">Falta pagar</span> {monto}
      </>
    );
  }
  if (pago.formaDePago === "sin_plata") return <>No pusiste plata (canje)</>;
  const medio = pago.formaDePago === "efectivo" ? "en efectivo" : "por transferencia";
  return (
    <>
      {pago.montoPagado === costo ? `Pagado ${medio}` : `Pusiste ${monto} ${medio}`}
      {pago.pagadoEn && <span className="client-meta"> · {fecha(pago.pagadoEn)}</span>}
    </>
  );
}
