/**
 * Falta un archivo de la app: se publicó una versión nueva con la pestaña abierta, o se cortó internet justo al bajarlo. Volver
 * a dibujar no alcanza, porque el navegador ya dio por perdido ese archivo: hay que recargar.
 */
export function faltaUnArchivo(error: unknown): boolean {
  if (!(error instanceof Error)) return false;
  return error.name === "ChunkLoadError" || /failed to load chunk|loading (css )?chunk|dynamically imported module|module script failed/i.test(error.message);
}

/** Lo que hace "Reintentar" en las pantallas de error. */
export function reintentar(error: unknown, volverADibujar: () => void): void {
  if (faltaUnArchivo(error)) window.location.reload();
  else volverADibujar();
}
