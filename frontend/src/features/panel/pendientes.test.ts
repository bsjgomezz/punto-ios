import { describe, expect, it } from "vitest";
import { leerPendientes } from "./pendientes";

const textos = (pendientes: unknown) => leerPendientes({ pendientes }).renglones.map((r) => [r.cantidad, r.texto, r.href]);

describe("leerPendientes", () => {
  it.each([
    ["comprobantes_por_revisar", "comprobante para revisar", "comprobantes para revisar", "/pedidos?pago=informado"],
    ["devoluciones_por_hacer", "pago para devolver", "pagos para devolver", "/pedidos?pago=a_devolver"],
    ["pedidos_por_entregar", "pedido pagado para entregar", "pedidos pagados para entregar", "/pedidos?pendiente=entregar"],
    ["canjes_por_cotizar", "canje para cotizar", "canjes para cotizar", "/canjes?estado=nueva"],
    ["reparaciones_para_entregar", "equipo listo para entregar", "equipos listos para entregar", "/reparaciones?pendiente=entregar"],
    ["celulares_para_publicar", "celular para volver a publicar", "celulares para volver a publicar", "/celulares?pendiente=publicar"],
    ["celulares_sin_costo", "celular vendido sin costo cargado", "celulares vendidos sin costo cargado", "/celulares?pendiente=costo"],
    ["repuestos_por_reponer", "repuesto por reponer", "repuestos por reponer", "/repuestos?stockBajo=true"],
    ["accesorios_por_reponer", "accesorio por reponer", "accesorios por reponer", "/accesorios?stockBajo=true"],
  ])("%s", (codigo, uno, varios, href) => {
    expect(textos([{ codigo, cantidad: 1 }])).toEqual([[1, uno, href]]);
    expect(textos([{ codigo, cantidad: 4 }])).toEqual([[4, varios, href]]);
  });

  it("la caja sin cerrar, que manda un servidor anterior, no se muestra ni cuenta como desconocida", () => {
    expect(leerPendientes({ pendientes: [{ codigo: "caja_sin_cerrar", cantidad: 1 }] })).toEqual({ renglones: [], hayDesconocidos: false });
  });

  it("respeta el orden del servidor y saltea los ceros y los códigos que no conoce", () => {
    const leidos = leerPendientes({
      pendientes: [
        { codigo: "canjes_por_cotizar", cantidad: 2 },
        { codigo: "algo_nuevo", cantidad: 5 },
        { codigo: "constructor", cantidad: 5 },
        { codigo: "accesorios_por_reponer", cantidad: 0 },
        { codigo: "comprobantes_por_revisar", cantidad: 1 },
      ],
    });
    expect(leidos.renglones.map((r) => r.codigo)).toEqual(["canjes_por_cotizar", "comprobantes_por_revisar"]);
    expect(leidos.hayDesconocidos).toBe(true);
  });

  it("una respuesta con otra forma es un error, no un 'todo al día'", () => {
    for (const cuerpo of [null, undefined, {}, [], { pendientes: "no" }]) expect(() => leerPendientes(cuerpo)).toThrow();
  });
});
