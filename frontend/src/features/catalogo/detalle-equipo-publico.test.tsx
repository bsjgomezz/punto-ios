import { cleanup, render, screen, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { DetalleEquipoPublico } from "./detalle-equipo-publico";
import { equipoDeEjemplo, json } from "./ejemplos.test-utils";

beforeEach(() => {
  vi.stubEnv("NEXT_PUBLIC_WHATSAPP_NUMERO", "5493498522613");
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.unstubAllEnvs();
});

const stubFetch = (respuesta: Response) => vi.stubGlobal("fetch", vi.fn(async () => respuesta));

describe("DetalleEquipoPublico", () => {
  it("muestra fotos, especificaciones, batería y el botón de WhatsApp", async () => {
    stubFetch(json(equipoDeEjemplo({ defectos: "Rayón leve en el marco" })));
    render(<DetalleEquipoPublico id="e1" />);

    expect(await screen.findByRole("heading", { level: 1, name: "iPhone 13" })).toBeInTheDocument();
    expect(screen.getByRole("img", { name: "iPhone 13 128 GB Azul, foto 1 de 2" })).toBeInTheDocument();
    expect(screen.getByRole("img", { name: "iPhone 13 128 GB Azul, foto 2 de 2" })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Ver foto 2 de 2" })).toBeInTheDocument();

    const specs = screen.getByRole("region", { name: "Especificaciones" });
    expect(specs).toHaveTextContent("Almacenamiento128 GB");
    expect(specs).toHaveTextContent("ColorAzul");
    expect(within(specs).getByRole("list", { name: "Escala de estado físico" })).toBeInTheDocument();

    const bateria = screen.getByRole("region", { name: "Condición de la batería" });
    expect(bateria).toHaveTextContent("Capacidad máxima92 %");
    expect(bateria).toHaveTextContent("Rinde como se espera para su uso diario.");
    expect(screen.getByRole("region", { name: "Detalles a tener en cuenta" })).toHaveTextContent("Rayón leve en el marco");

    const botones = screen.getAllByRole("link", { name: "Consultar por WhatsApp por iPhone 13 128 GB Azul" });
    expect(botones.length).toBeGreaterThan(0);
    for (const boton of botones) expect(boton.getAttribute("href")).toMatch(/^https:\/\/wa\.me\/5493498522613\?text=/);
  });

  it("sin defectos no muestra la sección de detalles", async () => {
    stubFetch(json(equipoDeEjemplo()));
    render(<DetalleEquipoPublico id="e1" />);

    await screen.findByRole("heading", { level: 1, name: "iPhone 13" });
    expect(screen.queryByRole("region", { name: "Detalles a tener en cuenta" })).not.toBeInTheDocument();
  });

  it("un reservado no tiene botón de contacto", async () => {
    stubFetch(json(equipoDeEjemplo({ estado: "reservado" })));
    render(<DetalleEquipoPublico id="e1" />);

    await screen.findByRole("heading", { level: 1, name: "iPhone 13" });
    expect(screen.getByText("Reservado")).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: /WhatsApp/ })).not.toBeInTheDocument();
  });

  it('un iPhone disponible ofrece "Entregá tu iPhone como parte de pago" con el equipo elegido', async () => {
    const equipo = equipoDeEjemplo();
    stubFetch(json(equipo));
    render(<DetalleEquipoPublico id={equipo.id} />);

    const canje = await screen.findByRole("link", { name: "Entregá tu iPhone como parte de pago" });
    expect(canje).toHaveAttribute("href", `/plan-canje?equipo=${equipo.id}`);
    expect(canje).toHaveClass("btn", "btn-quiet");
    expect(canje.closest(".cat-detalle-cta")).not.toBeNull();
  });

  it("el plan canje aparece aunque no haya número de WhatsApp", async () => {
    vi.stubEnv("NEXT_PUBLIC_WHATSAPP_NUMERO", "");
    stubFetch(json(equipoDeEjemplo()));
    render(<DetalleEquipoPublico id="e1" />);

    expect(await screen.findByRole("link", { name: "Entregá tu iPhone como parte de pago" })).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: /WhatsApp/ })).not.toBeInTheDocument();
  });

  it("un iPhone reservado o un equipo de otra marca no ofrecen el plan canje", async () => {
    stubFetch(json(equipoDeEjemplo({ estado: "reservado" })));
    const { unmount } = render(<DetalleEquipoPublico id="e1" />);
    await screen.findByRole("heading", { level: 1, name: "iPhone 13" });
    expect(screen.queryByRole("link", { name: "Entregá tu iPhone como parte de pago" })).not.toBeInTheDocument();
    unmount();

    stubFetch(json(equipoDeEjemplo({ marca: "Samsung", modelo: "Galaxy S23" })));
    render(<DetalleEquipoPublico id="e2" />);
    await screen.findByRole("heading", { level: 1, name: "Samsung Galaxy S23" });
    expect(screen.queryByRole("link", { name: "Entregá tu iPhone como parte de pago" })).not.toBeInTheDocument();
  });

  it("si el equipo ya no está a la venta lo dice y lleva al catálogo", async () => {
    stubFetch(json({ codigo: "equipo_no_disponible" }, 404));
    render(<DetalleEquipoPublico id="e1" />);

    expect(await screen.findByRole("heading", { name: "Este equipo ya no está disponible." })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Ver el catálogo" })).toHaveAttribute("href", "/");
  });
});
