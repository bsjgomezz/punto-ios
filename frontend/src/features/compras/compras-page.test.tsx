import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  return { getIdToken, user: { email: "a@b.com", getIdToken } };
});

vi.mock("next/navigation", () => ({ useRouter: () => ({ replace: vi.fn(), push: vi.fn() }) }));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user, signOut: vi.fn() }) }));

import { formatearMonto } from "@/features/reparaciones/api";
import { ComprasPage } from "./compras-page";

const fila = {
  id: "c1",
  numero: "C-000123",
  proveedorId: "prov1",
  proveedorNombre: "Repuestos Rosario",
  fecha: "2026-12-05",
  comprobante: "FA 0001-123",
  estado: "anulada",
  cantidadItems: 1,
  unidades: 2,
  total: 26000,
  registradaEn: "2026-12-05T15:00:00Z",
};

function me(permisos: string[]) {
  return { uid: "u", email: "a@b.com", emailVerificado: true, nombre: null, usuarioId: "id", rol: "Gestión", permisos };
}

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });
const pagina = (items: unknown[]) => ({ items, page: 1, pageSize: 20, totalCount: items.length, totalPages: 1 });
const pesos = (monto: number) => formatearMonto(monto).replace(/\s/g, " ");

function stubApi(permisos: string[]) {
  const fetchMock = vi.fn((url: string) => {
    if (url.includes("/api/v1/me")) return Promise.resolve(json(me(permisos)));
    if (url.includes("/api/v1/proveedores/listado")) {
      return Promise.resolve(json(pagina([{ id: "prov1", nombre: "Repuestos Rosario", telefono: null, nota: null, activo: true }])));
    }
    if (url.includes("/api/v1/compras?")) return Promise.resolve(json(pagina([fila])));
    return Promise.resolve(json({}, 404));
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

const consultas = (fetchMock: ReturnType<typeof stubApi>) =>
  fetchMock.mock.calls
    .map(([url]) => String(url))
    .filter((url) => url.includes("/api/v1/compras?"))
    .map((url) => Object.fromEntries(new URL(url).searchParams));

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.clearAllMocks();
});

describe("ComprasPage", () => {
  it("lista número, proveedor, fecha, comprobante, total y estado, y filtra", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(["compras.ver", "compras.gestionar"]);

    render(<ComprasPage />);

    const enlace = await screen.findByRole("link", { name: /^Compra C-000123/ });
    expect(enlace).toHaveAttribute("href", "/compras/c1");
    expect(enlace).toHaveTextContent("Repuestos Rosario");
    expect(enlace).toHaveTextContent("FA 0001-123");
    expect(enlace).toHaveTextContent(pesos(26000));
    expect(screen.getByText("Anulada", { selector: ".estado-chip" })).toHaveAttribute("data-estado", "anulada");
    expect(screen.getByRole("link", { name: "Registrar compra" })).toHaveAttribute("href", "/compras/nueva");

    await screen.findByRole("option", { name: "Repuestos Rosario" });
    fireEvent.change(screen.getByLabelText("Proveedor"), { target: { value: "prov1" } });
    fireEvent.change(screen.getByLabelText("Desde"), { target: { value: "2026-12-01" } });
    fireEvent.change(screen.getByLabelText("Estado"), { target: { value: "registrada" } });

    await vi.waitFor(() =>
      expect(consultas(fetchMock).at(-1)).toEqual({ page: "1", pageSize: "20", proveedorId: "prov1", desde: "2026-12-01", estado: "registrada" }),
    );
  });

  it("sin compras.gestionar no ofrece registrar", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(["compras.ver"]);

    render(<ComprasPage />);

    await screen.findByRole("link", { name: /^Compra C-000123/ });
    expect(screen.queryByRole("link", { name: "Registrar compra" })).not.toBeInTheDocument();
  });
});
