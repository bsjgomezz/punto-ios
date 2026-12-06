import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { CatalogoPublico } from "./catalogo-publico";
import { equipoDeEjemplo, json } from "./ejemplos.test-utils";

const equipos = [
  equipoDeEjemplo({ id: "e1", modelo: "iPhone 13", almacenamiento: "128 GB", color: "Azul" }),
  equipoDeEjemplo({ id: "e2", modelo: "iPhone 13", almacenamiento: "256 GB", color: "Negro" }),
  equipoDeEjemplo({ id: "e3", modelo: "iPhone 11", almacenamiento: "64 GB", color: "Negro" }),
  equipoDeEjemplo({ id: "e4", modelo: "iPhone 12", almacenamiento: "128 GB", color: "Blanco", estado: "reservado" }),
];

function stubFetch(...respuestas: (() => Promise<Response>)[]) {
  let i = 0;
  const fetchMock = vi.fn<(url: string, init?: RequestInit) => Promise<Response>>(() => {
    const respuesta = respuestas[Math.min(i, respuestas.length - 1)];
    i += 1;
    return respuesta();
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

const tarjetas = () => within(screen.getByRole("list", { name: "Equipos" })).getAllByRole("article");

beforeEach(() => {
  vi.stubEnv("NEXT_PUBLIC_WHATSAPP_NUMERO", "5493498522613");
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.unstubAllEnvs();
});

describe("CatalogoPublico", () => {
  it("ofrece solicitar una reparación desde la portada", async () => {
    stubFetch(async () => json(equipos));
    render(<CatalogoPublico />);

    expect(screen.getByRole("link", { name: "Solicitá tu reparación →" })).toHaveAttribute("href", "/reparar");
    expect(await screen.findByRole("list", { name: "Equipos" })).toBeInTheDocument();
  });

  it("ofrece, sin caja, ver los accesorios de la tienda", async () => {
    stubFetch(async () => json(equipos));
    render(<CatalogoPublico />);

    const acceso = screen.getByRole("link", { name: "Ver accesorios" });
    expect(acceso).toHaveAttribute("href", "/tienda");
    expect(acceso.closest("p")).toHaveTextContent("¿Buscás un cargador, una funda o un vidrio templado? Ver accesorios");
    expect(await screen.findByRole("list", { name: "Equipos" })).toBeInTheDocument();
  });

  it("pide el catálogo sin token y muestra todo lo que mandó el backend, en su orden", async () => {
    const fetchMock = stubFetch(async () => json(equipos));
    render(<CatalogoPublico />);

    expect(screen.getByRole("status")).toHaveTextContent("Cargando equipos…");
    await waitFor(() => expect(tarjetas()).toHaveLength(4));

    const [url, init] = fetchMock.mock.calls[0];
    expect(url).toMatch(/\/api\/v1\/publico\/celulares$/);
    expect(new Headers(init?.headers).has("Authorization")).toBe(false);
    expect(tarjetas().map((t) => within(t).getByRole("heading").textContent)).toEqual([
      "iPhone 13 128 GB Azul",
      "iPhone 13 256 GB Negro",
      "iPhone 11 64 GB Negro",
      "iPhone 12 128 GB Blanco",
    ]);
    expect(screen.getByText("4 equipos")).toBeInTheDocument();
  });

  it("el titular cuenta los disponibles con el número destacado", async () => {
    stubFetch(async () => json(equipos));
    render(<CatalogoPublico />);

    const titular = await screen.findByRole("heading", { level: 1, name: "3 iPhones revisados, listos para llevar." });
    expect(within(titular).getByText("3")).toHaveClass("cat-titular-numero");
  });

  it("los chips de modelo muestran la cantidad y filtran; la cantidad se actualiza en singular", async () => {
    stubFetch(async () => json(equipos));
    render(<CatalogoPublico />);
    await waitFor(() => expect(tarjetas()).toHaveLength(4));

    const modelos = screen.getByRole("group", { name: "Modelo" });
    expect(within(modelos).getByRole("button", { name: "Todos" })).toHaveAttribute("aria-pressed", "true");
    const chip13 = within(modelos).getByRole("button", { name: "iPhone 13 (2)" });

    fireEvent.click(chip13);
    expect(chip13).toHaveAttribute("aria-pressed", "true");
    expect(tarjetas()).toHaveLength(2);
    expect(screen.getByText("2 equipos")).toBeInTheDocument();

    fireEvent.change(screen.getByLabelText("Color"), { target: { value: "Negro" } });
    expect(tarjetas()).toHaveLength(1);
    expect(screen.getByText("1 equipo")).toBeInTheDocument();
  });

  it("si los filtros no dejan nada, ofrece limpiarlos", async () => {
    stubFetch(async () => json(equipos));
    render(<CatalogoPublico />);
    await waitFor(() => expect(tarjetas()).toHaveLength(4));

    fireEvent.click(within(screen.getByRole("group", { name: "Modelo" })).getByRole("button", { name: "iPhone 11 (1)" }));
    fireEvent.change(screen.getByLabelText("Almacenamiento"), { target: { value: "256 GB" } });

    expect(screen.getByText("No hay equipos con esos filtros.")).toBeInTheDocument();
    expect(screen.getByText("0 equipos")).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Limpiar filtros" }));
    expect(tarjetas()).toHaveLength(4);
  });

  it("un reservado tiene su etiqueta y no tiene botón de contacto", async () => {
    stubFetch(async () => json(equipos));
    render(<CatalogoPublico />);
    await waitFor(() => expect(tarjetas()).toHaveLength(4));

    expect(screen.getAllByRole("link", { name: /^Consultar por WhatsApp por / })).toHaveLength(3);
    const reservado = tarjetas()[3];
    expect(within(reservado).getByText("Reservado")).toBeInTheDocument();
    expect(within(reservado).queryByRole("link", { name: /WhatsApp/ })).not.toBeInTheDocument();
  });

  it("con el catálogo vacío invita a escribir por WhatsApp", async () => {
    stubFetch(async () => json([]));
    render(<CatalogoPublico />);

    expect(await screen.findByRole("heading", { level: 1, name: "Pronto entran equipos nuevos." })).toBeInTheDocument();
    expect(screen.getByText(/Ahora no tenemos equipos publicados/)).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Escribinos por WhatsApp" })).toHaveAttribute(
      "href",
      expect.stringMatching(/^https:\/\/wa\.me\/5493498522613\?text=/),
    );
    expect(screen.queryByRole("group", { name: "Modelo" })).not.toBeInTheDocument();
  });

  it("si falla, avisa y permite reintentar", async () => {
    stubFetch(
      async () => json({ title: "Error" }, 500),
      async () => json(equipos),
    );
    render(<CatalogoPublico />);

    expect(await screen.findByRole("alert")).toHaveTextContent(
      "No pudimos cargar el catálogo. Probá de nuevo en unos minutos.",
    );
    fireEvent.click(screen.getByRole("button", { name: "Reintentar" }));
    await waitFor(() => expect(tarjetas()).toHaveLength(4));
  });
});
