import { cleanup, fireEvent, render, screen, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  return { getIdToken, user: { email: "a@b.com", getIdToken } };
});

vi.mock("next/navigation", () => ({ useRouter: () => ({ replace: vi.fn(), push: vi.fn() }) }));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user, signOut: vi.fn() }) }));

import { formatearMonto } from "@/features/reparaciones/api";
import { CompraDetalle } from "./compra-detalle";

const compra = {
  id: "c1",
  numero: "C-000123",
  proveedorId: "prov1",
  proveedorNombre: "Repuestos Rosario",
  fecha: "2026-12-05",
  comprobante: "FA 0001-123",
  nota: null,
  estado: "registrada",
  items: [
    {
      varianteId: "v1",
      productoId: "r1",
      productoNombre: "Pantalla iPhone 13",
      varianteNombre: "Incell",
      cantidad: 2,
      costoUnitario: 13000,
      subtotal: 26000,
    },
  ],
  unidades: 2,
  total: 26000,
  usuario: "Ana",
  registradaEn: "2026-12-05T15:00:00Z",
  anuladaEn: null,
  anuladaPor: null,
  motivoAnulacion: null,
};

function me(permisos: string[]) {
  return { uid: "u", email: "a@b.com", emailVerificado: true, nombre: null, usuarioId: "id", rol: "Gestión", permisos };
}

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });
const pesos = (monto: number) => formatearMonto(monto).replace(/\s/g, " ");

function stubApi(permisos: string[], anular?: () => Response, ficha: Record<string, unknown> = compra) {
  const fetchMock = vi.fn((url: string, init?: RequestInit) => {
    if (init?.method === "POST" && url.endsWith("/anular") && anular) return Promise.resolve(anular());
    if (url.includes("/api/v1/me")) return Promise.resolve(json(me(permisos)));
    if (url.includes("/api/v1/compras/c1")) return Promise.resolve(json(ficha));
    return Promise.resolve(json({}, 404));
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.clearAllMocks();
});

describe("CompraDetalle", () => {
  it("muestra datos, ítems con subtotal y total; sin compras.gestionar no ofrece anular", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(["compras.ver"]);

    render(<CompraDetalle id="c1" />);

    expect(await screen.findByRole("heading", { name: "Compra C-000123" })).toBeInTheDocument();
    expect(screen.getByText("Registrada", { selector: ".estado-chip" })).toHaveAttribute("data-estado", "registrada");
    const datos = screen.getByRole("region", { name: "Datos de la compra" });
    expect(datos).toHaveTextContent("Repuestos Rosario");
    expect(datos).toHaveTextContent("FA 0001-123");
    expect(datos).not.toHaveTextContent("Pagada con");
    const items = screen.getByRole("region", { name: "Ítems de la compra" });
    expect(within(items).getByRole("row", { name: /Pantalla iPhone 13/ })).toHaveTextContent(pesos(13000));
    expect(within(items).getAllByText(pesos(26000))).toHaveLength(2);
    expect(screen.queryByRole("button", { name: "Anular compra" })).not.toBeInTheDocument();
  });

  it("anular pide motivo y, con 409 stock_insuficiente, explica qué no alcanza", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(["compras.ver", "compras.gestionar"], () =>
      json(
        {
          title: "No se puede anular.",
          codigo: "stock_insuficiente",
          items: [{ varianteId: "v1", productoNombre: "Pantalla iPhone 13", varianteNombre: "Incell", cantidad: 2, disponible: 1 }],
        },
        409,
      ),
    );

    render(<CompraDetalle id="c1" />);

    fireEvent.click(await screen.findByRole("button", { name: "Anular compra" }));
    const dialogo = screen.getByRole("dialog", { name: "¿Anular la compra C-000123?" });
    fireEvent.click(within(dialogo).getByRole("button", { name: "Sí, anular" }));
    expect(within(dialogo).getByRole("alert")).toHaveTextContent("El motivo tiene que tener entre 3 y 300 caracteres.");
    expect(fetchMock.mock.calls.some(([, init]) => init?.method === "POST")).toBe(false);

    fireEvent.change(within(dialogo).getByLabelText("Motivo"), { target: { value: "Mandaron otro modelo" } });
    fireEvent.click(within(dialogo).getByRole("button", { name: "Sí, anular" }));

    const alerta = await screen.findByText(/No alcanza el stock para devolver esta compra/);
    expect(alerta).toHaveTextContent("Pantalla iPhone 13 · Incell (la compra sumó 2, quedan 1 sin reservar)");
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    const post = fetchMock.mock.calls.find(([, init]) => init?.method === "POST")!;
    expect(String(post[0])).toContain("/api/v1/compras/c1/anular");
    expect(JSON.parse(String(post[1]!.body))).toEqual({ motivo: "Mandaron otro modelo" });
  });

  it("al anular muestra la compra anulada con el motivo", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(["compras.ver", "compras.gestionar"], () =>
      json({ ...compra, estado: "anulada", anuladaEn: "2026-12-06T10:00:00Z", anuladaPor: "Ana", motivoAnulacion: "Error de carga" }),
    );

    render(<CompraDetalle id="c1" />);

    fireEvent.click(await screen.findByRole("button", { name: "Anular compra" }));
    fireEvent.change(screen.getByLabelText("Motivo"), { target: { value: "Error de carga" } });
    fireEvent.click(screen.getByRole("button", { name: "Sí, anular" }));

    expect(await screen.findByText("Anulada", { selector: ".estado-chip" })).toHaveAttribute("data-estado", "anulada");
    expect(screen.getByRole("region", { name: "Estado de la compra" })).toHaveTextContent("Error de carga");
    expect(screen.queryByRole("button", { name: "Anular compra" })).not.toBeInTheDocument();
  });

  it("muestra Pagada con cuando la compra trae la cuenta", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(["compras.ver"], undefined, { ...compra, cuentaPagoNombre: "Banco" });

    render(<CompraDetalle id="c1" />);

    await screen.findByRole("heading", { name: "Compra C-000123" });
    const datos = screen.getByRole("region", { name: "Datos de la compra" });
    expect(datos).toHaveTextContent("Pagada conBanco");
  });
});
