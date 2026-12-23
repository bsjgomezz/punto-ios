import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  // Referencia estable, como el `user` real del AuthProvider (los efectos dependen de [user]).
  return { getIdToken, user: { email: "dueno@puntoios.com", getIdToken } };
});

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: vi.fn(), push: vi.fn() }),
  usePathname: () => "/canjes",
  useSearchParams: () => new URLSearchParams(),
}));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user, signOut: vi.fn() }) }));

import { formatearMonto } from "@/features/reparaciones/api";
import { CanjesPage } from "./canjes-page";

const oferta = {
  numero: 1,
  monto: 450000,
  nota: null,
  plazoHasta: "2026-12-22",
  creadaEn: "2026-12-20T15:00:00Z",
  respuesta: null,
  respondidaEn: null,
};

const cotizada = {
  id: "c4",
  numero: "CAN-000004",
  estado: "cotizada",
  modeloNombre: "iPhone 13",
  almacenamiento: "128 GB",
  porcentajeBateria: 87,
  creadaEn: "2026-12-20T14:00:00Z",
  actualizadaEn: "2026-12-20T15:00:00Z",
  ofertaVigente: oferta,
  plazoFinalizado: false,
  cliente: { cuentaClienteId: "cc1", clienteId: null, nombre: "Ana Pérez", telefono: "3498 123456" },
};
const vencida = {
  ...cotizada,
  id: "c5",
  numero: "CAN-000005",
  ofertaVigente: { ...oferta, plazoHasta: "2026-12-18" },
  plazoFinalizado: true,
  cliente: { ...cotizada.cliente, nombre: "Beto Gómez" },
};
const nueva = {
  ...cotizada,
  id: "c6",
  numero: "CAN-000006",
  estado: "nueva",
  modeloNombre: "iPhone 15 Pro",
  almacenamiento: "256 GB",
  porcentajeBateria: 91,
  ofertaVigente: null,
  cliente: { ...cotizada.cliente, nombre: "Caro Díaz" },
};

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
    .filter((url) => url.includes("/api/v1/canjes?"))
    .map((url) => Object.fromEntries(new URL(url, "http://x").searchParams));

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
  vi.clearAllMocks();
});

