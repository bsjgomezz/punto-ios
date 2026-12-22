"use client";

import { usePathname, useRouter, useSearchParams } from "next/navigation";
import { useState } from "react";

/**
 * Filtro con el que se abrió una pantalla desde "Para hacer hoy" (`/pedidos?pago=informado`).
 *
 * `claves` son las consultas que la pantalla conoce ("pago=informado"); cualquier otra se ignora. `alLlegar` deja los
 * filtros de la pantalla en lo que pide la clave, antes del primer pedido al servidor.
 *
 * Next conserva la pantalla con su estado al navegar, así que no alcanza con leer la dirección al montar: se aplica una vez
 * por visita. `bfcacheId` cambia al tocar un enlace y no al ir atrás: tocar otra vez el renglón empieza de nuevo, y volver
 * de una ficha deja la lista como estaba. Una pantalla conservada pero oculta ve la dirección de otra: por eso `ruta`.
 *
 * `soltar` saca el filtro de la dirección (al ver todo o elegir otro a mano): recargar no lo trae de vuelta.
 */
export function useLlegadaFiltrada<Clave extends string>(
  ruta: string,
  claves: readonly Clave[],
  alLlegar: (clave: Clave) => void,
): { filtro: Clave | null; soltar: () => void } {
  const enEstaPantalla = usePathname() === ruta;
  const parametros = useSearchParams();
  const { bfcacheId } = useRouter();

  const pedida = enEstaPantalla
    ? (claves.find((clave) => {
        const [parametro, valor] = clave.split("=");
        return parametros.get(parametro) === valor;
      }) ?? null)
    : null;
  const visita = pedida === null ? null : `${pedida}|${bfcacheId}`;

  const [aplicada, setAplicada] = useState<{ visita: string | null; filtro: Clave | null }>({ visita: null, filtro: null });
  if (pedida !== null && visita !== aplicada.visita) {
    setAplicada({ visita, filtro: pedida });
    alLlegar(pedida);
  } else if (pedida === null && aplicada.filtro === null && aplicada.visita !== null) {
    // Ya se soltó y la dirección quedó limpia: si vuelve a aparecer, es otra llegada.
    setAplicada({ visita: null, filtro: null });
  }

  function soltar() {
    if (aplicada.filtro === null) return;
    setAplicada((a) => ({ ...a, filtro: null }));
    window.history.replaceState(null, "", ruta);
  }

  return { filtro: aplicada.filtro, soltar };
}
