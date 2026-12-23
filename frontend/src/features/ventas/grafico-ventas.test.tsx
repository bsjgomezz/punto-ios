import { cleanup, createEvent, fireEvent, render, screen, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { formatearMonto } from "@/features/reparaciones/api";
import { sumarDias } from "@/features/finanzas/periodo";
import type { Canal, DiaDeVentas } from "./api";
import { GraficoVentas } from "./grafico-ventas";

const m = (n: number) => formatearMonto(n).replace(/\u00a0/g, " ");

const dia = (fecha: string, extra: Partial<DiaDeVentas> = {}): DiaDeVentas => ({
  fecha,
  vendidoLocales: 0,
  vendidoWeb: 0,
  ganancia: 0,
  cantidad: 0,
  sinCosto: 0,
  ...extra,
});

const SERIE: DiaDeVentas[] = [
  dia("2026-12-01", { vendidoLocales: 30000, ganancia: 9000, cantidad: 1 }),
  dia("2026-12-02"),
  dia("2026-12-03", { vendidoLocales: 100000, vendidoWeb: 850000, ganancia: 239000, cantidad: 3, sinCosto: 1 }),
  dia("2026-12-04", { vendidoWeb: 20000, ganancia: -4000, cantidad: 1 }),
];

function dibujar(serie: DiaDeVentas[] | null = SERIE, canal: Canal = "todas", elegido: string | null = "2026-12-04") {
  const onElegir = vi.fn();
  const vista = render(
    <GraficoVentas serie={serie} dias={serie?.length ?? 4} canal={canal} elegido={elegido} onElegir={onElegir} />,
  );
  return { ...vista, onElegir };
}

const grafico = () => screen.getByRole("group", { name: /Gráfico de ventas por día/ });
const barras = (serie: string) => Array.from(document.querySelectorAll<SVGPathElement>(`.ven-barra[data-serie="${serie}"]`));
const zona = () => document.querySelector<SVGRectElement>(".ven-zona")!;
/** Centro de la columna i, en las coordenadas de la zona tocable (en jsdom arranca en 0). */
const xDe = (i: number, n = 4) => (Number(zona().getAttribute("width")) / n) * (i + 0.5);
const tooltip = () => document.querySelector(".fin-tooltip");

afterEach(cleanup);

describe("GraficoVentas", () => {
  it("apila locales y web, uno por canal con ventas, con su leyenda", () => {
    dibujar();
    expect(barras("locales")).toHaveLength(2);
    expect(barras("web")).toHaveLength(2);
    expect(document.querySelector(".fin-grafico-leyenda")).toHaveTextContent("En el localPor la web");
  });

  it("con un solo canal la leyenda nombra solo ese", () => {
    dibujar([dia("2026-12-01", { vendidoWeb: 10, cantidad: 1 }), dia("2026-12-02")], "web", "2026-12-01");
    expect(document.querySelector(".fin-grafico-leyenda")?.textContent).toBe("Por la web");
  });

  it("tocar cualquier parte de la columna elige ese día, también uno sin ventas", () => {
    const { onElegir } = dibujar();
    // La zona ocupa todo el alto del gráfico, no solo la barra.
    expect(Number(zona().getAttribute("height"))).toBeGreaterThanOrEqual(200);
    fireEvent.click(zona(), { clientX: xDe(2) });
    expect(onElegir).toHaveBeenLastCalledWith("2026-12-03");
    fireEvent.click(zona(), { clientX: xDe(1) });
    expect(onElegir).toHaveBeenLastCalledWith("2026-12-02");
    fireEvent.click(zona(), { clientX: 99999 });
    expect(onElegir).toHaveBeenLastCalledWith("2026-12-04");
  });

  it("pasar el dedo o el mouse muestra el día, lo vendido y lo ganado, sin elegir", () => {
    const { onElegir } = dibujar();
    expect(tooltip()).toBeNull();
    fireEvent.pointerDown(zona(), { clientX: xDe(2), pointerType: "touch" });
    expect(tooltip()).toHaveTextContent("3 dic 2026");
    expect(tooltip()).toHaveTextContent(`${m(950000)} vendiste`);
    expect(tooltip()).toHaveTextContent(`${m(100000)} en el local`);
    expect(tooltip()).toHaveTextContent(`${m(850000)} por la web`);
    expect(tooltip()).toHaveTextContent(`${m(239000)} te dejó`);
    expect(tooltip()).toHaveTextContent("1 venta con algo sin costo cargado");
    fireEvent.pointerMove(zona(), { clientX: xDe(0), pointerType: "touch" });
    expect(tooltip()).toHaveTextContent(`${m(30000)} vendiste`);
    fireEvent.pointerMove(zona(), { clientX: xDe(1), pointerType: "touch" });
    expect(tooltip()).toHaveTextContent("Sin ventas");
    // El navegador toma el gesto para desplazar la página: se suelta.
    fireEvent.pointerCancel(zona());
    expect(tooltip()).toBeNull();
    expect(onElegir).not.toHaveBeenCalled();
  });

  it("no frena el gesto: ningún evento del puntero se cancela", () => {
    dibujar();
    const evento = createEvent.pointerDown(zona(), { clientX: xDe(2), pointerType: "touch" });
    fireEvent(zona(), evento);
    expect(evento.defaultPrevented).toBe(false);
  });

  it("con el teclado: las flechas recorren, Enter y espacio eligen, Escape suelta", () => {
    const { onElegir } = dibujar();
    fireEvent.focus(grafico());
    // Arranca en el día elegido.
    expect(grafico()).toHaveAccessibleDescription(expect.stringContaining("4 dic 2026"));
    expect(grafico()).toHaveAccessibleDescription(expect.stringContaining(`te dejó menos ${formatearMonto(4000)}`));
    fireEvent.keyDown(grafico(), { key: "ArrowLeft" });
    expect(grafico()).toHaveAccessibleDescription(expect.stringContaining(`vendiste ${formatearMonto(950000)}`));
    expect(grafico()).toHaveAccessibleDescription(expect.stringContaining("1 venta con algo sin costo cargado"));
    fireEvent.keyDown(grafico(), { key: "Enter" });
    expect(onElegir).toHaveBeenLastCalledWith("2026-12-03");
    fireEvent.keyDown(grafico(), { key: "Home" });
    fireEvent.keyDown(grafico(), { key: " " });
    expect(onElegir).toHaveBeenLastCalledWith("2026-12-01");
    fireEvent.keyDown(grafico(), { key: "End" });
    expect(grafico()).toHaveAccessibleDescription(expect.stringContaining("4 dic 2026"));
    fireEvent.keyDown(grafico(), { key: "Escape" });
    expect(tooltip()).toBeNull();
    fireEvent.keyDown(grafico(), { key: "Enter" });
    expect(onElegir).toHaveBeenCalledTimes(2);
  });

  it("tiene una tabla equivalente con los mismos datos y un botón por día con ventas", () => {
    const { onElegir } = dibujar();
    const filas = within(screen.getByRole("table", { name: /Ventas por día/ })).getAllByRole("row").slice(1);
    expect(filas).toHaveLength(4);
    expect(filas[2]).toHaveTextContent(m(100000));
    expect(filas[2]).toHaveTextContent(m(850000));
    expect(filas[2]).toHaveTextContent(m(239000));
    expect(filas[2]).toHaveTextContent("1 venta con algo sin costo cargado");
    expect(filas[3]).toHaveTextContent(`menos ${m(4000)}`);
    expect(within(filas[1]).queryByRole("button")).toBeNull();
    const boton = within(filas[2]).getByRole("button", { name: /Ver las ventas del jue, 3 dic 2026/ });
    // Fuera del recorrido con Tab: quien ve la pantalla no debe caer en 366 botones invisibles.
    expect(boton).toHaveAttribute("tabindex", "-1");
    fireEvent.click(boton);
    expect(onElegir).toHaveBeenLastCalledWith("2026-12-03");
  });

  it("marca el día elegido", () => {
    dibujar(SERIE, "todas", "2026-12-03");
    const marca = document.querySelector(".ven-elegido")!;
    const ancho = Number(zona().getAttribute("width")) / 4;
    expect(Number(marca.getAttribute("x"))).toBeCloseTo(ancho * 2, 0);
    expect(screen.getByRole("button", { name: /3 dic 2026/ })).toHaveAttribute("aria-current", "date");
  });

  it("con 366 días las barras no bajan de 3 px: el gráfico se desliza", () => {
    const serie = Array.from({ length: 366 }, (_, i) =>
      dia(sumarDias("2025-12-22", i), { vendidoLocales: 1000 + i, ganancia: 10, cantidad: 1 }),
    );
    dibujar(serie, "todas", "2026-12-22");
    const anchos = barras("locales").map((b) => Number(b.getAttribute("data-ancho")));
    expect(anchos).toHaveLength(366);
    expect(Math.min(...anchos)).toBeGreaterThanOrEqual(3);
    expect(document.querySelector(".ven-desliza")).toHaveAttribute("data-se-desliza", "true");
    // Las columnas no se pisan: la zona mide al menos una barra y su separación por día.
    expect(Number(zona().getAttribute("width"))).toBeGreaterThanOrEqual(366 * 5);
  });

  it("al elegir un día fuera de la vista, el gráfico se corre hasta mostrarlo", () => {
    const serie = Array.from({ length: 366 }, (_, i) => dia(sumarDias("2025-12-22", i), { vendidoLocales: 1000, cantidad: 1 }));
    dibujar(serie, "todas", "2026-12-22");
    const desliza = document.querySelector<HTMLDivElement>(".ven-desliza")!;
    Object.defineProperty(desliza, "clientWidth", { value: 300 });
    desliza.scrollLeft = 1500;
    fireEvent.focus(grafico());
    fireEvent.keyDown(grafico(), { key: "Home" });
    expect(desliza.scrollLeft).toBeLessThanOrEqual(0);
    fireEvent.keyDown(grafico(), { key: "End" });
    // La última columna entera adentro.
    expect(desliza.scrollLeft + 300).toBeGreaterThanOrEqual(Number(zona().getAttribute("width")));
  });

  it("una ganancia negativa o un monto enorme no rompen el dibujo", () => {
    dibujar(
      [
        dia("2026-12-01", { vendidoLocales: 99999999.99, vendidoWeb: 1, ganancia: -99999999.99, cantidad: 2 }),
        dia("2026-12-02", { vendidoLocales: 1, ganancia: -5, cantidad: 1 }),
      ],
      "todas",
      "2026-12-01",
    );
    for (const b of document.querySelectorAll(".ven-barra")) {
      expect(b.getAttribute("d")).not.toMatch(/NaN|Infinity/);
      // Una venta chica al lado de una enorme se ve igual.
      expect(Number(b.getAttribute("data-alto"))).toBeGreaterThanOrEqual(2);
    }
  });

  it("mientras carga deja el marco sin barras ni datos de antes", () => {
    dibujar(null, "todas", null);
    expect(document.querySelectorAll(".ven-barra")).toHaveLength(0);
    expect(document.querySelector(".ven-elegido")).toBeNull();
    expect(screen.queryByRole("table")).toBeNull();
    expect(document.querySelector(".fin-grafico-svg")).not.toBeNull();
  });
});
