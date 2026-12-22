import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  return { getIdToken, user: { getIdToken } };
});

vi.mock("@/features/auth/auth-provider", () => ({
  useAuth: () => ({ user: mocks.user }),
}));

import { LinkConfiguracionTienda } from "./link-configuracion-tienda";

function me(permisos: string[]) {
  return { uid: "u", email: "dueno@puntoios.com", emailVerificado: true, nombre: null, usuarioId: "id", rol: "Técnico", permisos };
}

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.clearAllMocks();
});

describe("LinkConfiguracionTienda", () => {
  it("muestra el acceso con el permiso tienda.configurar", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue(new Response(JSON.stringify(me(["tienda.configurar"])), { status: 200 })));

    render(<LinkConfiguracionTienda />);

    const enlace = await screen.findByRole("link", { name: /Configuración de la tienda/ });
    expect(enlace).toHaveAttribute("href", "/configuracion-tienda");
    expect(enlace).toHaveTextContent("Datos para cobrar por transferencia");
  });

  it("no muestra nada sin el permiso", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = vi.fn().mockResolvedValue(new Response(JSON.stringify(me(["pedidos.ver", "pedidos.gestionar"])), { status: 200 }));
    vi.stubGlobal("fetch", fetchMock);

    const { container } = render(<LinkConfiguracionTienda />);

    await vi.waitFor(() => expect(fetchMock).toHaveBeenCalled());
    await new Promise((r) => setTimeout(r, 0));
    expect(container).toBeEmptyDOMElement();
  });
});
