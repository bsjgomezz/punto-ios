/** Evento propio que avisa que cambió el estado de la instalación (lo escucha `InstalacionProvider`). */
export const AVISO_INSTALACION = "puntoios:instalacion";

/**
 * Script del <head> (lo inserta el layout): `beforeinstallprompt` puede llegar antes de que React hidrate, así que se
 * guarda en `window` desde que carga la página. `preventDefault` saca la barrita de Chrome en el celular: la
 * instalación se ofrece desde el botón "Instalar app".
 *
 * Va en un módulo sin "use client" para que el layout (componente de servidor) reciba el texto y no una referencia.
 */
export const SCRIPT_INSTALACION = `(function(){try{var w=window,a=${JSON.stringify(
  AVISO_INSTALACION,
)};w.addEventListener("beforeinstallprompt",function(e){e.preventDefault();w.__puntoiosInstalar=e;w.dispatchEvent(new Event(a))});w.addEventListener("appinstalled",function(){w.__puntoiosInstalar=null;w.__puntoiosInstalada=true;w.dispatchEvent(new Event(a))})}catch(e){}})();`;
