import { readFileSync } from "node:fs";
import path from "node:path";
import { runInNewContext } from "node:vm";
import { beforeEach, describe, expect, it, vi } from "vitest";

/*
 * public/sw.js es JS plano: se ejecuta en un contexto aparte con un `self` mínimo y se le pasan eventos fetch falsos
 * para ver si responde (respondWith) o deja el pedido al navegador.
 */
const ORIGEN = "https://punto-ios.vercel.app";

function cargarServiceWorker() {
  const oyentes: Record<string, (evento: unknown) => void> = {};
  const contexto = {
    self: {
      location: { href: `${ORIGEN}/sw.js?v=prueba`, origin: ORIGEN },
      addEventListener: (tipo: string, oyente: (evento: unknown) => void) => {
        oyentes[tipo] = oyente;
      },
      skipWaiting: vi.fn(),
    },
    caches: { open: vi.fn(async () => ({ match: vi.fn(), put: vi.fn() })), match: vi.fn(), keys: vi.fn(async () => []) },
    fetch: vi.fn(async () => new Response("ok")),
    URL,
    Promise,
  };
  const codigo = readFileSync(path.resolve(__dirname, "../../../public/sw.js"), "utf8");
  runInNewContext(codigo, contexto);
  return (url: string, { mode = "navigate", method = "GET" }: { mode?: string; method?: string } = {}) => {
    const respondWith = vi.fn();
    oyentes.fetch({
      request: { url, method, mode, destination: mode === "navigate" ? "document" : "", headers: new Headers() },
      respondWith,
      waitUntil: vi.fn(),
    });
    return respondWith;
  };
}

describe("public/sw.js", () => {
  it("no atiende las rutas de Firebase (/__/auth/handler, /__/auth/iframe, /__/…), ni siquiera navegaciones", () => {
    const pedir = cargarServiceWorker();
    for (const ruta of ["/__/auth/handler?apiKey=x", "/__/auth/iframe", "/__/firebase/init.json", "/__/auth/handler.js"]) {
      expect(pedir(`${ORIGEN}${ruta}`)).not.toHaveBeenCalled();
      expect(pedir(`${ORIGEN}${ruta}`, { mode: "no-cors" })).not.toHaveBeenCalled();
    }
  });

  it("sigue atendiendo las navegaciones normales y /ingresar", () => {
    const pedir = cargarServiceWorker();
    expect(pedir(`${ORIGEN}/panel`)).toHaveBeenCalledTimes(1);
    expect(pedir(`${ORIGEN}/ingresar`)).toHaveBeenCalledTimes(1);
  });
});

/** CacheStorage en memoria, por dirección completa (alcanza para lo que usa sw.js). */
function cachesEnMemoria() {
  const almacen = new Map<string, Map<string, Response>>();
  const direccion = (pedido: string | { url: string }) => new URL(typeof pedido === "string" ? pedido : pedido.url, ORIGEN).href;
  return {
    almacen,
    caches: {
      open: async (nombre: string) => {
        if (!almacen.has(nombre)) almacen.set(nombre, new Map());
        const cache = almacen.get(nombre)!;
        const add = async (pedido: string) => {
          const respuesta = await red.pedir(direccion(pedido));
          if (!respuesta.ok) throw new TypeError("addAll: respuesta mala");
          cache.set(direccion(pedido), respuesta);
        };
        return {
          match: async (pedido: string | { url: string }) => cache.get(direccion(pedido))?.clone(),
          put: async (pedido: string | { url: string }, respuesta: Response) => void cache.set(direccion(pedido), respuesta),
          add,
          addAll: async (pedidos: string[]) => void (await Promise.all(pedidos.map(add))),
        };
      },
      match: async (pedido: string | { url: string }, { cacheName }: { cacheName: string }) =>
        almacen.get(cacheName)?.get(direccion(pedido))?.clone(),
      keys: async () => [...almacen.keys()],
      delete: async (nombre: string) => almacen.delete(nombre),
    },
  };
}

