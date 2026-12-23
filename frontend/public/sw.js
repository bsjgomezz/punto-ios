/*
 * Service worker de Punto iOS (F12, S35b). JS plano, sin build.
 *
 * - /_next/static/*, /icons/* y fuentes del mismo origen: primero la caché (son archivos con hash).
 * - Navegaciones (HTML) del mismo origen: primero la red; sin red, la copia guardada de esa ruta o /sin-conexion.
 * - Al instalarse guarda /sin-conexion, el panel y las listas de stock con todos sus archivos (JS, CSS y fuentes): así abren
 *   sin internet aunque nunca se hayan abierto, y también apenas se actualiza la app.
 * - Nunca se guarda: otro origen (el backend), /seguimiento/*, /ingresar, métodos que no sean GET, ni los pedidos
 *   internos de Next (RSC y prefetch), que siempre van a la red.
 * - /__/* (el ingreso con Google, /__/auth/*, que next.config.ts reenvía a Firebase): el worker ni lo toca, ni
 *   siquiera las navegaciones; lo atiende el navegador directo con la red.
 * - La versión nueva no se activa sola: espera el mensaje { tipo: "ACTUALIZAR" } de la página.
 *
 * Cada build registra /sw.js?v=<versión>: cambia la URL, el navegador instala el worker nuevo y el caché lleva esa
 * versión en el nombre. Al activarse se borran los viejos menos el de la versión anterior: "Actualizar" no recarga las otras
 * pestañas, y las que siguen abiertas todavía piden archivos de esa versión, que el servidor ya no tiene.
 */

const VERSION = new URL(self.location.href).searchParams.get("v") || "sin-version";
const PREFIJO = "puntoios-v1";
const CACHE = PREFIJO + "-" + VERSION;
const SIN_CONEXION = "/sin-conexion";
/** Lo que tiene que abrir sin internet: el panel (con él arranca la app instalada) y el stock guardado en el equipo. */
const PANTALLAS_SIN_RED = [SIN_CONEXION, "/panel", "/accesorios", "/repuestos"];
/** Tope para bajar esas pantallas: con una red pésima la instalación termina igual, sin ellas. */
const ESPERA_MAXIMA_MS = 30000;
const PRECACHE = [
  SIN_CONEXION,
  "/icons/icon-192.png",
  "/icons/icon-512.png",
  "/icons/icon-maskable-512.png",
  "/icons/apple-touch-icon.png",
  "/icons/favicon-32.png",
];

self.addEventListener("install", (event) => {
  event.waitUntil(instalar());
});

async function instalar() {
  const cache = await caches.open(CACHE);
  await cache.addAll(PRECACHE);
  // Lo que sigue es un agregado: si algo no baja, el worker se instala igual. Nunca puede trabar una versión nueva.
  const pantallas = Promise.allSettled(PANTALLAS_SIN_RED.map((ruta) => guardarPantalla(cache, ruta)));
  await Promise.race([pantallas, new Promise((listo) => setTimeout(listo, ESPERA_MAXIMA_MS))]);
}

