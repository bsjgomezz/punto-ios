import { cleanup, fireEvent, render, screen, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { DetalleAccesorioPublico } from "./detalle-accesorio-publico";
import { detalleDeEjemplo, json, varianteDeEjemplo } from "./ejemplos.test-utils";

beforeEach(() => {
  vi.stubEnv("NEXT_PUBLIC_WHATSAPP_NUMERO", "5493498522613");
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.unstubAllEnvs();
});

const stubFetch = (respuesta: Response) => vi.stubGlobal("fetch", vi.fn(async () => respuesta));
const plano = (texto: string | null | undefined) => (texto ?? "").replace(/\s/g, " ");
const precio = () => document.querySelector(".tie-detalle-precio");
const disponibilidad = () => document.querySelector(".tie-detalle-disponibilidad");

/** Texto del mensaje de cada botón de WhatsApp de la ficha (el de escritorio y el de la barra del celular). */
const mensajesDeWhatsApp = () =>
  screen
    .getAllByRole("link", { name: /^Consultar por WhatsApp por / })
    .map((a) => new URL(a.getAttribute("href")!).searchParams.get("text"));

describe("DetalleAccesorioPublico", () => {
  it("muestra fotos, tipo, nombre, marca, modelos compatibles y descripción", async () => {
    stubFetch(json(detalleDeEjemplo({ modelosCompatibles: ["iPhone 15", "iPhone 15 Plus"] })));
    render(<DetalleAccesorioPublico id="a1" />);

    expect(await screen.findByRole("heading", { level: 1, name: "Funda de silicona MagSafe" })).toBeInTheDocument();
    expect(screen.getByText("Funda")).toHaveClass("tie-tipo");
    expect(screen.getByText("Apple")).toBeInTheDocument();
    expect(screen.getByRole("img", { name: "Funda de silicona MagSafe, foto 1 de 2" })).toBeInTheDocument();
    expect(screen.getByRole("region", { name: "Fotos del accesorio. Deslizá para ver más." })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Ver foto 2 de 2" })).toBeInTheDocument();

    const modelos = screen.getByRole("list", { name: "Modelos compatibles" });
    expect(within(modelos).getAllByRole("listitem").map((li) => li.textContent)).toEqual(["iPhone 15", "iPhone 15 Plus"]);
    expect(screen.getByRole("region", { name: "Descripción" })).toHaveTextContent("Silicona suave al tacto");
  });

  it("un accesorio sin modelos compatibles es Universal", async () => {
    stubFetch(json(detalleDeEjemplo({ modelosCompatibles: [] })));
    render(<DetalleAccesorioPublico id="a1" />);

    const modelos = await screen.findByRole("list", { name: "Modelos compatibles" });
    expect(within(modelos).getAllByRole("listitem").map((li) => li.textContent)).toEqual(["Universal"]);
  });

  it("elige la primera variante con stock; cambiar de variante cambia precio, disponibilidad y mensaje", async () => {
    stubFetch(json(detalleDeEjemplo()));
    render(<DetalleAccesorioPublico id="a1" />);

    const negro = await screen.findByRole("radio", { name: "iPhone 15 · Negro" });
    expect(negro).toBeChecked();
    expect(plano(precio()?.textContent)).toBe("$ 25.000");
    expect(disponibilidad()).toHaveTextContent("Disponible");
    expect(disponibilidad()).toHaveAttribute("data-disponibilidad", "disponible");
    expect(mensajesDeWhatsApp()).toEqual([
      "Hola, quiero consultar por Funda de silicona MagSafe (iPhone 15 · Negro).",
      "Hola, quiero consultar por Funda de silicona MagSafe (iPhone 15 · Negro).",
    ]);

    fireEvent.click(screen.getByRole("radio", { name: "iPhone 15 · Lila" }));

    expect(screen.getByRole("radio", { name: "iPhone 15 · Lila" })).toBeChecked();
    expect(negro).not.toBeChecked();
    expect(plano(precio()?.textContent)).toBe("$ 27.000");
    expect(disponibilidad()).toHaveTextContent("Últimas unidades");
    expect(disponibilidad()).toHaveAttribute("data-disponibilidad", "ultimas_unidades");
    expect(mensajesDeWhatsApp()[0]).toBe("Hola, quiero consultar por Funda de silicona MagSafe (iPhone 15 · Lila).");
    expect(screen.getAllByRole("link", { name: /WhatsApp/ })[0].getAttribute("href")).toMatch(
      /^https:\/\/wa\.me\/5493498522613\?text=/,
    );
  });

  it("una variante sin stock está deshabilitada y lo dice", async () => {
    stubFetch(json(detalleDeEjemplo()));
    render(<DetalleAccesorioPublico id="a1" />);

    const verde = await screen.findByRole("radio", { name: /iPhone 15 · Verde/ });
    expect(verde).toBeDisabled();
    expect(verde.closest("label")).toHaveTextContent("Sin stock");
    expect(verde).not.toBeChecked();
    expect(screen.getByRole("radio", { name: "iPhone 15 · Negro" })).toBeEnabled();
  });

  it("con todas las variantes sin stock no elige ninguna: precio 'desde', Sin stock y consulta sin variante", async () => {
    stubFetch(
      json(
        detalleDeEjemplo({
          disponibilidad: "sin_stock",
          precioDesde: 25000,
          precioHasta: 27000,
          variantes: [
            varianteDeEjemplo({ id: "v1", nombre: "Negro", disponibilidad: "sin_stock" }),
            varianteDeEjemplo({ id: "v2", nombre: "Lila", precio: 27000, disponibilidad: "sin_stock" }),
          ],
        }),
      ),
    );
    render(<DetalleAccesorioPublico id="a1" />);

    await screen.findByRole("heading", { level: 1 });
    for (const radio of screen.getAllByRole("radio")) {
      expect(radio).toBeDisabled();
      expect(radio).not.toBeChecked();
    }
    expect(plano(precio()?.textContent)).toBe("desde $ 25.000");
    expect(disponibilidad()).toHaveTextContent("Sin stock");
    expect(mensajesDeWhatsApp()[0]).toBe("Hola, quiero consultar por Funda de silicona MagSafe.");
  });

  it("sin número de WhatsApp configurado no muestra el botón", async () => {
    vi.stubEnv("NEXT_PUBLIC_WHATSAPP_NUMERO", "");
    stubFetch(json(detalleDeEjemplo()));
    render(<DetalleAccesorioPublico id="a1" />);

    await screen.findByRole("heading", { level: 1 });
    expect(screen.queryByRole("link", { name: /WhatsApp/ })).not.toBeInTheDocument();
  });

  it("si el accesorio no está publicado lo dice y lleva a la tienda", async () => {
    stubFetch(json({ codigo: "producto_no_disponible" }, 404));
    render(<DetalleAccesorioPublico id="a1" />);

    expect(await screen.findByRole("heading", { name: "Este accesorio ya no está disponible." })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Ver la tienda" })).toHaveAttribute("href", "/tienda");
  });

  it("si falla, avisa y permite reintentar", async () => {
    const respuestas = [json({ title: "Error" }, 500), json(detalleDeEjemplo())];
    vi.stubGlobal("fetch", vi.fn(async () => respuestas.shift()!));
    render(<DetalleAccesorioPublico id="a1" />);

    expect(await screen.findByRole("alert")).toHaveTextContent("No pudimos cargar el accesorio.");
    fireEvent.click(screen.getByRole("button", { name: "Reintentar" }));
    expect(await screen.findByRole("heading", { level: 1, name: "Funda de silicona MagSafe" })).toBeInTheDocument();
  });
});
