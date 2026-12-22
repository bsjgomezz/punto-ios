import { cleanup, fireEvent, render, screen, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

vi.mock("@/features/auth/use-sesion", () => ({
  useSesion: () => ({ estado: "sin-sesion", sesion: null, recargar: () => undefined }),
}));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: null }) }));

import { CLAVE_CELULARES, reiniciarAlmacenLocal } from "@/features/tienda/carrito/almacen-local";
import { CarritoProvider } from "@/features/tienda/carrito/carrito-provider";
import type { EquipoPublico } from "./api";
import { equipoDeEjemplo, json } from "./ejemplos.test-utils";
import { FOTOS_SIN_DEMORA, TarjetaEquipo } from "./tarjeta-equipo";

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

describe("TarjetaEquipo dentro del carrito", () => {
  const renderConCarrito = (equipo: EquipoPublico) => {
    vi.stubGlobal("fetch", vi.fn(async () => json({ items: [], total: 0, hayProblemas: false, celulares: [] })));
    return render(
      <CarritoProvider>
        <TarjetaEquipo equipo={equipo} indice={0} />
      </CarritoProvider>,
    );
  };

  it('un disponible con precio tiene "Agregar al carrito" fuera del enlace de la tarjeta, antes de "Consultar"', async () => {
    const equipo = equipoDeEjemplo();
    renderConCarrito(equipo);

    const agregar = screen.getByRole("button", { name: "Agregar al carrito: iPhone 13 128 GB Azul" });
    expect(agregar.closest("a")).toBeNull();
    const pie = agregar.closest(".cat-tarjeta-pie");
    expect(pie).not.toBeNull();
    const consultar = screen.getByRole("link", { name: "Consultar por WhatsApp por iPhone 13 128 GB Azul" });
    expect(agregar.nextElementSibling).toBe(consultar);

    fireEvent.click(agregar);
    expect(await screen.findByText("Agregado al carrito.")).toBeInTheDocument();
    expect(JSON.parse(localStorage.getItem(CLAVE_CELULARES)!)).toEqual([equipo.id]);
    expect(screen.getByRole("status").previousElementSibling).toBe(pie);
    expect(screen.getByRole("link", { name: "Ver carrito: iPhone 13 128 GB Azul ya está agregado" })).toHaveAttribute(
      "href",
      "/tienda/carrito",
    );
  });

  it.each([
    ["reservado", equipoDeEjemplo({ estado: "reservado" })],
    ["sin precio", equipoDeEjemplo({ precioVenta: null })],
  ])("%s no se puede agregar", (_caso, equipo) => {
    renderConCarrito(equipo);

    expect(screen.getByRole("article")).toBeInTheDocument();
    expect(screen.queryByRole("button")).not.toBeInTheDocument();
    expect(screen.queryByRole("status")).not.toBeInTheDocument();
  });

  it("sin proveedor no aparece", () => {
    render(<TarjetaEquipo equipo={equipoDeEjemplo()} indice={0} />);

    expect(screen.queryByRole("button")).not.toBeInTheDocument();
    expect(screen.getByRole("link", { name: /^Consultar por WhatsApp/ })).toBeInTheDocument();
  });
});
