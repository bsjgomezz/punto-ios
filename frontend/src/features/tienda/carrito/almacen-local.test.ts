import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import {
  agregarLinea,
  CLAVE_CARRITO,
  descontarLineas,
  fijarCantidad,
  leerLineas,
  normalizarLineas,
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
