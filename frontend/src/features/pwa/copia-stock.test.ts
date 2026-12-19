import { afterEach, describe, expect, it, vi } from "vitest";
import type { ProductoResumen } from "@/features/accesorios/api";
import { claveIdentidad, esFalloDeRed, guardarCopiaIdentidad, leerCopiaIdentidad } from "./copia-identidad";
import {
  INTERVALO_COPIA_MS,
  MAXIMO_PAGINAS_COPIA,
  TAMANO_PAGINA_COPIA,
  borrarCopiasDelUsuario,
  claveStock,
  copiaVencida,
  descargarStockCompleto,
  filtrarCopia,
  guardarCopiaStock,
  horaDeLaCopia,
  leerCopiaStock,
} from "./copia-stock";

const producto = (cambios: Partial<ProductoResumen> = {}): ProductoResumen => ({
  id: "p1",
  tipo: "repuesto",
  tipoNombre: "Repuesto",
  nombre: "Pantalla iPhone 13",
  marca: "Incell",
  estado: "publicado",
  portadaFotoId: "f1",
  cantidadVariantes: 1,
  stockTotal: 3,
  precioDesde: 50000,
  precioHasta: 50000,
  stockBajo: false,
  ...cambios,
});

/** Lo que se guarda de cada producto (sin portada, tipo ni cantidad de variantes). */
const fila = (p: ProductoResumen) => ({
  id: p.id,
  tipoNombre: p.tipoNombre,
  nombre: p.nombre,
  marca: p.marca,
  estado: p.estado,
  stockTotal: p.stockTotal,
  precioDesde: p.precioDesde,
  precioHasta: p.precioHasta,
  stockBajo: p.stockBajo,
});

const me = {
  uid: "u1",
  email: "tecnico@puntoios.com",
  emailVerificado: true,
  nombre: "Tomás",
  usuarioId: "us1",
  rol: "Técnico",
  permisos: ["repuestos.ver"],
};

const json = (cuerpo: unknown) => new Response(JSON.stringify(cuerpo), { status: 200 });

afterEach(() => {
  localStorage.clear();
  vi.unstubAllGlobals();
});

