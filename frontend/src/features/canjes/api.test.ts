import { afterEach, describe, expect, it, vi } from "vitest";
import { ApiError } from "@/lib/api/client";
import { API_BASE_URL } from "@/lib/api/config";
import {
  aceptarOferta,
  campoDelError,
  cancelarMiCanje,
  cerrarCanje,
  codigoDeError,
  crearSolicitudDeCanje,
  enviarOferta,
  listarCanjes,
  listarMisCanjes,
  obtenerImagenDeMiCanje,
  obtenerModelos,
  rechazarOferta,
  type DatosDeSolicitud,
} from "./api";

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });

function stubFetch(cuerpo: unknown = {}) {
  const fetchMock = vi.fn<(url: string, init?: RequestInit) => Promise<Response>>(() => Promise.resolve(json(cuerpo)));
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

afterEach(() => {
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

const jpeg = (nombre: string) => new File([new Uint8Array([0xff, 0xd8, 0xff])], nombre, { type: "image/jpeg" });

const datos: DatosDeSolicitud = {
  celularInteresId: null,
  modelo: "iphone_13",
  almacenamiento: "128 GB",
  porcentajeBateria: 87,
  imei: "35 693803-5643809",
  sinHistorialDePiezas: false,
  comentario: "Tiene un rayón",
  captura: jpeg("captura.jpg"),
  fotos: [],
};

describe("API del canje (cliente)", () => {
  it("crea la solicitud con multipart, el IMEI normalizado y sin los opcionales vacíos", async () => {
    const fetchMock = stubFetch({ id: "c1" });
    const f1 = jpeg("1.jpg");
    const f2 = jpeg("2.jpg");

    await crearSolicitudDeCanje("t", { ...datos, comentario: null, fotos: [f1, f2] });

    const [url, init] = fetchMock.mock.calls[0];
    const cuerpo = init!.body as FormData;
    expect(url).toBe(`${API_BASE_URL}/api/v1/mi-cuenta/canjes`);
    expect(init!.method).toBe("POST");
    expect(cuerpo.get("modelo")).toBe("iphone_13");
    expect(cuerpo.get("almacenamiento")).toBe("128 GB");
    expect(cuerpo.get("porcentajeBateria")).toBe("87");
    expect(cuerpo.get("imei")).toBe("356938035643809");
    expect(cuerpo.get("sinHistorialDePiezas")).toBe("false");
    expect(cuerpo.get("captura")).toBeInstanceOf(File);
    expect(cuerpo.getAll("fotos")).toHaveLength(2);
    expect(cuerpo.has("comentario")).toBe(false);
    expect(cuerpo.has("celularInteresId")).toBe(false);
  });

  it("manda el celular de interés, el comentario y sin captura si no hay historial", async () => {
    const fetchMock = stubFetch({ id: "c1" });

    await crearSolicitudDeCanje("t", { ...datos, celularInteresId: "cel-1", sinHistorialDePiezas: true, captura: null });

    const cuerpo = fetchMock.mock.calls[0][1]!.body as FormData;
    expect(cuerpo.get("celularInteresId")).toBe("cel-1");
    expect(cuerpo.get("comentario")).toBe("Tiene un rayón");
    expect(cuerpo.get("sinHistorialDePiezas")).toBe("true");
    expect(cuerpo.has("captura")).toBe(false);
  });

  it("los modelos son públicos (sin Authorization)", async () => {
    const fetchMock = stubFetch([]);
    await obtenerModelos();
    const [url, init] = fetchMock.mock.calls[0];
    expect(url).toBe(`${API_BASE_URL}/api/v1/publico/canjes/modelos`);
    expect(new Headers(init?.headers).has("Authorization")).toBe(false);
  });

  it("lista mis canjes por página", async () => {
    const fetchMock = stubFetch({ items: [], page: 2, pageSize: 20, totalCount: 0, totalPages: 0 });
    await listarMisCanjes("t", 2);
    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/api/v1/mi-cuenta/canjes?page=2`);
  });

  it("acepta y rechaza con el número de oferta y cancela", async () => {
    const fetchMock = stubFetch({});
    await aceptarOferta("t", "c4", 2);
    await rechazarOferta("t", "c4", 1);
    await cancelarMiCanje("t", "c4");

    const [[u1, i1], [u2, i2], [u3, i3]] = fetchMock.mock.calls;
    expect(u1).toBe(`${API_BASE_URL}/api/v1/mi-cuenta/canjes/c4/aceptar`);
    expect(i1!.method).toBe("POST");
    expect(JSON.parse(i1!.body as string)).toEqual({ ofertaNumero: 2 });
    expect(u2).toBe(`${API_BASE_URL}/api/v1/mi-cuenta/canjes/c4/rechazar`);
    expect(JSON.parse(i2!.body as string)).toEqual({ ofertaNumero: 1 });
    expect(u3).toBe(`${API_BASE_URL}/api/v1/mi-cuenta/canjes/c4/cancelar`);
    expect(i3!.method).toBe("POST");
  });

  it("descarga la imagen privada como blob", async () => {
    const fetchMock = vi.fn(() => Promise.resolve(new Response("x", { headers: { "Content-Type": "image/jpeg" } })));
    vi.stubGlobal("fetch", fetchMock);
    const blob = await obtenerImagenDeMiCanje("t", "c4", "i1");
    expect(blob.size).toBe(1);
    expect((fetchMock.mock.calls[0] as unknown[])[0]).toBe(`${API_BASE_URL}/api/v1/mi-cuenta/canjes/c4/imagenes/i1`);
  });
});

describe("API del canje (panel)", () => {
  it("lista sin estado vacío y con la búsqueda recortada", async () => {
    const fetchMock = stubFetch({ items: [], page: 2, pageSize: 20, totalCount: 0, totalPages: 0 });
    await listarCanjes("t", { estado: "", q: " imei ", page: 2 });
    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/api/v1/canjes?q=imei&page=2`);
  });

  it("lista con estado", async () => {
    const fetchMock = stubFetch({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 });
    await listarCanjes("t", { estado: "activas", q: "", page: 1 });
    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/api/v1/canjes?estado=activas&page=1`);
  });

  it("envía la oferta y cierra", async () => {
    const fetchMock = stubFetch({});
    await enviarOferta("t", "c4", { monto: 450000, nota: null, plazoHasta: "2026-12-22" });
    await cerrarCanje("t", "c4", { motivo: "concretada", nota: "Vendido" });

    const [[u1, i1], [u2, i2]] = fetchMock.mock.calls;
    expect(u1).toBe(`${API_BASE_URL}/api/v1/canjes/c4/ofertas`);
    expect(JSON.parse(i1!.body as string)).toEqual({ monto: 450000, nota: null, plazoHasta: "2026-12-22" });
    expect(u2).toBe(`${API_BASE_URL}/api/v1/canjes/c4/cerrar`);
    expect(JSON.parse(i2!.body as string)).toEqual({ motivo: "concretada", nota: "Vendido" });
  });
});

describe("errores", () => {
  it("lee el código y el campo del problem details", () => {
    const error = new ApiError(400, { codigo: "imagen_muy_grande", campo: "fotos" });
    expect(codigoDeError(error)).toBe("imagen_muy_grande");
    expect(campoDelError(error)).toBe("fotos");
    expect(campoDelError(new ApiError(400, { codigo: "imei_invalido" }))).toBeNull();
    expect(codigoDeError(new Error("x"))).toBeNull();
    expect(campoDelError("x")).toBeNull();
  });
});
