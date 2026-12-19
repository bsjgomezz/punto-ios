import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  return { getIdToken, user: { email: "a@b.com", getIdToken } };
});

vi.mock("next/navigation", () => ({ useRouter: () => ({ replace: vi.fn(), push: vi.fn() }) }));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user, signOut: vi.fn() }) }));

import { formatearMonto } from "@/features/reparaciones/api";
import { enlaceWhatsApp, textoDelComprobante, type VentaDeMostrador } from "./api";
import { ConexionContext } from "@/features/pwa/use-conexion";
import { MOTIVO_SIN_CONEXION } from "@/features/pwa/use-puede-guardar";
import { MostradorPage } from "./mostrador-page";

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });
const pesos = (monto: number) => formatearMonto(monto).replace(/\s/g, " ");

const funda = {
  varianteId: "v1",
  productoId: "p1",
  productoNombre: "Funda MagSafe",
  varianteNombre: "Negra",
  sku: "ACC-000001",
  tipoProducto: "funda",
  precio: 10000,
  disponible: 2,
};
const pantalla = { ...funda, varianteId: "v2", productoId: "p2", productoNombre: "Pantalla 13", varianteNombre: "Incell", sku: "REP-000002", tipoProducto: "repuesto", precio: 50000, disponible: 0 };

const venta = (cambios: Partial<VentaDeMostrador> = {}): VentaDeMostrador => ({
  id: "venta1",
  numero: "V-000045",
  estado: "registrada",
  items: [{ ...funda, cantidad: 2, precioLista: 10000, precioUnitario: 10000, subtotal: 20000 }],
  unidades: 2,
  total: 20000,
  tieneDescuento: false,
  metodoPago: "efectivo",
  clienteId: null,
  cliente: null,
  nota: null,
  usuario: "Ana",
  registradaEn: "2026-12-15T15:30:00Z",
  anuladaEn: null,
  anuladaPor: null,
  motivoAnulacion: null,
  ...cambios,
});

const listado = (ventas: VentaDeMostrador[]) => ({
  ventas: { items: ventas, page: 1, pageSize: 50, totalCount: ventas.length, totalPages: 1 },
  resumen: {
    ventas: ventas.filter((v) => v.estado === "registrada").length,
    total: ventas.filter((v) => v.estado === "registrada").reduce((s, v) => s + v.total, 0),
    anuladas: ventas.filter((v) => v.estado === "anulada").length,
    porMetodo: ventas.length ? [{ metodo: "efectivo", nombre: "Efectivo", ventas: 1, total: 20000 }] : [],
  },
});

function me(permisos: string[]) {
  return { uid: "u", email: "a@b.com", emailVerificado: true, nombre: null, usuarioId: "id", rol: "Recepción", permisos };
}

type Opciones = { permisos?: string[]; ventas?: VentaDeMostrador[]; respuestaVenta?: Response; resultados?: unknown[] };

