import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => ({
  signOut: vi.fn(),
  replace: vi.fn(),
}));

vi.mock("./auth-provider", () => ({
  useAuth: () => ({ user: { email: "taller@puntoios.com" }, signOut: mocks.signOut }),
}));

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: mocks.replace }),
}));

// La campanita tiene sus propias pruebas: acá solo importa la barra.
vi.mock("@/features/notificaciones/campana-notificaciones", () => ({
  CampanaNotificaciones: () => <button type="button">Notificaciones</button>,
}));

import { PermisosDeSesionContext } from "./permisos-de-sesion";
import { SessionBar } from "./session-bar";

afterEach(() => {
  cleanup();
  vi.clearAllMocks();
});

describe("SessionBar", () => {
  it("muestra el email, la campanita y el acceso al catálogo público", () => {
    render(<SessionBar />);

    expect(screen.getByText("taller@puntoios.com")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Notificaciones" })).toBeInTheDocument();
    const catalogo = screen.getByRole("link", { name: "Ver catálogo" });
    expect(catalogo).toHaveAttribute("href", "/");
  });

  it("cierra la sesión y vuelve a /ingresar", async () => {
    mocks.signOut.mockResolvedValue(undefined);
    render(<SessionBar />);

    fireEvent.click(screen.getByRole("button", { name: "Cerrar sesión" }));

    await waitFor(() => expect(mocks.replace).toHaveBeenCalledWith("/ingresar"));
    expect(mocks.signOut).toHaveBeenCalledTimes(1);
  });

  describe("Ajustes", () => {
    const conPermisos = (permisos: string[] | null) =>
      render(
        <PermisosDeSesionContext.Provider value={permisos}>
          <SessionBar />
        </PermisosDeSesionContext.Provider>,
      );

    it.each([
      [["tienda.configurar", "usuarios.ver", "roles.ver"], "/configuracion-tienda"],
      [["tienda.configurar", "comentarios.gestionar", "usuarios.ver", "roles.ver"], "/configuracion-tienda"],
      [["comentarios.gestionar"], "/comentarios"],
      [["usuarios.ver", "roles.ver"], "/usuarios"],
      [["roles.ver"], "/roles"],
    ])("con %j la ruedita abre %s", (permisos, ruta) => {
      conPermisos(permisos);
      expect(screen.getByRole("link", { name: "Ajustes" })).toHaveAttribute("href", ruta);
    });

    it.each([[["usuarios.gestionar", "roles.gestionar", "finanzas.ver"]], [[]], [null]])("con %j no aparece", (permisos) => {
      conPermisos(permisos);
      expect(screen.queryByRole("link", { name: "Ajustes" })).not.toBeInTheDocument();
    });
  });
});
