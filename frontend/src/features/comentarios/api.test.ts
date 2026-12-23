import { afterEach, describe, expect, it, vi } from "vitest";
import { API_BASE_URL } from "@/lib/api/config";
import {
  borrarComentario,
  borrarMiComentario,
  comentarDesdeElPortal,
  consultarComentariosDelPortal,
  listarComentarios,
  listarComentariosDelLocal,
  mostrarComentario,
  obtenerMisComentarios,
  publicarMiComentario,
} from "./api";
import { comentarioDeEjemplo, delLocalDeEjemplo, misComentariosDeEjemplo, paginaDe } from "./ejemplos.test-utils";

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });

function stubFetch(responder: () => Response) {
  const fetchMock = vi.fn<(url: string, init?: RequestInit) => Promise<Response>>(async () => responder());
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}
/** Método, ruta con su consulta y cuerpo del primer pedido. */
const pedido = (fetchMock: ReturnType<typeof stubFetch>) => {
  const [url, init] = fetchMock.mock.calls[0];
  return [init?.method, url.replace(API_BASE_URL, ""), init?.body ? JSON.parse(String(init.body)) : undefined];
};
const autorizacion = (fetchMock: ReturnType<typeof stubFetch>) => new Headers(fetchMock.mock.calls[0][1]?.headers).get("Authorization");

afterEach(() => {
  vi.unstubAllGlobals();
});

describe("comentarios públicos", () => {
  it("se piden sin sesión, en la misma base que el catálogo", async () => {
    const fetchMock = stubFetch(() => json(paginaDe([comentarioDeEjemplo()], 1, 2)));
    expect(await listarComentarios(1)).toEqual({ items: [comentarioDeEjemplo()], page: 1, totalPages: 2 });
    expect(pedido(fetchMock)).toEqual(["GET", "/api/v1/publico/comentarios?page=1&pageSize=12", undefined]);
    expect(autorizacion(fetchMock)).toBeNull();
  });

  it("descarta lo que no tiene forma de comentario", async () => {
    stubFetch(() => json(paginaDe([comentarioDeEjemplo(), null, { id: "x" }, { ...comentarioDeEjemplo({ id: "c2" }), estrellas: 9 }])));
    expect((await listarComentarios(1)).items.map((c) => c.id)).toEqual(["c1"]);
  });

  it("una respuesta rara es un error, no una lista", async () => {
    stubFetch(() => json({ hola: 1 }));
    await expect(listarComentarios(1)).rejects.toThrow();
  });
});

describe("comentarios del cliente", () => {
  it("con la cuenta: los pide, publica y borra con su sesión", async () => {
    let fetchMock = stubFetch(() => json(misComentariosDeEjemplo()));
    expect(await obtenerMisComentarios("tok")).toEqual(misComentariosDeEjemplo());
    expect(pedido(fetchMock)).toEqual(["GET", "/api/v1/mi-cuenta/comentarios", undefined]);
    expect(autorizacion(fetchMock)).toBe("Bearer tok");

    fetchMock = stubFetch(() => json({}, 201));
    await publicarMiComentario("tok", { tipo: "pedido", id: "p12" }, { estrellas: 4, texto: "Todo llegó bien." });
    expect(pedido(fetchMock)).toEqual([
      "POST",
      "/api/v1/mi-cuenta/comentarios",
      { tipo: "pedido", id: "p12", estrellas: 4, texto: "Todo llegó bien." },
    ]);

    fetchMock = stubFetch(() => new Response(null, { status: 204 }));
    await borrarMiComentario("tok", "a/b");
    expect(pedido(fetchMock)).toEqual(["DELETE", "/api/v1/mi-cuenta/comentarios/a%2Fb", undefined]);
  });

  it("una respuesta sin la forma acordada es un error", async () => {
    stubFetch(() => json({ nombre: "Ana", reparaciones: [] }));
    await expect(obtenerMisComentarios("tok")).rejects.toThrow();
  });

  it("con el código: va en el cuerpo, nunca en la dirección, y sin sesión", async () => {
    let fetchMock = stubFetch(() => json(misComentariosDeEjemplo()));
    await consultarComentariosDelPortal(" SECRETO-1 ");
    expect(pedido(fetchMock)).toEqual(["POST", "/api/v1/portal/comentarios/consulta", { codigo: "SECRETO-1" }]);
    expect(autorizacion(fetchMock)).toBeNull();

    fetchMock = stubFetch(() => json({}, 201));
    await comentarDesdeElPortal(" SECRETO-1 ", "rep-77", { estrellas: 5, texto: "Quedó como nuevo." });
    expect(pedido(fetchMock)).toEqual([
      "POST",
      "/api/v1/portal/comentarios",
      { codigo: "SECRETO-1", id: "rep-77", estrellas: 5, texto: "Quedó como nuevo." },
    ]);
    expect(fetchMock.mock.calls.every(([url]) => !url.includes("SECRETO"))).toBe(true);
  });

  it("dos consultas a la vez con el mismo código gastan una sola del límite", async () => {
    const fetchMock = stubFetch(() => json(misComentariosDeEjemplo()));
    await Promise.all([consultarComentariosDelPortal("DOBLE"), consultarComentariosDelPortal("DOBLE")]);
    expect(fetchMock).toHaveBeenCalledTimes(1);
    await consultarComentariosDelPortal("DOBLE");
    expect(fetchMock).toHaveBeenCalledTimes(2);
  });
});

describe("comentarios para el local", () => {
  it("lista por estado, con búsqueda y página", async () => {
    const fetchMock = stubFetch(() => json(paginaDe([delLocalDeEjemplo()])));
    await listarComentariosDelLocal("tok", { estado: "borrados", q: " ana ", page: 2 });
    expect(pedido(fetchMock)).toEqual(["GET", "/api/v1/comentarios?estado=borrados&page=2&pageSize=20&q=ana", undefined]);
    expect(autorizacion(fetchMock)).toBe("Bearer tok");
  });

  it("borra y vuelve a mostrar", async () => {
    let fetchMock = stubFetch(() => json(delLocalDeEjemplo()));
    await borrarComentario("tok", "c1");
    expect(pedido(fetchMock).slice(0, 2)).toEqual(["POST", "/api/v1/comentarios/c1/borrar"]);
    fetchMock = stubFetch(() => json(delLocalDeEjemplo()));
    await mostrarComentario("tok", "c1");
    expect(pedido(fetchMock).slice(0, 2)).toEqual(["POST", "/api/v1/comentarios/c1/mostrar"]);
  });
});
