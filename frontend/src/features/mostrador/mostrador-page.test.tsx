import { act, cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { useSyncExternalStore } from "react";
import { afterEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  return { getIdToken, user: { email: "a@b.com", getIdToken } };
});

/** Como en Next, lo que se lee de la dirección cambia con history.replaceState (jsdom no avisa: avisa `irA`). */
const oyentes = new Set<() => void>();
const replaceState = window.history.replaceState.bind(window.history);
function irA(ruta: string) {
  replaceState(null, "", ruta);
  oyentes.forEach((avisar) => avisar());
}

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: vi.fn(), push: vi.fn() }),
  useSearchParams: () =>
    new URLSearchParams(
      useSyncExternalStore(
        (avisar) => {
          oyentes.add(avisar);
          return () => oyentes.delete(avisar);
        },
        () => window.location.search,
      ),
    ),
}));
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

describe("MostradorPage con una venta en la dirección", () => {
  const ID = "0b6f6a52-6f0e-4c57-9d6c-2f1a3f0b7c11";
  const PERMISOS = ["ventas_mostrador.registrar", "ventas_mostrador.anular"];
  const deAntes = (cambios: Partial<VentaDeMostrador> = {}) =>
    venta({ id: ID, numero: "V-000007", registradaEn: "2026-12-03T15:30:00Z", ...cambios });

  /** `respuestas`: lo que contesta GET /ventas/{id}, en orden (la última se repite). `enLista`: también es de hoy. */
  function preparar({
    respuestas = [() => json(deAntes())],
    permisos = PERMISOS,
    enLista = false,
    ruta = `/mostrador?venta=${ID}`,
  }: { respuestas?: (() => Response | Promise<Response>)[]; permisos?: string[]; enLista?: boolean; ruta?: string } = {}) {
    mocks.getIdToken.mockResolvedValue("t");
    let anulada = false;
    const pendientes = [...respuestas];
    const fetchMock = vi.fn((url: string, init?: RequestInit) => {
      const datos = deAntes(anulada ? { estado: "anulada", motivoAnulacion: "Error de carga" } : {});
      if (url.includes("/api/v1/me")) return Promise.resolve(json(me(permisos)));
      if (url.endsWith(`/ventas/${ID}/anular`)) {
        anulada = true;
        return Promise.resolve(json({ ...datos, estado: "anulada" }));
      }
      if (url.includes("/mostrador/productos")) return Promise.resolve(json([funda]));
      if (url.includes("/mostrador/ventas?")) return Promise.resolve(json(listado(enLista ? [datos] : [venta()])));
      if (url.endsWith("/mostrador/ventas") && init?.method === "POST") return Promise.resolve(json(venta(), 201));
      if (url.includes("/mostrador/ventas/")) {
        return Promise.resolve((pendientes.length > 1 ? pendientes.shift()! : pendientes[0])());
      }
      return Promise.resolve(json({}, 404));
    });
    vi.stubGlobal("fetch", fetchMock);
    vi.spyOn(window.history, "replaceState").mockImplementation((_datos, _titulo, url) => irA(String(url)));
    replaceState(null, "", ruta);
    render(<MostradorPage />);
    return fetchMock;
  }

  const pedidosDeLaVenta = (fetchMock: ReturnType<typeof preparar>) =>
    fetchMock.mock.calls.filter(([u, i]) => /\/mostrador\/ventas\/[^/]*$/.test(u) && i?.method === "GET");

  afterEach(() => {
    cleanup();
    vi.restoreAllMocks();
    replaceState(null, "", "/");
    document.documentElement.removeAttribute("data-animaciones");
    Reflect.deleteProperty(Element.prototype, "scrollIntoView");
  });

  it("muestra la venta arriba de todo aunque no sea de hoy, sin tocar el formulario", async () => {
    const fetchMock = preparar();

    const vista = await screen.findByRole("region", { name: "Comprobante" });
    expect(vista).toHaveTextContent("Comprobante V-000007");
    expect(vista).toHaveTextContent("3/12/26");
    expect(vista).toHaveTextContent("2 × Funda MagSafe (Negra)");
    expect(vista).toHaveTextContent(`Total ${pesos(20000)}`);
    expect(vista).toHaveTextContent("Pago: Efectivo");
    const formulario = screen.getByRole("region", { name: "Nueva venta" });
    expect(vista.compareDocumentPosition(formulario) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    // El foco en el buscador correría la pantalla (y abriría el teclado) tapando la venta que se vino a ver.
    expect(screen.getByLabelText("Buscar producto")).not.toHaveFocus();
    expect(pedidosDeLaVenta(fetchMock).map(([u]) => u)).toEqual([expect.stringContaining(`/ventas/${ID}`)]);
    expect(await screen.findByRole("list", { name: "Ventas del día" })).toHaveTextContent("V-000045");
  });

  it("anula desde ahí: la vista y la lista quedan anuladas", async () => {
    const fetchMock = preparar({ enLista: true });
    const vista = await screen.findByRole("region", { name: "Comprobante" });

    fireEvent.click(await within(vista).findByRole("button", { name: "Anular V-000007" }));
    expect(screen.getAllByLabelText("Motivo de la anulación de V-000007")).toHaveLength(1);
    fireEvent.click(within(vista).getByRole("button", { name: "Anular y devolver stock" }));
    expect(within(vista).getByRole("alert")).toHaveTextContent("Escribí el motivo");
    fireEvent.change(within(vista).getByLabelText("Motivo de la anulación de V-000007"), {
      target: { value: "Error de carga" },
    });
    fireEvent.click(within(vista).getByRole("button", { name: "Anular y devolver stock" }));

    await waitFor(() => expect(vista).toHaveTextContent("Comprobante V-000007 · Anulada"));
    expect(cuerpoDe(fetchMock, `/ventas/${ID}/anular`)).toEqual({ motivo: "Error de carga" });
    await waitFor(() => expect(screen.getByRole("list", { name: "Ventas del día" })).toHaveTextContent("Anulada"));
    expect(screen.queryByRole("button", { name: "Anular V-000007" })).not.toBeInTheDocument();
  });

  it("si se anula desde la lista, la vista también queda anulada", async () => {
    preparar({ enLista: true });
    const vista = await screen.findByRole("region", { name: "Comprobante" });
    const lista = await screen.findByRole("list", { name: "Ventas del día" });

    fireEvent.click(await within(lista).findByRole("button", { name: "Anular V-000007" }));
    fireEvent.change(within(lista).getByLabelText("Motivo de la anulación de V-000007"), { target: { value: "Error" } });
    fireEvent.click(within(lista).getByRole("button", { name: "Anular y devolver stock" }));

    await waitFor(() => expect(vista).toHaveTextContent("Comprobante V-000007 · Anulada"));
  });

  /** jsdom no tiene scrollIntoView: se anota qué se acercó y cómo. */
  function espiarDesplazamiento() {
    const acercar = vi.fn(function (this: Element, opciones: ScrollIntoViewOptions) {
      return { elemento: this, opciones };
    });
    Element.prototype.scrollIntoView = acercar as unknown as Element["scrollIntoView"];
    return acercar;
  }

  async function anularEn(donde: HTMLElement) {
    fireEvent.click(await within(donde).findByRole("button", { name: "Anular V-000007" }));
    fireEvent.change(within(donde).getByLabelText("Motivo de la anulación de V-000007"), { target: { value: "Error" } });
    fireEvent.click(within(donde).getByRole("button", { name: "Anular y devolver stock" }));
    await waitFor(() => expect(within(donde).queryByLabelText(/^Motivo de la anulación/)).not.toBeInTheDocument());
  }

  it.each([
    ["on", "smooth"],
    ["off", "auto"],
  ])("al anular desde ahí se ve el resultado: título a la vista y con el foco (animaciones %s)", async (animaciones, behavior) => {
    document.documentElement.setAttribute("data-animaciones", animaciones);
    const acercar = espiarDesplazamiento();
    preparar({ enLista: true });
    const vista = await screen.findByRole("region", { name: "Comprobante" });
    // Solo abrir la venta no mueve nada.
    expect(acercar).not.toHaveBeenCalled();

    await anularEn(vista);

    const titulo = within(vista).getByRole("heading");
    await waitFor(() => expect(titulo).toHaveFocus());
    expect(acercar.mock.results.map((r) => r.value)).toEqual([
      { elemento: titulo, opciones: { block: "nearest", behavior } },
    ]);
    expect(titulo).toHaveAccessibleName("Comprobante V-000007 · Anulada");
    // El número no se parte en "V-" y "000007" al cambiar de renglón.
    expect(within(titulo).getByText("V-000007")).toHaveClass("fin-nowrap");
  });

  it("al anular desde la lista la pantalla no se mueve", async () => {
    const acercar = espiarDesplazamiento();
    preparar({ enLista: true });
    const vista = await screen.findByRole("region", { name: "Comprobante" });

    await anularEn(await screen.findByRole("list", { name: "Ventas del día" }));

    await waitFor(() => expect(vista).toHaveTextContent("Comprobante V-000007 · Anulada"));
    expect(acercar).not.toHaveBeenCalled();
    expect(within(vista).getByRole("heading")).not.toHaveFocus();
  });

  it("sin permiso de anular, o si ya está anulada, no ofrece anular", async () => {
    preparar({ permisos: ["ventas_mostrador.registrar"] });
    const vista = await screen.findByRole("region", { name: "Comprobante" });
    await screen.findByRole("list", { name: "Ventas del día" });
    expect(within(vista).queryByRole("button", { name: /^Anular/ })).not.toBeInTheDocument();
    cleanup();

    preparar({ respuestas: [() => json(deAntes({ estado: "anulada" }))] });
    const anulada = await screen.findByRole("region", { name: "Comprobante" });
    // La otra venta de la lista ya ofrece anular: los permisos llegaron.
    await screen.findByRole("button", { name: "Anular V-000045" });
    expect(within(anulada).queryByRole("button", { name: /^Anular/ })).not.toBeInTheDocument();
  });

  it("lo que ya se cargó en la venta nueva no se pierde al llegar, anular ni cerrar la otra", async () => {
    let responder!: (r: Response) => void;
    preparar({ respuestas: [() => new Promise<Response>((r) => (responder = r))] });
    expect(await screen.findByText("Cargando la venta…")).toBeInTheDocument();

    await buscar("acc-000001");
    await screen.findByRole("listitem", { name: "Funda MagSafe · Negra" });
    fireEvent.change(screen.getByLabelText("Nota (opcional)"), { target: { value: "Para regalo" } });
    await act(async () => responder(json(deAntes())));
    const vista = await screen.findByRole("region", { name: "Comprobante" });
    expect(screen.queryByText("Cargando la venta…")).not.toBeInTheDocument();
    fireEvent.click(within(vista).getByRole("button", { name: "Nueva venta" }));

    expect(screen.queryByRole("region", { name: "Comprobante" })).not.toBeInTheDocument();
    expect(window.location.search).toBe("");
    expect(screen.getByLabelText("Buscar producto")).toHaveFocus();
    expect(screen.getByRole("listitem", { name: "Funda MagSafe · Negra" })).toBeInTheDocument();
    expect(screen.getByLabelText("Nota (opcional)")).toHaveValue("Para regalo");
  });

  it("al cobrar otra venta, el comprobante nuevo ocupa su lugar", async () => {
    preparar();
    await screen.findByRole("region", { name: "Comprobante" });
    await buscar("acc-000001");
    await screen.findByRole("listitem", { name: "Funda MagSafe · Negra" });
    // Agregar productos no cierra la venta que se está mirando.
    expect(screen.getByRole("region", { name: "Comprobante" })).toHaveTextContent("V-000007");
    fireEvent.click(screen.getByRole("button", { name: "Efectivo" }));
    fireEvent.click(screen.getByRole("button", { name: /^Cobrar/ }));

    await waitFor(() => expect(screen.getByRole("region", { name: "Comprobante" })).toHaveTextContent("V-000045"));
    expect(window.location.search).toBe("");
  });

  it("si no existe lo dice y la pantalla sigue usable", async () => {
    preparar({ respuestas: [() => json({ title: "No existe." }, 404)] });

    expect(await screen.findByText("No encontramos esa venta.")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Reintentar" })).not.toBeInTheDocument();
    await buscar("acc-000001");
    expect(await screen.findByRole("listitem", { name: "Funda MagSafe · Negra" })).toBeInTheDocument();
  });

  it.each(["no-es-un-id", ".", "..%2Fproductos", ""])("con un id mal escrito (%j) no pide nada y dice que no la encontró", async (id) => {
    const fetchMock = preparar({ ruta: `/mostrador?venta=${id}` });

    expect(await screen.findByText("No encontramos esa venta.")).toBeInTheDocument();
    await screen.findByRole("list", { name: "Ventas del día" });
    expect(pedidosDeLaVenta(fetchMock)).toHaveLength(0);
  });

  it("si falla la conexión ofrece reintentar", async () => {
    preparar({ respuestas: [() => Promise.reject(new TypeError("Failed to fetch")), () => json(deAntes())] });

    expect(await screen.findByRole("alert")).toHaveTextContent("No se pudo cargar la venta.");
    fireEvent.click(screen.getByRole("button", { name: "Reintentar" }));
    expect(await screen.findByRole("region", { name: "Comprobante" })).toHaveTextContent("V-000007");
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
  });

  it("sin el parámetro no pide ninguna venta y el buscador arranca con el foco", async () => {
    const fetchMock = preparar({ ruta: "/mostrador" });

    await screen.findByRole("list", { name: "Ventas del día" });
    expect(screen.getByLabelText("Buscar producto")).toHaveFocus();
    expect(screen.queryByRole("region", { name: "Comprobante" })).not.toBeInTheDocument();
    expect(pedidosDeLaVenta(fetchMock)).toHaveLength(0);
    // "Ver" desde la lista sigue igual que siempre: sin anular en el comprobante.
    await screen.findByRole("button", { name: "Anular V-000045" });
    fireEvent.click(screen.getByRole("button", { name: "Ver" }));
    const vista = screen.getByRole("region", { name: "Comprobante" });
    expect(within(vista).queryByRole("button", { name: /^Anular/ })).not.toBeInTheDocument();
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
