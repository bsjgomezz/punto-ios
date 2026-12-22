import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  // Referencia estable, como el `user` real del AuthProvider (los useEffect dependen de [user]).
  return { getIdToken, user: { email: "a@b.com", getIdToken } };
});

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: vi.fn(), push: vi.fn() }),
  usePathname: () => "/reparaciones",
  useSearchParams: () => new URLSearchParams(),
}));
vi.mock("@/features/auth/auth-provider", () => ({
  useAuth: () => ({ user: mocks.user, signOut: vi.fn() }),
}));

import { ReparacionesPage } from "./reparaciones-page";

const me = (rol: string, permisos: string[], usuarioId = "tec-1") => ({
  uid: "u",
  email: "a@b.com",
  emailVerificado: true,
  nombre: null,
  usuarioId,
  rol,
  permisos,
});

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });

function stubApi(rol: string, permisos = ["reparaciones.ver"]) {
  const fetchMock = vi.fn<(url: string, init?: RequestInit) => Promise<Response>>((url) => {
    if (url.includes("/api/v1/me")) return Promise.resolve(json(me(rol, permisos)));
    return Promise.resolve(json({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 }));
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

const pedidosDeLista = (fetchMock: ReturnType<typeof stubApi>) =>
  fetchMock.mock.calls.map(([url]) => url).filter((url) => url.includes("/api/v1/reparaciones?"));

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.clearAllMocks();
});

describe("ReparacionesPage — filtros de la bandeja", () => {
  it("a un técnico le muestra solo sus órdenes activas por defecto", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi("Técnico", ["reparaciones.ver", "reparaciones.trabajo_tecnico"]);

    render(<ReparacionesPage />);

    expect(await screen.findByLabelText("Solo mis reparaciones")).toBeChecked();
    expect(screen.getByLabelText("Solo activas")).toBeChecked();
    await waitFor(() => expect(pedidosDeLista(fetchMock)).toHaveLength(1));
    const url = pedidosDeLista(fetchMock)[0];
    expect(url).toContain("tecnicoId=tec-1");
    expect(url).toContain("soloActivas=true");
  });

  it("a un rol que no es técnico no le muestra 'Solo mis reparaciones' ni filtra por técnico", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi("Recepción", ["reparaciones.ver", "reparaciones.recepcion"]);

    render(<ReparacionesPage />);

    expect(await screen.findByLabelText("Solo activas")).toBeChecked();
    await waitFor(() => expect(pedidosDeLista(fetchMock)).toHaveLength(1));
    expect(screen.queryByLabelText("Solo mis reparaciones")).not.toBeInTheDocument();
    expect(pedidosDeLista(fetchMock)[0]).not.toContain("tecnicoId");
  });

  it("al desmarcar 'Solo activas' vuelve a pedir la lista incluyendo entregadas y canceladas", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi("Administrador");
    render(<ReparacionesPage />);
    await waitFor(() => expect(pedidosDeLista(fetchMock)).toHaveLength(1));

    fireEvent.click(screen.getByLabelText("Solo activas"));

    await waitFor(() => expect(pedidosDeLista(fetchMock)).toHaveLength(2));
    const ultimo = pedidosDeLista(fetchMock)[1];
    expect(ultimo).toContain("soloActivas=false");
    expect(ultimo).toContain("page=1");
  });

  it("si el técnico desmarca 'Solo mis reparaciones' pide sin filtrar por técnico", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi("Técnico", ["reparaciones.ver", "reparaciones.trabajo_tecnico"]);
    render(<ReparacionesPage />);
    fireEvent.click(await screen.findByLabelText("Solo mis reparaciones"));

    await waitFor(() => expect(pedidosDeLista(fetchMock)).toHaveLength(2));
    expect(pedidosDeLista(fetchMock)[1]).not.toContain("tecnicoId");
  });

  it("no filtra por técnico aunque el rol se llame Técnico si no tiene los permisos de técnico", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi("Técnico", ["reparaciones.ver", "reparaciones.recepcion"]);

    render(<ReparacionesPage />);

    expect(await screen.findByLabelText("Solo activas")).toBeChecked();
    await waitFor(() => expect(pedidosDeLista(fetchMock)).toHaveLength(1));
    expect(screen.queryByLabelText("Solo mis reparaciones")).not.toBeInTheDocument();
    expect(pedidosDeLista(fetchMock)[0]).not.toContain("tecnicoId");
  });

  it("filtra por técnico aunque el rol se llame de otra manera si tiene los permisos", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi("Armador de equipos", ["reparaciones.ver", "reparaciones.trabajo_tecnico"]);

    render(<ReparacionesPage />);

    expect(await screen.findByLabelText("Solo mis reparaciones")).toBeChecked();
    await waitFor(() => expect(pedidosDeLista(fetchMock)).toHaveLength(1));
    expect(pedidosDeLista(fetchMock)[0]).toContain("tecnicoId=tec-1");
  });

  it("'Solo plazo vencido' envía plazoVencido=true y vuelve a la página 1 desde la página 2", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = vi.fn<(url: string, init?: RequestInit) => Promise<Response>>((url) => {
      if (url.includes("/api/v1/me")) return Promise.resolve(json(me("Recepción", ["reparaciones.ver"])));
      return Promise.resolve(json({ items: [], page: 1, pageSize: 20, totalCount: 30, totalPages: 2 }));
    });
    vi.stubGlobal("fetch", fetchMock);
    render(<ReparacionesPage />);

    const casilla = await screen.findByLabelText("Solo plazo vencido");
    expect(casilla).not.toBeChecked();
    // Con toda la suite corriendo en paralelo la primera carga puede pasar el segundo por defecto.
    expect(await screen.findByRole("button", { name: "Siguiente" }, { timeout: 5000 })).toBeEnabled();
    await waitFor(() => expect(pedidosDeLista(fetchMock)).toHaveLength(1));

    fireEvent.click(screen.getByRole("button", { name: "Siguiente" }));
    await waitFor(() => expect(pedidosDeLista(fetchMock)).toHaveLength(2));
    expect(pedidosDeLista(fetchMock)[1]).toContain("page=2");

    fireEvent.click(casilla);
    await waitFor(() => expect(pedidosDeLista(fetchMock)).toHaveLength(3));
    expect(pedidosDeLista(fetchMock)[2]).toContain("plazoVencido=true");
    expect(pedidosDeLista(fetchMock)[2]).toContain("page=1");

    fireEvent.click(casilla);
    await waitFor(() => expect(pedidosDeLista(fetchMock)).toHaveLength(4));
    expect(pedidosDeLista(fetchMock)[3]).not.toContain("plazoVencido");
  });
});
