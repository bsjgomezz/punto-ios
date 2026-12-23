import { afterEach, describe, expect, it, vi } from "vitest";
import { ApiError, apiGet, rechazoDelEnvio } from "./client";

afterEach(() => vi.unstubAllGlobals());

describe("rechazoDelEnvio", () => {
  it("devuelve lo que dice el servidor ante un 413 o un texto inválido", () => {
    expect(rechazoDelEnvio(new ApiError(413, { codigo: "cuerpo_muy_grande", title: "Es demasiado grande." }))).toBe("Es demasiado grande.");
    expect(rechazoDelEnvio(new ApiError(400, { codigo: "texto_invalido", title: "Tiene caracteres raros." }))).toBe("Tiene caracteres raros.");
  });

  it("un 413 sin cuerpo (lo corta el camino, no la API) también se entiende", () => {
    expect(rechazoDelEnvio(new ApiError(413))).toBe("Lo que mandaste es demasiado grande.");
  });

  it("no se mete con los demás errores", () => {
    expect(rechazoDelEnvio(new ApiError(409, { codigo: "otro", title: "Otro" }))).toBeNull();
    expect(rechazoDelEnvio(new TypeError("Failed to fetch"))).toBeNull();
  });
});

describe("filtros con caracteres de control", () => {
  it("se sacan de la dirección; las letras, el tab y el salto de línea quedan", async () => {
    const fetchMock = vi.fn<(url: string) => Promise<Response>>(async () => new Response("{}"));
    vi.stubGlobal("fetch", fetchMock);
    const params = new URLSearchParams({ buscar: "Ñan\u0000dú\u001f\u0085 10%\t\nó" });
    await apiGet(`/api/v1/clientes?${params}`, "t");
    const buscado = new URL(fetchMock.mock.calls[0][0], "http://x").searchParams.get("buscar");
    expect(buscado).toBe("Ñandú 10%\t\nó");
  });
});