function stubApi({ permisos = ["ventas_mostrador.registrar"], ventas = [], respuestaVenta, resultados = [funda, pantalla] }: Opciones = {}) {
  const fetchMock = vi.fn((url: string, init?: RequestInit) => {
    if (url.includes("/api/v1/me")) return Promise.resolve(json(me(permisos)));
    if (init?.method === "POST" && url.endsWith("/api/v1/mostrador/ventas")) {
      return Promise.resolve(respuestaVenta ?? json(venta(), 201));
    }
    if (init?.method === "POST" && url.includes("/anular")) {
      return Promise.resolve(json(venta({ estado: "anulada", motivoAnulacion: "Error" })));
    }
    if (url.includes("/api/v1/mostrador/productos")) return Promise.resolve(json(resultados));
    if (url.includes("/api/v1/mostrador/ventas")) return Promise.resolve(json(listado(ventas)));
    return Promise.resolve(json({}, 404));
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

const cuerpoDe = (fetchMock: ReturnType<typeof stubApi>, ruta: string) =>
  JSON.parse(fetchMock.mock.calls.find(([u, i]) => String(u).endsWith(ruta) && i?.method === "POST")![1]!.body as string);

async function buscar(texto: string) {
  fireEvent.change(screen.getByLabelText("Buscar producto"), { target: { value: texto } });
  fireEvent.click(screen.getByRole("button", { name: "Buscar" }));
}

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.clearAllMocks();
});

describe("MostradorPage", () => {
  it("busca, suma con + hasta lo disponible, cobra con el método elegido y muestra el comprobante", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi();
    render(<MostradorPage />);

    await buscar("funda");
    const resultados = await screen.findByRole("list", { name: "Resultados de la búsqueda" });
    expect(resultados).toHaveTextContent("ACC-000001 · quedan 2");
    expect(resultados).toHaveTextContent("REP-000002 · sin stock");
    expect(within(resultados).getByRole("button", { name: "Agregar Pantalla 13 · Incell" })).toBeDisabled();

    fireEvent.click(within(resultados).getByRole("button", { name: "Agregar Funda MagSafe · Negra" }));
    const linea = screen.getByRole("listitem", { name: "Funda MagSafe · Negra" });
    const mas = within(linea).getByRole("button", { name: "Una más de Funda MagSafe · Negra" });
    fireEvent.click(mas);
    expect(mas).toBeDisabled();
    expect(within(linea).getByText("2")).toBeInTheDocument();
    // Sin permiso de descuento no hay campo de precio.
    expect(within(linea).queryByLabelText("Precio por unidad")).not.toBeInTheDocument();

    const cobrar = screen.getByRole("button", { name: /^Cobrar/ });
    expect(cobrar).toHaveTextContent(`Cobrar ${pesos(20000)}`);
    fireEvent.click(cobrar);
    expect(await screen.findByRole("alert")).toHaveTextContent("Elegí el método de pago.");

    fireEvent.click(screen.getByRole("button", { name: "Débito" }));
    expect(screen.getByRole("button", { name: "Débito" })).toHaveAttribute("aria-pressed", "true");
    fireEvent.click(cobrar);

    const comprobante = await screen.findByRole("region", { name: "Comprobante" });
    expect(comprobante).toHaveTextContent("Comprobante V-000045");
    expect(within(comprobante).getByRole("link", { name: "Compartir por WhatsApp" })).toHaveAttribute(
      "href",
      expect.stringContaining("https://wa.me/?text="),
    );
    expect(cuerpoDe(fetchMock, "/api/v1/mostrador/ventas")).toEqual({
      items: [{ varianteId: "v1", cantidad: 2 }],
      metodoPago: "tarjeta_debito",
    });
    expect(screen.queryByRole("list", { name: "Productos de la venta" })).not.toBeInTheDocument();
  });

  it("ofrece Mercado Pago como método de pago y lo manda", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi();
    render(<MostradorPage />);

    const metodos = screen.getByRole("group", { name: "Método de pago" });
    expect(within(metodos).getAllByRole("button").map((b) => b.textContent)).toEqual([
      "Efectivo",
      "Transferencia",
      "Débito",
      "Crédito",
      "Mercado Pago",
    ]);

    await buscar("funda");
    const resultados = await screen.findByRole("list", { name: "Resultados de la búsqueda" });
    fireEvent.click(within(resultados).getByRole("button", { name: "Agregar Funda MagSafe · Negra" }));
    fireEvent.click(within(metodos).getByRole("button", { name: "Mercado Pago" }));
    fireEvent.click(screen.getByRole("button", { name: /^Cobrar/ }));

    await screen.findByRole("region", { name: "Comprobante" });
    expect(cuerpoDe(fetchMock, "/api/v1/mostrador/ventas")).toEqual({
      items: [{ varianteId: "v1", cantidad: 1 }],
      metodoPago: "mercado_pago",
    });
  });

  it("un SKU exacto con stock se agrega solo (escáner)", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi({ resultados: [funda] });
    render(<MostradorPage />);

    await buscar("acc-000001");

    expect(await screen.findByRole("listitem", { name: "Funda MagSafe · Negra" })).toBeInTheDocument();
    expect(screen.queryByRole("list", { name: "Resultados de la búsqueda" })).not.toBeInTheDocument();
    expect(screen.getByLabelText("Buscar producto")).toHaveValue("");
  });

  it("con permiso de descuento manda el precio menor y avisa si supera el de lista", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi({ permisos: ["ventas_mostrador.registrar", "ventas_mostrador.descuento"], resultados: [funda] });
    render(<MostradorPage />);
    await buscar("acc-000001");
    const linea = await screen.findByRole("listitem", { name: "Funda MagSafe · Negra" });

    await waitFor(() => expect(within(linea).getByLabelText("Precio por unidad")).toBeInTheDocument());
    fireEvent.change(within(linea).getByLabelText("Precio por unidad"), { target: { value: "12.000" } });
    fireEvent.click(screen.getByRole("button", { name: "Efectivo" }));
    fireEvent.click(screen.getByRole("button", { name: /^Cobrar/ }));
    expect(await screen.findByRole("alert")).toHaveTextContent("no superar");

    fireEvent.change(within(linea).getByLabelText("Precio por unidad"), { target: { value: "9.000" } });
    expect(screen.getByRole("button", { name: /^Cobrar/ })).toHaveTextContent(`Cobrar ${pesos(9000)}`);
    fireEvent.click(screen.getByRole("button", { name: /^Cobrar/ }));
    await screen.findByRole("region", { name: "Comprobante" });
    expect(cuerpoDe(fetchMock, "/api/v1/mostrador/ventas").items).toEqual([{ varianteId: "v1", cantidad: 1, precioUnitario: 9000 }]);
  });

  it("muestra el faltante de stock que devuelve el backend", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi({
      resultados: [funda],
      respuestaVenta: json(
        {
          title: "No hay unidades disponibles suficientes.",
          codigo: "sin_stock_suficiente",
          items: [{ varianteId: "v1", productoNombre: "Funda MagSafe", varianteNombre: "Negra", cantidad: 1, disponible: 0 }],
        },
        409,
      ),
    });
    render(<MostradorPage />);
    await buscar("acc-000001");
    await screen.findByRole("listitem", { name: "Funda MagSafe · Negra" });
    fireEvent.click(screen.getByRole("button", { name: "Efectivo" }));
    fireEvent.click(screen.getByRole("button", { name: /^Cobrar/ }));

    expect(await screen.findByRole("alert")).toHaveTextContent("Funda MagSafe (Negra): quedan 0");
    expect(screen.getByRole("listitem", { name: "Funda MagSafe · Negra" })).toBeInTheDocument();
  });

  it("lista las ventas del día con el total por método y anula con motivo solo con permiso", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi({ permisos: ["ventas_mostrador.registrar", "ventas_mostrador.anular"], ventas: [venta()] });
    render(<MostradorPage />);

    const delDia = await screen.findByRole("list", { name: "Ventas del día" });
    expect(delDia).toHaveTextContent("V-000045");
    expect(screen.getByRole("list", { name: "Total por método de pago" })).toHaveTextContent(`Efectivo ${pesos(20000)}`);

    fireEvent.click(within(delDia).getByRole("button", { name: "Anular V-000045" }));
    fireEvent.click(screen.getByRole("button", { name: "Anular y devolver stock" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("Escribí el motivo");

    fireEvent.change(screen.getByLabelText("Motivo de la anulación de V-000045"), { target: { value: "Error de carga" } });
    fireEvent.click(screen.getByRole("button", { name: "Anular y devolver stock" }));
    await waitFor(() => expect(cuerpoDe(fetchMock, "/api/v1/mostrador/ventas/venta1/anular")).toEqual({ motivo: "Error de carga" }));
  });

  it("sin permiso de anular no ofrece el botón", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi({ ventas: [venta()] });
    render(<MostradorPage />);

    const delDia = await screen.findByRole("list", { name: "Ventas del día" });
    expect(within(delDia).queryByRole("button", { name: "Anular V-000045" })).not.toBeInTheDocument();
  });
});

