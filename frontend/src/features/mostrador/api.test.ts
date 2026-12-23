import { afterEach, describe, expect, it, vi } from "vitest";
import {
  enlaceWhatsApp,
  esServidorAnterior,
  listarAccesoriosParaVender,
  listarCelularesParaVender,
  obtenerCelularParaVender,
  textoDeGarantia,
  textoDelComprobante,
} from "./api";
import { celularDeVenta, funda, iphone, json, venta } from "./ejemplos.test-utils";

type Respuesta = (url: URL) => Response;

function servidor(responder: Respuesta) {
  const pedidos: URL[] = [];
  vi.stubGlobal(
    "fetch",
    vi.fn(async (direccion: string) => {
      const url = new URL(direccion, "http://x");
      pedidos.push(url);
      return responder(url);
    }),
  );
  return pedidos;
}

afterEach(() => vi.unstubAllGlobals());

const pagina = (items: unknown[], totalCount = items.length) => ({ items, page: 1, pageSize: 20, totalCount, totalPages: 1 });

describe("lo que hay para vender", () => {
  it("pide los primeros accesorios con el texto y dice cuántos hay", async () => {
    const pedidos = servidor(() => json(pagina([funda], 31)));
    expect(await listarAccesoriosParaVender("t", "funda", 20)).toEqual({ items: [funda], total: 31 });
    expect(pedidos.map((u) => u.pathname + u.search)).toEqual(["/api/v1/mostrador/productos?q=funda&page=1&pageSize=20"]);
  });

  it("más de 100 van en varias páginas, en orden", async () => {
    const pedidos = servidor((url) => json(pagina([{ ...funda, varianteId: `v${url.searchParams.get("page")}` }], 170)));
    const { items, total } = await listarAccesoriosParaVender("t", "", 200);
    expect(items.map((i) => i.varianteId)).toEqual(["v1", "v2"]);
    expect(total).toBe(170);
    expect(pedidos.map((u) => u.searchParams.get("pageSize"))).toEqual(["100", "100"]);
  });

  it("un servidor anterior responde un arreglo: es la lista entera, sin los repuestos", async () => {
    servidor(() => json([funda, { ...funda, varianteId: "r1", tipoProducto: "repuesto" }]));
    expect(await listarAccesoriosParaVender("t", "a", 200)).toEqual({ items: [funda], total: 1 });
  });

  it("los celulares se piden igual, y uno solo por su id", async () => {
    const pedidos = servidor(() => json(pagina([iphone])));
    expect(await listarCelularesParaVender("t", "13", 6)).toEqual({ items: [iphone], total: 1 });
    expect(await obtenerCelularParaVender("t", iphone.celularId)).toEqual(iphone);
    expect(pedidos.map((u) => u.pathname + u.search)).toEqual([
      "/api/v1/mostrador/celulares?q=13&page=1&pageSize=6",
      `/api/v1/mostrador/celulares?id=${iphone.celularId}`,
    ]);
  });

  it("un celular que ya no se puede vender no viene", async () => {
    servidor(() => json(pagina([])));
    expect(await obtenerCelularParaVender("t", iphone.celularId)).toBeNull();
  });

  it("distingue un servidor anterior de un 404 con código", async () => {
    servidor(() => new Response(null, { status: 404 }));
    expect(esServidorAnterior(await listarCelularesParaVender("t", "", 6).catch((e: unknown) => e))).toBe(true);
    servidor(() => json({ title: "No existe", codigo: "celular_inexistente" }, 404));
    expect(esServidorAnterior(await listarCelularesParaVender("t", "", 6).catch((e: unknown) => e))).toBe(false);
    expect(esServidorAnterior(new TypeError("Failed to fetch"))).toBe(false);
  });
});

describe("comprobante", () => {
  const pesos = (m: number) => `$${m}`;

  it("arma el texto con ítems, total y pago, y el enlace de WhatsApp lo codifica", () => {
    const texto = textoDelComprobante(venta(), pesos);
    expect(texto).toContain("Comprobante V-000045");
    expect(texto).toContain("2 × Funda MagSafe (Negra) — $20000");
    expect(texto).toContain("Total: $20000");
    expect(texto).toContain("Pago: Efectivo");
    expect(texto).not.toContain("Cliente");
    expect(enlaceWhatsApp("a b")).toBe("https://wa.me/?text=a%20b");
  });

  it("suma cada celular con su garantía y el cliente", () => {
    const texto = textoDelComprobante(venta({ celulares: [celularDeVenta], total: 920000, cliente: "Pérez, Ana" }), pesos);
    expect(texto).toContain("iPhone 13 128 GB — $900000\nGarantía: 30 días, hasta el 21/1/2027\n2 × Funda MagSafe");
    expect(texto).toContain("Cliente: Pérez, Ana");
  });

  it("anulada no promete garantía", () => {
    const texto = textoDelComprobante(venta({ celulares: [celularDeVenta], estado: "anulada" }), pesos);
    expect(texto).toContain("iPhone 13 128 GB — $900000");
    expect(texto).not.toContain("Garantía");
    expect(texto).toMatch(/ANULADA$/);
  });

  it("dice la garantía en palabras, sin correr el día", () => {
    expect(textoDeGarantia({ garantia: "30_dias", garantiaVenceEn: "2027-01-21" })).toBe("Garantía: 30 días, hasta el 21/1/2027");
    // Medianoche UTC todavía es el día anterior en Argentina.
    expect(textoDeGarantia({ garantia: "30_dias", garantiaVenceEn: "2027-01-22T01:00:00Z" })).toBe("Garantía: 30 días, hasta el 21/1/2027");
    expect(textoDeGarantia({ garantia: "sin_garantia", garantiaVenceEn: null })).toBe("Sin garantía");
    expect(textoDeGarantia({ garantia: "15_dias", garantiaVenceEn: null })).toBe("Garantía: 15 días");
  });
});
