"use client";

import { useEffect } from "react";
import { PantallaDeAviso } from "@/features/sistema/pantalla-de-aviso";
import { reintentar } from "@/features/sistema/reintentar";

/** Una pantalla falló al dibujarse: el resto de la app sigue andando. */
export default function ErrorDePantalla({ error, retry }: { error: unknown; retry: () => void }) {
  useEffect(() => {
    console.error(error);
  }, [error]);

  return (
    <PantallaDeAviso
      titulo="Algo salió mal"
      texto="Esta pantalla no se pudo mostrar. Lo que ya habías guardado no se perdió: probá de nuevo."
      accion={
        <button type="button" className="btn" onClick={() => reintentar(error, retry)}>
          Reintentar
        </button>
      }
    />
  );
}