describe("textoDelComprobante", () => {
  it("arma el texto con ítems, total y pago, y el enlace de WhatsApp lo codifica", () => {
    const texto = textoDelComprobante(venta(), (m) => `$${m}`);
    expect(texto).toContain("Comprobante V-000045");
    expect(texto).toContain("2 × Funda MagSafe (Negra) — $20000");
    expect(texto).toContain("Total: $20000");
    expect(texto).toContain("Pago: Efectivo");
    expect(enlaceWhatsApp("a b")).toBe("https://wa.me/?text=a%20b");
  });
});

describe("MostradorPage sin conexión (F12)", () => {
  it("Cobrar queda desactivado con el motivo y vuelve solo al volver la conexión", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi();
    const { rerender } = render(
      <ConexionContext.Provider value="sin-internet">
        <MostradorPage />
      </ConexionContext.Provider>,
    );

    await buscar("funda");
    const resultados = await screen.findByRole("list", { name: "Resultados de la búsqueda" });
    fireEvent.click(within(resultados).getByRole("button", { name: "Agregar Funda MagSafe · Negra" }));

    const cobrar = screen.getByRole("button", { name: /^Cobrar/ });
    expect(cobrar).toBeDisabled();
    expect(cobrar).toHaveAttribute("title", MOTIVO_SIN_CONEXION);
    fireEvent.click(cobrar);
    expect(fetchMock.mock.calls.some(([, init]) => init?.method === "POST")).toBe(false);

    rerender(
      <ConexionContext.Provider value="en-linea">
        <MostradorPage />
      </ConexionContext.Provider>,
    );
    expect(screen.getByRole("button", { name: /^Cobrar/ })).toBeEnabled();
    expect(screen.getByRole("button", { name: /^Cobrar/ })).not.toHaveAttribute("title");
  });

  it("sin servidor también desactiva Cobrar", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi();
    render(
      <ConexionContext.Provider value="sin-servidor">
        <MostradorPage />
      </ConexionContext.Provider>,
    );

    await buscar("funda");
    const resultados = await screen.findByRole("list", { name: "Resultados de la búsqueda" });
    fireEvent.click(within(resultados).getByRole("button", { name: "Agregar Funda MagSafe · Negra" }));
    expect(screen.getByRole("button", { name: /^Cobrar/ })).toBeDisabled();
  });
});
