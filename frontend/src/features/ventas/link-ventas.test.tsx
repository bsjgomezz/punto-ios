import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn().mockResolvedValue("t");
  return { getIdToken, user: { uid: "u", email: "a@b.com", getIdToken } };
});

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: vi.fn(), push: vi.fn() }),
  usePathname: () => "/panel",
}));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user, signOut: vi.fn() }) }));
vi.mock("@/features/auth/require-personal", () => ({
  RequirePersonal: ({ children }: { children: React.ReactNode }) => children,
}));

import PanelPage from "@/app/panel/page";
import { LinkVentas } from "./link-ventas";

const me = (permisos: string[]) => ({
  uid: "u",
  email: "a@b.com",
  emailVerificado: true,
  nombre: null,
  usuarioId: "id",
  rol: "Dueño",
  permisos,
});

function stubMe(permisos: string[]) {
  const fetchMock = vi.fn((url: string) =>
    Promise.resolve(
      url.includes("/api/v1/me")
        ? new Response(JSON.stringify(me(permisos)), { status: 200 })
        : new Response("{}", { status: 404 }),
    ),
  );
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

describe("LinkVentas", () => {
  it("con finanzas.ver lleva a /ventas", async () => {
    stubMe(["finanzas.ver"]);
    render(<LinkVentas />);
    expect(await screen.findByRole("link", { name: /Ventas/ })).toHaveAttribute("href", "/ventas");
  });

  it("sin finanzas.ver no aparece", async () => {
    const fetchMock = stubMe(["ventas_mostrador.registrar"]);
    const { container } = render(<LinkVentas />);
    await vi.waitFor(() => expect(fetchMock).toHaveBeenCalled());
    await new Promise((r) => setTimeout(r, 0));
    expect(container).toBeEmptyDOMElement();
  });

  it("en el panel va justo antes de Finanzas", async () => {
    stubMe(["finanzas.ver"]);
    render(<PanelPage />);
    await screen.findByRole("link", { name: /^Ventas/ });
    const rutas = Array.from(document.querySelectorAll("nav[aria-label='Secciones'] a")).map((a) => a.getAttribute("href"));
    expect(rutas.indexOf("/ventas")).toBe(rutas.indexOf("/finanzas") - 1);
  });
});
