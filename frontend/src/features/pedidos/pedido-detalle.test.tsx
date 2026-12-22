import { act, cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  // Referencia estable, como el `user` real del AuthProvider (los efectos dependen de [user]).
  const user = { email: "a@b.com", getIdToken };
  return { getIdToken, user };
});

vi.mock("next/navigation", () => ({ useRouter: () => ({ replace: vi.fn(), push: vi.fn() }) }));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user, signOut: vi.fn() }) }));

import { ConexionContext } from "@/features/pwa/use-conexion";
import { MOTIVO_SIN_CONEXION } from "@/features/pwa/use-puede-guardar";
import { formatearMonto } from "@/features/reparaciones/api";
import type { PedidoPanel } from "./api";
import { PedidoDetalle } from "./pedido-detalle";

const base: PedidoPanel = {
  id: "o1",
  numero: "PED-000012",
  estado: "pendiente",
  entrega: "envio",
  total: 65000,
  cantidadDeUnidades: 3,
  creadoEn: "2026-12-05T12:00:00Z",
  venceEn: "2026-12-07T12:00:00Z",
  direccion: "San Martín 1234, San Justo",
  nota: "Tocar timbre",
  items: [
    { varianteId: "v1", productoId: "p1", productoNombre: "Funda de silicona MagSafe", varianteNombre: "iPhone 15 · Lila", precioUnitario: 25000, cantidad: 2, subtotal: 50000 },
    { varianteId: "v2", productoId: "p2", productoNombre: "Cable USB-C", varianteNombre: "1 m", precioUnitario: 15000, cantidad: 1, subtotal: 15000 },
  ],
  preparadoEn: null,
  entregadoEn: null,
  canceladoEn: null,
  canceladoPor: null,
  motivoCancelacion: null,
  cliente: {
    cuentaClienteId: "c1",
    clienteId: null,
    nombre: "Ana Pérez",
    telefono: "3498 123456",
    localidad: "San Justo",
    provincia: "Santa Fe",
    email: "ana@example.com",
  },
  formaDePago: "whatsapp",
  estadoDePago: "sin_pagar",
  medioDePago: null,
  pagadoEn: null,
  devueltoEn: null,
  comprobantes: [],
};

type Comprobante = PedidoPanel["comprobantes"][number];

const comprobante = (id: string, cambios: Partial<Comprobante> = {}): Comprobante => ({
  id,
  tipoContenido: "application/pdf",
  subidoEn: "2026-12-05T13:00:00Z",
  estado: "pendiente",
  motivoRechazo: null,
  revisadoEn: null,
  ...cambios,
});

const informado: PedidoPanel = {
  ...base,
  formaDePago: "transferencia",
  estadoDePago: "informado",
  comprobantes: [comprobante("c1")],
};
const pagado: PedidoPanel = {
  ...informado,
  estadoDePago: "pagado",
  medioDePago: "transferencia",
  pagadoEn: "2026-12-05T14:00:00Z",
  comprobantes: [comprobante("c1", { estado: "aceptado", revisadoEn: "2026-12-05T14:00:00Z" })],
};
const aDevolver: PedidoPanel = {
  ...pagado,
  estado: "cancelado",
  estadoDePago: "a_devolver",
  canceladoEn: "2026-12-05T15:00:00Z",
  canceladoPor: "local",
  motivoCancelacion: "Sin stock",
};

const UNA_HORA = 60 * 60 * 1000;
const enUnaHora = () => new Date(Date.now() + UNA_HORA).toISOString();
const haceUnaHora = () => new Date(Date.now() - UNA_HORA).toISOString();

const VER = ["pedidos.ver"];
const GESTION = ["pedidos.ver", "pedidos.gestionar"];

const pesos = (monto: number) => formatearMonto(monto).replace(/\s/g, " ");
const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });

function me(permisos: string[]) {
  return { uid: "u", email: "a@b.com", emailVerificado: true, nombre: null, usuarioId: "id", rol: "Gestión", permisos };
}

type Extra = (url: string, init?: RequestInit) => Response | Promise<Response> | undefined;