describe("CanjesPage", () => {
  it("arranca con las activas y muestra número, cliente, equipo, batería, oferta, plazo y estado", async () => {
    mocks.getIdToken.mockResolvedValue("token-1");
    const fetchMock = stubApi(() => json(pagina([cotizada, vencida, nueva])));

    render(<CanjesPage />);

    const fila = await screen.findByRole("link", { name: /^Canje CAN-000004/ });
    expect(fila).toHaveAttribute("href", "/canjes/c4");
    expect(fila).toHaveTextContent("Ana Pérez");
    expect(fila).toHaveTextContent("iPhone 13 128 GB");
    expect(fila).toHaveTextContent("batería 87 %");
    expect(fila).toHaveTextContent(`oferta ${pesos(450000)}`);
    expect(fila).toHaveTextContent("hasta el 22 dic 2026");
    expect(fila).not.toHaveTextContent("Plazo finalizado");
    const chip = within(fila).getByText("Cotizada");
    expect(chip).toHaveClass("estado-chip", "canje-estado");
    expect(chip).toHaveAttribute("data-estado", "cotizada");

    const sinOferta = screen.getByRole("link", { name: /^Canje CAN-000006/ });
    expect(sinOferta).toHaveTextContent("Caro Díaz");
    expect(sinOferta).toHaveTextContent("iPhone 15 Pro 256 GB");
    expect(sinOferta).toHaveTextContent("Nueva");
    expect(sinOferta).not.toHaveTextContent("oferta");

    expect(screen.getByText("3 canjes")).toBeInTheDocument();
    expect(screen.getByLabelText("Estado")).toHaveValue("activas");
    expect(consultas(fetchMock)).toEqual([{ estado: "activas", page: "1" }]);
    const llamada = fetchMock.mock.calls.find(([url]) => url.includes("/api/v1/canjes?"))!;
    expect(((llamada as unknown as [string, RequestInit])[1].headers as Record<string, string>).Authorization).toBe("Bearer token-1");
  });

  it("la fila muestra la etiqueta Plazo finalizado", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(() => json(pagina([vencida])));

    render(<CanjesPage />);

    const fila = await screen.findByRole("link", { name: /^Canje CAN-000005/ });
    const etiqueta = within(fila).getByText("Plazo finalizado");
    expect(etiqueta).toHaveClass("pedido-vence");
    expect(etiqueta).toHaveAttribute("data-vencido", "true");
    expect(fila).toHaveTextContent(`oferta ${pesos(450000)}`);
    expect(fila).not.toHaveTextContent("hasta el");
  });

  it("el filtro Plazo finalizado manda estado=plazo_finalizado y Todas no manda estado", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(() => json(pagina([cotizada])));

    render(<CanjesPage />);
    await screen.findByRole("link", { name: /^Canje CAN-000004/ });

    const filtro = screen.getByLabelText("Estado");
    expect(within(filtro).getAllByRole("option").map((o) => o.textContent)).toEqual([
      "Activas",
      "Nuevas",
      "Cotizadas",
      "Plazo finalizado",
      "Aceptadas",
      "Rechazadas",
      "Cerradas",
      "Canceladas",
      "Todas",
    ]);

    fireEvent.change(filtro, { target: { value: "plazo_finalizado" } });
    await waitFor(() => expect(consultas(fetchMock)).toHaveLength(2));
    fireEvent.change(filtro, { target: { value: "" } });
    await waitFor(() => expect(consultas(fetchMock)).toHaveLength(3));

    expect(consultas(fetchMock).slice(1)).toEqual([{ estado: "plazo_finalizado", page: "1" }, { page: "1" }]);
  });

  it("busca por texto, vuelve a la página 1 y se puede quitar el filtro", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi((url) =>
      url.includes("q=") ? json(pagina([], 0)) : json(pagina([cotizada], 41, url.includes("page=2") ? 2 : 1, 3)),
    );

    render(<CanjesPage />);
    await screen.findByRole("link", { name: /^Canje CAN-000004/ });
    expect(screen.getByPlaceholderText("Número, nombre, teléfono o IMEI")).toBeInTheDocument();

    fireEvent.click(screen.getByRole("button", { name: "Siguiente" }));
    await screen.findByText("Página 2 de 3");

    fireEvent.change(screen.getByLabelText("Buscar canjes"), { target: { value: "356938035643809" } });
    fireEvent.click(screen.getByRole("button", { name: "Buscar" }));

    expect(await screen.findByText("Ningún canje coincide con la búsqueda.")).toBeInTheDocument();
    expect(consultas(fetchMock).at(-1)).toEqual({ estado: "activas", q: "356938035643809", page: "1" });

    fireEvent.click(screen.getByRole("button", { name: "Quitar filtro" }));
    await waitFor(() => expect(consultas(fetchMock).at(-1)).toEqual({ estado: "activas", page: "1" }));
    expect(screen.getByLabelText("Buscar canjes")).toHaveValue("");
  });

  it("sin canjes avisa que no hay nada para mostrar", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(() => json(pagina([], 0)));

    render(<CanjesPage />);

    expect(await screen.findByText("No hay canjes para mostrar.")).toBeInTheDocument();
  });

  it("con 403 explica que el rol no permite ver los canjes", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(() => json({ status: 403 }, 403));

    render(<CanjesPage />);

    expect(await screen.findByRole("alert")).toHaveTextContent("Tu rol no permite ver los canjes.");
  });

  it("si falla la carga lo dice", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    vi.stubGlobal("fetch", vi.fn().mockRejectedValue(new TypeError("Failed to fetch")));

    render(<CanjesPage />);

    expect(await screen.findByRole("alert")).toHaveTextContent(
      "No se pudo cargar la lista. Fijate si hay internet y si la compu del local está prendida, y probá de nuevo.",
    );
  });

  it("muestra el estado de carga mientras espera", () => {
    mocks.getIdToken.mockReturnValue(new Promise(() => {}));
    stubApi(() => json(pagina([])));

    render(<CanjesPage />);

    expect(screen.getByRole("status")).toHaveTextContent("Cargando canjes…");
    expect(screen.getByRole("heading", { name: "Canjes" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: /Volver al panel/ })).toHaveAttribute("href", "/panel");
  });
});
