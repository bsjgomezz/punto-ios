import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

vi.mock("@/features/auth/use-sesion", async (original) => ({
  ...(await original<typeof import("@/features/auth/use-sesion")>()),
  useSesion: () => ({ estado: "sin-sesion", sesion: null, recargar: vi.fn() }),
}));

import ErrorDePantalla from "@/app/error";
import NoEncontrada from "@/app/not-found";
import { faltaUnArchivo, reintentar } from "./reintentar";

beforeEach(() => {
  vi.spyOn(console, "error").mockImplementation(() => undefined);
});

afterEach(() => {
  cleanup();
  window.history.replaceState(null, "", "/");
  vi.restoreAllMocks();
});

describe("pantalla de error", () => {
  it("en el panel ofrece Reintentar y volver al panel, sin el texto técnico del error", () => {
    window.history.replaceState(null, "", "/reparaciones/o1");
    const retry = vi.fn();
    render(<ErrorDePantalla error={new TypeError("Cannot read properties of null")} retry={retry} />);
    expect(screen.getByRole("heading", { name: "Algo salió mal" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Volver al panel" })).toHaveAttribute("href", "/panel");
    expect(document.body).not.toHaveTextContent("Cannot read");
    fireEvent.click(screen.getByRole("button", { name: "Reintentar" }));
    expect(retry).toHaveBeenCalledTimes(1);
  });

  it("en la tienda vuelve al inicio, con el encabezado de siempre", () => {
    window.history.replaceState(null, "", "/tienda/a1");
    render(<ErrorDePantalla error={new Error("x")} retry={vi.fn()} />);
    expect(screen.getByRole("link", { name: "Volver al inicio" })).toHaveAttribute("href", "/");
    expect(screen.getByRole("navigation", { name: "Principal" })).toBeInTheDocument();
  });
});

describe("dirección que no existe", () => {
  it("lo dice en español y vuelve al lado en el que se estaba", () => {
    window.history.replaceState(null, "", "/no-existe");
    const { unmount } = render(<NoEncontrada />);
    expect(screen.getByRole("heading", { name: "No encontramos esa página" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Volver al inicio" })).toBeInTheDocument();
    unmount();
    window.history.replaceState(null, "", "/clientes/c1/nada");
    render(<NoEncontrada />);
    expect(screen.getByRole("link", { name: "Volver al panel" })).toBeInTheDocument();
  });
});

describe("Reintentar", () => {
  it("si falta un archivo de la app (versión nueva publicada) no alcanza con volver a dibujar", () => {
    const deChunk = Object.assign(new Error("Failed to load chunk /_next/static/chunks/a.js"), { name: "ChunkLoadError" });
    expect(faltaUnArchivo(deChunk)).toBe(true);
    expect(faltaUnArchivo(new TypeError("Failed to fetch dynamically imported module: x"))).toBe(true);
    expect(faltaUnArchivo(new TypeError("Failed to fetch"))).toBe(false);
    expect(faltaUnArchivo("texto")).toBe(false);
    const volverADibujar = vi.fn();
    reintentar(new Error("x"), volverADibujar);
    expect(volverADibujar).toHaveBeenCalled();
  });
});
