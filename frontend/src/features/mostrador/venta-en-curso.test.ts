import { beforeEach, describe, expect, it } from "vitest";
import { cable, funda, iphone, iphone12, venta } from "./ejemplos.test-utils";
import {
  agregarAccesorio,
  agregarCelular,
  armarPedido,
  cambiarCantidad,
  problemaDe,
  productosDe,
  quitarLinea,
  totalDe,
  type VentaEnCurso,
} from "./venta-en-curso";
import { VENTA_VACIA, cambiarVenta, conservarVentaDe, leerVenta } from "./venta-guardada";

const conLineas = (cambios: Partial<VentaEnCurso> = {}): VentaEnCurso => {
  const base = agregarCelular(agregarAccesorio(VENTA_VACIA, funda).venta, iphone).venta;
  return { ...base, ...cambios };
};
/** Cambia una línea de la venta por su id. */
const conLinea = (v: VentaEnCurso, id: string, cambios: object): VentaEnCurso => ({
  ...v,
  lineas: v.lineas.map((l) => (l.id === id ? { ...l, ...cambios } : l)) as VentaEnCurso["lineas"],
});

beforeEach(() => conservarVentaDe(null));

describe("agregar y quitar", () => {
  it("un accesorio repetido suma una unidad, hasta lo disponible", () => {
    const una = agregarAccesorio(VENTA_VACIA, funda);
    const dos = agregarAccesorio(una.venta, funda);
    const tres = agregarAccesorio(dos.venta, funda);
    expect([una.resultado, dos.resultado, tres.resultado]).toEqual(["agregado", "agregado", "sin_mas"]);
    expect(tres.venta.lineas).toMatchObject([{ id: "v1", cantidad: 2 }]);
    expect(productosDe(tres.venta)).toBe(2);
    expect(agregarAccesorio(VENTA_VACIA, cable)).toEqual({ venta: VENTA_VACIA, resultado: "sin_mas" });
  });

  it("un celular va una sola vez y sin garantía elegida", () => {
    const uno = agregarCelular(VENTA_VACIA, iphone);
    expect(uno.venta.lineas).toMatchObject([{ id: iphone.celularId, garantia: "" }]);
    expect(agregarCelular(uno.venta, iphone)).toEqual({ venta: uno.venta, resultado: "sin_mas" });
  });

  it("lleva hasta 50 renglones entre celulares y accesorios", () => {
    let v = agregarCelular(VENTA_VACIA, iphone).venta;
    for (let i = 0; i < 49; i++) v = agregarAccesorio(v, { ...funda, varianteId: `a${i}` }).venta;
    expect(v.lineas).toHaveLength(50);
    expect(agregarAccesorio(v, funda)).toEqual({ venta: v, resultado: "llena" });
    expect(agregarCelular(v, iphone12)).toEqual({ venta: v, resultado: "llena" });
    // Sumar una unidad de lo que ya está no agrega renglones.
    expect(agregarAccesorio(v, { ...funda, varianteId: "a0" }).resultado).toBe("agregado");
  });

  it("agregar cierra el comprobante anterior y el error", () => {
    const { venta: v } = agregarAccesorio({ ...VENTA_VACIA, comprobante: venta(), error: { mensaje: "x" } }, funda);
    expect(v).toMatchObject({ comprobante: null, error: null });
  });

  it("bajar de una unidad quita el renglón", () => {
    const dos = cambiarCantidad(conLineas(), "v1", 1);
    expect(productosDe(dos)).toBe(3);
    expect(cambiarCantidad(dos, "v1", 1)).toMatchObject({ lineas: [{ cantidad: 2 }, {}] });
    expect(cambiarCantidad(cambiarCantidad(dos, "v1", -1), "v1", -1).lineas.map((l) => l.id)).toEqual([iphone.celularId]);
    expect(quitarLinea(dos, iphone.celularId).lineas.map((l) => l.id)).toEqual(["v1"]);
  });
});

