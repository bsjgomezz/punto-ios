import { cleanup, fireEvent, render, screen, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  const push = vi.fn();
  return { getIdToken, push, user: { email: "a@b.com", getIdToken } };
});

vi.mock("next/navigation", () => ({ useRouter: () => ({ replace: vi.fn(), push: mocks.push }) }));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user, signOut: vi.fn() }) }));

import { formatearMonto } from "@/features/reparaciones/api";
import { costoPromedio } from "./api";
import { NuevaCompraPage } from "./nueva-compra-page";

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });
const pagina = (items: unknown[]) => ({ items, page: 1, pageSize: 20, totalCount: items.length, totalPages: 1 });
const pesos = (monto: number) => formatearMonto(monto).replace(/\s/g, " ");

const variante = (id: string, nombre: string, sku: string, stockActual: number, costo: number | null) => ({
  id,
  nombre,
  sku,
  precio: 1,
  costo,
  stockActual,
  stockReservado: 0,
  disponible: stockActual,
  stockMinimo: 0,
  activa: true,
  stockBajo: false,
});

const pantalla = {
  id: "r1",
  tipo: "repuesto",
  tipoNombre: "Repuesto",
  nombre: "Pantalla iPhone 13",
  marca: null,
  descripcion: null,
  modelosCompatibles: [],
  estado: "publicado",
  fotos: [],
  variantes: [variante("v1", "Incell", "REP-000001", 4, 10000)],
  creadoEn: "2026-12-01T12:00:00Z",
};

const funda = {
  ...pantalla,
  id: "a1",
  tipo: "funda",
  tipoNombre: "Funda",
  nombre: "Funda iPhone 13",
  variantes: [variante("v2", "Negra", "ACC-000002", 0, null)],
};

const resumen = (p: typeof pantalla) => ({ id: p.id, tipo: p.tipo, nombre: p.nombre });

const GESTION = ["compras.gestionar", "repuestos.ver_costos", "accesorios.ver_costos"];

function me(permisos: string[]) {
  return { uid: "u", email: "a@b.com", emailVerificado: true, nombre: null, usuarioId: "id", rol: "Gestión", permisos };
}

const CUENTAS = [
  { id: "cta-efectivo", nombre: "Efectivo", codigo: "efectivo", esEfectivo: true, activa: true, saldo: 100000 },
  { id: "cta-banco", nombre: "Banco", codigo: "banco", esEfectivo: false, activa: true, saldo: 500000 },
  { id: "cta-vieja", nombre: "Caja vieja", codigo: "otra", esEfectivo: false, activa: false, saldo: 0 },
];

type Opciones = { sinAccesorios?: boolean; permisos?: string[]; repuesto?: typeof pantalla; cuentas?: Response };

