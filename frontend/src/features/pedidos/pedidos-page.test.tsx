import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  // Referencia estable, como el `user` real del AuthProvider (los efectos dependen de [user]).
  return { getIdToken, user: { email: "dueno@puntoios.com", getIdToken } };
});

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: vi.fn(), push: vi.fn() }),
  usePathname: () => "/pedidos",
  useSearchParams: () => new URLSearchParams(),
}));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user, signOut: vi.fn() }) }));

import { formatearMonto } from "@/features/reparaciones/api";
import { PedidosPage } from "./pedidos-page";

const AHORA = new Date("2026-12-06T12:00:00Z").getTime();
const horasDesdeAhora = (h: number) => new Date(AHORA + h * 3_600_000).toISOString();

const pendiente = {
  id: "o1",
  numero: "PED-000012",
  estado: "pendiente",
  entrega: "retiro",
  total: 50000,
  cantidadDeUnidades: 2,
  creadoEn: horasDesdeAhora(-10),
  venceEn: horasDesdeAhora(5.5),
  cliente: { nombre: "Ana Pérez", telefono: "3498 123456" },
  formaDePago: "whatsapp",
  estadoDePago: "sin_pagar",
};
const vencido = { ...pendiente, id: "o2", numero: "PED-000013", venceEn: horasDesdeAhora(-1), cliente: { nombre: "Beto", telefono: "1" } };
const preparado = { ...pendiente, id: "o3", numero: "PED-000014", estado: "preparado", cantidadDeUnidades: 1, cliente: { nombre: "Caro", telefono: "2" } };

function pagina(items: unknown[], totalCount = items.length, page = 1, totalPages = 1) {
  return { items, page, pageSize: 20, totalCount, totalPages };
}

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });
const pesos = (monto: number) => formatearMonto(monto).replace(/\s/g, " ");

