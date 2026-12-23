import { describe, expect, it } from "vitest";
import { origenesDe, periodoSinMovimientos, sinCostoDe } from "./cuenta";
import { NEGOCIO, SIN_MOVIMIENTOS, resumenDe } from "./servidor.test-utils";

const MES = ["2026-12-01", "2026-12-22"] as const;
const enCentavos = (n: number) => Math.round(n * 100);
/** Un servidor anterior no manda el sin costo: ahí todo lo vendido entraba en la ganancia. */
const deUnServidorAnterior = () => {
  const { sinCosto, sinCostoPorFuente, ...r } = resumenDe(NEGOCIO, ...MES);
  void sinCosto;
  void sinCostoPorFuente;
  return { ...r, gananciaBruta: 396000.25, gananciaNeta: 226000.25 };
};

describe("origenesDe", () => {
  it("son tres, y En el local junta los celulares con el mostrador", () => {
    expect(origenesDe(resumenDe(NEGOCIO, ...MES))).toEqual([
      { clave: "reparaciones", nombre: "Reparaciones", vendido: 100000.5, costo: 40000.25, sinCosto: 0, dejo: 60000.25 },
      { clave: "locales", nombre: "En el local", vendido: 457000, costo: 351000, sinCosto: 12000, dejo: 94000 },
      { clave: "web", nombre: "Por la web", vendido: 850000, costo: 620000, sinCosto: 0, dejo: 230000 },
    ]);
  });

  it("suman al centavo la cuenta antes de los gastos, aun con montos que en coma flotante no cierran", () => {
    const negocio = {
      ...NEGOCIO,
      reparaciones: [
        { fecha: "2026-12-10T15:00:00Z", monto: 0.3, costo: 0.1 },
        { fecha: "2026-12-11T15:00:00Z", monto: 1234567.89, costo: null },
      ],
      ventas: [
        { ...NEGOCIO.ventas[0], renglones: [[0.7, 0.1]] as [number, number][] },
        { ...NEGOCIO.ventas[4], renglones: [[99999999.99, 33333333.33]] as [number, number][] },
        { ...NEGOCIO.ventas[3], renglones: [[4.35, 1.1]] as [number, number][] },
      ],
    };
    const r = resumenDe(negocio, ...MES);
    const origenes = origenesDe(r);
    const total = origenes.reduce((t, o) => t + enCentavos(o.dejo), 0);
    expect(total).toBe(enCentavos(r.gananciaBruta));
    for (const o of origenes) expect(o.dejo).toBe(enCentavos(o.dejo) / 100);
  });

  it("lo que no dejó nada es cero, no menos cero", () => {
    for (const o of origenesDe(resumenDe(SIN_MOVIMIENTOS, ...MES))) expect(Object.is(o.dejo, 0)).toBe(true);
  });
});

describe("sinCostoDe", () => {
  it("dice cuántos, cuánta plata y de dónde", () => {
    expect(sinCostoDe(resumenDe(NEGOCIO, ...MES))).toMatchObject({ cantidad: 1, monto: 12000 });
  });

  it("un servidor anterior no lo manda: es cero y los orígenes siguen sumando", () => {
    const r = deUnServidorAnterior();
    expect(sinCostoDe(r)).toMatchObject({ cantidad: 0, monto: 0 });
    expect(origenesDe(r).reduce((t, o) => t + enCentavos(o.dejo), 0)).toBe(enCentavos(r.gananciaBruta));
  });
});

describe("periodoSinMovimientos", () => {
  it("solo si no se movió nada, ni siquiera en una cuenta", () => {
    expect(periodoSinMovimientos(resumenDe(SIN_MOVIMIENTOS, ...MES))).toBe(true);
    expect(periodoSinMovimientos(resumenDe(NEGOCIO, ...MES))).toBe(false);
    expect(periodoSinMovimientos({ ...resumenDe(SIN_MOVIMIENTOS, ...MES), retiros: 1 })).toBe(false);
    expect(periodoSinMovimientos({ ...resumenDe(SIN_MOVIMIENTOS, ...MES), pusisteEnEquipos: 1 })).toBe(false);
    expect(periodoSinMovimientos({ ...resumenDe(SIN_MOVIMIENTOS, ...MES), pusisteEnEquipos: null })).toBe(true);
    const cuentas = SIN_MOVIMIENTOS.cuentas.map((c, i) => (i === 0 ? { ...c, egresos: 5 } : c));
    expect(periodoSinMovimientos({ ...resumenDe(SIN_MOVIMIENTOS, ...MES), cuentas })).toBe(false);
  });
});
