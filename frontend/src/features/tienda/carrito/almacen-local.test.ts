import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import {
  agregarCelular,
  agregarLinea,
  CLAVE_CARRITO,
  CLAVE_CELULARES,
  descontarCelulares,
  descontarLineas,
  fijarCantidad,
  leerCelulares,
  leerCelularesEnServidor,
  leerLineas,
  normalizarCelulares,
  normalizarLineas,
  quitarCelular,
  reiniciarAlmacenLocal,
  suscribir,
} from "./almacen-local";

const guardado = () => JSON.parse(localStorage.getItem(CLAVE_CARRITO) ?? "null");

beforeEach(() => {
  localStorage.clear();
  reiniciarAlmacenLocal();
});

afterEach(() => {
  vi.restoreAllMocks();
});

describe("carrito del navegador", () => {
  it("agrega, suma con tope de 10 (o el disponible) y guarda en localStorage", () => {
    expect(agregarLinea("v1", 3)).toEqual({ ok: true, cantidad: 3, sinCambios: false });
    expect(agregarLinea("v1", 9)).toEqual({ ok: true, cantidad: 10, sinCambios: false });
    expect(agregarLinea("v2", 5, 2)).toEqual({ ok: true, cantidad: 2, sinCambios: false });
    expect(agregarLinea("v2", 1, 2)).toEqual({ ok: true, cantidad: 2, sinCambios: true });
    expect(guardado()).toEqual([
      { varianteId: "v1", cantidad: 10 },
      { varianteId: "v2", cantidad: 2 },
    ]);
  });

  it("no pasa de 20 productos distintos", () => {
    for (let i = 0; i < 20; i++) agregarLinea(`v${i}`, 1);
    expect(agregarLinea("otra", 1)).toEqual({ ok: false, motivo: "lleno" });
    expect(agregarLinea("v3", 1).ok).toBe(true);
    expect(leerLineas()).toHaveLength(20);
  });

  it("cambia la cantidad y con 0 quita; vacío borra la clave", () => {
    agregarLinea("v1", 2);
    agregarLinea("v2", 1);
    fijarCantidad("v1", 4);
    expect(leerLineas()).toEqual([
      { varianteId: "v1", cantidad: 4 },
      { varianteId: "v2", cantidad: 1 },
    ]);
    fijarCantidad("v1", 0);
    fijarCantidad("v2", 0);
    expect(leerLineas()).toEqual([]);
    expect(localStorage.getItem(CLAVE_CARRITO)).toBeNull();
  });

  it("devuelve la misma referencia mientras no cambia y avisa a los suscriptos", () => {
    const oyente = vi.fn();
    const desuscribir = suscribir(oyente);
    const antes = leerLineas();
    expect(leerLineas()).toBe(antes);
    agregarLinea("v1", 1);
    expect(oyente).toHaveBeenCalledTimes(1);
    expect(leerLineas()).not.toBe(antes);
    desuscribir();
  });

  it("descuenta lo fusionado y deja lo agregado mientras tanto", () => {
    agregarLinea("v1", 2);
    agregarLinea("v2", 1);
    const fusionadas = leerLineas();
    agregarLinea("v1", 1);
    agregarLinea("v3", 1);
    descontarLineas(fusionadas);
    expect(leerLineas()).toEqual([
      { varianteId: "v1", cantidad: 1 },
      { varianteId: "v3", cantidad: 1 },
    ]);
  });

  it("ignora datos rotos o de otra versión", () => {
    localStorage.setItem(CLAVE_CARRITO, "{no es json");
    expect(leerLineas()).toEqual([]);
    expect(
      normalizarLineas([
        { varianteId: "v1", cantidad: 15 },
        { varianteId: "v1", cantidad: 2 },
        { varianteId: "", cantidad: 1 },
        { varianteId: "v2", cantidad: 0 },
        { varianteId: "v3", cantidad: "2" },
        null,
        { varianteId: "v4", cantidad: 2.7 },
      ]),
    ).toEqual([
      { varianteId: "v1", cantidad: 10 },
      { varianteId: "v4", cantidad: 2 },
    ]);
  });

  it("sin localStorage (modo privado) funciona en memoria", () => {
    vi.spyOn(Storage.prototype, "getItem").mockImplementation(() => {
      throw new Error("SecurityError");
    });
    vi.spyOn(Storage.prototype, "setItem").mockImplementation(() => {
      throw new Error("QuotaExceededError");
    });
    expect(leerLineas()).toEqual([]);
    expect(agregarLinea("v1", 2).ok).toBe(true);
    expect(leerLineas()).toEqual([{ varianteId: "v1", cantidad: 2 }]);
  });
});

