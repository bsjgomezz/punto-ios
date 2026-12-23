import { afterEach, describe, expect, it, vi } from "vitest";
import {
  contarNoLeidas,
  enlaceSeguro,
  formatearHoraRelativa,
  listarNotificaciones,
  marcarLeida,
  marcarTodasLeidas,
} from "./api";

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });

function stubFetch(cuerpo: unknown) {
  const fetchMock = vi.fn<(url: string, init?: RequestInit) => Promise<Response>>(() => Promise.resolve(json(cuerpo)));
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

afterEach(() => {
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

describe("llamadas a la API de notificaciones", () => {
  it("lista con filtro, página y tamaño en la query y el token en el header", async () => {
    const fetchMock = stubFetch({ items: [], page: 2, pageSize: 20, totalCount: 0, totalPages: 0 });

    await listarNotificaciones("tok", { soloNoLeidas: true, page: 2 });

    const [url, init] = fetchMock.mock.calls[0];
    expect(url).toContain("/api/v1/notificaciones?");
    const params = new URL(url).searchParams;
    expect(params.get("soloNoLeidas")).toBe("true");
    expect(params.get("page")).toBe("2");
    expect(params.get("pageSize")).toBe("20");
    expect(init?.method).toBe("GET");
    expect((init?.headers as Record<string, string>).Authorization).toBe("Bearer tok");
  });

  it("por defecto pide todas (soloNoLeidas=false) desde la página 1", async () => {
    const fetchMock = stubFetch({ items: [], page: 1, pageSize: 10, totalCount: 0, totalPages: 0 });

    await listarNotificaciones("tok", { pageSize: 10 });

    const params = new URL(fetchMock.mock.calls[0][0]).searchParams;
    expect(params.get("soloNoLeidas")).toBe("false");
    expect(params.get("page")).toBe("1");
    expect(params.get("pageSize")).toBe("10");
  });

  it("cuenta las no leídas con GET a /no-leidas", async () => {
    const fetchMock = stubFetch({ cantidad: 4 });

    expect(await contarNoLeidas("tok")).toEqual({ cantidad: 4 });
    const [url, init] = fetchMock.mock.calls[0];
    expect(url.endsWith("/api/v1/notificaciones/no-leidas")).toBe(true);
    expect(init?.method).toBe("GET");
  });

  it("marca una como leída con POST y cuerpo vacío", async () => {
    const fetchMock = stubFetch({ id: "n1" });

    await marcarLeida("tok", "n1");

    const [url, init] = fetchMock.mock.calls[0];
    expect(url.endsWith("/api/v1/notificaciones/n1/leida")).toBe(true);
    expect(init?.method).toBe("POST");
    expect(init?.body).toBe("{}");
  });

  it("marca todas como leídas con POST a /leidas", async () => {
    const fetchMock = stubFetch({ marcadas: 3 });

    expect(await marcarTodasLeidas("tok")).toEqual({ marcadas: 3 });
    const [url, init] = fetchMock.mock.calls[0];
    expect(url.endsWith("/api/v1/notificaciones/leidas")).toBe(true);
    expect(init?.method).toBe("POST");
    expect(init?.body).toBe("{}");
  });
});

describe("enlaceSeguro", () => {
  it("deja pasar rutas internas y manda lo demás a la lista", () => {
    expect(enlaceSeguro("/reparaciones/o1")).toBe("/reparaciones/o1");
    // "Ana P. dejó un comentario" abre Ajustes → Comentarios.
    expect(enlaceSeguro("/comentarios")).toBe("/comentarios");
    expect(enlaceSeguro("https://otro.com")).toBe("/notificaciones");
    expect(enlaceSeguro("//otro.com")).toBe("/notificaciones");
    expect(enlaceSeguro("javascript:alert(1)")).toBe("/notificaciones");
    expect(enlaceSeguro(null)).toBe("/notificaciones");
  });
});

describe("formatearHoraRelativa", () => {
  // Fechas en hora local para que "ayer" no dependa de la zona horaria de la máquina.
  const ahora = new Date(2026, 10, 26, 15, 0, 0);
  const hace = (ms: number) => new Date(ahora.getTime() - ms).toISOString();

  it("menos de un minuto: recién", () => {
    expect(formatearHoraRelativa(hace(30_000), ahora)).toBe("recién");
  });

  it("minutos", () => {
    expect(formatearHoraRelativa(hace(5 * 60_000), ahora)).toBe("hace 5 min");
    expect(formatearHoraRelativa(hace(59 * 60_000), ahora)).toBe("hace 59 min");
  });

  it("horas", () => {
    expect(formatearHoraRelativa(hace(2 * 3_600_000), ahora)).toBe("hace 2 h");
    expect(formatearHoraRelativa(hace(23 * 3_600_000), ahora)).toBe("hace 23 h");
  });

  it("ayer (día calendario anterior, más de 24 h)", () => {
    expect(formatearHoraRelativa(new Date(2026, 10, 25, 9, 0).toISOString(), ahora)).toBe("ayer");
  });

  it("antes de ayer: fecha corta", () => {
    expect(formatearHoraRelativa(new Date(2026, 10, 12, 9, 0).toISOString(), ahora)).toBe("12 nov");
  });

  it("de otro año: fecha corta con el año", () => {
    expect(formatearHoraRelativa(new Date(2025, 0, 3, 9, 0).toISOString(), ahora)).toBe("3 ene 2025");
  });
});
