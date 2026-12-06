import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { API_BASE_URL } from "@/lib/api/config";
import type { PedidoDto, PedidoResumenDto } from "@/features/tienda/carrito/api";
import { descripcionDeEstado, PestanaCompras } from "./pestana-compras";

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });

type Manejador = (init?: RequestInit) => Response | Promise<Response>;

function stubServidor(rutas: Record<string, Manejador>) {
  const fetchMock = vi.fn(async (url: string, init?: RequestInit) => {
    const clave = `${init?.method ?? "GET"} ${url.replace(API_BASE_URL, "")}`;
    const manejador = rutas[clave];
    return manejador ? manejador(init) : json({ title: "sin stub" }, 500);
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

const resumen = (cambios: Partial<PedidoResumenDto> = {}): PedidoResumenDto => ({
  id: "p12",
  numero: "PED-000012",
  estado: "pendiente",
  entrega: "retiro",
  total: 50000,
  cantidadDeUnidades: 2,
  creadoEn: "2026-12-05T15:00:00Z",
  venceEn: "2026-12-07T15:00:00Z",
  ...cambios,
});

const pedido = (cambios: Partial<PedidoDto> = {}): PedidoDto => ({
  ...resumen(),
  direccion: null,
  nota: "Lo paso a buscar el viernes",
  items: [
    {
      varianteId: "v2",
      productoId: "a1",
      productoNombre: "Funda de silicona MagSafe",
      varianteNombre: "iPhone 15 · Lila",
      precioUnitario: 25000,
      cantidad: 2,
      subtotal: 50000,
    },
  ],
  preparadoEn: null,
  entregadoEn: null,
  canceladoEn: null,
  canceladoPor: null,
  motivoCancelacion: null,
  ...cambios,
});

const pagina = (items: PedidoResumenDto[], page = 1, totalPages = 1) =>
  json({ items, page, pageSize: 20, totalCount: items.length, totalPages });

const obtenerToken = () => Promise.resolve("token-ana");

beforeEach(() => {
  vi.stubEnv("NEXT_PUBLIC_WHATSAPP_NUMERO", "5493498522613");
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.unstubAllEnvs();
});

describe("PestanaCompras", () => {
  it("lista los pedidos con número, fecha, estado, entrega y total", async () => {
    const fetchMock = stubServidor({
      "GET /api/v1/mi-cuenta/pedidos?page=1": () =>
        pagina([
          resumen(),
          resumen({ id: "p9", numero: "PED-000009", estado: "entregado", entrega: "envio", total: 8000, cantidadDeUnidades: 1 }),
        ]),
    });
    render(<PestanaCompras obtenerToken={obtenerToken} />);

    const fila = await screen.findByRole("button", { name: /PED-000012/ });
    expect(fila).toHaveTextContent("Pendiente");
    expect(fila).toHaveTextContent("Retiro en el local · 2 unidades");
    expect(fila).toHaveTextContent(/\$\s50\.000/);
    const otra = screen.getByRole("button", { name: /PED-000009/ });
    expect(otra).toHaveTextContent("Entregado");
    expect(otra).toHaveTextContent("Envío · 1 unidad");
    expect(within(fila).getByText("Pendiente")).toHaveAttribute("data-estado", "pendiente");
    expect(fetchMock.mock.calls[0][1]?.headers).toMatchObject({ Authorization: "Bearer token-ana" });
  });

  it("Ver más trae la página siguiente", async () => {
    stubServidor({
      "GET /api/v1/mi-cuenta/pedidos?page=1": () => pagina([resumen()], 1, 2),
      "GET /api/v1/mi-cuenta/pedidos?page=2": () => pagina([resumen({ id: "p3", numero: "PED-000003" })], 2, 2),
    });
    render(<PestanaCompras obtenerToken={obtenerToken} />);

    fireEvent.click(await screen.findByRole("button", { name: "Ver más" }));
    expect(await screen.findByRole("button", { name: /PED-000003/ })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: /PED-000012/ })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Ver más" })).not.toBeInTheDocument();
  });

  it("si la lista falla, avisa y permite reintentar", async () => {
    const respuestas = [json({}, 500), pagina([resumen()])];
    stubServidor({ "GET /api/v1/mi-cuenta/pedidos?page=1": () => respuestas.shift()! });
    render(<PestanaCompras obtenerToken={obtenerToken} />);

    expect(await screen.findByRole("alert")).toHaveTextContent("No pudimos cargar tus compras.");
    fireEvent.click(screen.getByRole("button", { name: "Reintentar" }));
    expect(await screen.findByRole("button", { name: /PED-000012/ })).toBeInTheDocument();
  });

  it("al abrir un pedido muestra ítems, entrega, nota, fechas y WhatsApp; Volver regresa a la lista", async () => {
    stubServidor({
      "GET /api/v1/mi-cuenta/pedidos?page=1": () => pagina([resumen()]),
      "GET /api/v1/mi-cuenta/pedidos/p12": () => json(pedido()),
    });
    render(<PestanaCompras obtenerToken={obtenerToken} />);

    fireEvent.click(await screen.findByRole("button", { name: /PED-000012/ }));

    const titulo = await screen.findByRole("heading", { name: "Pedido PED-000012" });
    await waitFor(() => expect(titulo).toHaveFocus());
    expect(screen.getByText("Recibimos tu pedido")).toBeInTheDocument();
    const items = screen.getByRole("list", { name: "Productos" });
    expect(items).toHaveTextContent("Funda de silicona MagSafe");
    expect(items).toHaveTextContent("iPhone 15 · Lila");
    expect(items).toHaveTextContent(/2 × \$\s25\.000/);
    expect(screen.getByText("Retiro en el local")).toBeInTheDocument();
    expect(screen.getByText("Lo paso a buscar el viernes")).toBeInTheDocument();
    expect(screen.getByText("Reserva hasta")).toBeInTheDocument();
    const whatsapp = screen.getByRole("link", { name: "Escribinos por WhatsApp por el pedido PED-000012" });
    expect(new URL(whatsapp.getAttribute("href")!).searchParams.get("text")).toBe(
      "Hola, te escribo por el pedido PED-000012.",
    );

    fireEvent.click(screen.getByRole("button", { name: "Volver a mis compras" }));
    const fila = await screen.findByRole("button", { name: /PED-000012/ });
    await waitFor(() => expect(fila).toHaveFocus());
  });

  it("cancela un pedido pendiente con confirmación y motivo opcional", async () => {
    const fetchMock = stubServidor({
      "GET /api/v1/mi-cuenta/pedidos?page=1": () => pagina([resumen()]),
      "GET /api/v1/mi-cuenta/pedidos/p12": () => json(pedido()),
      "POST /api/v1/mi-cuenta/pedidos/p12/cancelar": () =>
        json(
          pedido({
            estado: "cancelado",
            canceladoPor: "cliente",
            canceladoEn: "2026-12-05T16:00:00Z",
            motivoCancelacion: "Me equivoqué de modelo",
          }),
        ),
    });
    render(<PestanaCompras obtenerToken={obtenerToken} />);
    fireEvent.click(await screen.findByRole("button", { name: /PED-000012/ }));

    fireEvent.click(await screen.findByRole("button", { name: "Cancelar pedido" }));
    const dialogo = screen.getByRole("dialog", { name: "¿Cancelar el pedido PED-000012?" });
    fireEvent.change(within(dialogo).getByLabelText("Motivo (opcional)"), {
      target: { value: "  Me equivoqué de modelo " },
    });
    fireEvent.click(within(dialogo).getByRole("button", { name: "Sí, cancelar el pedido" }));

    expect(await screen.findByText("Motivo: Me equivoqué de modelo")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Cancelar pedido" })).not.toBeInTheDocument();
    const [, init] = fetchMock.mock.calls.find(([, i]) => i?.method === "POST")!;
    expect(JSON.parse(String(init?.body))).toEqual({ motivo: "Me equivoqué de modelo" });

    // La lista ya muestra el estado nuevo, sin volver a pedirla.
    fireEvent.click(screen.getByRole("button", { name: "Volver a mis compras" }));
    expect(await screen.findByRole("button", { name: /PED-000012/ })).toHaveTextContent("Cancelado");
  });

  it("si el local ya lo preparó (transicion_invalida) lo explica y recarga el pedido", async () => {
    const detalles = [pedido(), pedido({ estado: "preparado", preparadoEn: "2026-12-05T16:00:00Z" })];
    stubServidor({
      "GET /api/v1/mi-cuenta/pedidos?page=1": () => pagina([resumen()]),
      "GET /api/v1/mi-cuenta/pedidos/p12": () => json(detalles.shift() ?? pedido({ estado: "preparado" })),
      "POST /api/v1/mi-cuenta/pedidos/p12/cancelar": () => json({ codigo: "transicion_invalida", title: "x" }, 409),
    });
    render(<PestanaCompras obtenerToken={obtenerToken} />);
    fireEvent.click(await screen.findByRole("button", { name: /PED-000012/ }));
    fireEvent.click(await screen.findByRole("button", { name: "Cancelar pedido" }));
    fireEvent.click(screen.getByRole("button", { name: "Sí, cancelar el pedido" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("Este pedido ya no se puede cancelar desde acá.");
    expect(await screen.findByText("Listo para retirar")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Cancelar pedido" })).not.toBeInTheDocument();
  });
});

describe("descripcionDeEstado", () => {
  const base = { entrega: "retiro", canceladoPor: null, motivoCancelacion: null };

  it("usa las palabras del cliente para cada estado", () => {
    expect(descripcionDeEstado({ ...base, estado: "pendiente" })).toBe("Recibimos tu pedido");
    expect(descripcionDeEstado({ ...base, estado: "preparado" })).toBe("Listo para retirar");
    expect(descripcionDeEstado({ ...base, estado: "preparado", entrega: "envio" })).toBe("Listo para enviar");
    expect(descripcionDeEstado({ ...base, estado: "entregado" })).toBeNull();
  });

  it("cancelado: venció la reserva o el motivo", () => {
    expect(
      descripcionDeEstado({ ...base, estado: "cancelado", canceladoPor: "vencimiento", motivoCancelacion: "Venció la reserva" }),
    ).toBe("Venció la reserva de 48 horas");
    expect(
      descripcionDeEstado({ ...base, estado: "cancelado", canceladoPor: "local", motivoCancelacion: "Sin stock real" }),
    ).toBe("Motivo: Sin stock real");
  });
});
