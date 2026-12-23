import { cleanup, fireEvent, render as renderBase, screen, within } from "@testing-library/react";
import type { ReactElement } from "react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

vi.mock("@/features/auth/use-sesion", () => ({
  useSesion: () => ({ estado: "sin-sesion", sesion: null, recargar: () => undefined }),
}));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: null }) }));

import { CLAVE_CARRITO, reiniciarAlmacenLocal } from "./carrito/almacen-local";
import { CarritoProvider } from "./carrito/carrito-provider";
import { DetalleAccesorioPublico } from "./detalle-accesorio-publico";
import { detalleDeEjemplo, json, varianteDeEjemplo } from "./ejemplos.test-utils";

/** La ficha vive dentro del carrito de /tienda (layout). Sin sesión: carrito del navegador. */
const render = (elemento: ReactElement) => renderBase(<CarritoProvider>{elemento}</CarritoProvider>);

beforeEach(() => {
  localStorage.clear();
  reiniciarAlmacenLocal();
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

  it("agrega al carrito la variante y la cantidad elegidas, con tope en cantidadMaxima", async () => {
    stubFetch(json(detalleDeEjemplo()));
    render(<DetalleAccesorioPublico id="a1" />);

    fireEvent.click(await screen.findByRole("radio", { name: "iPhone 15 · Lila" }));
    const cantidad = screen.getByRole("combobox", { name: "Cantidad" });
    expect(within(cantidad).getAllByRole("option").map((o) => o.textContent)).toEqual(["1", "2"]);
    fireEvent.change(cantidad, { target: { value: "2" } });

    // Principal en escritorio y en la barra del celular (cada una se oculta con CSS en el otro tamaño).
    const botones = screen.getAllByRole("button", { name: "Agregar al carrito" });
    expect(botones).toHaveLength(2);
    fireEvent.click(botones[0]);

    // También en la página y en la barra: en el celular la página queda fuera de la pantalla.
    expect(await screen.findAllByText(/Agregado al carrito/)).toHaveLength(2);
    for (const enlace of screen.getAllByRole("link", { name: "Ver carrito" })) expect(enlace).toHaveAttribute("href", "/tienda/carrito");
    expect(JSON.parse(localStorage.getItem(CLAVE_CARRITO)!)).toEqual([{ varianteId: "v2", cantidad: 2 }]);

    // Volver a agregar no pasa el tope de la variante.
    fireEvent.click(screen.getAllByRole("button", { name: "Agregar al carrito" })[1]);
    await screen.findAllByText(/Agregado al carrito/);
    expect(JSON.parse(localStorage.getItem(CLAVE_CARRITO)!)).toEqual([{ varianteId: "v2", cantidad: 2 }]);
  });

  it("sin stock el botón dice Sin stock, está deshabilitado y no hay selector de cantidad", async () => {
    stubFetch(
      json(
        detalleDeEjemplo({
          disponibilidad: "sin_stock",
          variantes: [varianteDeEjemplo({ id: "v1", nombre: "Negro", disponibilidad: "sin_stock" })],
        }),
      ),
    );
    render(<DetalleAccesorioPublico id="a1" />);

    await screen.findByRole("heading", { level: 1 });
    for (const boton of screen.getAllByRole("button", { name: "Sin stock" })) expect(boton).toBeDisabled();
    expect(screen.queryByRole("button", { name: "Agregar al carrito" })).not.toBeInTheDocument();
    expect(screen.queryByRole("combobox", { name: "Cantidad" })).not.toBeInTheDocument();
  });

  it("con el carrito lleno (20 productos) avisa y no agrega", async () => {
    const llenas = Array.from({ length: 20 }, (_, i) => ({ varianteId: `otra-${i}`, cantidad: 1 }));
    localStorage.setItem(CLAVE_CARRITO, JSON.stringify(llenas));
    const fetchMock = vi.fn(async (url: string) =>
      url.endsWith("/carrito") ? json({ items: [], total: 0, hayProblemas: false }) : json(detalleDeEjemplo()),
    );
    vi.stubGlobal("fetch", fetchMock);
    render(<DetalleAccesorioPublico id="a1" />);

    await screen.findByRole("heading", { level: 1 });
    fireEvent.click(screen.getAllByRole("button", { name: "Agregar al carrito" })[0]);

    expect((await screen.findAllByText(/Tu carrito ya tiene 20 productos distintos/)).length).toBeGreaterThan(0);
    expect(JSON.parse(localStorage.getItem(CLAVE_CARRITO)!)).toHaveLength(20);
  });

  it("si no se pudo agregar, el error también está en la barra del celular, pegado al botón, cada uno en su región", async () => {
    localStorage.setItem(
      CLAVE_CARRITO,
      JSON.stringify(Array.from({ length: 20 }, (_, i) => ({ varianteId: `otra-${i}`, cantidad: 1 }))),
    );
    vi.stubGlobal(
      "fetch",
      vi.fn(async (url: string) =>
        url.endsWith("/carrito") ? json({ items: [], total: 0, hayProblemas: false }) : json(detalleDeEjemplo()),
      ),
    );
    render(<DetalleAccesorioPublico id="a1" />);
    await screen.findByRole("heading", { level: 1 });
    const barra = document.querySelector<HTMLElement>(".cat-barra-movil")!;
    // Montada desde antes, para que el lector de pantalla anuncie lo que aparece.
    const enLaBarra = within(barra).getByRole("status");
    expect(enLaBarra).toBeEmptyDOMElement();

    fireEvent.click(within(barra).getByRole("button", { name: "Agregar al carrito" }));

    expect(await within(barra).findByText(/Tu carrito ya tiene 20 productos distintos/)).toBeInTheDocument();
    expect(enLaBarra).toHaveClass("tie-barra-error");
    // La de la página se oculta en el celular (tienda.css) y la barra, en escritorio: se ve y se anuncia una sola.
    const enLaPagina = document.querySelector(".cat-detalle-info .form-error")!;
    expect(enLaPagina).toHaveClass("tie-solo-en-pagina");
    expect(enLaBarra.querySelector(".tie-solo-en-pagina")).toBeNull();

    // Al cambiar de opción el error de antes ya no corresponde.
    fireEvent.click(screen.getByRole("radio", { name: "iPhone 15 · Lila" }));
    expect(enLaBarra).toBeEmptyDOMElement();
  });

  it("lo agregado se avisa arriba de la barra, y en la página queda la copia que el celular oculta", async () => {
    stubFetch(json(detalleDeEjemplo()));
    render(<DetalleAccesorioPublico id="a1" />);
    await screen.findByRole("heading", { level: 1 });
    const barra = document.querySelector<HTMLElement>(".cat-barra-movil")!;
    fireEvent.click(within(barra).getByRole("button", { name: "Agregar al carrito" }));

    await screen.findAllByText(/Agregado al carrito/);
    expect(within(barra).getByRole("status")).toHaveTextContent("Agregado al carrito. Ver carrito");
    const enLaPagina = screen.getAllByText(/Agregado al carrito/).filter((p) => !barra.contains(p));
    expect(enLaPagina).toHaveLength(1);
    expect(enLaPagina[0].closest(".tie-solo-en-pagina")).not.toBeNull();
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