function stubApi(handler: (url: string) => Response) {
  const fetchMock = vi.fn((url: string) => Promise.resolve(handler(url)));
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

/** Parámetros de cada pedido del listado, en orden. */
const consultas = (fetchMock: ReturnType<typeof stubApi>) =>
  fetchMock.mock.calls
    .map(([url]) => String(url))
    .filter((url) => url.includes("/api/v1/pedidos?"))
    .map((url) => Object.fromEntries(new URL(url, "http://x").searchParams));

beforeEach(() => {
  vi.spyOn(Date, "now").mockReturnValue(AHORA);
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
  vi.clearAllMocks();
});

describe("PedidosPage", () => {
  it("arranca con los activos y muestra número, cliente, total, estado y vencimiento", async () => {
    mocks.getIdToken.mockResolvedValue("token-1");
    const fetchMock = stubApi(() => json(pagina([pendiente, vencido, preparado])));

    render(<PedidosPage />);

    const fila = await screen.findByRole("link", { name: /^Pedido PED-000012/ });
    expect(fila).toHaveAttribute("href", "/pedidos/o1");
    expect(fila).toHaveTextContent("Ana Pérez");
    expect(fila).toHaveTextContent(pesos(50000));
    expect(fila).toHaveTextContent("2 unidades");
    expect(fila).toHaveTextContent("Pendiente");
    expect(fila).toHaveTextContent("vence en 5 h");

    expect(screen.getByRole("link", { name: /^Pedido PED-000013/ })).toHaveTextContent("venció");
    const listo = screen.getByRole("link", { name: /^Pedido PED-000014/ });
    expect(listo).toHaveTextContent("Preparado");
    expect(listo).toHaveTextContent("1 unidad");
    expect(listo).not.toHaveTextContent("vence");

    expect(screen.getByText("3 pedidos")).toBeInTheDocument();
    expect(screen.getByLabelText("Estado")).toHaveValue("activos");
    expect(consultas(fetchMock)).toEqual([{ estado: "activos", page: "1" }]);
    const llamada = fetchMock.mock.calls.find(([url]) => url.includes("/api/v1/pedidos?"))!;
    expect(((llamada as unknown as [string, RequestInit])[1].headers as Record<string, string>).Authorization).toBe("Bearer token-1");
  });

  it("filtra por estado y con Todos no manda estado", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(() => json(pagina([])));

    render(<PedidosPage />);
    await screen.findByText("No hay pedidos para mostrar.");

    const opciones = Array.from((screen.getByLabelText("Estado") as HTMLSelectElement).options).map((o) => o.text);
    expect(opciones).toEqual(["Activos", "Pendientes", "Preparados", "Entregados", "Cancelados", "Todos"]);

    fireEvent.change(screen.getByLabelText("Estado"), { target: { value: "entregado" } });
    await waitFor(() => expect(consultas(fetchMock)).toHaveLength(2));
    expect(consultas(fetchMock)[1]).toEqual({ estado: "entregado", page: "1" });

    fireEvent.change(screen.getByLabelText("Estado"), { target: { value: "" } });
    await waitFor(() => expect(consultas(fetchMock)).toHaveLength(3));
    expect(consultas(fetchMock)[2]).toEqual({ page: "1" });
  });

  it('el filtro "Pagos para revisar" manda pago=informado y con Todos no manda pago', async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(() => json(pagina([])));

    render(<PedidosPage />);
    await screen.findByText("No hay pedidos para mostrar.");

    const filtro = screen.getByLabelText("Pago") as HTMLSelectElement;
    expect(filtro).toHaveValue("");
    expect(Array.from(filtro.options).map((o) => o.text)).toEqual([
      "Todos",
      "Pagos para revisar",
      "Sin pagar",
      "Pagados",
      "A devolver",
    ]);

    fireEvent.change(filtro, { target: { value: "informado" } });
    await waitFor(() => expect(consultas(fetchMock)).toHaveLength(2));
    expect(consultas(fetchMock)[1]).toEqual({ estado: "activos", pago: "informado", page: "1" });

    fireEvent.change(filtro, { target: { value: "" } });
    await waitFor(() => expect(consultas(fetchMock)).toHaveLength(3));
    expect(consultas(fetchMock)[2]).toEqual({ estado: "activos", page: "1" });
  });

  it('"A devolver" pasa el estado a Todos: esos pedidos siempre están cancelados', async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(() => json(pagina([])));

    render(<PedidosPage />);
    await screen.findByText("No hay pedidos para mostrar.");

    fireEvent.change(screen.getByLabelText("Pago"), { target: { value: "a_devolver" } });
    await waitFor(() => expect(consultas(fetchMock)).toHaveLength(2));
    expect(consultas(fetchMock)[1]).toEqual({ pago: "a_devolver", page: "1" });
    expect(screen.getByLabelText("Estado")).toHaveValue("");
  });

  it("la fila muestra el chip del pago, y nunca uno de sin pagar", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const informado = { ...pendiente, id: "o4", numero: "PED-000015", formaDePago: "transferencia", estadoDePago: "informado" };
    const aDevolver = { ...informado, id: "o5", numero: "PED-000016", estado: "cancelado", estadoDePago: "a_devolver" };
    // Entregado antes de que se guardara el pago: se cobró aunque figure sin pagar.
    const entregado = { ...pendiente, id: "o6", numero: "PED-000017", estado: "entregado" };
    stubApi(() => json(pagina([pendiente, informado, aDevolver, entregado])));

    render(<PedidosPage />);

    const chip = within(await screen.findByRole("link", { name: /PED-000015/ })).getByText("Pago informado");
    expect(chip).toHaveClass("estado-chip", "pago-estado");
    expect(chip).toHaveAttribute("data-estado", "informado");
    expect(within(screen.getByRole("link", { name: /PED-000016/ })).getByText("A devolver")).toHaveAttribute(
      "data-estado",
      "a_devolver",
    );
    for (const numero of [/PED-000012/, /PED-000017/]) {
      const fila = screen.getByRole("link", { name: numero });
      expect(fila.querySelector(".pago-estado")).toBeNull();
      expect(fila).not.toHaveTextContent("Sin pagar");
    }
  });

  it("un pendiente con el pago informado o pagado no dice que vence", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const informado = { ...vencido, id: "o4", numero: "PED-000015", estadoDePago: "informado" };
    const pagado = { ...pendiente, id: "o5", numero: "PED-000016", estadoDePago: "pagado" };
    const rechazado = { ...pendiente, id: "o6", numero: "PED-000017", estadoDePago: "rechazado" };
    stubApi(() => json(pagina([informado, pagado, rechazado])));

    render(<PedidosPage />);

    expect(await screen.findByRole("link", { name: /PED-000015/ })).not.toHaveTextContent(/venc/);
    expect(screen.getByRole("link", { name: /PED-000016/ })).not.toHaveTextContent(/vence/);
    expect(screen.getByRole("link", { name: /PED-000017/ })).toHaveTextContent("vence en 5 h");
  });

  it("la fila muestra el iPhone con almacenamiento, color y foto", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    vi.spyOn(URL, "createObjectURL").mockReturnValue("blob:foto");
    vi.spyOn(URL, "revokeObjectURL").mockImplementation(() => undefined);
    const iphone = { celularId: "c1", marca: "Apple", modelo: "iPhone 13", almacenamiento: "128 GB", color: "Azul", tieneFoto: true, precio: 850000 };
    const sinFoto = { ...iphone, celularId: "c2", modelo: "iPhone 12", almacenamiento: "64 GB", color: null, tieneFoto: false };
    const fetchMock = stubApi((url) =>
      url.endsWith("/foto") ? new Response("x") : json(pagina([{ ...pendiente, celulares: [iphone, sinFoto] }, { ...preparado, celulares: [] }])),
    );

    render(<PedidosPage />);

    const fila = await screen.findByRole("link", { name: /^Pedido PED-000012/ });
    const cuerpo = fila.querySelector<HTMLElement>(".orden-row-cuerpo")!;
    expect(cuerpo).toHaveTextContent("iPhone 13");
    expect(cuerpo).toHaveTextContent("128 GB · Azul");
    expect(cuerpo).toHaveTextContent("iPhone 12");
    await waitFor(() => expect(cuerpo.querySelector("img")).toHaveAttribute("src", "blob:foto"));
    // La fila ya es un enlace: no puede llevar otro adentro.
    expect(fila.querySelector("a")).toBeNull();
    const fotos = fetchMock.mock.calls.map(([url]) => url).filter((url) => url.endsWith("/foto"));
    expect(fotos).toEqual([expect.stringMatching(/\/api\/v1\/pedidos\/o1\/celulares\/c1\/foto$/)]);
    expect(screen.getByRole("link", { name: /PED-000014/ }).querySelector(".foto-miniatura")).toBeNull();
  });

  it("sin celulares en la respuesta (una API anterior) la fila queda como siempre", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(() => json(pagina([pendiente])));

    render(<PedidosPage />);

    const fila = await screen.findByRole("link", { name: /^Pedido PED-000012/ });
    expect(fila.querySelector(".orden-row-cuerpo")!.children).toHaveLength(2);
    expect(fila.querySelector(".foto-miniatura")).toBeNull();
  });

  it("avisa en la fila que el iPhone volvió a la venta o que falta; con un pedido terminado no dice nada", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const iphone = { celularId: "c1", marca: "Apple", modelo: "iPhone 13", almacenamiento: "128 GB", color: "Azul", tieneFoto: false, precio: 850000 };
    const fila = (id: string, numero: string, cambios: object) => ({ ...pendiente, id, numero, ...cambios });
    stubApi(() =>
      json(
        pagina([
          fila("o1", "PED-000001", { estadoDePago: "informado", celulares: [{ ...iphone, situacion: "en_venta" }] }),
          fila("o2", "PED-000002", { estadoDePago: "pagado", celulares: [{ ...iphone, situacion: "no_disponible" }] }),
          fila("o3", "PED-000003", { estado: "cancelado", estadoDePago: "a_devolver", celulares: [{ ...iphone, situacion: "no_disponible" }] }),
          fila("o4", "PED-000004", { estadoDePago: "informado", celulares: [{ ...iphone, situacion: null }] }),
        ]),
      ),
    );

    render(<PedidosPage />);

    expect(await screen.findByRole("link", { name: /PED-000001/ })).toHaveTextContent("A revisar: el iPhone volvió a la venta");
    expect(screen.getByRole("link", { name: /PED-000002/ })).toHaveTextContent("Falta el iPhone: ya no está disponible");
    expect(screen.getByRole("link", { name: /PED-000003/ })).not.toHaveTextContent(/disponible|a la venta/);
    expect(screen.getByRole("link", { name: /PED-000004/ })).not.toHaveTextContent(/disponible|a la venta/);
  });

  it("busca por número, nombre o teléfono y quita el filtro", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi((url) => (url.includes("q=") ? json(pagina([])) : json(pagina([pendiente]))));

    render(<PedidosPage />);
    await screen.findByRole("link", { name: /PED-000012/ });

    fireEvent.change(screen.getByRole("searchbox", { name: "Buscar pedidos" }), { target: { value: "  perez " } });
    fireEvent.click(screen.getByRole("button", { name: "Buscar" }));

    expect(await screen.findByText("Ningún pedido coincide con la búsqueda.")).toBeInTheDocument();
    expect(consultas(fetchMock)[1]).toEqual({ estado: "activos", q: "perez", page: "1" });

    fireEvent.click(screen.getByRole("button", { name: "Quitar filtro" }));
    await screen.findByRole("link", { name: /PED-000012/ });
    expect(consultas(fetchMock)[2]).toEqual({ estado: "activos", page: "1" });
  });

  it("pagina hacia adelante y hacia atrás", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi((url) =>
      url.includes("page=2") ? json(pagina([preparado], 21, 2, 2)) : json(pagina([pendiente], 21, 1, 2)),
    );

    render(<PedidosPage />);
    expect(await screen.findByText("Página 1 de 2")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Anterior" })).toBeDisabled();

    fireEvent.click(screen.getByRole("button", { name: "Siguiente" }));
    expect(await screen.findByText("Página 2 de 2")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: /PED-000014/ })).toBeInTheDocument();
    expect(consultas(fetchMock)[1]).toEqual({ estado: "activos", page: "2" });

    fireEvent.click(screen.getByRole("button", { name: "Anterior" }));
    expect(await screen.findByText("Página 1 de 2")).toBeInTheDocument();
  });

  it("con 403 avisa que el rol no permite ver los pedidos", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(() => json({ title: "Prohibido" }, 403));

    render(<PedidosPage />);

    expect(await screen.findByRole("alert")).toHaveTextContent("Tu rol no permite ver los pedidos.");
  });

  it("si falla la carga lo dice", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(() => json({}, 500));

    render(<PedidosPage />);

    expect(await screen.findByRole("alert")).toHaveTextContent("No se pudo cargar la lista.");
  });
});
