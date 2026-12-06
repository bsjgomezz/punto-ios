import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => ({ estado: "cargando", fetchMock: vi.fn() }));

vi.mock("@/features/auth/use-sesion", () => ({
  useSesion: () => ({ estado: mocks.estado, sesion: null, recargar: vi.fn() }),
}));

import { EncabezadoPublico } from "./encabezado-publico";

beforeEach(() => {
  mocks.estado = "cargando";
  vi.stubGlobal("fetch", mocks.fetchMock);
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.clearAllMocks();
});

describe("EncabezadoPublico", () => {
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

  it("deja los accesos públicos intactos", () => {
    render(<EncabezadoPublico />);

    expect(screen.getByRole("link", { name: "Seguí tu reparación" })).toHaveAttribute("href", "/seguimiento");
    expect(screen.getByRole("link", { name: "Solicitá tu reparación" })).toHaveAttribute("href", "/reparar");
    expect(screen.getByRole("link", { name: "Punto iOS" })).toHaveAttribute("href", "/");
  });
});
