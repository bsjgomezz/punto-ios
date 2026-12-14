import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  return { getIdToken, user: { getIdToken } };
});

vi.mock("@/features/auth/auth-provider", () => ({
  useAuth: () => ({ user: mocks.user }),
}));

import { LinkCompras } from "@/features/compras/link-compras";
import { LinkProveedores } from "@/features/proveedores/link-proveedores";
import { LinkRepuestos } from "./link-repuestos";

function me(permisos: string[]) {
  return { uid: "u", email: "a@b.com", emailVerificado: true, nombre: null, usuarioId: "id", rol: "Gestión", permisos };
}

function stubMe(permisos: string[]) {
  mocks.getIdToken.mockResolvedValue("t");
  const fetchMock = vi.fn().mockImplementation(() => Promise.resolve(new Response(JSON.stringify(me(permisos)), { status: 200 })));
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

function Modulos() {
  return (
    <nav>
      <LinkRepuestos />
      <LinkCompras />
      <LinkProveedores />
    </nav>
  );
}

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.clearAllMocks();
});

describe("módulos de F10 en el panel", () => {
  it("con repuestos.ver y compras.ver muestra Repuestos, Compras y Proveedores con su pista", async () => {
    stubMe(["repuestos.ver", "compras.ver"]);

    render(<Modulos />);

    const repuestos = await screen.findByRole("link", { name: /Repuestos/ });
    expect(repuestos).toHaveAttribute("href", "/repuestos");
    expect(repuestos).toHaveTextContent("Stock del taller");
    const compras = screen.getByRole("link", { name: /Compras/ });
    expect(compras).toHaveAttribute("href", "/compras");
    expect(compras).toHaveTextContent("Compras a proveedores");
    const proveedores = screen.getByRole("link", { name: /Proveedores/ });
    expect(proveedores).toHaveAttribute("href", "/proveedores");
    expect(proveedores).toHaveTextContent("Datos de tus proveedores");
  });

  it("el técnico (solo repuestos.ver) ve Repuestos pero no Compras ni Proveedores", async () => {
    stubMe(["repuestos.ver", "reparaciones.ver"]);

    render(<Modulos />);

    expect(await screen.findByRole("link", { name: /Repuestos/ })).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: /Compras/ })).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: /Proveedores/ })).not.toBeInTheDocument();
  });

  it("sin los permisos no muestra nada", async () => {
    const fetchMock = stubMe(["accesorios.ver", "compras.gestionar"]);

    const { container } = render(<Modulos />);

    await vi.waitFor(() => expect(fetchMock).toHaveBeenCalled());
    await new Promise((r) => setTimeout(r, 0));
    expect(container.querySelector("a")).toBeNull();
  });
});
