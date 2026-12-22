import { afterEach, describe, expect, it, vi } from "vitest";
import { formatearMonto } from "@/features/reparaciones/api";
import {
  diaConVentasAnterior,
  diaConVentasSiguiente,
  enlaceDeVenta,
  enlacesDeCosto,
  horaDeVenta,
  leerMonto,
  obtenerVentasDelDia,
  obtenerVentasDelPeriodo,
  rangoEnPalabras,
  tituloDelDia,
  ultimoDiaConVentas,
  type DiaDeVentas,
  type VentaDelDia,
} from "./api";

const dia = (fecha: string, cantidad: number): DiaDeVentas => ({
  fecha,
  vendidoLocales: cantidad * 1000,
  vendidoWeb: 0,
  ganancia: cantidad * 100,
  cantidad,
  sinCosto: 0,
});

const venta = (extra: Partial<VentaDelDia>): VentaDelDia => ({
  id: "v1",
  fuente: "mostrador",
  canal: "locales",
  numero: "V-000045",
  descripcion: "Funda de silicona",
  fecha: "2026-12-05T13:12:00Z",
  monto: 30000,
  costo: 21000,
  ganancia: 9000,
  costoFaltante: false,
  gananciaAntes: 0,
  gananciaDespues: 9000,
  celularId: null,
  ...extra,
});

afterEach(() => vi.unstubAllGlobals());

describe("rutas de la API", () => {
  it("piden el período y el día con el canal", async () => {
    const fetchMock = vi.fn((url: string, init?: RequestInit) => {
      void url;
      void init;
      return Promise.resolve(new Response("{}", { status: 200 }));
    });
    vi.stubGlobal("fetch", fetchMock);
    await obtenerVentasDelPeriodo("t", "2026-12-01", "2026-12-22", "web");
    await obtenerVentasDelDia("t", "2026-12-05", "todas");
    const rutas = fetchMock.mock.calls.map(([url]) => {
      const u = new URL(url);
      return u.pathname + u.search;
    });
    expect(rutas).toEqual([
      "/api/v1/finanzas/ventas?desde=2026-12-01&hasta=2026-12-22&canal=web",
      "/api/v1/finanzas/ventas/dia?fecha=2026-12-05&canal=todas",
    ]);
    expect(fetchMock.mock.calls[0][1]?.headers).toEqual({ Authorization: "Bearer t" });
  });
});

describe("rangoEnPalabras", () => {
  const hoy = "2026-12-22";
  it("abrevia lo que se repite y agrega el año solo si no es el actual", () => {
    expect(rangoEnPalabras({ desde: "2026-12-01", hasta: "2026-12-22" }, hoy)).toBe("Del 1 al 22 de dic");
    expect(rangoEnPalabras({ desde: "2026-11-28", hasta: "2026-12-04" }, hoy)).toBe("Del 28 de nov al 4 de dic");
    expect(rangoEnPalabras({ desde: "2025-12-22", hasta: "2026-12-22" }, hoy)).toBe(
      "Del 22 de dic de 2025 al 22 de dic de 2026",
    );
    expect(rangoEnPalabras({ desde: "2025-03-01", hasta: "2025-03-31" }, hoy)).toBe("Del 1 al 31 de mar de 2025");
    expect(rangoEnPalabras({ desde: "2026-12-22", hasta: "2026-12-22" }, hoy)).toBe("El 22 de dic");
  });
});

describe("tituloDelDia", () => {
  it("dice el día de la semana sin correrlo por la zona horaria", () => {
    expect(tituloDelDia("2026-12-04", "2026-12-22")).toBe("Vie 4 de dic");
    expect(tituloDelDia("2025-12-31", "2026-12-22")).toBe("Mié 31 de dic de 2025");
  });
});

describe("horaDeVenta", () => {
  it("es la hora de Argentina, de 24 horas", () => {
    expect(horaDeVenta("2026-12-05T19:40:00Z")).toBe("16:40");
    expect(horaDeVenta("2026-12-06T02:30:00Z")).toBe("23:30");
    expect(horaDeVenta("2026-12-06T03:10:00Z")).toBe("00:10");
  });
});

