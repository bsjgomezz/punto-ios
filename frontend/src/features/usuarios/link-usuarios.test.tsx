import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  return { getIdToken, user: { getIdToken } };
});

vi.mock("@/features/auth/auth-provider", () => ({
  useAuth: () => ({ user: mocks.user }),
}));

import { LinkUsuarios } from "./link-usuarios";

function me(permisos: string[]) {
  return { uid: "u", email: "dueno@puntoios.com", emailVerificado: true, nombre: null, usuarioId: "id", rol: "Administrador", permisos };
}

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.clearAllMocks();
});

describe("LinkUsuarios", () => {
  it("muestra el acceso a Usuarios con el permiso usuarios.ver", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue(new Response(JSON.stringify(me(["usuarios.ver"])), { status: 200 })));

    render(<LinkUsuarios />);

    const link = await screen.findByRole("link", { name: /Usuarios/ });
    expect(link).toHaveAttribute("href", "/usuarios");
    expect(screen.getByText("Registrar al personal y asignar roles")).toBeInTheDocument();
  });

  it("no muestra nada sin el permiso", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = vi.fn().mockResolvedValue(new Response(JSON.stringify(me(["clientes.ver"])), { status: 200 }));
    vi.stubGlobal("fetch", fetchMock);

    const { container } = render(<LinkUsuarios />);

    await vi.waitFor(() => expect(fetchMock).toHaveBeenCalled());
    await new Promise((r) => setTimeout(r, 0));
    expect(container).toBeEmptyDOMElement();
    expect(screen.queryByRole("link")).not.toBeInTheDocument();
  });
});
