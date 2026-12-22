import { cleanup, render, screen, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn(async () => "t");
  return { user: { uid: "u", email: "a@b.com", emailVerified: true, getIdToken } };
});

vi.mock("next/navigation", () => ({ useRouter: () => ({ replace: vi.fn(), push: vi.fn() }), usePathname: () => "/panel" }));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ status: "signedIn", user: mocks.user, signOut: vi.fn() }) }));

import PanelPage from "./page";

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });

function stubApi(permisos: string[], pendientes: () => Response = () => json({ pendientes: [] })) {
  vi.stubGlobal(
    "fetch",
    vi.fn(async (url: string) => {
      if (url.endsWith("/api/v1/sesion")) return json({ tipo: "personal", nombre: "Ana", rol: "Rol", permisos });
      if (url.endsWith("/api/v1/me")) {
        return json({ uid: "u", email: "a@b.com", emailVerificado: true, nombre: "Ana", usuarioId: "id", rol: "Rol", permisos });
      }
      if (url.endsWith("/panel/pendientes")) return pendientes();
      if (url.includes("no-leidas")) return json({ cantidad: 0 });
      return json({}, 404);
    }),
  );
}

const TODOS = [
  "ventas_mostrador.registrar",
  "caja.operar",
  "celulares.ver",
  "accesorios.ver",
  "repuestos.ver",
  "compras.ver",
  "finanzas.ver",
  "control.ver",
  "pedidos.ver",
  "canjes.ver",
  "tienda.configurar",
  "usuarios.ver",
  "roles.ver",
];

const tarjetas = async () =>
  within(await screen.findByRole("navigation", { name: "Secciones" }))
    .getAllByRole("link")
    .map((a) => [a.querySelector(".panel-link-name")?.textContent, a.querySelector(".panel-link-hint")?.textContent, a.getAttribute("href")]);

beforeEach(() => vi.spyOn(console, "error"));
afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

describe("Panel", () => {
  it("un administrador ve seis secciones y los ajustes en la ruedita", async () => {
    stubApi(TODOS);
    render(<PanelPage />);
    expect(await tarjetas()).toEqual([
      ["Reparaciones", "Órdenes y tablero", "/reparaciones"],
      ["Vender", "Mostrador, celulares, accesorios y reservas", "/mostrador"],
      ["Tienda web", "Pedidos y canjes", "/pedidos"],
      ["Repuestos y compras", "Repuestos, compras, proveedores, uso y movimientos", "/repuestos"],
      ["Plata", "Caja, ventas, finanzas y gastos", "/caja"],
      ["Clientes", "Buscar y registrar clientes", "/clientes"],
    ]);
    expect(screen.getByRole("link", { name: "Ajustes" })).toHaveAttribute("href", "/configuracion-tienda");
    expect(screen.getByRole("complementary", { name: "Tu cuenta" })).toBeInTheDocument();
  });

  it("un técnico ve solo lo suyo y cada sección abre su primera pantalla permitida", async () => {
    stubApi(["reparaciones.ver", "repuestos.ver"]);
    render(<PanelPage />);
    expect(await tarjetas()).toEqual([
      ["Reparaciones", "Órdenes", "/reparaciones"],
      ["Repuestos y compras", "Repuestos", "/repuestos"],
      ["Clientes", "Buscar y registrar clientes", "/clientes"],
    ]);
    expect(screen.queryByRole("link", { name: "Ajustes" })).not.toBeInTheDocument();
  });

  it("si la primera pestaña no está permitida, la sección abre la siguiente", async () => {
    stubApi(["accesorios.ver", "finanzas.ver", "control.ver"]);
    render(<PanelPage />);
    expect((await tarjetas()).map(([nombre, , href]) => [nombre, href])).toEqual([
      ["Reparaciones", "/reparaciones"],
      ["Vender", "/accesorios"],
      ["Repuestos y compras", "/control/uso"],
      ["Plata", "/ventas"],
      ["Clientes", "/clientes"],
    ]);
  });

  it("mientras no se sabe qué puede hacer no muestra ninguna sección", () => {
    stubApi(TODOS);
    render(<PanelPage />);
    expect(screen.queryByRole("navigation")).not.toBeInTheDocument();
    expect(screen.queryByRole("link")).not.toBeInTheDocument();
  });

  it("lo pendiente va antes que las secciones", async () => {
    stubApi(TODOS, () => json({ pendientes: [{ codigo: "canjes_por_cotizar", cantidad: 1 }] }));
    render(<PanelPage />);
    const renglon = await screen.findByRole("link", { name: "1 canje para cotizar" });
    const secciones = screen.getByRole("navigation", { name: "Secciones" });
    expect(renglon.compareDocumentPosition(secciones) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it.each([
    ["un servidor viejo (404)", 404],
    ["un error", 400],
  ])("con %s en los pendientes, las secciones están igual", async (_, status) => {
    stubApi(TODOS, () => json({}, status));
    render(<PanelPage />);
    expect(await tarjetas()).toHaveLength(6);
  });
});