/** Responde /me y la ficha; `extra` atiende primero (POST de estado, fichas nuevas…). */
function stubApi(permisos: string[], pedido: PedidoPanel, extra?: Extra) {
  const fetchMock = vi.fn((url: string, init?: RequestInit) => {
    const propia = extra?.(url, init);
    if (propia) return Promise.resolve(propia);
    if (url.includes("/api/v1/me")) return Promise.resolve(json(me(permisos)));
    return Promise.resolve(json(pedido));
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

const posts = (fetchMock: ReturnType<typeof stubApi>) => fetchMock.mock.calls.filter(([, init]) => init?.method === "POST");
const cuerpo = (llamada: [string, RequestInit?]) => JSON.parse(String(llamada[1]!.body)) as Record<string, unknown>;
const getsDeFicha = (fetchMock: ReturnType<typeof stubApi>) =>
  fetchMock.mock.calls.filter(([url, init]) => (init?.method ?? "GET") === "GET" && /\/api\/v1\/pedidos\/o1$/.test(url));

/** Espera la ficha y que /me haya respondido (los botones dependen del permiso). */
async function cargar(fetchMock: ReturnType<typeof stubApi>) {
  render(<PedidoDetalle id="o1" />);
  await screen.findByRole("heading", { name: "Pedido PED-000012" });
  await waitFor(() => expect(fetchMock.mock.calls.some(([url]) => url.includes("/api/v1/me"))).toBe(true));
  await new Promise((r) => setTimeout(r, 0));
}

beforeEach(() => {
  vi.spyOn(URL, "createObjectURL").mockReturnValue("blob:comprobante");
  vi.spyOn(URL, "revokeObjectURL").mockImplementation(() => undefined);
});

afterEach(() => {
  cleanup();
  vi.useRealTimers();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
  vi.clearAllMocks();
});

describe("PedidoDetalle", () => {
  it("muestra cliente con WhatsApp, entrega, ítems, total y fechas, sin acciones para quien solo ve", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(VER, base);

    await cargar(fetchMock);

    expect(screen.getByText("Pendiente")).toBeInTheDocument();
    const cliente = screen.getByRole("region", { name: "Cliente" });
    expect(cliente).toHaveTextContent("Ana Pérez");
    expect(cliente).toHaveTextContent("3498 123456");
    expect(cliente).toHaveTextContent("San Justo, Santa Fe");
    expect(cliente).toHaveTextContent("ana@example.com");
    const whatsapp = within(cliente).getByRole("link", { name: "Escribir por WhatsApp" });
    expect(whatsapp.getAttribute("href")).toMatch(/^https:\/\/wa\.me\/5493498123456\?text=/);
    expect(decodeURIComponent(whatsapp.getAttribute("href")!)).toContain("PED-000012");

    const entrega = screen.getByRole("region", { name: "Entrega" });
    expect(entrega).toHaveTextContent("Envío");
    expect(entrega).toHaveTextContent("San Martín 1234, San Justo");
    expect(entrega).toHaveTextContent("Tocar timbre");

    const fila = screen.getByRole("rowheader", { name: /Funda de silicona MagSafe/ }).closest("tr")!;
    expect(fila).toHaveTextContent("iPhone 15 · Lila");
    expect(fila).toHaveTextContent(pesos(25000));
    expect(fila).toHaveTextContent(pesos(50000));
    expect(screen.getByRole("rowheader", { name: "Total" }).closest("tr")).toHaveTextContent(pesos(65000));

    const fechas = screen.getByRole("region", { name: "Fechas" });
    expect(fechas).toHaveTextContent("Creado");
    expect(fechas).toHaveTextContent("Reserva hasta");

    expect(screen.queryByRole("button", { name: "Marcar preparado" })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Marcar entregado" })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Cancelar pedido" })).not.toBeInTheDocument();
  });

  it("con retiro no muestra dirección", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(VER, { ...base, entrega: "retiro", direccion: null, nota: null });

    await cargar(fetchMock);

    const entrega = screen.getByRole("region", { name: "Entrega" });
    expect(entrega).toHaveTextContent("Retiro en el local");
    expect(entrega).not.toHaveTextContent("Dirección");
  });

  it("muestra las acciones según el estado", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(GESTION, { ...base, estado: "preparado", preparadoEn: "2026-12-05T15:00:00Z" });

    await cargar(fetchMock);

    expect(screen.queryByRole("button", { name: "Marcar preparado" })).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Marcar entregado" })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Cancelar pedido" })).toBeInTheDocument();
    expect(screen.getByRole("region", { name: "Fechas" })).toHaveTextContent("Preparado");
    expect(screen.getByRole("region", { name: "Fechas" })).not.toHaveTextContent("Reserva hasta");
  });

  it("un pedido cancelado no tiene acciones y muestra quién y por qué", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(GESTION, {
      ...base,
      estado: "cancelado",
      canceladoEn: "2026-12-07T12:05:00Z",
      canceladoPor: "vencimiento",
      motivoCancelacion: "Venció la reserva",
    });

    await cargar(fetchMock);

    expect(screen.queryByRole("region", { name: "Acciones del pedido" })).not.toBeInTheDocument();
    const fechas = screen.getByRole("region", { name: "Fechas" });
    expect(fechas).toHaveTextContent("Venció la reserva");
    expect(fechas).toHaveTextContent("Motivo: Venció la reserva");
  });

  it("marca preparado sin confirmación y muestra la ficha nueva", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(GESTION, base, (url, init) =>
      init?.method === "POST" && url.endsWith("/pedidos/o1/estado")
        ? json({ ...base, estado: "preparado", preparadoEn: "2026-12-06T10:00:00Z" })
        : undefined,
    );

    await cargar(fetchMock);
    fireEvent.click(screen.getByRole("button", { name: "Marcar preparado" }));

    expect(await screen.findByText("Pedido marcado como preparado.")).toBeInTheDocument();
    expect(cuerpo(posts(fetchMock)[0])).toEqual({ estado: "preparado" });
    expect(screen.getByText("Preparado", { selector: ".estado-chip" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Marcar preparado" })).not.toBeInTheDocument();
  });

  it("marcar entregado abre el cobro con el total precargado y manda monto y método", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(GESTION, base, (url, init) =>
      init?.method === "POST" ? json({ ...base, estado: "entregado", entregadoEn: "2026-12-06T10:00:00Z" }) : undefined,
    );

    await cargar(fetchMock);
    fireEvent.click(screen.getByRole("button", { name: "Marcar entregado" }));

    const dialogo = screen.getByRole("dialog", { name: "Cobrar y entregar el pedido PED-000012" });
    expect(within(dialogo).getByLabelText("Monto cobrado")).toHaveValue("65.000");
    const metodos = within(dialogo).getByRole("group", { name: "Método de pago" });
    expect(within(metodos).getAllByRole("radio").map((r) => r.closest("label")!.textContent)).toEqual([
      "Efectivo",
      "Transferencia bancaria",
      "Tarjeta de débito",
      "Tarjeta de crédito",
      "Mercado Pago",
    ]);
    expect(posts(fetchMock)).toHaveLength(0);

    fireEvent.click(within(dialogo).getByRole("button", { name: "Volver" }));
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();

    fireEvent.click(screen.getByRole("button", { name: "Marcar entregado" }));
    const otra = screen.getByRole("dialog");
    // Sin método no se manda nada.
    fireEvent.click(within(otra).getByRole("button", { name: "Cobrar y entregar" }));
    expect(within(otra).getByRole("alert")).toHaveTextContent("Elegí el método de pago.");
    expect(within(otra).getByRole("alert")).toHaveClass("form-error");
    expect(posts(fetchMock)).toHaveLength(0);

    fireEvent.change(within(otra).getByLabelText("Monto cobrado"), { target: { value: "60.000,50" } });
    fireEvent.click(within(otra).getByRole("radio", { name: "Mercado Pago" }));
    fireEvent.click(within(otra).getByRole("button", { name: "Cobrar y entregar" }));

    expect(await screen.findByText(/Pedido entregado/)).toBeInTheDocument();
    expect(cuerpo(posts(fetchMock)[0])).toEqual({ estado: "entregado", montoCobrado: 60000.5, metodoPago: "mercado_pago" });
    expect(screen.queryByRole("region", { name: "Acciones del pedido" })).not.toBeInTheDocument();
  });

  it("con 409 cobro_requerido deja el diálogo de cobro abierto con el aviso", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(GESTION, base, (url, init) =>
      init?.method === "POST" ? json({ title: "Falta el cobro.", codigo: "cobro_requerido" }, 409) : undefined,
    );

    await cargar(fetchMock);
    fireEvent.click(screen.getByRole("button", { name: "Marcar entregado" }));
    const dialogo = screen.getByRole("dialog");
    fireEvent.click(within(dialogo).getByRole("radio", { name: "Efectivo" }));
    fireEvent.click(within(dialogo).getByRole("button", { name: "Cobrar y entregar" }));

    const alerta = await within(dialogo).findByRole("alert");
    expect(alerta).toHaveTextContent("anotá el monto cobrado y el método de pago");
    expect(alerta).toHaveClass("form-error");
    expect(screen.getByRole("dialog")).toBeInTheDocument();
    expect(cuerpo(posts(fetchMock)[0])).toEqual({ estado: "entregado", montoCobrado: 65000, metodoPago: "efectivo" });
  });

  it("con 400 monto_invalido avisa dentro del diálogo", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(GESTION, base, (url, init) =>
      init?.method === "POST" ? json({ title: "Monto inválido.", codigo: "monto_invalido" }, 400) : undefined,
    );

    await cargar(fetchMock);
    fireEvent.click(screen.getByRole("button", { name: "Marcar entregado" }));
    const dialogo = screen.getByRole("dialog");
    fireEvent.click(within(dialogo).getByRole("radio", { name: "Tarjeta de débito" }));
    fireEvent.click(within(dialogo).getByRole("button", { name: "Cobrar y entregar" }));

    expect(await within(dialogo).findByRole("alert")).toHaveTextContent("mayor a cero");
    expect(screen.getByRole("dialog")).toBeInTheDocument();
  });

  it("cancelar exige un motivo de 3 a 200 caracteres y lo manda", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(GESTION, base, (url, init) =>
      init?.method === "POST"
        ? json({ ...base, estado: "cancelado", canceladoEn: "2026-12-06T10:00:00Z", canceladoPor: "local", motivoCancelacion: "Sin respuesta" })
        : undefined,
    );

    await cargar(fetchMock);
    fireEvent.click(screen.getByRole("button", { name: "Cancelar pedido" }));
    const dialogo = screen.getByRole("dialog", { name: "¿Cancelar el pedido PED-000012?" });

    fireEvent.change(within(dialogo).getByLabelText("Motivo"), { target: { value: " no " } });
    fireEvent.click(within(dialogo).getByRole("button", { name: "Sí, cancelar pedido" }));
    expect(within(dialogo).getByRole("alert")).toHaveTextContent("entre 3 y 200 caracteres");
    expect(posts(fetchMock)).toHaveLength(0);

    fireEvent.change(within(dialogo).getByLabelText("Motivo"), { target: { value: "  Sin respuesta " } });
    fireEvent.click(within(dialogo).getByRole("button", { name: "Sí, cancelar pedido" }));

    expect(await screen.findByText(/Pedido cancelado/)).toBeInTheDocument();
    expect(cuerpo(posts(fetchMock)[0])).toEqual({ estado: "cancelado", motivo: "Sin respuesta" });
    expect(screen.getByRole("region", { name: "Fechas" })).toHaveTextContent("El local");
  });

  it("con 400 motivo_requerido deja el diálogo abierto con el aviso", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(GESTION, base, (url, init) =>
      init?.method === "POST" ? json({ title: "Falta el motivo.", codigo: "motivo_requerido" }, 400) : undefined,
    );

    await cargar(fetchMock);
    fireEvent.click(screen.getByRole("button", { name: "Cancelar pedido" }));
    const dialogo = screen.getByRole("dialog");
    fireEvent.change(within(dialogo).getByLabelText("Motivo"), { target: { value: "Cliente no responde" } });
    fireEvent.click(within(dialogo).getByRole("button", { name: "Sí, cancelar pedido" }));

    expect(await within(dialogo).findByRole("alert")).toHaveTextContent("Escribí el motivo de la cancelación");
    expect(screen.getByRole("dialog")).toBeInTheDocument();
  });

  it("con 409 transicion_invalida avisa y vuelve a pedir la ficha", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    let posteado = false;
    const fetchMock = stubApi(GESTION, base, (url, init) => {
      if (init?.method === "POST") {
        posteado = true;
        return json({ title: "Transición inválida.", codigo: "transicion_invalida" }, 409);
      }
      // Mientras tanto otro usuario lo entregó.
      if (posteado && /\/pedidos\/o1$/.test(url)) return json({ ...base, estado: "entregado", entregadoEn: "2026-12-06T10:00:00Z" });
      return undefined;
    });

    await cargar(fetchMock);
    fireEvent.click(screen.getByRole("button", { name: "Marcar preparado" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("Ese cambio ya no es posible: el pedido cambió mientras tanto.");
    await waitFor(() => expect(getsDeFicha(fetchMock)).toHaveLength(2));
    expect(await screen.findByText("Entregado", { selector: ".estado-chip" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Marcar preparado" })).not.toBeInTheDocument();
  });

  it("con 409 stock_insuficiente al entregar avisa y el pedido no cambia", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(GESTION, base, (url, init) =>
      init?.method === "POST" ? json({ title: "Stock insuficiente.", codigo: "stock_insuficiente" }, 409) : undefined,
    );

    await cargar(fetchMock);
    fireEvent.click(screen.getByRole("button", { name: "Marcar entregado" }));
    fireEvent.click(within(screen.getByRole("dialog")).getByRole("radio", { name: "Efectivo" }));
    fireEvent.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Cobrar y entregar" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("No hay stock suficiente para entregar el pedido.");
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    expect(screen.getByText("Pendiente", { selector: ".estado-chip" })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Marcar entregado" })).toBeInTheDocument();
    expect(getsDeFicha(fetchMock)).toHaveLength(1);
  });

  it("con 403 al cambiar el estado avisa que el rol no lo permite", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(GESTION, base, (url, init) => (init?.method === "POST" ? json({ title: "Prohibido" }, 403) : undefined));

    await cargar(fetchMock);
    fireEvent.click(screen.getByRole("button", { name: "Marcar preparado" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("Tu rol no permite cambiar el estado del pedido.");
  });

  it("con 404 dice que no se encontró el pedido", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(VER, base, (url) => (/\/pedidos\/o1$/.test(url) ? json({ codigo: "pedido_inexistente" }, 404) : undefined));

    render(<PedidoDetalle id="o1" />);

    expect(await screen.findByRole("alert")).toHaveTextContent("No se encontró el pedido.");
  });

  it("con 403 al cargar avisa que el rol no permite ver los pedidos", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi([], base, (url) => (/\/pedidos\/o1$/.test(url) ? json({ title: "Prohibido" }, 403) : undefined));

    render(<PedidoDetalle id="o1" />);

    expect(await screen.findByRole("alert")).toHaveTextContent("Tu rol no permite ver los pedidos.");
  });
});

describe("PedidoDetalle: pago", () => {
  const pago = () => screen.getByRole("region", { name: "Pago" });
  const chipDePago = (texto: string) => within(pago()).getByText(texto, { selector: ".pago-estado" });
  const descargas = (fetchMock: ReturnType<typeof stubApi>) =>
    fetchMock.mock.calls.map(([url]) => url).filter((url) => url.includes("/comprobantes/"));

  beforeEach(() => {
    mocks.getIdToken.mockResolvedValue("t");
  });

  it("muestra la forma, el estado y el monto exacto del pago", async () => {
    await cargar(stubApi(VER, { ...base, total: 65000.5 }));

    expect(pago()).toHaveTextContent("Forma de pagoCoordinar por WhatsApp");
    expect(pago()).toHaveTextContent("Estado del pagoSin pagar");
    expect(pago()).toHaveTextContent(pesos(65000.5));
    expect(within(pago()).queryByText("Comprobantes")).not.toBeInTheDocument();
  });

  it("con pago informado confirma el pago y muestra el comprobante al lado del cliente y el monto", async () => {
    const fetchMock = stubApi(GESTION, informado, (url, init) => (init?.method === "POST" ? json(pagado) : undefined));

    await cargar(fetchMock);

    expect(await screen.findByRole("link", { name: "Ver comprobante (PDF)" })).toHaveAttribute("href", "blob:comprobante");
    expect(descargas(fetchMock)).toEqual([expect.stringMatching(/\/api\/v1\/pedidos\/o1\/comprobantes\/c1$/)]);
    expect(chipDePago("Pago informado")).toHaveAttribute("data-estado", "informado");
    expect(pago()).toHaveTextContent("Forma de pagoTransferencia");
    expect(pago()).toHaveTextContent("Ana Pérez");
    expect(pago()).toHaveTextContent(pesos(65000));
    expect(pago()).toHaveTextContent("En revisión");

    fireEvent.click(screen.getByRole("button", { name: "Confirmar pago" }));
    const dialogo = within(pago()).getByRole("dialog");
    expect(dialogo).toHaveTextContent(`¿Confirmás el pago de ${pesos(65000)}?`);
    expect(dialogo).toHaveTextContent("Revisá que la transferencia esté acreditada en la cuenta.");
    // El comprobante sigue a la vista con el diálogo abierto.
    expect(screen.getByRole("link", { name: "Ver comprobante (PDF)" })).toBeInTheDocument();
    expect(posts(fetchMock)).toHaveLength(0);
    fireEvent.click(screen.getByRole("button", { name: "Sí, confirmar el pago" }));

    expect(await screen.findByText("Pago confirmado.")).toBeInTheDocument();
    expect(posts(fetchMock)[0][0]).toMatch(/\/api\/v1\/pedidos\/o1\/pago\/confirmar$/);
    expect(cuerpo(posts(fetchMock)[0])).toEqual({ comprobanteId: "c1" });
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    expect(chipDePago("Pagado")).toBeInTheDocument();
    expect(pago()).toHaveTextContent("MedioTransferencia");
    expect(pago()).toHaveTextContent("Aceptado");
    expect(screen.queryByRole("button", { name: "Confirmar pago" })).not.toBeInTheDocument();
  });

  it("con varios comprobantes revisa el último, que va primero", async () => {
    const fetchMock = stubApi(
      GESTION,
      {
        ...informado,
        comprobantes: [
          comprobante("c1", { estado: "rechazado", motivoRechazo: "No se ve el monto", revisadoEn: "2026-12-05T14:00:00Z" }),
          comprobante("c2", { tipoContenido: "image/png", subidoEn: "2026-12-05T15:00:00Z" }),
        ],
      },
      (url, init) => (init?.method === "POST" ? json(pagado) : undefined),
    );

    await cargar(fetchMock);

    const filas = within(within(pago()).getByRole("list", { name: "Comprobantes" })).getAllByRole("listitem");
    expect(filas).toHaveLength(2);
    expect(filas[0]).toHaveTextContent("En revisión");
    expect(await within(filas[0]).findByRole("img", { name: "Ver comprobante" })).toBeInTheDocument();
    expect(within(filas[0]).getByRole("button", { name: "Confirmar pago" })).toBeInTheDocument();
    expect(filas[1]).toHaveTextContent("Rechazado: No se ve el monto");
    expect(within(filas[1]).queryByRole("button")).not.toBeInTheDocument();

    fireEvent.click(screen.getByRole("button", { name: "Confirmar pago" }));
    fireEvent.click(screen.getByRole("button", { name: "Sí, confirmar el pago" }));
    await screen.findByText("Pago confirmado.");
    expect(cuerpo(posts(fetchMock)[0])).toEqual({ comprobanteId: "c2" });
  });

  it("manda el comprobante que se veía al abrir el diálogo aunque la ficha se haya vuelto a leer", async () => {
    const nueva = {
      ...informado,
      comprobantes: [comprobante("c1", { estado: "rechazado", motivoRechazo: "Otro monto" }), comprobante("c2")],
    };
    let releida = false;
    const fetchMock = stubApi(GESTION, informado, (url, init) => {
      if (init?.method === "POST") return json({ title: "El cliente subió otro comprobante.", codigo: "comprobante_desactualizado" }, 409);
      return releida && /\/pedidos\/o1$/.test(url) ? json(nueva) : undefined;
    });
    const usuario = mocks.user;
    try {
      const { rerender } = render(<PedidoDetalle id="o1" />);
      fireEvent.click(await screen.findByRole("button", { name: "Confirmar pago" }));

      // La sesión se renueva con el diálogo abierto: la ficha se vuelve a pedir y trae otro comprobante.
      releida = true;
      mocks.user = { ...usuario };
      rerender(<PedidoDetalle id="o1" />);
      const revisado = (await screen.findByText(/Rechazado: Otro monto/)).closest("li")!;

      // El diálogo sigue debajo del comprobante que se estaba revisando, no del nuevo.
      fireEvent.click(within(revisado).getByRole("button", { name: "Sí, confirmar el pago" }));
      await waitFor(() => expect(posts(fetchMock)).toHaveLength(1));
      expect(cuerpo(posts(fetchMock)[0])).toEqual({ comprobanteId: "c1" });
      expect(await within(pago()).findByRole("alert")).toBeInTheDocument();
    } finally {
      mocks.user = usuario;
    }
  });

  it.each([
    ["confirmar", "Confirmar pago", "Sí, confirmar el pago"],
    ["rechazar", "Rechazar comprobante", "Sí, rechazar el comprobante"],
  ])("al %s un comprobante desactualizado cierra el diálogo, avisa y muestra el nuevo", async (_, abrir, confirmar) => {
    const nueva: PedidoPanel = {
      ...informado,
      comprobantes: [comprobante("c1", { estado: "rechazado", motivoRechazo: "Otro monto" }), comprobante("c2")],
    };
    let respuesta = json({ title: "El cliente subió otro comprobante. Revisalo antes de seguir.", codigo: "comprobante_desactualizado" }, 409);
    let posteado = false;
    let llegaLaNueva = () => {};
    const fetchMock = stubApi(GESTION, informado, (url, init) => {
      if (init?.method === "POST") {
        posteado = true;
        return respuesta;
      }
      if (!posteado || !/\/pedidos\/o1$/.test(url)) return undefined;
      return new Promise<Response>((resolver) => {
        llegaLaNueva = () => resolver(json(nueva));
      });
    });

    await cargar(fetchMock);
    const intentar = () => {
      fireEvent.click(screen.getByRole("button", { name: abrir }));
      const motivo = screen.queryByLabelText("Motivo");
      if (motivo) fireEvent.change(motivo, { target: { value: "No se ve el monto" } });
      fireEvent.click(screen.getByRole("button", { name: confirmar }));
    };
    intentar();

    const aviso = await within(pago()).findByRole("alert");
    expect(aviso).toHaveTextContent("El cliente subió otro comprobante. Revisalo antes de seguir.");
    expect(aviso).toHaveClass("form-error");
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    // Mientras llega la ficha nueva no se puede decidir sobre el comprobante viejo.
    await waitFor(() => expect(getsDeFicha(fetchMock)).toHaveLength(2));
    expect(screen.getByRole("button", { name: abrir })).toBeDisabled();

    llegaLaNueva();
    expect(await screen.findByText(/Rechazado: Otro monto/)).toBeInTheDocument();
    expect(getsDeFicha(fetchMock)).toHaveLength(2);
    await waitFor(() => expect(descargas(fetchMock).at(-1)).toMatch(/\/comprobantes\/c2$/));
    expect(within(pago()).getByRole("alert")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: abrir })).toBeEnabled();

    respuesta = json(pagado);
    intentar();
    await waitFor(() => expect(posts(fetchMock)).toHaveLength(2));
    expect(cuerpo(posts(fetchMock)[0]).comprobanteId).toBe("c1");
    expect(cuerpo(posts(fetchMock)[1]).comprobanteId).toBe("c2");
    await waitFor(() => expect(screen.queryByRole("alert")).not.toBeInTheDocument());
  });

  it("rechazar pide el motivo y lo manda", async () => {
    const vigente = { ...informado, venceEn: enUnaHora() };
    const fetchMock = stubApi(GESTION, vigente, (url, init) =>
      init?.method === "POST"
        ? json({
            ...vigente,
            estadoDePago: "rechazado",
            comprobantes: [comprobante("c1", { estado: "rechazado", motivoRechazo: "No se ve el monto" })],
          })
        : undefined,
    );

    await cargar(fetchMock);
    fireEvent.click(screen.getByRole("button", { name: "Rechazar comprobante" }));
    const dialogo = screen.getByRole("dialog");
    expect(dialogo).toHaveTextContent("El cliente va a ver el motivo.");
    expect(dialogo).not.toHaveTextContent("La reserva ya venció");

    fireEvent.change(within(dialogo).getByLabelText("Motivo"), { target: { value: " no " } });
    fireEvent.click(within(dialogo).getByRole("button", { name: "Sí, rechazar el comprobante" }));
    expect(within(dialogo).getByRole("alert")).toHaveTextContent("Escribí el motivo del rechazo (entre 3 y 200 caracteres).");
    expect(posts(fetchMock)).toHaveLength(0);

    fireEvent.change(within(dialogo).getByLabelText("Motivo"), { target: { value: "  No se ve el monto " } });
    fireEvent.click(within(dialogo).getByRole("button", { name: "Sí, rechazar el comprobante" }));

    expect(await screen.findByText("Comprobante rechazado: el cliente puede subir otro.")).toBeInTheDocument();
    expect(posts(fetchMock)[0][0]).toMatch(/\/pago\/rechazar$/);
    expect(cuerpo(posts(fetchMock)[0])).toEqual({ comprobanteId: "c1", motivo: "No se ve el monto" });
    expect(chipDePago("Comprobante rechazado")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Marcar como pagado" })).toBeInTheDocument();
  });

  const AVISO_RESERVA_VENCIDA = "La reserva ya venció: si lo rechazás, el pedido se cancela y los productos se liberan.";
  const RECHAZADO = "Comprobante rechazado: el cliente puede subir otro.";
  const RECHAZADO_Y_VENCIDO = "Comprobante rechazado. Como la reserva ya venció, el pedido se cancela.";

  /** Rechaza el comprobante de `pedido`; el backend devuelve la ficha rechazada con `cambios`. */
  async function abrirRechazo(pedido: PedidoPanel, cambios: Partial<PedidoPanel> = {}) {
    const fetchMock = stubApi(GESTION, pedido, (url, init) =>
      init?.method === "POST" ? json({ ...pedido, estadoDePago: "rechazado", ...cambios }) : undefined,
    );
    await cargar(fetchMock);
    fireEvent.click(screen.getByRole("button", { name: "Rechazar comprobante" }));
    const dialogo = screen.getByRole("dialog");
    return {
      dialogo,
      rechazar: () => {
        fireEvent.change(within(dialogo).getByLabelText("Motivo"), { target: { value: "No se ve el monto" } });
        fireEvent.click(within(dialogo).getByRole("button", { name: "Sí, rechazar el comprobante" }));
      },
    };
  }

  it("rechazar con la reserva vencida avisa que el pedido se cancela", async () => {
    const { dialogo, rechazar } = await abrirRechazo({ ...informado, venceEn: haceUnaHora() });

    expect(dialogo).toHaveTextContent(AVISO_RESERVA_VENCIDA);
    rechazar();

    expect(await screen.findByText(RECHAZADO_Y_VENCIDO)).toBeInTheDocument();
    expect(screen.queryByText(RECHAZADO)).not.toBeInTheDocument();
  });

  it("un pedido preparado no vence: rechazar conserva los textos aunque haya pasado el plazo", async () => {
    const { dialogo, rechazar } = await abrirRechazo({ ...informado, estado: "preparado", venceEn: haceUnaHora() });

    expect(dialogo).not.toHaveTextContent("La reserva ya venció");
    rechazar();

    expect(await screen.findByText(RECHAZADO)).toBeInTheDocument();
  });

  it("si la reserva vence con el diálogo abierto, el aviso aparece y el mensaje lo dice", async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    const { dialogo, rechazar } = await abrirRechazo({ ...informado, venceEn: enUnaHora() });
    expect(dialogo).not.toHaveTextContent("La reserva ya venció");

    await act(() => vi.advanceTimersByTimeAsync(UNA_HORA));
    expect(dialogo).toHaveTextContent(AVISO_RESERVA_VENCIDA);
    rechazar();

    expect(await screen.findByText(RECHAZADO_Y_VENCIDO)).toBeInTheDocument();
  });

  it("si mientras tanto otro lo marcó preparado, el mensaje no dice que se cancela", async () => {
    const { rechazar } = await abrirRechazo({ ...informado, venceEn: haceUnaHora() }, { estado: "preparado" });
    rechazar();

    expect(await screen.findByText(RECHAZADO)).toBeInTheDocument();
  });

  it.each(["motivo_requerido", "motivo_invalido"])("con 400 %s el diálogo del rechazo sigue abierto", async (codigo) => {
    const fetchMock = stubApi(GESTION, informado, (url, init) =>
      init?.method === "POST" ? json({ title: "Motivo inválido.", codigo }, 400) : undefined,
    );

    await cargar(fetchMock);
    fireEvent.click(screen.getByRole("button", { name: "Rechazar comprobante" }));
    const dialogo = screen.getByRole("dialog");
    fireEvent.change(within(dialogo).getByLabelText("Motivo"), { target: { value: "No se ve el monto" } });
    fireEvent.click(within(dialogo).getByRole("button", { name: "Sí, rechazar el comprobante" }));

    expect(await within(dialogo).findByRole("alert")).toHaveTextContent("Escribí el motivo del rechazo");
    expect(within(dialogo).getByLabelText("Motivo")).toHaveValue("No se ve el monto");
  });

  it("marcar como pagado manda el medio", async () => {
    const fetchMock = stubApi(GESTION, base, (url, init) =>
      init?.method === "POST"
        ? json({ ...base, estadoDePago: "pagado", medioDePago: "efectivo", pagadoEn: "2026-12-05T14:00:00Z" })
        : undefined,
    );

    await cargar(fetchMock);
    fireEvent.click(screen.getByRole("button", { name: "Marcar como pagado" }));
    const dialogo = screen.getByRole("dialog");
    const medio = within(dialogo).getByLabelText("Medio") as HTMLSelectElement;
    expect(Array.from(medio.options).map((o) => o.text)).toEqual(["Elegí el medio", "Transferencia", "Efectivo", "Otro"]);

    // Sin medio no se manda nada.
    fireEvent.click(within(dialogo).getByRole("button", { name: "Marcar pagado" }));
    expect(within(dialogo).getByRole("alert")).toHaveTextContent("Elegí el medio: transferencia, efectivo u otro.");
    expect(posts(fetchMock)).toHaveLength(0);

    fireEvent.change(medio, { target: { value: "efectivo" } });
    fireEvent.click(within(dialogo).getByRole("button", { name: "Marcar pagado" }));

    expect(await screen.findByText("Pago registrado.")).toBeInTheDocument();
    expect(posts(fetchMock)[0][0]).toMatch(/\/pago\/registrar$/);
    expect(cuerpo(posts(fetchMock)[0])).toEqual({ medio: "efectivo" });
    expect(pago()).toHaveTextContent("MedioEfectivo");
    expect(screen.queryByRole("button", { name: "Marcar como pagado" })).not.toBeInTheDocument();
  });

  it("un pedido entregado antes de que se guardara el pago figura pagado y no se puede marcar", async () => {
    await cargar(stubApi(GESTION, { ...base, estado: "entregado", entregadoEn: "2026-12-05T14:00:00Z" }));

    expect(chipDePago("Pagado")).toBeInTheDocument();
    expect(screen.queryByText("Sin pagar")).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Marcar como pagado" })).not.toBeInTheDocument();
  });

  it("un cancelado sin pagar no se puede marcar como pagado", async () => {
    await cargar(stubApi(GESTION, { ...base, estado: "cancelado", canceladoEn: "2026-12-05T14:00:00Z", canceladoPor: "cliente" }));

    expect(pago()).toHaveTextContent("Sin pagar");
    expect(within(pago()).queryByRole("button")).not.toBeInTheDocument();
  });

  it('a_devolver ofrece "Marqué la devolución"', async () => {
    const fetchMock = stubApi(GESTION, aDevolver, (url, init) =>
      init?.method === "POST" ? json({ ...aDevolver, estadoDePago: "devuelto", devueltoEn: "2026-12-06T10:00:00Z" }) : undefined,
    );

    await cargar(fetchMock);

    expect(chipDePago("A devolver")).toBeInTheDocument();
    expect(pago()).toHaveTextContent('Devolvé el pago por transferencia y después tocá "Marqué la devolución".');
    fireEvent.click(screen.getByRole("button", { name: "Marqué la devolución" }));
    expect(screen.getByRole("dialog", { name: "¿Ya devolviste el pago?" })).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Sí, ya lo devolví" }));

    expect(await screen.findByText("Devolución registrada.")).toBeInTheDocument();
    expect(posts(fetchMock)[0][0]).toMatch(/\/pago\/devolucion$/);
    expect(chipDePago("Devuelto")).toBeInTheDocument();
    expect(pago()).not.toHaveTextContent("Devolvé el pago");
  });

  it("un pago en efectivo no se pide devolver por transferencia", async () => {
    await cargar(stubApi(GESTION, { ...aDevolver, medioDePago: "efectivo" }));

    expect(pago()).toHaveTextContent('Devolvé el pago y después tocá "Marqué la devolución".');
  });

  it.each([
    ["Confirmar pago", "Sí, confirmar el pago", informado, "pago_no_informado", "No hay un comprobante para revisar."],
    ["Marcar como pagado", "Marcar pagado", base, "pago_ya_registrado", "El pago de este pedido ya está registrado."],
    ["Marcar como pagado", "Marcar pagado", base, "pago_por_revisar", "Revisá el comprobante antes: confirmá o rechazá el pago."],
    ["Marqué la devolución", "Sí, ya lo devolví", aDevolver, "sin_devolucion_pendiente", "Este pedido no tiene una devolución pendiente."],
  ])("%s: con 409 muestra el mensaje del servidor y vuelve a pedir la ficha (%#)", async (abrir, confirmar, pedido, codigo, title) => {
    const fetchMock = stubApi(GESTION, pedido, (url, init) => (init?.method === "POST" ? json({ title, codigo }, 409) : undefined));

    await cargar(fetchMock);
    fireEvent.click(screen.getByRole("button", { name: abrir }));
    const medio = screen.queryByLabelText("Medio");
    if (medio) fireEvent.change(medio, { target: { value: "otro" } });
    fireEvent.click(screen.getByRole("button", { name: confirmar }));

    expect(await within(pago()).findByRole("alert")).toHaveTextContent(title);
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    await waitFor(() => expect(getsDeFicha(fetchMock)).toHaveLength(2));
  });

  it("con 403 avisa que el rol no permite gestionar los pagos", async () => {
    const fetchMock = stubApi(GESTION, informado, (url, init) => (init?.method === "POST" ? json({ title: "Prohibido" }, 403) : undefined));

    await cargar(fetchMock);
    fireEvent.click(screen.getByRole("button", { name: "Confirmar pago" }));
    fireEvent.click(screen.getByRole("button", { name: "Sí, confirmar el pago" }));

    expect(await within(pago()).findByRole("alert")).toHaveTextContent("Tu rol no permite gestionar los pagos de los pedidos.");
    expect(getsDeFicha(fetchMock)).toHaveLength(1);
  });

  it.each([
    ["informado", informado],
    ["sin pagar", base],
    ["a devolver", aDevolver],
  ])("sin pedidos.gestionar no hay acciones de pago (%s)", async (_, pedido) => {
    await cargar(stubApi(VER, pedido));

    expect(within(pago()).queryByRole("button")).not.toBeInTheDocument();
    expect(pago()).not.toHaveTextContent("Marqué la devolución");
    if (pedido === informado) expect(await screen.findByRole("link", { name: "Ver comprobante (PDF)" })).toBeInTheDocument();
  });

  it("sin conexión las acciones de pago quedan desactivadas", async () => {
    stubApi(GESTION, informado);
    render(
      <ConexionContext.Provider value="sin-servidor">
        <PedidoDetalle id="o1" />
      </ConexionContext.Provider>,
    );

    for (const name of ["Confirmar pago", "Rechazar comprobante"]) {
      const boton = await screen.findByRole("button", { name });
      expect(boton).toBeDisabled();
      expect(boton).toHaveAttribute("title", MOTIVO_SIN_CONEXION);
    }
  });

  it("con un diálogo abierto no se puede abrir otro", async () => {
    await cargar(stubApi(GESTION, informado));

    fireEvent.click(screen.getByRole("button", { name: "Confirmar pago" }));
    expect(screen.getByRole("button", { name: "Marcar entregado" })).toBeDisabled();
    fireEvent.click(screen.getByRole("button", { name: "Volver" }));

    fireEvent.click(screen.getByRole("button", { name: "Marcar entregado" }));
    expect(screen.getByRole("button", { name: "Confirmar pago" })).toBeDisabled();
    expect(screen.getAllByRole("dialog")).toHaveLength(1);
  });

  it.each([
    ["transferencia", pagado, "Transferencia bancaria"],
    ["efectivo", { ...pagado, medioDePago: "efectivo" } as PedidoPanel, "Efectivo"],
  ])('entregar un pagado por %s arranca con ese método', async (_, pedido, metodo) => {
    await cargar(stubApi(GESTION, pedido));

    fireEvent.click(screen.getByRole("button", { name: "Marcar entregado" }));
    expect(within(screen.getByRole("dialog")).getByRole("radio", { name: metodo })).toBeChecked();
  });

  it("entregar con el pago sin revisar avisa y vuelve a pedir la ficha", async () => {
    const fetchMock = stubApi(GESTION, informado, (url, init) =>
      init?.method === "POST"
        ? json({ title: "Revisá el comprobante antes: confirmá o rechazá el pago.", codigo: "pago_por_revisar" }, 409)
        : undefined,
    );

    await cargar(fetchMock);
    fireEvent.click(screen.getByRole("button", { name: "Marcar entregado" }));
    const dialogo = screen.getByRole("dialog");
    expect(within(dialogo).getAllByRole("radio").some((r) => (r as HTMLInputElement).checked)).toBe(false);
    fireEvent.click(within(dialogo).getByRole("radio", { name: "Efectivo" }));
    fireEvent.click(within(dialogo).getByRole("button", { name: "Cobrar y entregar" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("Revisá el comprobante antes: confirmá o rechazá el pago.");
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    await waitFor(() => expect(getsDeFicha(fetchMock)).toHaveLength(2));
  });

  it("cancelar un pagado avisa que el pago no se devuelve solo", async () => {
    await cargar(stubApi(GESTION, pagado));

    fireEvent.click(screen.getByRole("button", { name: "Cancelar pedido" }));
    expect(screen.getByRole("dialog")).toHaveTextContent(
      'El pago no se devuelve solo: devolvelo por transferencia y después tocá "Marqué la devolución".',
    );
  });

  it("cancelar uno sin pagar no habla de devolver", async () => {
    await cargar(stubApi(GESTION, base));

    fireEvent.click(screen.getByRole("button", { name: "Cancelar pedido" }));
    expect(screen.getByRole("dialog")).not.toHaveTextContent("devuelve");
  });

  it.each([
    ["informado", informado],
    ["pagado", pagado],
  ])("con el pago %s la reserva ya no vence", async (_, pedido) => {
    await cargar(stubApi(VER, pedido));

    expect(screen.getByRole("region", { name: "Fechas" })).not.toHaveTextContent("Reserva hasta");
  });
});
