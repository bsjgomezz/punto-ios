import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  return { getIdToken, user: { getIdToken } };
});

vi.mock("@/features/auth/auth-provider", () => ({
  useAuth: () => ({ user: mocks.user }),
}));

import { LinkRoles } from "./link-roles";

function me(permisos: string[]) {
  return { uid: "u", email: "dueno@puntoios.com", emailVerificado: true, nombre: null, usuarioId: "id", rol: "Administrador", permisos };
}

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.clearAllMocks();
});

describe("LinkRoles", () => {
  it("muestra el acceso a Roles y permisos con roles.ver", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue(new Response(JSON.stringify(me(["roles.ver"])), { status: 200 })));

    render(<LinkRoles />);

    const link = await screen.findByRole("link", { name: /Roles y permisos/ });
    expect(link).toHaveAttribute("href", "/roles");
    expect(screen.getByText("Definir quién puede hacer qué")).toBeInTheDocument();
  });

  it("no muestra nada sin roles.ver", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = vi.fn().mockResolvedValue(new Response(JSON.stringify(me(["roles.gestionar"])), { status: 200 }));
    vi.stubGlobal("fetch", fetchMock);

    const { container } = render(<LinkRoles />);

    await vi.waitFor(() => expect(fetchMock).toHaveBeenCalled());
    await new Promise((resolve) => setTimeout(resolve, 0));
    expect(container).toBeEmptyDOMElement();
    expect(screen.queryByRole("link")).not.toBeInTheDocument();
  });
});
