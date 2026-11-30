import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => ({
  replace: vi.fn(),
  signOut: vi.fn(),
  sesion: { estado: "cargando" as string, sesion: null as unknown },
}));

vi.mock("next/navigation", () => ({ useRouter: () => ({ replace: mocks.replace }) }));
vi.mock("@/features/auth/use-sesion", () => ({
  useSesion: () => mocks.sesion,
}));
vi.mock("@/features/auth/auth-provider", () => ({
  useAuth: () => ({
    user: { email: "dueno@puntoios.com", displayName: "Gustavo" },
    signOut: mocks.signOut,
  }),
}));

import { MiCuenta } from "./mi-cuenta";

beforeEach(() => {
  mocks.sesion = { estado: "cargando", sesion: null };
  mocks.signOut.mockResolvedValue(undefined);
});

afterEach(() => {
  cleanup();
  vi.clearAllMocks();
});

describe("MiCuenta", () => {
  it("mientras carga no muestra datos ni menú interno", () => {
    render(<MiCuenta />);

    expect(screen.getByRole("status")).toHaveTextContent("Cargando tu cuenta");
    expect(screen.queryByText("Cuenta de cliente")).not.toBeInTheDocument();
    expect(screen.queryByRole("navigation", { name: "Accesos de tu cuenta" })).not.toBeInTheDocument();
    expect(mocks.replace).not.toHaveBeenCalled();
  });

  it("sin sesión redirige al ingreso", async () => {
    mocks.sesion = { estado: "sin-sesion", sesion: null };
    render(<MiCuenta />);

    await waitFor(() => expect(mocks.replace).toHaveBeenCalledWith("/ingresar?volver=%2Fmi-cuenta"));
    expect(screen.queryByText("Cuenta de cliente")).not.toBeInTheDocument();
  });

  it("la cuenta de cliente ve el cartel, sus datos y los accesos públicos", () => {
    mocks.sesion = {
      estado: "cliente",
      sesion: { tipo: "cliente", email: "ana@gmail.com", nombre: "Ana" },
    };
    render(<MiCuenta />);

    expect(screen.getByRole("heading", { name: "Cuenta de cliente" })).toBeInTheDocument();
    expect(
      screen.getByText("Con tu cuenta vas a poder seguir tus reparaciones y ver tus compras."),
    ).toBeInTheDocument();
    expect(screen.getByText("ana@gmail.com")).toBeInTheDocument();
    expect(screen.getByText("Ana")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Ver celulares en venta" })).toHaveAttribute("href", "/");
    expect(screen.getByRole("link", { name: "Seguir una reparación" })).toHaveAttribute("href", "/seguimiento");
    expect(screen.queryByRole("link", { name: "Ir al panel" })).not.toBeInTheDocument();
    expect(screen.queryByRole("navigation", { name: "Panel" })).not.toBeInTheDocument();
  });

  it("el personal ve además el acceso al panel", () => {
    mocks.sesion = {
      estado: "personal",
      sesion: { tipo: "personal", nombre: "Gustavo", rol: "Administrador", permisos: [] },
    };
    render(<MiCuenta />);

    expect(screen.getByRole("link", { name: "Ir al panel" })).toHaveAttribute("href", "/panel");
    expect(screen.getByText("dueno@puntoios.com")).toBeInTheDocument();
    expect(screen.queryByText("Cuenta de cliente")).not.toBeInTheDocument();
  });

  it("cerrar sesión usa el proveedor de autenticación y vuelve al catálogo", async () => {
    mocks.sesion = {
      estado: "cliente",
      sesion: { tipo: "cliente", email: "ana@gmail.com", nombre: null },
    };
    render(<MiCuenta />);

    fireEvent.click(screen.getByRole("button", { name: "Cerrar sesión" }));

    await waitFor(() => expect(mocks.signOut).toHaveBeenCalled());
    await waitFor(() => expect(mocks.replace).toHaveBeenCalledWith("/"));
  });
  it("si el servidor no confirma la sesión, muestra el aviso sin redirigir", () => {
    mocks.sesion = { estado: "error", sesion: null, recargar: vi.fn() } as typeof mocks.sesion;
    render(<MiCuenta />);

    expect(screen.getByRole("alert")).toHaveTextContent("No pudimos verificar tu cuenta");
    expect(mocks.replace).not.toHaveBeenCalled();
  });
});
