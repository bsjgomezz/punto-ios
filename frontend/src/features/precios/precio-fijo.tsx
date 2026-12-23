import { formatearMonto } from "@/features/reparaciones/api";
import { FALTA_EL_PRECIO, LO_CAMBIA_GESTION } from "./reglas";

/** Un precio que quien mira no puede cambiar (falta `precios.definir`): se lee, no es un campo apagado. */
export function PrecioFijo({ etiqueta, monto, nota }: { etiqueta: string; monto: number | null; nota?: string }) {
  return (
    <div className="field" role="group" aria-label={etiqueta}>
      <p className="ficha-subtitulo">{etiqueta}</p>
      <p className="precio-fijo">{monto === null ? "Sin precio" : formatearMonto(monto)}</p>
      <p className="monto-ayuda">{nota ?? (monto === null ? FALTA_EL_PRECIO : LO_CAMBIA_GESTION)}</p>
    </div>
  );
}