/** Guarda una pantalla con sus archivos. El HTML va al final: sin todos sus archivos abriría en blanco. */
async function guardarPantalla(cache, ruta) {
  const respuesta = await fetch(ruta);
  if (!sePuedeGuardar(respuesta)) throw new Error("No se puede guardar " + ruta);
  const html = await respuesta.clone().text();
  const archivos = new Set(html.match(/\/_next\/static\/[^"'\\\s<>()&]+/g));
  await Promise.all(
    [...archivos].map(async (archivo) => {
      if (!(await cache.match(archivo))) await cache.add(archivo);
    }),
  );
  await cache.put(self.location.origin + ruta, respuesta);
}

/** Solo respuestas buenas y propias. Una redirigida no sirve para una navegación: el navegador la rechaza. */
function sePuedeGuardar(respuesta) {
  return respuesta.ok && respuesta.type === "basic" && !respuesta.redirected;
}

/** Los cachés de versiones anteriores, del más viejo al más nuevo. */
async function cachesAnteriores() {
  const claves = await caches.keys();
  return claves.filter((clave) => clave.startsWith(PREFIJO) && clave !== CACHE);
}

self.addEventListener("activate", (event) => {
  event.waitUntil(
    cachesAnteriores().then((claves) => Promise.all(claves.slice(0, -1).map((clave) => caches.delete(clave)))),
  );
});

/** Busca en el caché de esta versión y, si no está, en el de la anterior. */
async function buscarGuardado(clave) {
  for (const nombre of [CACHE, ...(await cachesAnteriores()).reverse()]) {
    const guardada = await caches.match(clave, { cacheName: nombre });
    if (guardada) return guardada;
  }
  return undefined;
}

self.addEventListener("message", (event) => {
  if (event.data && event.data.tipo === "ACTUALIZAR") self.skipWaiting();
});

/** Rutas que nunca se guardan: el portal del cliente (lleva su código) y el ingreso. */
function esPrivada(ruta) {
  return ruta === "/seguimiento" || ruta.startsWith("/seguimiento/") || ruta === "/ingresar" || ruta.startsWith("/ingresar/");
}

/** Rutas reservadas de Firebase (/__/auth/handler, /__/auth/iframe…): nunca pasan por el worker. */
function esDeFirebase(url) {
  return url.pathname.startsWith("/__/");
}

/** Pedidos internos del router de Next (payload RSC y prefetch): siempre a la red, sin guardar. */
function esPedidoDeNext(request, url) {
  return (
    url.searchParams.has("_rsc") ||
    request.headers.get("RSC") === "1" ||
    request.headers.has("Next-Router-Prefetch") ||
    request.headers.has("Next-Router-State-Tree")
  );
}

function esEstatico(request, url) {
  return url.pathname.startsWith("/_next/static/") || url.pathname.startsWith("/icons/") || request.destination === "font";
}

self.addEventListener("fetch", (event) => {
  const request = event.request;
  if (request.method !== "GET") return;
  const url = new URL(request.url);
  if (url.origin !== self.location.origin) return;
  if (esDeFirebase(url)) return;
  if (esPedidoDeNext(request, url)) return;

  if (esPrivada(url.pathname)) {
    // Nunca se guardan; sin red, en vez del error del navegador se ve la página de sin conexión.
    if (request.mode === "navigate") event.respondWith(soloRed(request));
    return;
  }

  if (request.mode === "navigate") {
    event.respondWith(navegar(event, url));
    return;
  }
  if (esEstatico(request, url)) {
    event.respondWith(primeroCache(event));
  }
});

/*
 * La copia se guarda en segundo plano (waitUntil): esperar a cache.put antes de devolver la respuesta frenaría el
 * HTML que Next manda de a partes (streaming) hasta que llegue entero.
 */
async function navegar(event, url) {
  // La copia se guarda por ruta, sin la query: /accesorios?pagina=2 sin red muestra la última /accesorios.
  const clave = url.origin + url.pathname;
  const cache = await caches.open(CACHE);
  try {
    const respuesta = await fetch(event.request);
    if (sePuedeGuardar(respuesta)) event.waitUntil(cache.put(clave, respuesta.clone()));
    return respuesta;
  } catch (error) {
    const copia = (await buscarGuardado(clave)) || (await buscarGuardado(SIN_CONEXION));
    if (copia) return copia;
    throw error;
  }
}

async function soloRed(request) {
  try {
    return await fetch(request);
  } catch (error) {
    const pagina = await buscarGuardado(SIN_CONEXION);
    if (pagina) return pagina;
    throw error;
  }
}

async function primeroCache(event) {
  const request = event.request;
  const cache = await caches.open(CACHE);
  const guardada = await buscarGuardado(request);
  if (guardada) return guardada;
  const respuesta = await fetch(request);
  if (respuesta.ok && respuesta.type === "basic") {
    event.waitUntil(cache.put(request, respuesta.clone()));
  }
  return respuesta;
}
