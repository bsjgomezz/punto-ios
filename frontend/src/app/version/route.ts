/**
 * La versión publicada en este momento. Una pestaña abierta la compara con la suya al volver a ella (ver
 * features/pwa/registrar-sw.tsx): así se entera de una versión nueva sin recargar.
 */
export function GET() {
  return Response.json({ version: process.env.PUNTOIOS_VERSION ?? null });
}