function stubApi({ sinAccesorios = false, permisos = GESTION, repuesto = pantalla, cuentas }: Opciones = {}) {
  const fetchMock = vi.fn((url: string, init?: RequestInit) => {
    if (url.includes("/api/v1/finanzas/cuentas")) return Promise.resolve(cuentas ?? json({}, 404));
    if (init?.method === "POST" && url.endsWith("/api/v1/compras")) return Promise.resolve(json({ id: "c9", items: [] }, 201));
    if (url.includes("/api/v1/me")) return Promise.resolve(json(me(permisos)));
    if (url.includes("/api/v1/proveedores/listado")) {
      return Promise.resolve(json(pagina([{ id: "prov1", nombre: "Repuestos Rosario", telefono: null, nota: null, activo: true }])));
    }
    if (url.includes("/api/v1/repuestos?")) return Promise.resolve(json(pagina([resumen(pantalla)])));
    if (url.includes("/api/v1/repuestos/r1")) return Promise.resolve(json(repuesto));
    if (url.includes("/api/v1/accesorios?")) {
      return Promise.resolve(sinAccesorios ? json({ codigo: "sin_permiso" }, 403) : json(pagina([resumen(funda)])));
    }
    if (url.includes("/api/v1/accesorios/a1")) return Promise.resolve(json(funda));
    return Promise.resolve(json({}, 404));
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

async function buscar(texto: string) {
  fireEvent.change(screen.getByLabelText("Buscar repuestos y accesorios"), { target: { value: texto } });
  fireEvent.click(screen.getByRole("button", { name: "Buscar" }));
}

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.clearAllMocks();
});

describe("costoPromedio", () => {
  it("usa la fórmula del backend: sin costo o sin stock, el de la compra; si no, el promedio redondeado", () => {
    expect(costoPromedio(0, 5000, 3, 7000)).toBe(7000);
    expect(costoPromedio(4, null, 3, 7000)).toBe(7000);
    expect(costoPromedio(4, 10000, 2, 13000)).toBe(11000);
    // (1 × 10 + 2 × 10,01) / 3 = 10,00666… → 10,01
    expect(costoPromedio(1, 10, 2, 10.01)).toBe(10.01);
    // (1 × 0,01 + 1 × 0) / 2 = 0,005 → medio centavo lejos del cero: 0,01
    expect(costoPromedio(1, 0.01, 1, 0)).toBe(0.01);
  });
});

describe("NuevaCompraPage", () => {
  it("busca en repuestos y accesorios, calcula costo nuevo y total, y envía la compra", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi();

    render(<NuevaCompraPage />);

    const registrar = screen.getByRole("button", { name: "Registrar compra" });
    expect(registrar).toBeDisabled();

    await buscar("iphone 13");
    const resultados = await screen.findByRole("list", { name: "Resultados de la búsqueda" });
    expect(resultados).toHaveTextContent("Pantalla iPhone 13 · Incell (REP-000001) — stock 4");
    expect(resultados).toHaveTextContent("Funda iPhone 13 · Negra (ACC-000002) — stock 0");

    fireEvent.click(within(resultados).getByRole("button", { name: "Agregar Pantalla iPhone 13 · Incell" }));
    fireEvent.click(within(resultados).getByRole("button", { name: "Agregar Funda iPhone 13 · Negra" }));
    expect(within(resultados).getByRole("button", { name: "Agregar Pantalla iPhone 13 · Incell" })).toBeDisabled();

    const filaPantalla = screen.getByRole("row", { name: "Pantalla iPhone 13 · Incell" });
    expect(filaPantalla).toHaveTextContent(pesos(10000));
    fireEvent.change(within(filaPantalla).getByLabelText("Cantidad"), { target: { value: "2" } });
    fireEvent.change(within(filaPantalla).getByLabelText("Costo unitario"), { target: { value: "13.000" } });
    // (4 × 10.000 + 2 × 13.000) / 6 = 11.000
    expect(filaPantalla).toHaveTextContent(`Costo nuevo ≈ ${pesos(11000)}`);
    expect(filaPantalla).toHaveTextContent(pesos(26000));

    const filaFunda = screen.getByRole("row", { name: "Funda iPhone 13 · Negra" });
    fireEvent.change(within(filaFunda).getByLabelText("Cantidad"), { target: { value: "3" } });
    fireEvent.change(within(filaFunda).getByLabelText("Costo unitario"), { target: { value: "1.500,50" } });
    // Nunca tuvo costo (y se pueden ver los costos): queda el de la compra.
    expect(filaFunda).toHaveTextContent("Sin costo cargado: queda el de esta compra");
    expect(filaFunda).not.toHaveTextContent("Costo nuevo");

    // 26.000 + 3 × 1.500,50 = 30.501,50
    expect(screen.getByText(pesos(30501.5))).toBeInTheDocument();

    fireEvent.change(screen.getByLabelText("Proveedor"), { target: { value: "prov1" } });
    fireEvent.change(screen.getByLabelText("Comprobante (opcional)"), { target: { value: " FA 0001-123 " } });
    expect(registrar).toBeEnabled();
    fireEvent.click(registrar);

    await vi.waitFor(() => expect(mocks.push).toHaveBeenCalledWith("/compras/c9"));
    const post = fetchMock.mock.calls.find(([, init]) => init?.method === "POST")!;
    const cuerpo = JSON.parse(String(post[1]!.body));
    expect(cuerpo).toEqual({
      proveedorId: "prov1",
      fecha: expect.stringMatching(/^\d{4}-\d{2}-\d{2}$/),
      comprobante: "FA 0001-123",
      items: [
        { varianteId: "v1", cantidad: 2, costoUnitario: 13000 },
        { varianteId: "v2", cantidad: 3, costoUnitario: 1500.5 },
      ],
      operacionId: expect.stringMatching(/^[0-9a-f-]{36}$/),
    });
  });

  it("ignora la sección sin permiso (403) y quitar una fila la saca del total", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi({ sinAccesorios: true });

    render(<NuevaCompraPage />);

    await buscar("pantalla");
    const resultados = await screen.findByRole("list", { name: "Resultados de la búsqueda" });
    expect(resultados).toHaveTextContent("Pantalla iPhone 13");
    expect(resultados).not.toHaveTextContent("Funda");
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();

    fireEvent.click(within(resultados).getByRole("button", { name: "Agregar Pantalla iPhone 13 · Incell" }));
    const fila = screen.getByRole("row", { name: "Pantalla iPhone 13 · Incell" });
    fireEvent.change(within(fila).getByLabelText("Costo unitario"), { target: { value: "9.000" } });
    expect(screen.getByText(pesos(9000), { selector: "strong" })).toBeInTheDocument();

    fireEvent.click(within(fila).getByRole("button", { name: "Quitar Pantalla iPhone 13 · Incell" }));
    expect(screen.queryByRole("row", { name: "Pantalla iPhone 13 · Incell" })).not.toBeInTheDocument();
    expect(screen.getByText(pesos(0), { selector: "strong" })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Registrar compra" })).toBeDisabled();
  });

  it("con costo actual null y stock > 0 no muestra Costo nuevo; sin permiso de ver costos no muestra ninguna línea", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const sinCosto = { ...pantalla, variantes: [variante("v1", "Incell", "REP-000001", 4, null)] };
    stubApi({ repuesto: sinCosto, permisos: ["compras.gestionar"], sinAccesorios: true });

    render(<NuevaCompraPage />);

    await buscar("pantalla");
    const resultados = await screen.findByRole("list", { name: "Resultados de la búsqueda" });
    fireEvent.click(within(resultados).getByRole("button", { name: "Agregar Pantalla iPhone 13 · Incell" }));
    const fila = screen.getByRole("row", { name: "Pantalla iPhone 13 · Incell" });
    fireEvent.change(within(fila).getByLabelText("Costo unitario"), { target: { value: "9.000" } });

    expect(within(fila).getByText(`Se guarda como ${pesos(9000)}`)).toBeInTheDocument();
    expect(fila).not.toHaveTextContent("Costo nuevo");
    expect(fila).not.toHaveTextContent("Sin costo cargado");
  });

  it("con permiso de ver costos y costo null avisa que queda el de esta compra", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const sinCosto = { ...pantalla, variantes: [variante("v1", "Incell", "REP-000001", 4, null)] };
    stubApi({ repuesto: sinCosto, permisos: ["compras.gestionar", "repuestos.ver_costos"], sinAccesorios: true });

    render(<NuevaCompraPage />);

    await buscar("pantalla");
    const resultados = await screen.findByRole("list", { name: "Resultados de la búsqueda" });
    fireEvent.click(within(resultados).getByRole("button", { name: "Agregar Pantalla iPhone 13 · Incell" }));
    const fila = await screen.findByRole("row", { name: "Pantalla iPhone 13 · Incell" });
    fireEvent.change(within(fila).getByLabelText("Costo unitario"), { target: { value: "9.000" } });

    expect(await within(fila).findByText("Sin costo cargado: queda el de esta compra")).toBeInTheDocument();
    expect(fila).not.toHaveTextContent("Costo nuevo");
  });

  it("Pagada con: lista las cuentas activas y manda la elegida", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi({ cuentas: json(CUENTAS) });

    render(<NuevaCompraPage />);

    const pagadaCon = await screen.findByLabelText("Pagada con (opcional)");
    expect(pagadaCon).toHaveValue("");
    expect(within(pagadaCon).getAllByRole("option").map((o) => o.textContent)).toEqual([
      "Sin registrar el pago",
      "Efectivo",
      "Banco",
    ]);

    await buscar("pantalla");
    const resultados = await screen.findByRole("list", { name: "Resultados de la búsqueda" });
    fireEvent.click(within(resultados).getByRole("button", { name: "Agregar Pantalla iPhone 13 · Incell" }));
    const fila = screen.getByRole("row", { name: "Pantalla iPhone 13 · Incell" });
    fireEvent.change(within(fila).getByLabelText("Costo unitario"), { target: { value: "9.000" } });
    await screen.findByRole("option", { name: "Repuestos Rosario" });
    fireEvent.change(screen.getByLabelText("Proveedor"), { target: { value: "prov1" } });
    fireEvent.change(pagadaCon, { target: { value: "cta-banco" } });
    fireEvent.click(screen.getByRole("button", { name: "Registrar compra" }));

    await vi.waitFor(() => expect(mocks.push).toHaveBeenCalledWith("/compras/c9"));
    const post = fetchMock.mock.calls.find(([, init]) => init?.method === "POST")!;
    expect(JSON.parse(String(post[1]!.body))).toMatchObject({ proveedorId: "prov1", cuentaPagoId: "cta-banco" });
  });

  it("sin finanzas.ver (403) oculta Pagada con y no manda la cuenta", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi({ cuentas: json({ codigo: "sin_permiso" }, 403) });

    render(<NuevaCompraPage />);

    await screen.findByRole("option", { name: "Repuestos Rosario" });
    await vi.waitFor(() =>
      expect(fetchMock.mock.calls.some(([url]) => String(url).includes("/api/v1/finanzas/cuentas"))).toBe(true),
    );
    await new Promise((r) => setTimeout(r, 0));
    expect(screen.queryByLabelText("Pagada con (opcional)")).not.toBeInTheDocument();

    await buscar("pantalla");
    const resultados = await screen.findByRole("list", { name: "Resultados de la búsqueda" });
    fireEvent.click(within(resultados).getByRole("button", { name: "Agregar Pantalla iPhone 13 · Incell" }));
    const fila = screen.getByRole("row", { name: "Pantalla iPhone 13 · Incell" });
    fireEvent.change(within(fila).getByLabelText("Costo unitario"), { target: { value: "9.000" } });
    fireEvent.change(screen.getByLabelText("Proveedor"), { target: { value: "prov1" } });
    fireEvent.click(screen.getByRole("button", { name: "Registrar compra" }));

    await vi.waitFor(() => expect(mocks.push).toHaveBeenCalledWith("/compras/c9"));
    const post = fetchMock.mock.calls.find(([, init]) => init?.method === "POST")!;
    expect(JSON.parse(String(post[1]!.body))).not.toHaveProperty("cuentaPagoId");
  });
});
