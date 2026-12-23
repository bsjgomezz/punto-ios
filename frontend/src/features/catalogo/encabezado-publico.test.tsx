import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => ({ estado: "cargando", fetchMock: vi.fn() }));

vi.mock("@/features/auth/use-sesion", () => ({
  useSesion: () => ({ estado: mocks.estado, sesion: null, recargar: vi.fn() }),
}));

vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: null }) }));

import { CLAVE_CARRITO, reiniciarAlmacenLocal } from "@/features/tienda/carrito/almacen-local";
import { CarritoProvider } from "@/features/tienda/carrito/carrito-provider";
import { EncabezadoPublico, nombreDelCarrito } from "./encabezado-publico";

beforeEach(() => {
  mocks.estado = "cargando";
  localStorage.clear();
  reiniciarAlmacenLocal();
  vi.stubGlobal("fetch", mocks.fetchMock);
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.clearAllMocks();
});

describe("EncabezadoPublico", () => {
  it("el primer acceso del menú es Celulares, con la silueta del iPhone, y vuelve al catálogo", () => {
    render(<EncabezadoPublico />);

    const celulares = screen.getByRole("link", { name: "Celulares" });
    expect(celulares).toHaveAttribute("href", "/");
    expect(celulares.querySelector("svg")).not.toBeNull();
    const enlacesDelMenu = screen.getByRole("navigation", { name: "Principal" }).querySelectorAll("a");
    expect(enlacesDelMenu[0]).toBe(celulares);
  });

  it("el botón de animaciones las apaga y las prende, y guarda la elección", () => {
    document.documentElement.setAttribute("data-animaciones", "on");
    render(<EncabezadoPublico />);

    const boton = screen.getByRole("button", { name: "Apagar animaciones" });
    expect(boton).toHaveAttribute("aria-pressed", "true");
    expect(boton).toHaveAttribute("title", "Apagar animaciones");
    expect(boton).toHaveTextContent("Animaciones");

    fireEvent.click(boton);
    expect(boton).toHaveAttribute("aria-pressed", "false");
    expect(boton).toHaveAccessibleName("Prender animaciones");
    expect(boton).toHaveAttribute("title", "Prender animaciones");
    expect(document.documentElement).toHaveAttribute("data-animaciones", "off");
    expect(localStorage.getItem("puntoios.animaciones")).toBe("off");

    fireEvent.click(boton);
    expect(boton).toHaveAttribute("aria-pressed", "true");
    expect(boton).toHaveAccessibleName("Apagar animaciones");
    expect(document.documentElement).toHaveAttribute("data-animaciones", "on");
    expect(localStorage.getItem("puntoios.animaciones")).toBe("on");
  });

  it("el ícono de animaciones se tacha cuando están apagadas", () => {
    document.documentElement.setAttribute("data-animaciones", "off");
    render(<EncabezadoPublico />);

    const boton = screen.getByRole("button", { name: "Prender animaciones" });
    expect(boton.querySelectorAll("svg path")).toHaveLength(3);

    fireEvent.click(boton);
    expect(boton.querySelectorAll("svg path")).toHaveLength(2);
  });

  it("con la sesión abierta pero sin poder verificarla no ofrece Ingresar", () => {
    mocks.estado = "error";
    render(<EncabezadoPublico />);
    expect(screen.queryByRole("link", { name: "Ingresar" })).not.toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Mi cuenta" })).toHaveAttribute("href", "/mi-cuenta");
  });

  it("sin sesión (o mientras se averigua) ofrece Ingresar", () => {
    render(<EncabezadoPublico />);

    expect(screen.getByRole("link", { name: "Ingresar" })).toHaveAttribute("href", "/ingresar");
    expect(screen.queryByRole("link", { name: "Panel" })).not.toBeInTheDocument();
  });

  it("una cuenta de cliente ve Mi cuenta", () => {
    mocks.estado = "cliente";
    render(<EncabezadoPublico />);

    expect(screen.getByRole("link", { name: "Mi cuenta" })).toHaveAttribute("href", "/mi-cuenta");
    expect(screen.queryByRole("link", { name: "Panel" })).not.toBeInTheDocument();
  });

  it("el personal ve Panel", () => {
    mocks.estado = "personal";
    render(<EncabezadoPublico />);

    expect(screen.getByRole("link", { name: "Panel" })).toHaveAttribute("href", "/panel");
    expect(screen.queryByRole("link", { name: "Ingresar" })).not.toBeInTheDocument();
  });

  it("lleva a la tienda de accesorios", () => {
    render(<EncabezadoPublico />);

    expect(screen.getByRole("link", { name: "Accesorios" })).toHaveAttribute("href", "/tienda");
  });

  it("el carrito lleva a /tienda/carrito; sin unidades no muestra la insignia", () => {
    render(<EncabezadoPublico />);

    const carrito = screen.getByRole("link", { name: "Carrito" });
    expect(carrito).toHaveAttribute("href", "/tienda/carrito");
    expect(carrito.querySelector(".cat-nav-insignia")).toBeNull();
  });

  it("fuera de la tienda cuenta las unidades del carrito del navegador", () => {
    localStorage.setItem(
      CLAVE_CARRITO,
      JSON.stringify([
        { varianteId: "v1", cantidad: 2 },
        { varianteId: "v2", cantidad: 1 },
      ]),
    );
    mocks.estado = "sin-sesion";
    render(<EncabezadoPublico />);

    const carrito = screen.getByRole("link", { name: "Carrito, 3 unidades" });
    expect(carrito.querySelector(".cat-nav-insignia")).toHaveTextContent("3");
    expect(mocks.fetchMock).not.toHaveBeenCalled();
  });

  it("fuera de la tienda, con cuenta de cliente (carrito en el servidor), no inventa una cantidad", () => {
    localStorage.setItem(CLAVE_CARRITO, JSON.stringify([{ varianteId: "v1", cantidad: 2 }]));
    mocks.estado = "cliente";
    render(<EncabezadoPublico />);

    expect(screen.getByRole("link", { name: "Carrito" })).toBeInTheDocument();
  });

  it("dentro de la tienda usa las unidades del proveedor del carrito", () => {
    localStorage.setItem(CLAVE_CARRITO, JSON.stringify([{ varianteId: "v1", cantidad: 1 }]));
    mocks.estado = "sin-sesion";
    mocks.fetchMock.mockResolvedValue(new Response(JSON.stringify({ items: [], total: 0, hayProblemas: false })));
    render(
      <CarritoProvider>
        <EncabezadoPublico />
      </CarritoProvider>,
    );

    expect(screen.getByRole("link", { name: "Carrito, 1 unidad" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Ingresar" })).toBeInTheDocument();
  });

  it("nombra el carrito con las unidades", () => {
    expect(nombreDelCarrito(null)).toBe("Carrito");
    expect(nombreDelCarrito(0)).toBe("Carrito");
    expect(nombreDelCarrito(1)).toBe("Carrito, 1 unidad");
    expect(nombreDelCarrito(12)).toBe("Carrito, 12 unidades");
  });

  it("deja los accesos públicos intactos", () => {
    render(<EncabezadoPublico />);

    expect(screen.getByRole("link", { name: "Seguí tu reparación" })).toHaveAttribute("href", "/seguimiento");
    expect(screen.getByRole("link", { name: "Solicitá tu reparación" })).toHaveAttribute("href", "/reparar");
    expect(screen.getByRole("link", { name: "Punto iOS" })).toHaveAttribute("href", "/");
  });

  it("ofrece el Plan canje después de Solicitá tu reparación", () => {
    render(<EncabezadoPublico />);

    const planCanje = screen.getByRole("link", { name: "Plan canje" });
    expect(planCanje).toHaveAttribute("href", "/plan-canje");
    const enlaces: HTMLElement[] = Array.from(screen.getByRole("navigation", { name: "Principal" }).querySelectorAll("a"));
    const reparar = screen.getByRole("link", { name: "Solicitá tu reparación" });
    expect(enlaces.indexOf(planCanje)).toBe(enlaces.indexOf(reparar) + 1);
  });
});
