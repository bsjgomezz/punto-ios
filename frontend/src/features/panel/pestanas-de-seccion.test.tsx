import { cleanup, render, screen, within } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";
import { PermisosDeSesionContext } from "@/features/auth/permisos-de-sesion";
import { PestanasDeSeccion } from "./pestanas-de-seccion";
import type { RutaDePestana } from "./secciones";

afterEach(cleanup);

const montar = (ruta: RutaDePestana, permisos: string[] | null) =>
  render(
    <PermisosDeSesionContext.Provider value={permisos}>
      <PestanasDeSeccion ruta={ruta} />
    </PermisosDeSesionContext.Provider>,
  );

const enlaces = (seccion: string) =>
  within(screen.getByRole("navigation", { name: seccion }))
    .getAllByRole("link")
    .map((a) => [a.textContent, a.getAttribute("href"), a.getAttribute("aria-current")]);

describe("PestanasDeSeccion", () => {
  it("son enlaces a las pantallas de la sección y marca la actual", () => {
    montar("/canjes", ["pedidos.ver", "canjes.ver"]);
    expect(enlaces("Tienda web")).toEqual([
      ["Pedidos", "/pedidos", null],
      ["Canjes", "/canjes", "page"],
    ]);
  });

  it("muestra solo las permitidas", () => {
    montar("/repuestos", ["repuestos.ver", "control.ver"]);
    expect(enlaces("Repuestos y compras").map(([nombre]) => nombre)).toEqual(["Repuestos", "Uso", "Movimientos"]);
  });

  it("con una sola pestaña permitida no muestra nada", () => {
    expect(montar("/repuestos", ["repuestos.ver"]).container).toBeEmptyDOMElement();
  });

  it("en una pantalla sin permiso ofrece las otras de la sección, sin marcar ninguna", () => {
    montar("/finanzas", ["celulares.ver", "caja.operar"]);
    expect(screen.queryByRole("navigation")).not.toBeInTheDocument();
    cleanup();
    montar("/caja", ["finanzas.ver"]);
    expect(enlaces("Plata")).toEqual([
      ["Ventas", "/ventas", null],
      ["Finanzas", "/finanzas", null],
      ["Gastos", "/finanzas/gastos", null],
    ]);
  });

  it("los listados que se abren desde Vender dejan marcada Vender, sin decir que es la página actual", () => {
    const vende = ["ventas_mostrador.registrar", "celulares.ver", "accesorios.ver"];
    montar("/accesorios", vende);
    expect(enlaces("Vender")).toEqual([
      ["Vender", "/mostrador", "true"],
      ["Reservas", "/celulares/reservas", null],
      ["Ventas de hoy", "/mostrador/ventas", null],
    ]);
    cleanup();
    montar("/accesorios", ["celulares.ver", "accesorios.ver"]);
    expect(enlaces("Vender")).toEqual([
      ["Celulares", "/celulares", null],
      ["Accesorios", "/accesorios", "page"],
      ["Reservas", "/celulares/reservas", null],
    ]);
  });

  it("mientras no se saben los permisos no muestra ninguna", () => {
    expect(montar("/pedidos", null).container).toBeEmptyDOMElement();
  });
});