describe("cuentas y controles", () => {
  it("suma con el precio escrito o el de lista", () => {
    expect(totalDe(conLineas())).toBe(910000);
    expect(totalDe(conLinea(conLineas(), "v1", { cantidad: 2, precioTexto: "9.000,50" }))).toBe(918001);
    // El celular admite otro precio, también mayor.
    expect(totalDe(conLinea(conLineas(), iphone.celularId, { precioTexto: "950.000" }))).toBe(960000);
  });

  it("dice qué falta, de a una cosa y señalando el renglón", () => {
    const lista = conLineas({ metodo: "efectivo" });
    const completa = conLinea(lista, iphone.celularId, { garantia: "30_dias" });
    expect(problemaDe(VENTA_VACIA)).toEqual({ mensaje: "Agregá al menos un producto." });
    expect(problemaDe(lista)).toEqual({ mensaje: "Elegí la garantía del celular.", linea: iphone.celularId, campo: "garantia" });
    const dos = agregarCelular(completa, iphone12).venta;
    expect(problemaDe(dos)?.mensaje).toBe("Elegí la garantía del iPhone 12 64 GB.");
    expect(problemaDe({ ...completa, metodo: null })).toEqual({ mensaje: "Elegí el método de pago.", campo: "metodo" });
    expect(problemaDe(completa)).toBeNull();
  });

  it("no deja cobrar un precio inválido, algo que ya no está ni más de lo que queda", () => {
    const completa = conLinea(conLineas({ metodo: "efectivo" }), iphone.celularId, { garantia: "sin_garantia" });
    expect(problemaDe(conLinea(completa, "v1", { precioTexto: "12.000" }))).toMatchObject({ linea: "v1", campo: "precio" });
    expect(problemaDe(conLinea(completa, "v1", { precioTexto: "12.000" }))?.mensaje).toContain("no superar");
    expect(problemaDe(conLinea(completa, iphone.celularId, { precioTexto: "0" }))).toMatchObject({ campo: "precio" });
    expect(problemaDe(conLinea(completa, iphone.celularId, { precioTexto: "100.000.000" }))).toMatchObject({ campo: "precio" });
    expect(problemaDe(conLinea(completa, iphone.celularId, { noDisponible: true }))?.mensaje).toBe(
      "El iPhone 13 128 GB ya no está disponible. Quitalo para seguir.",
    );
    expect(problemaDe(conLinea(completa, "v1", { cantidad: 2, disponible: 1 }))?.mensaje).toBe(
      "Queda 1 de Funda MagSafe · Negra. Bajá la cantidad para seguir.",
    );
    expect(problemaDe(conLinea(completa, "v1", { disponible: 0 }))?.mensaje).toBe(
      "Ya no hay stock de Funda MagSafe · Negra. Quitalo para seguir.",
    );
  });

  it("arma el pedido: descuento solo si es menor, y el celular con el precio que se ve", () => {
    const v = conLinea(conLineas({ metodo: "mercado_pago", nota: "  Para regalo ", cliente: { id: "cl1", nombre: "Ana", telefono: "1" } }), iphone.celularId, {
      garantia: "30_dias",
    });
    expect(armarPedido(v)).toEqual({
      items: [{ varianteId: "v1", cantidad: 1 }],
      celulares: [{ celularId: iphone.celularId, precio: 900000, garantia: "30_dias" }],
      metodoPago: "mercado_pago",
      clienteId: "cl1",
      nota: "Para regalo",
    });
    expect(armarPedido(conLinea(v, "v1", { precioTexto: "9.000" })).items).toEqual([{ varianteId: "v1", cantidad: 1, precioUnitario: 9000 }]);
    // Sin accesorios no manda `items`; sin celulares, ni `celulares` ni el cliente elegido para la garantía.
    expect(armarPedido(quitarLinea(v, "v1"))).not.toHaveProperty("items");
    const sinCelular = armarPedido(quitarLinea(v, iphone.celularId));
    expect(sinCelular).not.toHaveProperty("celulares");
    expect(sinCelular).not.toHaveProperty("clienteId");
  });
});

describe("la venta se guarda en memoria para su cuenta", () => {
  it("otra cuenta no la ve, y cerrar sesión o cambiar de cuenta la vacía", () => {
    cambiarVenta("u1", () => conLineas());
    expect(leerVenta("u1").lineas).toHaveLength(2);
    expect(leerVenta("u2")).toBe(VENTA_VACIA);
    expect(leerVenta(undefined)).toBe(VENTA_VACIA);

    conservarVentaDe("u1");
    expect(leerVenta("u1").lineas).toHaveLength(2);
    conservarVentaDe("u2");
    conservarVentaDe("u1");
    expect(leerVenta("u1")).toBe(VENTA_VACIA);

    cambiarVenta("u1", () => conLineas());
    conservarVentaDe(null);
    expect(leerVenta("u1")).toBe(VENTA_VACIA);
  });
});