describe("iPhones del carrito del navegador", () => {
  it("un carrito v1 guardado se lee igual y sumar un iPhone no lo cambia", () => {
    localStorage.setItem("puntoios.carrito.v1", '[{"varianteId":"v2","cantidad":2}]');
    agregarCelular("c1");
    expect(leerLineas()).toEqual([{ varianteId: "v2", cantidad: 2 }]);
    expect(localStorage.getItem("puntoios.carrito.v1")).toBe('[{"varianteId":"v2","cantidad":2}]');
    expect(leerCelulares()).toEqual(["c1"]);
    expect(localStorage.getItem("puntoios.carrito.celulares.v1")).toBe('["c1"]');
  });

  it("un carrito v1 lleno, de antes de los iPhones, se lee entero", () => {
    const lineas = Array.from({ length: 20 }, (_, i) => ({ varianteId: `v${i}`, cantidad: (i % 10) + 1 }));
    localStorage.setItem(CLAVE_CARRITO, JSON.stringify(lineas));
    expect(leerLineas()).toEqual(lineas);
    expect(leerCelulares()).toEqual([]);
  });

  it("normalizarCelulares descarta lo que no es texto, los repetidos y la basura", () => {
    expect(normalizarCelulares(["c1", "", 3, null, { id: "c9" }, ["c8"], "c2", "c1"])).toEqual(["c1", "c2"]);
    expect(normalizarCelulares(Array.from({ length: 25 }, (_, i) => `c${i}`))).toHaveLength(20);
    for (const basura of [null, undefined, "{roto", 7, {}, { celulares: ["c1"] }]) {
      expect(normalizarCelulares(basura)).toEqual([]);
    }
  });

  it.each(["{roto", "null", '"c1"', "{}", "[null,1]"])("con la clave dañada (%s) no falla ni pierde los accesorios", (dato) => {
    localStorage.setItem(CLAVE_CARRITO, '[{"varianteId":"v2","cantidad":2}]');
    localStorage.setItem(CLAVE_CELULARES, dato);
    expect(leerCelulares()).toEqual([]);
    expect(leerLineas()).toEqual([{ varianteId: "v2", cantidad: 2 }]);
    expect(agregarCelular("c1").ok).toBe(true);
    expect(leerCelulares()).toEqual(["c1"]);
  });

  it("con los accesorios dañados, los iPhones se conservan", () => {
    localStorage.setItem(CLAVE_CARRITO, "{roto");
    localStorage.setItem(CLAVE_CELULARES, '["c1"]');
    expect(leerLineas()).toEqual([]);
    expect(leerCelulares()).toEqual(["c1"]);
  });

  it("agregar dos veces el mismo iPhone lo deja una vez", () => {
    expect(agregarCelular("c1")).toEqual({ ok: true, cantidad: 1, sinCambios: false });
    expect(agregarCelular("c1")).toEqual({ ok: true, cantidad: 1, sinCambios: true });
    expect(leerCelulares()).toEqual(["c1"]);
  });

  it("con 20 líneas no entra un iPhone, ni un accesorio nuevo si los iPhones completan las 20", () => {
    for (let i = 0; i < 19; i++) agregarLinea(`v${i}`, 1);
    expect(agregarCelular("c1").ok).toBe(true);
    expect(agregarCelular("c2")).toEqual({ ok: false, motivo: "lleno" });
    expect(agregarCelular("c1").ok).toBe(true);
    expect(agregarLinea("otra", 1)).toEqual({ ok: false, motivo: "lleno" });
    expect(agregarLinea("v3", 1).ok).toBe(true);
    expect(leerLineas()).toHaveLength(19);
    expect(leerCelulares()).toEqual(["c1"]);
  });

  it("quitar saca solo ese; vacío borra la clave y no toca los accesorios", () => {
    agregarLinea("v1", 1);
    agregarCelular("c1");
    agregarCelular("c2");
    quitarCelular("c1");
    expect(leerCelulares()).toEqual(["c2"]);
    quitarCelular("c2");
    expect(leerCelulares()).toEqual([]);
    expect(localStorage.getItem(CLAVE_CELULARES)).toBeNull();
    expect(leerLineas()).toEqual([{ varianteId: "v1", cantidad: 1 }]);
  });

  it("descuenta los fusionados y deja el agregado mientras tanto", () => {
    agregarCelular("c1");
    const fusionados = leerCelulares();
    agregarCelular("c2");
    descontarCelulares(fusionados);
    expect(leerCelulares()).toEqual(["c2"]);
  });

  it("devuelve la misma referencia mientras no cambia y avisa solo si cambió algo", () => {
    const oyente = vi.fn();
    const desuscribir = suscribir(oyente);
    agregarCelular("c1");
    expect(oyente).toHaveBeenCalledTimes(1);
    const antes = leerCelulares();
    agregarCelular("c1");
    quitarCelular("no-esta");
    descontarCelulares(["no-esta"]);
    expect(leerCelulares()).toBe(antes);
    expect(oyente).toHaveBeenCalledTimes(1);
    expect(leerCelularesEnServidor()).toBe(leerCelularesEnServidor());
    expect(leerCelularesEnServidor()).toEqual([]);
    desuscribir();
  });

  it("se entera de los cambios de otra pestaña en cualquiera de las dos claves", () => {
    const oyente = vi.fn();
    const desuscribir = suscribir(oyente);
    agregarLinea("v1", 1);
    agregarCelular("c1");
    oyente.mockClear();

    localStorage.setItem(CLAVE_CELULARES, '["c1","c2"]');
    window.dispatchEvent(new StorageEvent("storage", { key: CLAVE_CELULARES }));
    expect(oyente).toHaveBeenCalledTimes(1);
    expect(leerCelulares()).toEqual(["c1", "c2"]);

    // Una pestaña vieja reescribe solo la v1: los iPhones siguen.
    localStorage.setItem(CLAVE_CARRITO, '[{"varianteId":"v9","cantidad":3}]');
    window.dispatchEvent(new StorageEvent("storage", { key: CLAVE_CARRITO }));
    expect(leerLineas()).toEqual([{ varianteId: "v9", cantidad: 3 }]);
    expect(leerCelulares()).toEqual(["c1", "c2"]);

    window.dispatchEvent(new StorageEvent("storage", { key: "otra" }));
    expect(oyente).toHaveBeenCalledTimes(2);
    desuscribir();
  });

  it("sin localStorage (modo privado) funciona en memoria", () => {
    vi.spyOn(Storage.prototype, "getItem").mockImplementation(() => {
      throw new Error("SecurityError");
    });
    vi.spyOn(Storage.prototype, "setItem").mockImplementation(() => {
      throw new Error("QuotaExceededError");
    });
    expect(leerCelulares()).toEqual([]);
    expect(agregarCelular("c1").ok).toBe(true);
    expect(leerCelulares()).toEqual(["c1"]);
  });
});
