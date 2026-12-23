import { cleanup, render, screen, within } from "@testing-library/react";
import type { ComponentType } from "react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn(async () => "t");
  return { user: { uid: "u", email: "a@b.com", emailVerified: true, getIdToken } };
});
vi.mock("next/navigation", () => import("./navegacion.test-utils"));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ status: "signedIn", user: mocks.user, signOut: vi.fn() }) }));

import { abrir } from "./navegacion.test-utils";
import { AJUSTES, SECCIONES, pestanaMarcada, pestanasPermitidas, seccionDe, type RutaDePestana } from "./secciones";

/** La pantalla de cada pestaña. Si se agrega una pestaña, TypeScript pide su pantalla acá. */
const PANTALLAS: Record<RutaDePestana, () => Promise<{ default: ComponentType }>> = {
  "/reparaciones": () => import("@/app/reparaciones/page"),
  "/control": () => import("@/app/control/page"),
  "/mostrador": () => import("@/app/mostrador/page"),
  "/mostrador/ventas": () => import("@/app/mostrador/ventas/page"),
  "/celulares": () => import("@/app/celulares/page"),
  "/accesorios": () => import("@/app/accesorios/page"),
  "/celulares/reservas": () => import("@/app/celulares/reservas/page"),
  "/pedidos": () => import("@/app/pedidos/page"),
  "/canjes": () => import("@/app/canjes/page"),
  "/repuestos": () => import("@/app/repuestos/page"),
  "/compras": () => import("@/app/compras/page"),
  "/proveedores": () => import("@/app/proveedores/page"),
  "/control/uso": () => import("@/app/control/uso/page"),
  "/control/movimientos": () => import("@/app/control/movimientos/page"),
  "/caja": () => import("@/app/caja/page"),
  "/finanzas": () => import("@/app/finanzas/page"),
  "/finanzas/gastos": () => import("@/app/finanzas/gastos/page"),
  "/clientes": () => import("@/app/clientes/page"),
  "/configuracion-tienda": () => import("@/app/configuracion-tienda/page"),
  "/comentarios": () => import("@/app/comentarios/page"),
  "/usuarios": () => import("@/app/usuarios/page"),
  "/roles": () => import("@/app/roles/page"),
};

const TODOS = [...SECCIONES, AJUSTES].flatMap((s) => s.pestanas.map((p) => p.permiso)).filter((p) => p !== null);
const CON_PESTANAS = [...SECCIONES, AJUSTES].filter((s) => s.pestanas.length > 1).flatMap((s) => s.pestanas.map((p) => p.ruta));

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });

beforeEach(() => {
  vi.stubGlobal("matchMedia", () => ({ matches: false, addEventListener: vi.fn(), removeEventListener: vi.fn() }));
  vi.stubGlobal(
    "fetch",
    vi.fn(async (url: string) => {
      if (url.endsWith("/api/v1/sesion")) return json({ tipo: "personal", nombre: "Ana", rol: "Rol", permisos: TODOS });
      // El perfil no llega: las pestañas no lo esperan.
      if (url.endsWith("/api/v1/me")) return new Promise<Response>(() => {});
      return json({ title: "x" }, 403);
    }),
  );
});
afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

describe("pestañas en las pantallas", () => {
  it.each(CON_PESTANAS)("%s muestra las de su sección con la suya marcada, y el botón de volver al panel", async (ruta) => {
    abrir(ruta);
    const { default: Pantalla } = await PANTALLAS[ruta]();
    render(<Pantalla />);

    const volver = await screen.findByRole("link", { name: "Volver al panel" });
    const nav = screen.getByRole("navigation", { name: seccionDe(ruta).nombre });
    expect(volver).toHaveAttribute("href", "/panel");
    expect(volver.compareDocumentPosition(nav) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(within(nav).getAllByRole("link")).toHaveLength(pestanasPermitidas(seccionDe(ruta), TODOS).length);
    const marcada = pestanaMarcada(ruta, TODOS);
    expect(within(nav).getByRole("link", { current: marcada === ruta ? "page" : true })).toHaveAttribute("href", marcada);
  });

  it("Clientes no lleva pestañas", async () => {
    abrir("/clientes");
    const { default: Pantalla } = await PANTALLAS["/clientes"]();
    render(<Pantalla />);
    await screen.findByRole("link", { name: "Volver al panel" });
    expect(screen.queryByRole("navigation", { name: "Clientes" })).not.toBeInTheDocument();
  });
});
