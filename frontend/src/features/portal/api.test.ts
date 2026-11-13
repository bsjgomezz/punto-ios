import { afterEach, describe, expect, it, vi } from "vitest";
import { ApiError } from "@/lib/api/client";
import { ESTADOS } from "@/features/reparaciones/api";
import { consultarPortal, mensajeDeErrorDelPortal, textoDeEstadoParaCliente } from "./api";

const portal = { nombre: "Ana", equipos: [], reparaciones: [] };
const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });

afterEach(() => {
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

describe("mensajeDeErrorDelPortal", () => {
  it("404: código inválido o vencido", () => {
    expect(mensajeDeErrorDelPortal(new ApiError(404, { codigo: "codigo_invalido" }))).toBe(
      "El código no es válido o ya no está vigente. Revisá el link que te enviamos o pedinos uno nuevo por WhatsApp.",
    );
  });

  it("429 con 30 segundos: 1 minuto (singular)", () => {
    const error = new ApiError(429, { codigo: "demasiados_intentos", reintentarEnSegundos: 30 });
    expect(mensajeDeErrorDelPortal(error)).toBe("Hiciste demasiadas consultas. Probá de nuevo en 1 minuto.");
  });

  it("429 con 90 segundos: redondea hacia arriba a 2 minutos", () => {
    const error = new ApiError(429, { codigo: "demasiados_intentos", reintentarEnSegundos: 90 });
    expect(mensajeDeErrorDelPortal(error)).toBe("Hiciste demasiadas consultas. Probá de nuevo en 2 minutos.");
  });

  it("429 sin el dato de espera", () => {
    expect(mensajeDeErrorDelPortal(new ApiError(429, { codigo: "demasiados_intentos" }))).toBe(
      "Hiciste demasiadas consultas. Esperá un momento y volvé a intentar.",
    );
  });

  it("cualquier otro error: mensaje genérico", () => {
    const generico = "No pudimos cargar la información. Verificá tu conexión e intentá de nuevo.";
    expect(mensajeDeErrorDelPortal(new ApiError(500))).toBe(generico);
    expect(mensajeDeErrorDelPortal(new TypeError("Failed to fetch"))).toBe(generico);
  });
});

describe("consultarPortal", () => {
  it("hace POST anónimo a /api/v1/portal/consulta con el código en el cuerpo", async () => {
    const fetchMock = vi.fn<(url: string, init?: RequestInit) => Promise<Response>>(() => Promise.resolve(json(portal)));
    vi.stubGlobal("fetch", fetchMock);

    await expect(consultarPortal("ABCD-1234")).resolves.toEqual(portal);

    expect(fetchMock).toHaveBeenCalledTimes(1);
    const [url, init] = fetchMock.mock.calls[0];
    expect(url).toMatch(/\/api\/v1\/portal\/consulta$/);
    expect(init?.method).toBe("POST");
    expect(JSON.parse(String(init?.body))).toEqual({ codigo: "ABCD-1234" });
    const headers = new Headers(init?.headers);
    expect(headers.has("Authorization")).toBe(false);
    expect(headers.get("Content-Type")).toBe("application/json");
  });

  it("lanza ApiError con el status y el cuerpo del problema", async () => {
    vi.stubGlobal("fetch", vi.fn(() => Promise.resolve(json({ title: "x", codigo: "codigo_invalido" }, 404))));
    await expect(consultarPortal("ERROR-404")).rejects.toMatchObject({ status: 404, problem: { codigo: "codigo_invalido" } });
  });

  it("deduplica consultas en vuelo del mismo código y no cachea las terminadas", async () => {
    let responder: (r: Response) => void = () => {};
    const fetchMock = vi.fn(
      () =>
        new Promise<Response>((resolve) => {
          responder = resolve;
        }),
    );
    vi.stubGlobal("fetch", fetchMock);

    const primera = consultarPortal("DEDUP-1");
    const segunda = consultarPortal(" DEDUP-1 ");
    expect(fetchMock).toHaveBeenCalledTimes(1);

    responder(json(portal));
    await expect(primera).resolves.toEqual(portal);
    await expect(segunda).resolves.toEqual(portal);

    const tercera = consultarPortal("DEDUP-1");
    expect(fetchMock).toHaveBeenCalledTimes(2);
    responder(json(portal));
    await expect(tercera).resolves.toEqual(portal);
  });

  it("el corte de un consumidor no cancela la consulta compartida", async () => {
    let responder: (r: Response) => void = () => {};
    const fetchMock = vi.fn(
      () =>
        new Promise<Response>((resolve) => {
          responder = resolve;
        }),
    );
    vi.stubGlobal("fetch", fetchMock);

    const control = new AbortController();
    const cortada = consultarPortal("CORTE-1", control.signal);
    const otra = consultarPortal("CORTE-1");
    control.abort();

    await expect(cortada).rejects.toMatchObject({ name: "AbortError" });
    responder(json(portal));
    await expect(otra).resolves.toEqual(portal);
    expect(fetchMock).toHaveBeenCalledTimes(1);
  });
});

describe("textoDeEstadoParaCliente", () => {
  it("tiene una frase para cada estado del catálogo", () => {
    for (const { codigo } of ESTADOS) {
      const texto = textoDeEstadoParaCliente(codigo);
      expect(texto.trim(), codigo).not.toBe("");
      expect(texto, codigo).not.toBe(codigo);
    }
  });

  it("frases clave", () => {
    expect(textoDeEstadoParaCliente("recibido")).toBe("Recibimos tu equipo");
    expect(textoDeEstadoParaCliente("listo_para_retirar")).toBe("¡Tu equipo está listo para retirar!");
    expect(textoDeEstadoParaCliente("esperando_aprobacion")).toBe("Te enviamos el presupuesto: esperamos tu respuesta");
    expect(textoDeEstadoParaCliente("entregado")).toBe("Entregado");
    expect(textoDeEstadoParaCliente("cancelado")).toBe("Cancelada");
  });

  it("con un estado desconocido devuelve algo (el código tal cual, como nombreDeEstado)", () => {
    expect(textoDeEstadoParaCliente("estado_nuevo")).toBe("estado_nuevo");
    expect(textoDeEstadoParaCliente("toString")).toBe("toString");
  });
});
