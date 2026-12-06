import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  return { getIdToken, user: { getIdToken } };
});

vi.mock("@/features/auth/auth-provider", () => ({
  useAuth: () => ({ user: mocks.user }),
}));

import { LinkPedidos } from "./link-pedidos";

function me(permisos: string[]) {
  return { uid: "u", email: "dueno@puntoios.com", emailVerificado: true, nombre: null, usuarioId: "id", rol: "Técnico", permisos };
}

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.clearAllMocks();
});

describe("LinkPedidos", () => {
  it("muestra el acceso a Pedidos con el permiso pedidos.ver", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue(new Response(JSON.stringify(me(["pedidos.ver"])), { status: 200 })));

    render(<LinkPedidos />);

    const enlace = await screen.findByRole("link", { name: /Pedidos/ });
    expect(enlace).toHaveAttribute("href", "/pedidos");
    expect(enlace).toHaveTextContent("Pedidos de la tienda para preparar y entregar");
  });

  it("no muestra nada sin el permiso", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = vi.fn().mockResolvedValue(new Response(JSON.stringify(me(["accesorios.ver", "accesorios.gestionar"])), { status: 200 }));
    vi.stubGlobal("fetch", fetchMock);

    const { container } = render(<LinkPedidos />);

    await vi.waitFor(() => expect(fetchMock).toHaveBeenCalled());
    await new Promise((r) => setTimeout(r, 0));
    expect(container).toBeEmptyDOMElement();
  });
});
