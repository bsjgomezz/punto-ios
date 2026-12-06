/**
 * El iPhone que eligió la persona en la tienda, recordado en este navegador (localStorage) para la próxima visita.
 * Todo envuelto en try/catch: con el almacenamiento bloqueado (modo privado, cookies apagadas) la tienda anda igual,
 * solo que no recuerda. Se expone como "store" externo para leerlo con useSyncExternalStore (sin desfase de hidratación).
 */

export const CLAVE_MODELO = "punto-ios:tienda:modelo";

const oyentes = new Set<() => void>();

function avisar() {
  for (const oyente of oyentes) oyente();
}

export function leerModeloRecordado(): string | null {
  try {
    const valor = window.localStorage.getItem(CLAVE_MODELO)?.trim();
    return valor ? valor : null;
  } catch {
    return null;
  }
}

/** Guarda el modelo elegido; null lo olvida ("Todos"). */
export function recordarModelo(modelo: string | null): void {
  try {
    if (modelo) window.localStorage.setItem(CLAVE_MODELO, modelo);
    else window.localStorage.removeItem(CLAVE_MODELO);
  } catch {
    // Sin almacenamiento: no se recuerda, y nada más.
  }
  avisar();
}

/** Suscripción para useSyncExternalStore: cambios de esta pestaña y de otras (evento "storage"). */
export function suscribirModeloRecordado(oyente: () => void): () => void {
  oyentes.add(oyente);
  const alCambiarEnOtraPestana = (evento: StorageEvent) => {
    if (evento.key === null || evento.key === CLAVE_MODELO) oyente();
  };
  window.addEventListener("storage", alCambiarEnOtraPestana);
  return () => {
    oyentes.delete(oyente);
    window.removeEventListener("storage", alCambiarEnOtraPestana);
  };
}
