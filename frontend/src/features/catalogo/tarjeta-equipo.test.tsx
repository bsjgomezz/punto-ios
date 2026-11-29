import { cleanup, render, screen, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { equipoDeEjemplo } from "./ejemplos.test-utils";
import { FOTOS_SIN_DEMORA, TarjetaEquipo } from "./tarjeta-equipo";

beforeEach(() => {
  vi.stubEnv("NEXT_PUBLIC_WHATSAPP_NUMERO", "5493498522613");
});

afterEach(() => {
  cleanup();
  vi.unstubAllEnvs();
});

describe("TarjetaEquipo", () => {
  it("muestra nombre, detalle, estado, batería, precio y el link a la ficha", () => {
    render(<TarjetaEquipo equipo={equipoDeEjemplo()} indice={0} />);

    const tarjeta = screen.getByRole("article");
    expect(within(tarjeta).getByRole("heading", { name: "iPhone 13 128 GB Azul" })).toBeInTheDocument();
    expect(within(tarjeta).getByRole("link", { name: "iPhone 13 128 GB Azul" })).toHaveAttribute(
      "href",
      "/equipos/0195a000-0000-7000-8000-000000000001",
    );
    expect(tarjeta).toHaveTextContent("128 GB · Azul");
    expect(tarjeta).toHaveTextContent("Estado físico: Muy bueno");
    expect(tarjeta).toHaveTextContent("Batería: 92 %");
    expect(tarjeta.textContent?.replace(/\s/g, " ")).toContain("$ 850.000");
    expect(within(tarjeta).getByRole("img", { name: "iPhone 13 128 GB Azul, foto 1 de 2" })).toHaveAttribute(
      "loading",
      "eager",
    );
  });

  it("un disponible tiene el botón de WhatsApp con el mensaje del equipo, separado del link a la ficha", () => {
    render(<TarjetaEquipo equipo={equipoDeEjemplo()} indice={FOTOS_SIN_DEMORA} />);

    const boton = screen.getByRole("link", { name: "Consultar por WhatsApp por iPhone 13 128 GB Azul" });
    expect(boton).toHaveTextContent("Consultar");
    expect(boton.getAttribute("href")).toMatch(/^https:\/\/wa\.me\/5493498522613\?text=Hola%2C%20me%20interesa/);
    expect(boton).toHaveAttribute("target", "_blank");
    expect(boton.closest("a[href^='/equipos/']")).toBeNull();
    expect(screen.getByRole("img")).toHaveAttribute("loading", "lazy");
  });

  it("un reservado muestra la etiqueta y el precio, pero no el botón de contacto", () => {
    render(<TarjetaEquipo equipo={equipoDeEjemplo({ estado: "reservado" })} indice={0} />);

    const tarjeta = screen.getByRole("article");
    expect(within(tarjeta).getByText("Reservado")).toBeInTheDocument();
    expect(tarjeta).toHaveTextContent("Reservado — consultá por otros equipos");
    expect(tarjeta.textContent?.replace(/\s/g, " ")).toContain("$ 850.000");
    expect(within(tarjeta).queryByRole("link", { name: /WhatsApp/ })).not.toBeInTheDocument();
    expect(within(tarjeta).getAllByRole("link")).toHaveLength(1);
  });

  it("sin número de WhatsApp configurado no muestra el botón", () => {
    vi.stubEnv("NEXT_PUBLIC_WHATSAPP_NUMERO", "");
    render(<TarjetaEquipo equipo={equipoDeEjemplo()} indice={0} />);

    expect(screen.queryByRole("link", { name: /WhatsApp/ })).not.toBeInTheDocument();
  });

  it("sin dato de batería no dibuja el glifo", () => {
    render(<TarjetaEquipo equipo={equipoDeEjemplo({ saludBateria: null })} indice={0} />);

    expect(screen.getByRole("article")).not.toHaveTextContent("Batería");
  });
});
