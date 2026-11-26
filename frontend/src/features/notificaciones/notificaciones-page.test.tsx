import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  return { getIdToken, user: { email: "a@b.com", getIdToken } };
});

vi.mock("next/navigation", () => ({ useRouter: () => ({ replace: vi.fn(), push: vi.fn() }) }));
vi.mock("@/features/auth/auth-provider", () => ({
  useAuth: () => ({ user: mocks.user, signOut: vi.fn() }),
}));

import { NotificacionesPage } from "./notificaciones-page";
import { reiniciarContadorNotificaciones } from "./use-contador-notificaciones";

type Llamada = [url: string, init?: RequestInit];

const ahora = new Date().toISOString();
const notificacion = (id: string, leidaEn: string | null) => ({
  id,
  tipo: "estado_cambiado",
  titulo: `Aviso ${id}`,
  texto: "Cambió el estado de la orden",
  enlace: `/reparaciones/${id}`,
  creadaEn: ahora,
  leidaEn,
});

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });

/** Backend falso: 25 notificaciones (3 sin leer) en páginas de 20. */
function stubApi({ total = 25, sinLeer = 3 } = {}) {
  const estado = { sinLeer };
  const fetchMock = vi.fn<(...args: Llamada) => Promise<Response>>((url, init) => {
    if (url.endsWith("/no-leidas")) return Promise.resolve(json({ cantidad: estado.sinLeer }));
    if (init?.method === "POST" && url.endsWith("/notificaciones/leidas")) {
      const marcadas = estado.sinLeer;
      estado.sinLeer = 0;
      return Promise.resolve(json({ marcadas }));
    }
    if (url.includes("/api/v1/notificaciones?")) {
      const params = new URL(url).searchParams;
      const page = Number(params.get("page"));
      const soloNoLeidas = params.get("soloNoLeidas") === "true";
      const todas = Array.from({ length: total }, (_, i) => notificacion(`n${i + 1}`, i < estado.sinLeer ? null : ahora));
      const filtradas = soloNoLeidas ? todas.filter((n) => n.leidaEn === null) : todas;
      const items = filtradas.slice((page - 1) * 20, page * 20);
      return Promise.resolve(
        json({ items, page, pageSize: 20, totalCount: filtradas.length, totalPages: Math.ceil(filtradas.length / 20) }),
      );
    }
    return Promise.resolve(json({}, 404));
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

const pedidosDeLista = (fetchMock: ReturnType<typeof stubApi>) =>
  fetchMock.mock.calls.map(([url]) => url).filter((url) => url.includes("/api/v1/notificaciones?"));

beforeEach(() => {
  reiniciarContadorNotificaciones();
  mocks.getIdToken.mockResolvedValue("t");
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.clearAllMocks();
});

describe("NotificacionesPage", () => {
  it("lista todas por defecto, 20 por página", async () => {
    const fetchMock = stubApi();
    render(<NotificacionesPage />);

    expect(await screen.findByText("25 notificaciones")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Todas" })).toHaveAttribute("aria-pressed", "true");
    expect(screen.getByRole("button", { name: "Sin leer" })).toHaveAttribute("aria-pressed", "false");
    const params = new URL(pedidosDeLista(fetchMock)[0]).searchParams;
    expect(params.get("soloNoLeidas")).toBe("false");
    expect(params.get("pageSize")).toBe("20");
    expect(screen.getAllByRole("link", { name: /Aviso n/ })).toHaveLength(20);
  });

  it("el filtro 'Sin leer' pide soloNoLeidas=true desde la página 1", async () => {
    const fetchMock = stubApi();
    render(<NotificacionesPage />);
    await screen.findByText("25 notificaciones");

    fireEvent.click(screen.getByRole("button", { name: "Sin leer" }));

    expect(await screen.findByText("3 notificaciones")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Sin leer" })).toHaveAttribute("aria-pressed", "true");
    const params = new URL(pedidosDeLista(fetchMock).at(-1)!).searchParams;
    expect(params.get("soloNoLeidas")).toBe("true");
    expect(params.get("page")).toBe("1");
  });

  it("sin notificaciones sin leer muestra el vacío propio del filtro", async () => {
    stubApi({ sinLeer: 0 });
    render(<NotificacionesPage />);
    await screen.findByText("25 notificaciones");

    fireEvent.click(screen.getByRole("button", { name: "Sin leer" }));

    expect(await screen.findByText("No tenés notificaciones sin leer.")).toBeInTheDocument();
  });

  it("sin ninguna notificación muestra el vacío general", async () => {
    stubApi({ total: 0, sinLeer: 0 });
    render(<NotificacionesPage />);

    expect(await screen.findByText("No tenés notificaciones.")).toBeInTheDocument();
  });

  it("pagina con Anterior y Siguiente", async () => {
    const fetchMock = stubApi();
    render(<NotificacionesPage />);
    await screen.findByText("Página 1 de 2");
    expect(screen.getByRole("button", { name: "Anterior" })).toBeDisabled();

    fireEvent.click(screen.getByRole("button", { name: "Siguiente" }));

    expect(await screen.findByText("Página 2 de 2")).toBeInTheDocument();
    expect(new URL(pedidosDeLista(fetchMock).at(-1)!).searchParams.get("page")).toBe("2");
    expect(screen.getAllByRole("link", { name: /Aviso n/ })).toHaveLength(5);
    expect(screen.getByRole("button", { name: "Siguiente" })).toBeDisabled();
  });

  it("'Marcar todas como leídas' hace el POST, recarga la lista y deja el contador de la campanita en 0", async () => {
    const fetchMock = stubApi();
    render(<NotificacionesPage />);
    await screen.findByRole("button", { name: "Notificaciones: 3 sin leer" });
    await screen.findByText("25 notificaciones");
    const pedidosAntes = pedidosDeLista(fetchMock).length;

    fireEvent.click(screen.getByRole("button", { name: "Marcar todas como leídas" }));

    await waitFor(() =>
      expect(fetchMock.mock.calls.some(([url, init]) => init?.method === "POST" && url.endsWith("/notificaciones/leidas"))).toBe(true),
    );
    await waitFor(() => expect(screen.getByRole("button", { name: /^Notificaciones/ })).toHaveAccessibleName("Notificaciones"));
    await waitFor(() => expect(pedidosDeLista(fetchMock).length).toBe(pedidosAntes + 1));
    await waitFor(() => expect(screen.queryByRole("button", { name: "Marcar todas como leídas" })).toBeNull());
    expect(screen.getByText("Aviso n1").closest("li")).toHaveAttribute("data-leida", "true");
  });
});
