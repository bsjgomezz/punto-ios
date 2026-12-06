import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  return { getIdToken, user: { getIdToken } };
});

vi.mock("@/features/auth/auth-provider", () => ({
  useAuth: () => ({ user: mocks.user }),
}));

import { LinkAccesorios } from "./link-accesorios";

function me(permisos: string[]) {
  return { uid: "u", email: "dueno@puntoios.com", emailVerificado: true, nombre: null, usuarioId: "id", rol: "Técnico", permisos };
}

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.clearAllMocks();
});

describe("LinkAccesorios", () => {
  it("muestra el acceso a Accesorios con el permiso accesorios.ver", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue(new Response(JSON.stringify(me(["accesorios.ver"])), { status: 200 })));

    render(<LinkAccesorios />);

    const enlace = await screen.findByRole("link", { name: /Accesorios/ });
    expect(enlace).toHaveAttribute("href", "/accesorios");
    expect(enlace).toHaveTextContent("Productos, variantes y stock");
  });

  it("no muestra nada sin el permiso", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = vi.fn().mockResolvedValue(new Response(JSON.stringify(me(["celulares.ver"])), { status: 200 }));
    vi.stubGlobal("fetch", fetchMock);

    const { container } = render(<LinkAccesorios />);

    await vi.waitFor(() => expect(fetchMock).toHaveBeenCalled());
    await new Promise((r) => setTimeout(r, 0));
    expect(container).toBeEmptyDOMElement();
  });
});
