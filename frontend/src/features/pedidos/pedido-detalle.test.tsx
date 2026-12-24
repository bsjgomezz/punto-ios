import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { renderConservada } from "@/lib/pantalla-conservada.test-utils";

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
  celulares: [],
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
const GESTION = ["pedidos.ver", "pedidos.gestionar", "precios.definir"];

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

  it("al ir y volver sin internet, la ficha y el cobro a medio cargar siguen; el aviso viejo no", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    let caido = false;
    stubApi(GESTION, base, (url, init) => {
      if (caido) return json({ title: "x" }, 503);
      return init?.method === "POST" && url.endsWith("/pedidos/o1/estado") ? json({ ...base, estado: "preparado" }) : undefined;
    });
    const { irse, volver } = renderConservada(() => <PedidoDetalle id="o1" />);
    fireEvent.click(await screen.findByRole("button", { name: "Marcar preparado" }));
    await screen.findByText("Pedido marcado como preparado.");
    fireEvent.click(screen.getByRole("button", { name: "Marcar entregado" }));
    fireEvent.change(screen.getByLabelText("Monto cobrado"), { target: { value: "60.000" } });
    irse();
    caido = true;
    volver();
    await new Promise((r) => setTimeout(r, 20));
    expect(screen.getByLabelText("Monto cobrado")).toHaveValue("60.000");
    expect(screen.queryByText("Pedido marcado como preparado.")).not.toBeInTheDocument();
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

    // Se cobra otra cosa que el total: primero lo muestra, y cambiar el monto vuelve a preguntar.
    expect(within(otra).getByRole("alert")).toHaveTextContent(`El pedido es de ${pesos(65000)} y vas a cobrar ${pesos(60000.5)}.`);
    expect(posts(fetchMock)).toHaveLength(0);
    fireEvent.change(within(otra).getByLabelText("Monto cobrado"), { target: { value: "60.000,00" } });
    expect(within(otra).queryByRole("alert")).not.toBeInTheDocument();
    fireEvent.change(within(otra).getByLabelText("Monto cobrado"), { target: { value: "60.000,50" } });
    fireEvent.click(within(otra).getByRole("button", { name: "Cobrar y entregar" }));
    expect(posts(fetchMock)).toHaveLength(0);
    fireEvent.click(within(otra).getByRole("button", { name: `Sí, cobrar ${formatearMonto(60000.5)}` }));

    expect(await screen.findByText(/Pedido entregado/)).toBeInTheDocument();
    expect(cuerpo(posts(fetchMock)[0])).toEqual({ estado: "entregado", montoCobrado: 60000.5, metodoPago: "mercado_pago" });
    expect(screen.queryByRole("region", { name: "Acciones del pedido" })).not.toBeInTheDocument();
  });

  it("sin permiso de precios se entrega por el total, que se lee y no se cambia", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const respuestas = [
      () => json({ title: "El precio lo cambia Gestión.", codigo: "precio_no_permitido", precio: 70000 }, 403),
      () => json({ ...base, total: 70000, estado: "entregado", entregadoEn: "2026-12-06T10:00:00Z" }),
    ];
    let total = base.total;
    const fetchMock = stubApi(["pedidos.ver", "pedidos.gestionar"], base, (url, init) => {
      if (init?.method === "POST") return respuestas.shift()!();
      return /\/api\/v1\/pedidos\/o1$/.test(url) ? json({ ...base, total }) : undefined;
    });
    await cargar(fetchMock);
    const cobrar = () => {
      fireEvent.click(screen.getByRole("button", { name: "Marcar entregado" }));
      const dialogo = within(screen.getByRole("dialog"));
      const monto = dialogo.getByRole("group", { name: "Monto cobrado" }).textContent!.replace(/\s/g, " ");
      expect(dialogo.queryByLabelText("Monto cobrado", { selector: "input" })).not.toBeInTheDocument();
      fireEvent.click(dialogo.getByRole("radio", { name: "Efectivo" }));
      fireEvent.click(dialogo.getByRole("button", { name: "Cobrar y entregar" }));
      return monto;
    };

    total = 70000;
    expect(cobrar()).toContain(`${pesos(65000)}Es el total del pedido. El precio lo cambia Gestión.`);
    // El total cambió con la ficha abierta: se dice cuál es y se vuelve a leer.
    expect(await screen.findByRole("alert")).toHaveTextContent(`El precio que corresponde es ${pesos(70000)}.`);
    await waitFor(() => expect(screen.getByRole("button", { name: "Marcar entregado" })).toBeEnabled());
    expect(cobrar()).toContain(pesos(70000));
    expect(await screen.findByText(/Pedido entregado/)).toBeInTheDocument();
    expect(posts(fetchMock).map((p) => cuerpo(p).montoCobrado)).toEqual([65000, 70000]);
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

    fireEvent.change(within(dialogo).getByLabelText("Motivo"), { target: { value: " no " } });
    fireEvent.click(within(dialogo).getByRole("button", { name: "Sí, rechazar el comprobante" }));
    expect(within(dialogo).getByRole("alert")).toHaveTextContent("Escribí el motivo del rechazo (entre 3 y 200 caracteres).");
    expect(posts(fetchMock)).toHaveLength(0);

    fireEvent.change(within(dialogo).getByLabelText("Motivo"), { target: { value: "  No se ve el monto " } });
    fireEvent.click(within(dialogo).getByRole("button", { name: "Sí, rechazar el comprobante" }));

    expect(await screen.findByText(/^Comprobante rechazado: el cliente puede subir otro hasta el /)).toBeInTheDocument();
    expect(posts(fetchMock)[0][0]).toMatch(/\/pago\/rechazar$/);
    expect(cuerpo(posts(fetchMock)[0])).toEqual({ comprobanteId: "c1", motivo: "No se ve el monto" });
    expect(chipDePago("Comprobante rechazado")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Marcar como pagado" })).toBeInTheDocument();
  });

  /** Rechaza el comprobante de `pedido`; el backend devuelve la ficha rechazada con `cambios`. */
  async function rechazar(pedido: PedidoPanel, cambios: Partial<PedidoPanel> = {}) {
    const fetchMock = stubApi(GESTION, pedido, (url, init) =>
      init?.method === "POST"
        ? json({
            ...pedido,
            estadoDePago: "rechazado",
            comprobantes: [comprobante("c1", { estado: "rechazado", motivoRechazo: "No se ve el monto." })],
            ...cambios,
          })
        : undefined,
    );
    await cargar(fetchMock);
    fireEvent.click(screen.getByRole("button", { name: "Rechazar comprobante" }));
    const dialogo = screen.getByRole("dialog");
    const texto = dialogo.textContent;
    fireEvent.change(within(dialogo).getByLabelText("Motivo"), { target: { value: "No se ve el monto." } });
    fireEvent.click(within(dialogo).getByRole("button", { name: "Sí, rechazar el comprobante" }));
    return texto;
  }

  it("rechazar un pendiente avisa las 2 horas, dice hasta cuándo puede subir otro y ofrece avisarle por WhatsApp", async () => {
    const texto = await rechazar({ ...informado, venceEn: haceUnaHora() }, { venceEn: "2026-12-22T17:30:00Z" });

    expect(texto).toContain("Va a tener por lo menos 2 horas para subir otro.");
    expect(
      await screen.findByText("Comprobante rechazado: el cliente puede subir otro hasta el 22 de dic de 2026, 14:30."),
    ).toBeInTheDocument();
    const link = screen.getByRole("link", { name: "Avisarle por WhatsApp" });
    const mensaje = new URL(link.getAttribute("href")!).searchParams.get("text")!;
    expect(mensaje).toContain("no pudimos confirmar el comprobante: No se ve el monto. Podés subir otro hasta el 22 de dic de 2026, 14:30");
  });

  it("un pedido preparado no vence: rechazar no habla de plazos", async () => {
    const texto = await rechazar({ ...informado, estado: "preparado", venceEn: haceUnaHora() });

    expect(texto).not.toContain("2 horas");
    expect(await screen.findByText("Comprobante rechazado: el cliente puede subir otro.")).toBeInTheDocument();
    const mensaje = new URL(screen.getByRole("link", { name: "Avisarle por WhatsApp" }).getAttribute("href")!).searchParams.get("text")!;
    expect(mensaje).not.toContain("hasta el");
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

describe("PedidoDetalle: iPhones", () => {
  const iphone = (cambios: Partial<PedidoPanel["celulares"][number]> = {}): PedidoPanel["celulares"][number] => ({
    celularId: "c1",
    marca: "Apple",
    modelo: "iPhone 13",
    almacenamiento: "128 GB",
    color: "Azul",
    tieneFoto: true,
    precio: 850000,
    ...cambios,
  });
  const segundo = iphone({ celularId: "c2", modelo: "iPhone 12", almacenamiento: "64 GB", color: null, tieneFoto: false, precio: 600000 });
  const funda = { ...base.items[0], cantidad: 1, subtotal: 25000 };
  const conIphone: PedidoPanel = { ...base, total: 875000, cantidadDeUnidades: 2, items: [funda], celulares: [iphone()] };
  const conDos: PedidoPanel = { ...conIphone, total: 1475000, cantidadDeUnidades: 3, celulares: [iphone(), segundo] };
  /** Una API anterior a la compra de iPhones no manda `celulares`. */
  const deAntes: Partial<PedidoPanel> = { ...base };
  delete deAntes.celulares;

  const GARANTIA = "Garantía de iPhone 13 128 GB Azul";
  const GARANTIA_2 = "Garantía de iPhone 12 64 GB";
  const NO_RESERVADO = "El iPhone 13 128 GB Azul ya no está reservado para este pedido. Revisá su ficha.";
  const entregado = (pedido: PedidoPanel) => json({ ...pedido, estado: "entregado", entregadoEn: "2026-12-06T10:00:00Z" });
  const fotos = (fetchMock: ReturnType<typeof stubApi>) => fetchMock.mock.calls.filter(([url]) => url.endsWith("/foto"));

  /** Atiende la foto y, con `estado`, el cambio de estado. */
  const responder =
    (estado?: () => Response | Promise<Response>): Extra =>
    (url, init) => {
      if (url.endsWith("/foto")) return new Response("x");
      return init?.method === "POST" ? estado?.() : undefined;
    };

  const abrirEntrega = () => {
    fireEvent.click(screen.getByRole("button", { name: "Marcar entregado" }));
    return screen.getByRole("dialog");
  };
  const elegir = (etiqueta: string, value: string) => fireEvent.change(screen.getByLabelText(etiqueta), { target: { value } });
  const cobrar = () => fireEvent.click(screen.getByRole("button", { name: "Cobrar y entregar" }));

  beforeEach(() => {
    mocks.getIdToken.mockResolvedValue("t");
  });

  it("los ítems muestran primero el iPhone, con foto, enlace a su ficha, precio y subtotal", async () => {
    const fetchMock = stubApi([...VER, "celulares.ver"], conIphone, responder());

    await cargar(fetchMock);

    const filas = within(screen.getByRole("region", { name: "Ítems del pedido" })).getAllByRole("row");
    expect(filas).toHaveLength(4);
    expect(await within(filas[1]).findByRole("link", { name: /iPhone 13/ })).toHaveAttribute("href", "/celulares/c1");
    expect(within(filas[1]).getByRole("rowheader")).toHaveTextContent("128 GB · Azul");
    expect(within(filas[1]).getAllByRole("cell").map((c) => c.textContent!.replace(/\s/g, " "))).toEqual([
      pesos(850000),
      "1",
      pesos(850000),
    ]);
    await waitFor(() => expect(filas[1].querySelector("img")).toHaveAttribute("src", "blob:comprobante"));
    const [url, init] = fotos(fetchMock)[0];
    expect(url).toMatch(/\/api\/v1\/pedidos\/o1\/celulares\/c1\/foto$/);
    expect(init?.headers).toMatchObject({ Authorization: "Bearer t" });
    expect(filas[2]).toHaveTextContent("Funda de silicona MagSafe");
    expect(filas[3]).toHaveTextContent(pesos(875000));
  });

  it("sin celulares.ver el iPhone no es un enlace", async () => {
    await cargar(stubApi(GESTION, conIphone, responder()));

    const fila = screen.getAllByRole("row")[1];
    expect(fila).toHaveTextContent("iPhone 13");
    expect(within(fila).queryByRole("link")).not.toBeInTheDocument();
  });

  it("un iPhone sin foto no la pide", async () => {
    const fetchMock = stubApi(GESTION, { ...conIphone, celulares: [segundo] }, responder());

    await cargar(fetchMock);

    expect(screen.getAllByRole("row")[1]).toHaveTextContent("iPhone 12");
    expect(fotos(fetchMock)).toHaveLength(0);
  });

  it("entregar un pedido con un iPhone pide su garantía y la manda", async () => {
    const fetchMock = stubApi(GESTION, conIphone, responder(() => entregado(conIphone)));
    await cargar(fetchMock);

    const dialogo = abrirEntrega();
    expect(dialogo).toHaveTextContent(
      "Registra la venta, descuenta el stock, marca vendidos los iPhones y anota el cobro en la caja.",
    );
    const garantia = screen.getByLabelText<HTMLSelectElement>(GARANTIA);
    expect(garantia).toHaveValue("");
    expect(Array.from(garantia.options).map((o) => [o.value, o.text])).toEqual([
      ["", "Elegí la garantía"],
      ["sin_garantia", "Sin garantía"],
      ["15_dias", "15 días"],
      ["30_dias", "30 días"],
      ["45_dias", "45 días"],
      ["60_dias", "60 días"],
    ]);

    fireEvent.click(screen.getByLabelText("Efectivo"));
    cobrar();
    expect(screen.getByRole("alert")).toHaveTextContent("Elegí la garantía de cada iPhone.");
    expect(garantia).toHaveAttribute("aria-invalid", "true");
    expect(posts(fetchMock)).toHaveLength(0);

    elegir(GARANTIA, "30_dias");
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
    expect(garantia).not.toHaveAttribute("aria-invalid");
    cobrar();

    expect(await screen.findByText(/Pedido entregado/)).toBeInTheDocument();
    expect(posts(fetchMock)).toHaveLength(1);
    expect(cuerpo(posts(fetchMock)[0])).toEqual({
      estado: "entregado",
      montoCobrado: 875000,
      metodoPago: "efectivo",
      garantias: [{ celularId: "c1", garantia: "30_dias" }],
    });
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
  });

  it("con dos iPhones no entrega hasta elegir las dos garantías y manda cada una con su iPhone", async () => {
    const fetchMock = stubApi(GESTION, conDos, responder(() => entregado(conDos)));
    await cargar(fetchMock);
    abrirEntrega();
    fireEvent.click(screen.getByLabelText("Efectivo"));

    elegir(GARANTIA_2, "sin_garantia");
    cobrar();
    expect(screen.getByRole("alert")).toHaveTextContent("Elegí la garantía de cada iPhone.");
    expect(screen.getByLabelText(GARANTIA)).toHaveAttribute("aria-invalid", "true");
    expect(screen.getByLabelText(GARANTIA_2)).not.toHaveAttribute("aria-invalid");

    // Volver a "Elegí la garantía" también cuenta como que falta.
    elegir(GARANTIA, "60_dias");
    elegir(GARANTIA_2, "");
    cobrar();
    expect(screen.getByRole("alert")).toHaveTextContent("Elegí la garantía de cada iPhone.");
    expect(posts(fetchMock)).toHaveLength(0);

    elegir(GARANTIA_2, "sin_garantia");
    cobrar();
    await screen.findByText(/Pedido entregado/);
    expect(cuerpo(posts(fetchMock)[0]).garantias).toEqual([
      { celularId: "c1", garantia: "60_dias" },
      { celularId: "c2", garantia: "sin_garantia" },
    ]);
  });

  it("dos iPhones iguales llevan el mismo número en los ítems y en su garantía; el distinto no lleva", async () => {
    const pedido = { ...conDos, celulares: [iphone(), segundo, iphone({ celularId: "c3", tieneFoto: false })] };
    const fetchMock = stubApi([...GESTION, "celulares.ver"], pedido, responder(() => entregado(pedido)));
    await cargar(fetchMock);

    const filas = screen.getAllByRole("row");
    expect(await within(filas[1]).findByRole("link", { name: /^iPhone 13 \(1\)/ })).toHaveAttribute("href", "/celulares/c1");
    expect(within(filas[2]).getByRole("link", { name: /^iPhone 12\s*64 GB$/ })).toHaveAttribute("href", "/celulares/c2");
    expect(within(filas[3]).getByRole("link", { name: /^iPhone 13 \(2\)/ })).toHaveAttribute("href", "/celulares/c3");

    abrirEntrega();
    fireEvent.click(screen.getByLabelText("Efectivo"));
    elegir(`${GARANTIA} (1)`, "30_dias");
    elegir(GARANTIA_2, "sin_garantia");
    elegir(`${GARANTIA} (2)`, "60_dias");
    cobrar();
    await screen.findByText(/Pedido entregado/);
    expect(cuerpo(posts(fetchMock)[0]).garantias).toEqual([
      { celularId: "c1", garantia: "30_dias" },
      { celularId: "c2", garantia: "sin_garantia" },
      { celularId: "c3", garantia: "60_dias" },
    ]);
  });

  it("el mismo modelo en otro color no lleva número", async () => {
    const negro = iphone({ celularId: "c3", color: "Negro", tieneFoto: false });
    await cargar(stubApi(GESTION, { ...conDos, celulares: [iphone(), negro] }, responder()));

    expect(screen.getByRole("region", { name: "Ítems del pedido" })).not.toHaveTextContent(/\(\d\)/);
    abrirEntrega();
    expect(screen.getByLabelText(GARANTIA)).toBeInTheDocument();
    expect(screen.getByLabelText("Garantía de iPhone 13 128 GB Negro")).toBeInTheDocument();
  });

  it("al volver a abrir el diálogo las garantías arrancan sin elegir", async () => {
    const fetchMock = stubApi(GESTION, conIphone, responder());
    await cargar(fetchMock);

    abrirEntrega();
    elegir(GARANTIA, "60_dias");
    fireEvent.click(screen.getByRole("button", { name: "Volver" }));
    abrirEntrega();

    expect(screen.getByLabelText(GARANTIA)).toHaveValue("");
    fireEvent.click(screen.getByLabelText("Efectivo"));
    cobrar();
    expect(screen.getByRole("alert")).toHaveTextContent("Elegí la garantía de cada iPhone.");
    expect(posts(fetchMock)).toHaveLength(0);
  });

  it.each([
    ["sin iPhones", base],
    ["sin celulares en la respuesta (una API anterior)", deAntes as PedidoPanel],
  ])("un pedido %s no pide garantía ni la manda", async (_, pedido) => {
    const fetchMock = stubApi(GESTION, pedido, responder(() => entregado(pedido)));
    await cargar(fetchMock);
    expect(screen.getAllByRole("row")).toHaveLength(4);

    const dialogo = abrirEntrega();
    expect(dialogo).toHaveTextContent("Registra la venta, descuenta el stock y anota el cobro en la caja.");
    expect(dialogo).not.toHaveTextContent(/iPhone|garantía/i);
    fireEvent.click(screen.getByLabelText("Efectivo"));
    cobrar();

    await screen.findByText(/Pedido entregado/);
    expect(cuerpo(posts(fetchMock)[0])).toStrictEqual({ estado: "entregado", montoCobrado: 65000, metodoPago: "efectivo" });
  });

  it("mientras se registra no se puede mandar de nuevo", async () => {
    let responderEstado = () => {};
    const fetchMock = stubApi(
      GESTION,
      conIphone,
      responder(() => new Promise<Response>((resolver) => (responderEstado = () => resolver(entregado(conIphone))))),
    );
    await cargar(fetchMock);
    abrirEntrega();
    fireEvent.click(screen.getByLabelText("Efectivo"));
    elegir(GARANTIA, "30_dias");

    cobrar();
    cobrar();
    await waitFor(() => expect(posts(fetchMock)).toHaveLength(1));
    expect(screen.getByRole("button", { name: "Cobrar y entregar" })).toBeDisabled();
    expect(screen.getByLabelText(GARANTIA)).toBeDisabled();
    fireEvent.keyDown(document, { key: "Escape" });
    expect(screen.getByRole("dialog")).toBeInTheDocument();
    cobrar();
    responderEstado();

    await screen.findByText(/Pedido entregado/);
    expect(posts(fetchMock)).toHaveLength(1);
  });

  it.each([
    [
      "garantia_requerida",
      409,
      "Elegí la garantía de cada iPhone para entregar el pedido. Si no ves la opción, actualizá la página.",
    ],
    ["garantia_invalida", 400, "Elegí la garantía: sin garantía, 15, 30, 45 o 60 días."],
  ])("%s no cierra el diálogo: se corrige y se reintenta sin volver a cargar nada", async (codigo, status, title) => {
    let respuesta = json({ title, codigo }, status);
    const fetchMock = stubApi(GESTION, conIphone, responder(() => respuesta));
    await cargar(fetchMock);
    const dialogo = abrirEntrega();
    fireEvent.change(screen.getByLabelText("Monto cobrado"), { target: { value: "870.000" } });
    fireEvent.click(screen.getByLabelText("Mercado Pago"));
    elegir(GARANTIA, "15_dias");
    cobrar();
    const confirmar = () => fireEvent.click(screen.getByRole("button", { name: `Sí, cobrar ${formatearMonto(870000)}` }));
    confirmar();

    await waitFor(() => expect(within(dialogo).getByRole("alert")).toHaveTextContent(title));
    expect(screen.queryByText(/Pedido entregado/)).not.toBeInTheDocument();
    expect(getsDeFicha(fetchMock)).toHaveLength(1);
    expect(screen.getByLabelText("Monto cobrado")).toHaveValue("870.000");
    expect(screen.getByLabelText("Mercado Pago")).toBeChecked();
    expect(screen.getByLabelText(GARANTIA)).toHaveValue("15_dias");

    respuesta = entregado(conIphone);
    elegir(GARANTIA, "30_dias");
    confirmar();
    await screen.findByText(/Pedido entregado/);
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
    expect(posts(fetchMock)).toHaveLength(2);
    expect(cuerpo(posts(fetchMock)[1])).toEqual({
      estado: "entregado",
      montoCobrado: 870000,
      metodoPago: "mercado_pago",
      garantias: [{ celularId: "c1", garantia: "30_dias" }],
    });
  });

  it("celular_no_reservado cierra el diálogo, muestra el aviso y relee la ficha", async () => {
    const fetchMock = stubApi(
      GESTION,
      conIphone,
      responder(() => json({ title: NO_RESERVADO, codigo: "celular_no_reservado" }, 409)),
    );
    await cargar(fetchMock);
    abrirEntrega();
    fireEvent.click(screen.getByLabelText("Efectivo"));
    elegir(GARANTIA, "30_dias");
    cobrar();

    expect(await screen.findByRole("alert")).toHaveTextContent(NO_RESERVADO);
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    expect(screen.queryByText(/Pedido entregado/)).not.toBeInTheDocument();
    await waitFor(() => expect(getsDeFicha(fetchMock)).toHaveLength(2));
    expect(screen.getByRole("alert")).toHaveTextContent(NO_RESERVADO);
  });

  it.each([
    [1, conIphone, "El iPhone queda oculto, fuera de la tienda, hasta que lo vuelvas a publicar desde su ficha."],
    [2, conDos, "Los iPhones quedan ocultos, fuera de la tienda, hasta que los vuelvas a publicar desde sus fichas."],
  ])("cancelar avisa que el iPhone queda oculto (%i)", async (_, pedido, aviso) => {
    await cargar(stubApi(GESTION, pedido, responder()));

    fireEvent.click(screen.getByRole("button", { name: "Cancelar pedido" }));

    const dialogo = screen.getByRole("dialog");
    expect(dialogo).toHaveTextContent("Se libera el stock reservado y no se puede deshacer.");
    expect(within(dialogo).getByText(aviso)).toBeInTheDocument();
  });

  it("cancelar un pedido sin iPhones no habla de iPhones", async () => {
    await cargar(stubApi(GESTION, base));

    fireEvent.click(screen.getByRole("button", { name: "Cancelar pedido" }));
    expect(screen.getByRole("dialog")).not.toHaveTextContent("iPhone");
  });
});

describe("PedidoDetalle: un iPhone que nadie apartó de nuevo", () => {
  type Situacion = "en_venta" | "no_disponible" | null;
  const equipo = (celularId: string, situacion?: Situacion, color = "Azul"): PedidoPanel["celulares"][number] => ({
    celularId,
    marca: "Apple",
    modelo: "iPhone 13",
    almacenamiento: "128 GB",
    color,
    tieneFoto: false,
    precio: 850000,
    situacion,
  });
  const con = (pedido: PedidoPanel, ...celulares: PedidoPanel["celulares"]): PedidoPanel => ({
    ...pedido,
    celulares,
    celularesLiberadosEn: "2026-12-08T15:00:00Z",
  });
  const acciones = () =>
    within(screen.getByRole("region", { name: "Acciones del pedido" }))
      .getAllByRole("button")
      .map((b) => b.textContent);

  it("sin revisar y en venta: lo dice arriba, no ofrece preparar ni entregar y deja revisar el pago", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    await cargar(stubApi(GESTION, con(informado, equipo("i1", "en_venta"))));

    const aviso = screen.getByRole("note");
    expect(aviso).toHaveTextContent("A revisar: el iPhone volvió a la venta");
    expect(aviso).toHaveTextContent("si sigue en venta, se aparta de nuevo para este pedido");
    expect(acciones()).toEqual(["Cancelar pedido"]);
    fireEvent.click(screen.getByRole("button", { name: "Confirmar pago" }));
    expect(screen.getByRole("dialog")).toHaveTextContent("se aparta de nuevo para este pedido si sigue en venta");
  });

  it("sin revisar y ya de otro: avisa antes de confirmar y al confirmar queda pagado con el iPhone que falta", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(GESTION, con(informado, equipo("i1", "no_disponible")), (url) =>
      url.endsWith("/pago/confirmar") ? json(con(pagado, equipo("i1", "no_disponible"))) : undefined,
    );
    await cargar(fetchMock);

    expect(screen.getByRole("note")).toHaveTextContent("Ese iPhone ya no está disponible. Si la plata entró, confirmá el pago igual");
    fireEvent.click(screen.getByRole("button", { name: "Confirmar pago" }));
    expect(screen.getByRole("dialog")).toHaveTextContent("vas a tener que ofrecerle otro o devolverle la plata");
    fireEvent.click(screen.getByRole("button", { name: "Sí, confirmar el pago" }));

    expect(await screen.findByText("Pago confirmado.")).toBeInTheDocument();
    expect(screen.getByRole("note")).toHaveTextContent(
      "Ese iPhone ya no está disponible. Ofrecele otro o cancelá el pedido y devolvele la plata.",
    );
    expect(acciones()).toEqual(["Cancelar pedido"]);
    // Cancelar no oculta un equipo que es de otro.
    fireEvent.click(screen.getByRole("button", { name: "Cancelar pedido" }));
    expect(screen.getByRole("dialog")).not.toHaveTextContent("oculto");
    expect(screen.getByRole("dialog")).toHaveTextContent("El pago no se devuelve solo");
  });

  it("al rechazar uno que ya no está no promete que puede subir otro, ni en la pantalla ni por WhatsApp", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const rechazado: PedidoPanel = {
      ...informado,
      estadoDePago: "rechazado",
      comprobantes: [comprobante("c1", { estado: "rechazado", motivoRechazo: "No se lee" })],
    };
    await cargar(
      stubApi(GESTION, con(informado, equipo("i1", "no_disponible")), (url) =>
        url.endsWith("/pago/rechazar") ? json(con(rechazado, equipo("i1", "no_disponible"))) : undefined,
      ),
    );

    fireEvent.click(screen.getByRole("button", { name: "Rechazar comprobante" }));
    expect(screen.getByRole("dialog")).toHaveTextContent("no va a poder subir otro");
    expect(screen.getByRole("dialog")).not.toHaveTextContent("2 horas");
    fireEvent.change(screen.getByLabelText("Motivo"), { target: { value: "No se lee" } });
    fireEvent.click(screen.getByRole("button", { name: "Sí, rechazar el comprobante" }));

    expect(await screen.findByText("Comprobante rechazado. El cliente no puede subir otro.")).toBeInTheDocument();
    expect(screen.getByRole("note")).toHaveTextContent("El cliente no puede subir otro comprobante.");
    const mensaje = decodeURIComponent(screen.getByRole("link", { name: "Avisarle por WhatsApp" }).getAttribute("href")!);
    expect(mensaje).toContain("El iPhone ya no está disponible, así que no hagas otra transferencia.");
    expect(mensaje).not.toContain("subir otro");
  });

  it("con dos iPhones dice cuál falta", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    await cargar(stubApi(GESTION, con(pagado, equipo("i1", null), equipo("i2", "no_disponible", "Negro"))));
    expect(screen.getByRole("note")).toHaveTextContent("El iPhone 13 128 GB Negro ya no está disponible.");
  });

  it("con todo apartado, o con un servidor anterior, la ficha queda como siempre", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    await cargar(stubApi(GESTION, { ...pagado, celulares: [equipo("i1")] }));
    expect(screen.queryByRole("note")).not.toBeInTheDocument();
    expect(acciones()).toEqual(["Marcar preparado", "Marcar entregado", "Cancelar pedido"]);
  });
});

