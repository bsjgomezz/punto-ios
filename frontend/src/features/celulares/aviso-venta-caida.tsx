"use client";

import Link from "next/link";
import { IconoLapiz } from "@/components/icono-lapiz";
import { tituloSinConexion, usePuedeGuardar } from "@/features/pwa/use-puede-guardar";
import type { CelularResumen } from "./api";

type Props = {
  celular: Pick<CelularResumen, "marca" | "modelo" | "almacenamiento">;
  /** Con `celulares.gestionar`: sin él se ve el aviso, sin acciones. */
  puedeGestionar: boolean;
  /** Hay un cambio de estado en curso. */
  ocupado: boolean;
  error: string | null;
  onPublicar: () => void;
  /** Cómo se abre la edición: la dirección de la ficha (lista) o una acción (ficha). Sin él no hay lápiz. */
  editar?: string | (() => void);
};

/** Aviso de un celular oculto por una venta caída (`ventaCaida`): volver a publicarlo o editarlo antes. */
export function AvisoVentaCaida({ celular, puedeGestionar, ocupado, error, onPublicar, editar }: Props) {
  const puedeGuardar = usePuedeGuardar();

  return (
    <div
      className="aviso-destacado venta-caida"
      role="group"
      aria-label={`Venta caída de ${celular.marca} ${celular.modelo} ${celular.almacenamiento}`}
    >
      <p>La venta no se concretó: está fuera de la tienda.</p>
      {puedeGestionar && (
        <div className="venta-caida-acciones">
          <button
            type="button"
            className="btn"
            disabled={ocupado || !puedeGuardar}
            title={tituloSinConexion(puedeGuardar)}
            onClick={onPublicar}
          >
            Volver a publicar
          </button>
          {typeof editar === "string" ? (
            <Link href={editar} className="btn btn-quiet" aria-label="Editar" title="Editar">
              <IconoLapiz />
            </Link>
          ) : (
            editar && (
              <button type="button" className="btn btn-quiet" aria-label="Editar" title="Editar" onClick={editar}>
                <IconoLapiz />
              </button>
            )
          )}
        </div>
      )}
      {error && (
        <p className="form-error" role="alert">
          {error}
        </p>
      )}
    </div>
  );
}
