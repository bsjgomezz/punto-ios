import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  // Referencia estable, como el `user` real del AuthProvider (los efectos dependen de [user]).
  return { getIdToken, user: { email: "a@b.com", getIdToken } };
});

vi.mock("next/navigation", () => ({ useRouter: () => ({ replace: vi.fn(), push: vi.fn() }) }));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user, signOut: vi.fn() }) }));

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
};

const VER = ["pedidos.ver"];
const GESTION = ["pedidos.ver", "pedidos.gestionar"];

const pesos = (monto: number) => formatearMonto(monto).replace(/\s/g, " ");
const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });

function me(permisos: string[]) {
  return { uid: "u", email: "a@b.com", emailVerificado: true, nombre: null, usuarioId: "id", rol: "Gestión", permisos };
}

type Extra = (url: string, init?: RequestInit) => Response | undefined;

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

afterEach(() => {
  cleanup();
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