describe("PedidoDetalle: sin respuesta del servidor", () => {
  const SIN_RESPUESTA = "No sabemos si llegó a guardarse. Tocá de nuevo el botón para reintentar: no se guarda dos veces.";
  const conIphone: PedidoPanel = {
    ...base,
    celulares: [
      { celularId: "c1", marca: "Apple", modelo: "iPhone 13", almacenamiento: "128 GB", color: "Azul", tieneFoto: false, precio: 850000 },
    ],
  };
  const entregado: PedidoPanel = { ...conIphone, estado: "entregado", entregadoEn: "2026-12-06T10:00:00Z" };
  const cancelado: PedidoPanel = { ...base, estado: "cancelado", canceladoEn: "2026-12-06T10:00:00Z", canceladoPor: "local" };
  const rechazado: PedidoPanel = {
    ...informado,
    estadoDePago: "rechazado",
    comprobantes: [comprobante("c1", { estado: "rechazado", motivoRechazo: "No se ve" })],
  };
  const FALLAS: [string, () => Response | Promise<Response>][] = [
    ["se corta la red", () => Promise.reject(new TypeError("Failed to fetch"))],
    ["responde 500", () => json({ title: "An error occurred while processing your request." }, 500)],
  ];
  const cambio = (codigo: string) => () => json({ title: "Ya no se puede.", codigo }, 409);

  /** Cada POST consume una respuesta. La ficha es `antes` hasta el segundo POST y `despues` desde ahí. */
  async function abrirFicha(antes: PedidoPanel, respuestas: (() => Response | Promise<Response>)[], despues = antes) {
    let enviados = 0;
    const fetchMock = stubApi(GESTION, antes, (url, init) => {
      if (init?.method === "POST") return respuestas[enviados++]();
      return enviados > 1 && /\/pedidos\/o1$/.test(url) ? json(despues) : undefined;
    });
    await cargar(fetchMock);
    return fetchMock;
  }

  const tocar = (name: string) => fireEvent.click(screen.getByRole("button", { name }));
  const dialogo = () => screen.getByRole("dialog");
  const estado = (texto: string) => screen.findByText(texto, { selector: ".pedido-estado" });

  async function entregarSinRespuesta() {
    tocar("Marcar entregado");
    fireEvent.click(screen.getByLabelText("Efectivo"));
    fireEvent.change(screen.getByLabelText("Garantía de iPhone 13 128 GB Azul"), { target: { value: "30_dias" } });
    tocar("Cobrar y entregar");
    expect(await within(dialogo()).findByRole("alert")).toHaveTextContent(SIN_RESPUESTA);
  }

  beforeEach(() => {
    mocks.getIdToken.mockResolvedValue("t");
  });

  it.each(FALLAS)("al entregar, si %s el diálogo queda con lo elegido y se puede reintentar", async (_, falla) => {
    const fetchMock = await abrirFicha(conIphone, [falla, () => json(entregado)]);
    await entregarSinRespuesta();

    expect(screen.getByLabelText("Garantía de iPhone 13 128 GB Azul")).toHaveValue("30_dias");
    expect(screen.getByLabelText("Efectivo")).toBeChecked();
    tocar("Cobrar y entregar");

    expect(await screen.findByText(/^Pedido entregado/)).toBeInTheDocument();
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    const [primero, segundo] = posts(fetchMock).map(cuerpo);
    expect(segundo).toEqual(primero);
  });

  it("si la entrega ya se había hecho, al reintentar muestra el pedido entregado y ningún error", async () => {
    await abrirFicha(conIphone, [FALLAS[0][1], cambio("transicion_invalida")], entregado);
    await entregarSinRespuesta();
    tocar("Cobrar y entregar");

    expect(await estado("Entregado")).toBeInTheDocument();
    expect(screen.getByText("El pedido ya había quedado entregado. No se guardó dos veces.")).toBeInTheDocument();
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
  });

  it("si al reintentar el pedido quedó en otro estado, avisa que cambió", async () => {
    await abrirFicha(conIphone, [FALLAS[0][1], cambio("transicion_invalida")], cancelado);
    await entregarSinRespuesta();
    tocar("Cobrar y entregar");

    expect(await estado("Cancelado")).toBeInTheDocument();
    expect(screen.getByRole("alert")).toHaveTextContent("Ese cambio ya no es posible: el pedido cambió mientras tanto.");
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
  });

  it("si tampoco se puede leer cómo quedó, el diálogo sigue abierto", async () => {
    let enviados = 0;
    const fetchMock = stubApi(GESTION, conIphone, (url, init) => {
      if (init?.method === "POST") return enviados++ === 0 ? FALLAS[0][1]() : cambio("transicion_invalida")();
      return enviados > 1 && /\/pedidos\/o1$/.test(url) ? json({}, 500) : undefined;
    });
    await cargar(fetchMock);
    await entregarSinRespuesta();
    tocar("Cobrar y entregar");

    await waitFor(() => expect(getsDeFicha(fetchMock)).toHaveLength(2));
    expect(await within(dialogo()).findByRole("alert")).toHaveTextContent(SIN_RESPUESTA);
    expect(screen.getByLabelText("Garantía de iPhone 13 128 GB Azul")).toHaveValue("30_dias");
  });

  it.each(FALLAS)("al cancelar, si %s no se pierde el motivo; si ya estaba cancelado lo muestra", async (_, falla) => {
    await abrirFicha(base, [falla, cambio("transicion_invalida")], cancelado);
    tocar("Cancelar pedido");
    fireEvent.change(screen.getByLabelText("Motivo"), { target: { value: "Sin stock" } });
    tocar("Sí, cancelar pedido");

    expect(await within(dialogo()).findByRole("alert")).toHaveTextContent(SIN_RESPUESTA);
    expect(screen.getByLabelText("Motivo")).toHaveValue("Sin stock");
    expect(screen.getByLabelText("Motivo")).not.toHaveAttribute("aria-invalid");
    tocar("Sí, cancelar pedido");

    expect(await estado("Cancelado")).toBeInTheDocument();
    expect(screen.getByText("El pedido ya había quedado cancelado. No se guardó dos veces.")).toBeInTheDocument();
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
  });

  const escribirMotivo = () => fireEvent.change(screen.getByLabelText("Motivo"), { target: { value: "No se ve" } });
  const elegirMedio = () => fireEvent.change(screen.getByLabelText("Medio"), { target: { value: "efectivo" } });
  const nada = () => undefined;

  it.each([
    ["confirmar el pago", informado, "Confirmar pago", nada, "Sí, confirmar el pago", "pago_no_informado", pagado, "El pago ya había quedado confirmado."],
    ["rechazar", informado, "Rechazar comprobante", escribirMotivo, "Sí, rechazar el comprobante", "pago_no_informado", rechazado, "El comprobante ya había quedado rechazado."],
    ["registrar un pago", base, "Marcar como pagado", elegirMedio, "Marcar pagado", "pago_ya_registrado", { ...base, estadoDePago: "pagado", medioDePago: "efectivo" } as PedidoPanel, "El pago ya había quedado registrado."],
    ["anotar la devolución", aDevolver, "Marqué la devolución", nada, "Sí, ya lo devolví", "sin_devolucion_pendiente", { ...aDevolver, estadoDePago: "devuelto" } as PedidoPanel, "La devolución ya había quedado registrada."],
  ])("al %s queda el diálogo con el error y al reintentar muestra lo que ya se guardó", async (_, antes, abrir, completar, confirmar, codigo, despues, mensaje) => {
    await abrirFicha(antes, [FALLAS[0][1], cambio(codigo)], despues);
    tocar(abrir);
    completar();
    tocar(confirmar);
    expect(await within(dialogo()).findByRole("alert")).toHaveTextContent(SIN_RESPUESTA);
    tocar(confirmar);

    expect(await screen.findByText(`${mensaje} No se guardó dos veces.`)).toBeInTheDocument();
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
  });

  it("marcar preparado no tiene diálogo: avisa abajo y al reintentar muestra que ya estaba", async () => {
    const preparado: PedidoPanel = { ...base, estado: "preparado", preparadoEn: "2026-12-06T10:00:00Z" };
    await abrirFicha(base, [FALLAS[0][1], cambio("transicion_invalida")], preparado);
    tocar("Marcar preparado");
    expect(await screen.findByRole("alert")).toHaveTextContent(SIN_RESPUESTA);
    tocar("Marcar preparado");

    expect(await estado("Preparado")).toBeInTheDocument();
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
  });
});
