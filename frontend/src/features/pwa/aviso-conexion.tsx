"use client";

import { useConexion, type EstadoConexion } from "./use-conexion";

const TEXTOS: Record<Exclude<EstadoConexion, "en-linea">, string> = {
  "sin-internet":
    "Sin conexión. Podés ver el stock; para cobrar, abrir o cerrar la caja o cargar gastos esperá a que vuelva internet.",
  "sin-servidor": "No se puede conectar con el servidor del local. Revisá que la notebook esté prendida.",
};

/**
 * Franja arriba de las pantallas del personal cuando no hay conexión (F12, S35c). Es `sticky`: empuja el contenido en
 * lugar de taparlo y sigue a la vista al bajar. La región viva queda siempre montada (vacía y sin alto en línea) para
 * que el lector de pantalla anuncie el cambio.
 */
export function AvisoConexion() {
  const estado = useConexion();
  const texto = estado === "en-linea" ? null : TEXTOS[estado];

  return (
    <div className="aviso-conexion" data-estado={estado} role="status" aria-live="polite">
      {texto && <p className="aviso-conexion-texto">{texto}</p>}
    </div>
  );
}
