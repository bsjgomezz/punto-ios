import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { PedidoDto } from "./api";
import { CoordinarEntrega, debeCoordinarEntrega, mensajeDeEntrega } from "./coordinar-entrega";
import { pedidoDeEjemplo } from "./ejemplos-carrito.test-utils";

const pagado = (cambios: Partial<PedidoDto> = {}) => pedidoDeEjemplo({ estadoDePago: "pagado", ...cambios });

beforeEach(() => {
  vi.stubEnv("NEXT_PUBLIC_WHATSAPP_NUMERO", "5493498522613");
});

afterEach(() => {
  cleanup();
  vi.unstubAllEnvs();
});

describe("mensajeDeEntrega", () => {
  it("dice el número del pedido y si es retiro o envío", () => {
    expect(mensajeDeEntrega({ numero: "PED-000012", entrega: "retiro" })).toBe(
      "Hola, ya está confirmado el pago de mi pedido PED-000012. Quiero coordinar el retiro.",
    );
    expect(mensajeDeEntrega({ numero: "PED-000012", entrega: "envio" })).toBe(
      "Hola, ya está confirmado el pago de mi pedido PED-000012. Quiero coordinar el envío.",
    );
  });
});

describe("debeCoordinarEntrega", () => {
  it("solo con el pago confirmado y sin entregar ni cancelar", () => {
    expect(debeCoordinarEntrega({ estado: "pendiente", estadoDePago: "pagado" })).toBe(true);
    expect(debeCoordinarEntrega({ estado: "preparado", estadoDePago: "pagado" })).toBe(true);
    expect(debeCoordinarEntrega({ estado: "entregado", estadoDePago: "pagado" })).toBe(false);
    expect(debeCoordinarEntrega({ estado: "cancelado", estadoDePago: "pagado" })).toBe(false);
    for (const estadoDePago of ["sin_pagar", "informado", "rechazado", "a_devolver", "devuelto"] as const) {
      expect(debeCoordinarEntrega({ estado: "pendiente", estadoDePago })).toBe(false);
    }
  });
});

describe("CoordinarEntrega", () => {
  it("destaca el pago confirmado y abre WhatsApp con el mensaje armado", () => {
    render(<CoordinarEntrega pedido={pagado()} />);

    expect(screen.getByText("Tu pago está confirmado")).toHaveClass("cj-destino-titulo");
    expect(screen.getByText("Escribinos para coordinar la entrega.")).toBeInTheDocument();
    const boton = screen.getByRole("link", { name: "Coordinar la entrega por WhatsApp del pedido PED-000012" });
    expect(boton).toHaveTextContent("Coordinar la entrega por WhatsApp");
    expect(boton).toHaveAttribute("data-grande", "true");
    expect(boton.closest(".cj-destino")).not.toBeNull();
    expect(new URL(boton.getAttribute("href")!).searchParams.get("text")).toBe(mensajeDeEntrega(pagado()));
  });

  it("sin número de WhatsApp lo explica sin botón", () => {
    vi.stubEnv("NEXT_PUBLIC_WHATSAPP_NUMERO", "");
    render(<CoordinarEntrega pedido={pagado()} />);

    expect(screen.getByText("Te escribimos para coordinar la entrega.")).toBeInTheDocument();
    expect(screen.queryByText("Escribinos para coordinar la entrega.")).not.toBeInTheDocument();
    expect(screen.queryByRole("link")).not.toBeInTheDocument();
  });
});
