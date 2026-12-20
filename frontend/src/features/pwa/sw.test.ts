import { readFileSync } from "node:fs";
import path from "node:path";
import { runInNewContext } from "node:vm";
import { describe, expect, it, vi } from "vitest";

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