describe("copia-stock", () => {
  it("guarda y lee el stock por usuario y sección, con la hora de la descarga completa", () => {
    const cuando = new Date(2026, 11, 19, 13, 40);
    guardarCopiaStock("u1", "repuestos", [producto()], cuando);

    const copia = leerCopiaStock("u1", "repuestos");
    expect(copia?.guardadoEn).toBe(cuando.toISOString());
    expect(copia?.filas).toEqual([fila(producto())]);
    expect(horaDeLaCopia(copia!.guardadoEn)).toBe("13:40 del 19/12");

    // Otra sección u otro usuario no la ven.
    expect(leerCopiaStock("u1", "accesorios")).toBeNull();
    expect(leerCopiaStock("u2", "repuestos")).toBeNull();
  });

  it("guarda solo los campos que muestra la lista (nada de fotos ni datos extra)", () => {
    const conExtra = { ...producto(), fotoBase64: "data:image/png;base64,AAAA" } as ProductoResumen;
    guardarCopiaStock("u1", "accesorios", [conExtra]);

    const crudo = localStorage.getItem(claveStock("u1", "accesorios"))!;
    expect(crudo).not.toContain("base64");
    expect(crudo).not.toContain("portadaFotoId");
    expect(leerCopiaStock("u1", "accesorios")?.filas[0]).toEqual(fila(producto()));
  });

  it("una copia rota o de la forma vieja (una sola página) se ignora", () => {
    localStorage.setItem(claveStock("u1", "repuestos"), "{no es json");
    expect(leerCopiaStock("u1", "repuestos")).toBeNull();
    localStorage.setItem(
      claveStock("u1", "repuestos"),
      JSON.stringify({ guardadoEn: new Date().toISOString(), datos: { items: [producto()], page: 1, totalCount: 1, totalPages: 1 } }),
    );
    expect(leerCopiaStock("u1", "repuestos")).toBeNull();
  });

  it("la copia vence a los 5 minutos", () => {
    const ahora = new Date(2026, 11, 19, 13, 40).getTime();
    expect(copiaVencida("u1", "repuestos", ahora)).toBe(true);

    guardarCopiaStock("u1", "repuestos", [producto()], new Date(ahora));
    expect(copiaVencida("u1", "repuestos", ahora + INTERVALO_COPIA_MS - 1)).toBe(false);
    expect(copiaVencida("u1", "repuestos", ahora + INTERVALO_COPIA_MS)).toBe(true);
  });

  it("descarga todas las páginas de la lista sin filtros, de a 100 y una después de otra", async () => {
    const fetchMock = vi.fn((url: string) => {
      const page = Number(new URL(url).searchParams.get("page"));
      return Promise.resolve(
        json({ items: [producto({ id: `p${page}` })], page, pageSize: TAMANO_PAGINA_COPIA, totalCount: 3, totalPages: 3 }),
      );
    });
    vi.stubGlobal("fetch", fetchMock);

    const productos = await descargarStockCompleto("t", "/api/v1/repuestos", new AbortController().signal);

    expect(productos.map((p) => p.id)).toEqual(["p1", "p2", "p3"]);
    const urls = fetchMock.mock.calls.map(([url]) => new URL(url));
    expect(urls.map((u) => u.pathname)).toEqual(["/api/v1/repuestos", "/api/v1/repuestos", "/api/v1/repuestos"]);
    expect(urls.map((u) => u.searchParams.get("page"))).toEqual(["1", "2", "3"]);
    expect(urls.every((u) => u.searchParams.get("pageSize") === "100")).toBe(true);
    expect(urls.every((u) => !u.searchParams.has("buscar") && !u.searchParams.has("estado") && !u.searchParams.has("stockBajo"))).toBe(true);
  });

  it("corta a las 50 páginas", async () => {
    const fetchMock = vi.fn((url: string) => {
      const page = Number(new URL(url).searchParams.get("page"));
      return Promise.resolve(json({ items: [producto({ id: `p${page}` })], page, pageSize: 100, totalCount: 9999, totalPages: 999 }));
    });
    vi.stubGlobal("fetch", fetchMock);

    const productos = await descargarStockCompleto("t", "/api/v1/accesorios", new AbortController().signal);
    expect(productos).toHaveLength(MAXIMO_PAGINAS_COPIA);
    expect(fetchMock).toHaveBeenCalledTimes(MAXIMO_PAGINAS_COPIA);
  });

  it("si una página falla, rechaza (no se guarda una copia a medias)", async () => {
    let llamadas = 0;
    vi.stubGlobal(
      "fetch",
      vi.fn(() => {
        llamadas++;
        return llamadas === 1
          ? Promise.resolve(json({ items: [producto()], page: 1, pageSize: 100, totalCount: 2, totalPages: 2 }))
          : Promise.reject(new TypeError("Failed to fetch"));
      }),
    );
    await expect(descargarStockCompleto("t", "/api/v1/repuestos", new AbortController().signal)).rejects.toThrow(TypeError);
  });

  it("la búsqueda local filtra por nombre, marca o tipo, sin importar acentos ni mayúsculas", () => {
    const filas = [
      fila(producto({ id: "a", nombre: "Batería iPhone 11", marca: "Original", tipoNombre: "Repuesto" })),
      fila(producto({ id: "b", nombre: "Pantalla iPhone 13", marca: "Incell" })),
      fila(producto({ id: "c", nombre: "Funda", marca: null, tipoNombre: "Funda" })),
    ];
    expect(filtrarCopia(filas, "").map((f) => f.id)).toEqual(["a", "b", "c"]);
    expect(filtrarCopia(filas, "BATERIA").map((f) => f.id)).toEqual(["a"]);
    expect(filtrarCopia(filas, "incell 13").map((f) => f.id)).toEqual(["b"]);
    expect(filtrarCopia(filas, "funda").map((f) => f.id)).toEqual(["c"]);
    expect(filtrarCopia(filas, "samsung")).toEqual([]);
  });

  it("al salir borra el stock y la identidad de ese usuario, y nada de otros", () => {
    guardarCopiaStock("u1", "repuestos", [producto()]);
    guardarCopiaStock("u1", "accesorios", [producto()]);
    guardarCopiaIdentidad("u1", me);
    guardarCopiaStock("u2", "repuestos", [producto()]);
    guardarCopiaIdentidad("u2", { ...me, uid: "u2" });
    localStorage.setItem("puntoios.carrito.v1", "[]");

    borrarCopiasDelUsuario("u1");

    expect(leerCopiaStock("u1", "repuestos")).toBeNull();
    expect(leerCopiaStock("u1", "accesorios")).toBeNull();
    expect(leerCopiaIdentidad("u1")).toBeNull();
    expect(leerCopiaStock("u2", "repuestos")).not.toBeNull();
    expect(leerCopiaIdentidad("u2")).not.toBeNull();
    expect(localStorage.getItem("puntoios.carrito.v1")).toBe("[]");
  });
});

describe("copia-identidad", () => {
  it("guarda la identidad y la devuelve marcada sinConexion", () => {
    guardarCopiaIdentidad("u1", me);
    expect(JSON.parse(localStorage.getItem(claveIdentidad("u1"))!)).not.toHaveProperty("sinConexion");
    expect(leerCopiaIdentidad("u1")).toEqual({ ...me, sinConexion: true });
  });

  it("no guarda la de otro uid ni devuelve una cuenta sin rol (no es del personal)", () => {
    guardarCopiaIdentidad("u2", me);
    expect(leerCopiaIdentidad("u2")).toBeNull();

    guardarCopiaIdentidad("u1", { ...me, rol: null, usuarioId: null });
    expect(leerCopiaIdentidad("u1")).toBeNull();
  });

  it("fallo de red: TypeError o Firebase sin red; nunca una respuesta del servidor", () => {
    expect(esFalloDeRed(new TypeError("Failed to fetch"))).toBe(true);
    expect(esFalloDeRed({ code: "auth/network-request-failed" })).toBe(true);
    expect(esFalloDeRed(Object.assign(new Error("401"), { status: 401 }))).toBe(false);
    expect(esFalloDeRed(new Error("La respuesta de la sesión no es válida."))).toBe(false);
  });
});
