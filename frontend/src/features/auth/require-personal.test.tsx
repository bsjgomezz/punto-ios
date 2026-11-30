import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => ({
  replace: vi.fn(),
  pathname: "/clientes/abc",
  estado: "cargando",
  recargar: vi.fn(),
}));

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: mocks.replace }),
  usePathname: () => mocks.pathname,
}));
vi.mock("./auth-provider", () => ({ useAuth: () => ({ signOut: vi.fn() }) }));
vi.mock("./use-sesion", () => ({
  useSesion: () => ({ estado: mocks.estado, sesion: null, recargar: mocks.recargar }),
}));

import { RequirePersonal } from "./require-personal";

afterEach(() => {
  cleanup();
  vi.clearAllMocks();
  mocks.pathname = "/clientes/abc";
});

describe("RequirePersonal", () => {
  it("mientras carga no muestra el panel ni redirige", () => {
    mocks.estado = "cargando";
    render(
      <RequirePersonal>
        <h1>Panel interno</h1>
        <nav>Menú interno</nav>
      </RequirePersonal>,
    );

    expect(screen.queryByText("Panel interno")).not.toBeInTheDocument();
    expect(screen.queryByRole("navigation")).not.toBeInTheDocument();
    expect(screen.getByRole("status")).toHaveTextContent("Verificando tu sesión");
    expect(mocks.replace).not.toHaveBeenCalled();
  });

  it("sin sesión redirige al ingreso con la ruta donde estaba, sin mostrar el panel", async () => {
    mocks.estado = "sin-sesion";
    render(
      <RequirePersonal>
        <h1>Panel interno</h1>
      </RequirePersonal>,
    );

    await waitFor(() =>
      expect(mocks.replace).toHaveBeenCalledWith("/ingresar?volver=%2Fclientes%2Fabc"),
    );
    expect(screen.queryByText("Panel interno")).not.toBeInTheDocument();
  });

  it("una cuenta de cliente va a mi cuenta sin ver el panel", async () => {
    mocks.estado = "cliente";
    render(
      <RequirePersonal>
        <h1>Panel interno</h1>
        <nav>Menú interno</nav>
      </RequirePersonal>,
    );

    await waitFor(() => expect(mocks.replace).toHaveBeenCalledWith("/mi-cuenta"));
    expect(screen.queryByText("Panel interno")).not.toBeInTheDocument();
    expect(screen.queryByRole("navigation")).not.toBeInTheDocument();
  });

  it("el personal ve el panel", () => {
    mocks.estado = "personal";
    render(
      <RequirePersonal>
        <h1>Panel interno</h1>
      </RequirePersonal>,
    );

    expect(screen.getByRole("heading", { name: "Panel interno" })).toBeInTheDocument();
    expect(mocks.replace).not.toHaveBeenCalled();
  });
  it("si el servidor no confirma la sesión, ofrece reintentar sin redirigir ni mostrar el panel", () => {
    mocks.estado = "error";
    render(
      <RequirePersonal>
        <h1>Panel interno</h1>
      </RequirePersonal>,
    );

    expect(screen.getByRole("alert")).toHaveTextContent("No pudimos verificar tu cuenta");
    expect(screen.queryByText("Panel interno")).not.toBeInTheDocument();
    expect(mocks.replace).not.toHaveBeenCalled();
    fireEvent.click(screen.getByRole("button", { name: "Reintentar" }));
    expect(mocks.recargar).toHaveBeenCalled();
  });
});