/** El servidor: qué contesta cada dirección. `caida`: sin internet. */
const red = {
  caida: false,
  faltan: new Set<string>(),
  pedir: async (pedido: string | { url: string }): Promise<Response> => {
    const { pathname } = new URL(typeof pedido === "string" ? pedido : pedido.url, ORIGEN);
    if (red.caida) throw new TypeError("Failed to fetch");
    const html = `<link href="/_next/static/chunks/a.css"><script src="/_next/static/chunks/comun.js"></script>
      <script>self.__next_f.push([1,"\\"/_next/static/chunks${pathname}.js\\""])</script>${pathname}`;
    const respuesta = red.faltan.has(pathname)
      ? new Response("no está", { status: 404 })
      : new Response(/^\/(_next|icons)\//.test(pathname) ? pathname : html);
    Object.defineProperty(respuesta, "type", { value: "basic" });
    // `clone` de un Response de Node pierde el `type` puesto a mano: acá no importa, sw.js lo mira en el original.
    return respuesta;
  },
};

function instalarEn(memoria: ReturnType<typeof cachesEnMemoria>, version: string) {
  const oyentes: Record<string, (evento: unknown) => void> = {};
  const contexto = {
    self: {
      location: { href: `${ORIGEN}/sw.js?v=${version}`, origin: ORIGEN },
      addEventListener: (tipo: string, oyente: (evento: unknown) => void) => void (oyentes[tipo] = oyente),
      skipWaiting: vi.fn(),
    },
    caches: memoria.caches,
    fetch: red.pedir,
    setTimeout: () => 0,
    URL,
    Promise,
    Set,
    Error,
  };
  runInNewContext(readFileSync(path.resolve(__dirname, "../../../public/sw.js"), "utf8"), contexto);
  const esperar = async (tipo: string) => {
    const pendientes: Promise<unknown>[] = [];
    oyentes[tipo]({ waitUntil: (p: Promise<unknown>) => pendientes.push(p) });
    await Promise.all(pendientes);
  };
  return {
    contexto,
    instalar: () => esperar("install"),
    activar: () => esperar("activate"),
    async pedir(ruta: string, mode = "navigate"): Promise<string> {
      let respuesta: Promise<Response> | undefined;
      oyentes.fetch({
        request: { url: ORIGEN + ruta, method: "GET", mode, destination: "", headers: new Headers() },
        respondWith: (r: Promise<Response>) => (respuesta = r),
        waitUntil: () => undefined,
      });
      return (await respuesta!).text();
    },
  };
}

describe("public/sw.js sin internet", () => {
  beforeEach(() => {
    red.caida = false;
    red.faltan = new Set();
  });

  it("recién instalado, el panel, el stock y /sin-conexion abren con todos sus archivos aunque nunca se hayan visto", async () => {
    const memoria = cachesEnMemoria();
    const sw = instalarEn(memoria, "v1");
    await sw.instalar();
    await sw.activar();
    red.caida = true;
    for (const ruta of ["/sin-conexion", "/panel", "/accesorios", "/repuestos"]) {
      expect(await sw.pedir(ruta)).toContain(ruta);
      expect(await sw.pedir(`/_next/static/chunks${ruta}.js`, "no-cors")).toBe(`/_next/static/chunks${ruta}.js`);
    }
    expect(await sw.pedir("/_next/static/chunks/comun.js", "no-cors")).toBe("/_next/static/chunks/comun.js");
    // Una pantalla que no se guardó muestra la de sin conexión.
    expect(await sw.pedir("/clientes")).toContain("/sin-conexion");
    expect(await sw.pedir("/seguimiento/ABC")).toContain("/sin-conexion");
  });

  it("si un archivo de una pantalla no baja, se instala igual y esa pantalla no queda guardada a medias", async () => {
    red.faltan = new Set(["/_next/static/chunks/repuestos.js"]);
    const memoria = cachesEnMemoria();
    const sw = instalarEn(memoria, "v1");
    await sw.instalar();
    red.caida = true;
    expect(await sw.pedir("/accesorios")).toContain("/accesorios");
    expect(await sw.pedir("/repuestos")).toContain("/sin-conexion");
  });

  it("no se instala sin lo indispensable: queda el worker anterior", async () => {
    red.faltan = new Set(["/icons/icon-192.png"]);
    await expect(instalarEn(cachesEnMemoria(), "v1").instalar()).rejects.toThrow();
  });

  it("al actualizar guarda la versión anterior (otra pestaña puede seguir en ella) y borra las más viejas", async () => {
    const memoria = cachesEnMemoria();
    for (const version of ["v1", "v2", "v3"]) {
      const sw = instalarEn(memoria, version);
      await sw.instalar();
      (await memoria.caches.open(`puntoios-v1-${version}`)).put(`/_next/static/chunks/solo-${version}.js`, new Response(version));
      await sw.activar();
    }
    expect([...memoria.almacen.keys()]).toEqual(["puntoios-v1-v2", "puntoios-v1-v3"]);
    const v3 = instalarEn(memoria, "v3");
    red.caida = true;
    expect(await v3.pedir("/_next/static/chunks/solo-v2.js", "no-cors")).toBe("v2");
  });

  it("nunca toma el control solo: espera a que se toque Actualizar", async () => {
    const sw = instalarEn(cachesEnMemoria(), "v1");
    await sw.instalar();
    await sw.activar();
    expect(sw.contexto.self.skipWaiting).not.toHaveBeenCalled();
  });
});
