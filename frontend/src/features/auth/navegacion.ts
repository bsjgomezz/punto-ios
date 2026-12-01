/**
 * Navega con carga completa. Tras ingresar evita reutilizar pantallas que Next conserva en memoria
 * (con `cacheComponents`), como el formulario trabado en "Ingresando…".
 */
export function irConCargaCompleta(destino: string): void {
  window.location.replace(destino);
}