describe("leerMonto", () => {
  it("un monto negativo se lee con la palabra menos, no con un guion", () => {
    expect(leerMonto(9000)).toBe(formatearMonto(9000));
    expect(leerMonto(0)).toBe(formatearMonto(0));
    expect(leerMonto(-4000)).toBe(`menos ${formatearMonto(4000)}`);
  });
});

describe("días con ventas", () => {
  const serie = [dia("2026-12-01", 2), dia("2026-12-02", 0), dia("2026-12-03", 1), dia("2026-12-04", 0)];
  it("busca el último, el anterior y el siguiente salteando los días sin ventas", () => {
    expect(ultimoDiaConVentas(serie)).toBe("2026-12-03");
    expect(ultimoDiaConVentas([dia("2026-12-01", 0)])).toBeNull();
    expect(diaConVentasAnterior(serie, "2026-12-03")).toBe("2026-12-01");
    expect(diaConVentasAnterior(serie, "2026-12-01")).toBeNull();
    expect(diaConVentasSiguiente(serie, "2026-12-01")).toBe("2026-12-03");
    expect(diaConVentasSiguiente(serie, "2026-12-03")).toBeNull();
    // Parado en un día sin ventas también encuentra a los dos vecinos.
    expect(diaConVentasAnterior(serie, "2026-12-02")).toBe("2026-12-01");
    expect(diaConVentasSiguiente(serie, "2026-12-02")).toBe("2026-12-03");
  });
});

describe("enlaceDeVenta", () => {
  const todos = ["pedidos.ver", "celulares.ver", "ventas_mostrador.registrar"];
  it("lleva al origen de cada venta", () => {
    expect(enlaceDeVenta(venta({}), todos)).toEqual({ href: "/mostrador?venta=v1", texto: "Ver venta V-000045" });
    expect(enlaceDeVenta(venta({ id: "p1", fuente: "pedido_web", canal: "web", numero: "PED-000012" }), todos)).toEqual({
      href: "/pedidos/p1",
      texto: "Ver pedido PED-000012",
    });
    // El celular va por su ficha, no por el id de la venta.
    expect(enlaceDeVenta(venta({ id: "vc1", fuente: "venta_celular", numero: null, celularId: "c9" }), todos)).toEqual({
      href: "/celulares/c9",
      texto: "Ver ficha del celular",
    });
  });

  it("sin el permiso de esa pantalla no hay enlace", () => {
    expect(enlaceDeVenta(venta({}), ["finanzas.ver", "pedidos.ver", "celulares.ver"])).toBeNull();
    expect(enlaceDeVenta(venta({ fuente: "pedido_web" }), ["celulares.ver", "ventas_mostrador.registrar"])).toBeNull();
    expect(enlaceDeVenta(venta({ fuente: "venta_celular", celularId: "c9" }), ["pedidos.ver"])).toBeNull();
    expect(enlaceDeVenta(venta({ fuente: "venta_celular", celularId: null }), todos)).toBeNull();
  });
});

describe("enlacesDeCosto", () => {
  const puede = ["celulares.gestionar", "celulares.ver_costos"];
  const [azul, negro] = [
    { id: "c1", nombre: "iPhone 13 128 GB Azul" },
    { id: "c2", nombre: "iPhone 11 64 GB Negro" },
  ];

  it("lleva a la sección de costos de la ficha, con un enlace por celular", () => {
    expect(enlacesDeCosto(venta({ celularesSinCosto: [azul] }), puede)).toEqual([
      { href: "/celulares/c1#costos", texto: "Cargar el costo del celular" },
    ]);
    expect(enlacesDeCosto(venta({ celularesSinCosto: [azul, negro] }), puede)).toEqual([
      { href: "/celulares/c1#costos", texto: "Cargar el costo del iPhone 13 128 GB Azul" },
      { href: "/celulares/c2#costos", texto: "Cargar el costo del iPhone 11 64 GB Negro" },
    ]);
  });

  it("pide los dos permisos, y sin celulares sin costo no hay enlaces", () => {
    for (const permiso of puede) expect(enlacesDeCosto(venta({ celularesSinCosto: [azul] }), [permiso])).toEqual([]);
    expect(enlacesDeCosto(venta({ celularesSinCosto: [] }), puede)).toEqual([]);
    // Una API anterior no manda la lista.
    expect(enlacesDeCosto(venta({}), puede)).toEqual([]);
  });
});
