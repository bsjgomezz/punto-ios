import { act, cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import type { ComponentProps } from "react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  // Referencia estable, como el `user` real del AuthProvider.
  return { getIdToken, user: { email: "a@b.com", getIdToken }, navegar: vi.fn() };
});

vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user }) }));
// El Link real necesita el router de la app: acá es un <a> que registra a dónde navegaría.
vi.mock("next/link", () => ({
  default: ({ href, onClick, children, ...resto }: ComponentProps<"a"> & { href: string }) => (
    <a
      href={href}
      {...resto}
      onClick={(evento) => {
        evento.preventDefault();
        onClick?.(evento);
        mocks.navegar(href);
      }}
    >
      {children}
    </a>
  ),
}));

import { CampanaNotificaciones } from "./campana-notificaciones";
import { reiniciarContadorNotificaciones } from "./use-contador-notificaciones";

type Llamada = [url: string, init?: RequestInit];

const ahora = new Date().toISOString();
const noLeida = {
  id: "n1",
  tipo: "presupuesto_respondido_portal",
  titulo: "Ana aprobó el presupuesto",
  texto: "Orden 12 · iPhone 13",
  enlace: "/reparaciones/o1",
  creadaEn: ahora,
  leidaEn: null,
};
const leida = { ...noLeida, id: "n2", tipo: "equipo_recibido", titulo: "Equipo recibido", enlace: "/reparaciones/o2", leidaEn: ahora };

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });
const pagina = (items: unknown[]) => ({ items, page: 1, pageSize: 10, totalCount: items.length, totalPages: 1 });

/** Backend falso con estado: el contador baja al marcar leídas. */
function stubApi({ cantidad = 0, items = [noLeida, leida] as unknown[], fallarLista = false } = {}) {
  const estado = { cantidad, fallarLista };
  const fetchMock = vi.fn<(...args: Llamada) => Promise<Response>>((url, init) => {
    if (url.endsWith("/no-leidas")) return Promise.resolve(json({ cantidad: estado.cantidad }));
    if (init?.method === "POST" && url.endsWith("/notificaciones/leidas")) {
      const marcadas = estado.cantidad;
      estado.cantidad = 0;
      return Promise.resolve(json({ marcadas }));
    }
    if (init?.method === "POST" && url.endsWith("/leida")) {
      estado.cantidad = Math.max(0, estado.cantidad - 1);
      return Promise.resolve(json({ ...noLeida, leidaEn: ahora }));
    }
    if (url.includes("/api/v1/notificaciones?")) {
      return Promise.resolve(estado.fallarLista ? json({ title: "Error" }, 500) : json(pagina(items)));
    }
    return Promise.resolve(json({}, 404));
  });
  vi.stubGlobal("fetch", fetchMock);
  return { fetchMock, estado };
}

const pedidosDeContador = (fetchMock: ReturnType<typeof stubApi>["fetchMock"]) =>
  fetchMock.mock.calls.filter(([url]) => url.endsWith("/no-leidas")).length;

const campana = () => screen.getByRole("button", { name: /^Notificaciones/ });

let visibilidad: DocumentVisibilityState = "visible";

beforeEach(() => {
  reiniciarContadorNotificaciones();
  mocks.getIdToken.mockResolvedValue("t");
  visibilidad = "visible";
  Object.defineProperty(document, "visibilityState", { configurable: true, get: () => visibilidad });
});

afterEach(() => {
  cleanup();
  vi.useRealTimers();
  vi.unstubAllGlobals();
  vi.clearAllMocks();
  delete (document as unknown as { visibilityState?: unknown }).visibilityState;
});

describe("CampanaNotificaciones — contador", () => {
  it("sin no leídas no muestra insignia", async () => {
    const { fetchMock } = stubApi({ cantidad: 0 });
    const { container } = render(<CampanaNotificaciones />);

    await waitFor(() => expect(pedidosDeContador(fetchMock)).toBe(1));
    expect(campana()).toHaveAccessibleName("Notificaciones");
    expect(container.querySelector(".notif-insignia")).toBeNull();
  });

  it("con 3 no leídas muestra '3' y lo dice en el nombre accesible", async () => {
    stubApi({ cantidad: 3 });
    render(<CampanaNotificaciones />);

    expect(await screen.findByRole("button", { name: "Notificaciones: 3 sin leer" })).toBeInTheDocument();
    expect(screen.getByText("3")).toHaveClass("notif-insignia");
  });

  it("con 12 no leídas la insignia dice '9+' pero el nombre accesible da el número real", async () => {
    stubApi({ cantidad: 12 });
    render(<CampanaNotificaciones />);

    expect(await screen.findByRole("button", { name: "Notificaciones: 12 sin leer" })).toBeInTheDocument();
    expect(screen.getByText("9+")).toBeInTheDocument();
  });
});

describe("CampanaNotificaciones — bandeja", () => {
  it("al abrir pide las últimas 10 y distingue las no leídas", async () => {
    const { fetchMock } = stubApi({ cantidad: 1 });
    render(<CampanaNotificaciones />);
    await screen.findByRole("button", { name: "Notificaciones: 1 sin leer" });

    fireEvent.click(campana());

    expect(campana()).toHaveAttribute("aria-expanded", "true");
    expect(screen.getByRole("status")).toHaveTextContent("Cargando…");
    const itemNoLeido = (await screen.findByText("Ana aprobó el presupuesto")).closest("li")!;
    const itemLeido = screen.getByText("Equipo recibido").closest("li")!;
    expect(itemNoLeido).toHaveAttribute("data-leida", "false");
    expect(within(itemNoLeido).getByText("Sin leer:")).toBeInTheDocument();
    expect(itemLeido).toHaveAttribute("data-leida", "true");
    expect(within(itemLeido).queryByText("Sin leer:")).toBeNull();
    expect(within(itemNoLeido).getByRole("link")).toHaveAttribute("href", "/reparaciones/o1");

    const pedido = fetchMock.mock.calls.find(([url]) => url.includes("/api/v1/notificaciones?"))!;
    const params = new URL(pedido[0]).searchParams;
    expect(params.get("pageSize")).toBe("10");
    expect(params.get("soloNoLeidas")).toBe("false");
  });

  it("sin notificaciones muestra el vacío", async () => {
    stubApi({ items: [] });
    render(<CampanaNotificaciones />);
    fireEvent.click(campana());

    expect(await screen.findByText("No tenés notificaciones.")).toBeInTheDocument();
  });

  it("tocar un ítem lo marca leído, baja el contador, cierra y navega", async () => {
    const { fetchMock } = stubApi({ cantidad: 2 });
    render(<CampanaNotificaciones />);
    await screen.findByRole("button", { name: "Notificaciones: 2 sin leer" });
    fireEvent.click(campana());

    fireEvent.click(await screen.findByRole("link", { name: /Ana aprobó el presupuesto/ }));

    expect(mocks.navegar).toHaveBeenCalledWith("/reparaciones/o1");
    expect(screen.queryByText("Ver todas")).toBeNull();
    expect(campana()).toHaveAttribute("aria-expanded", "false");
    expect(campana()).toHaveAccessibleName("Notificaciones: 1 sin leer");
    await waitFor(() =>
      expect(fetchMock.mock.calls.some(([url, init]) => init?.method === "POST" && url.endsWith("/notificaciones/n1/leida"))).toBe(true),
    );
  });

  it("tocar uno ya leído no manda el POST", async () => {
    const { fetchMock } = stubApi({ cantidad: 1 });
    render(<CampanaNotificaciones />);
    fireEvent.click(campana());

    fireEvent.click(await screen.findByRole("link", { name: /Equipo recibido/ }));

    expect(mocks.navegar).toHaveBeenCalledWith("/reparaciones/o2");
    expect(fetchMock.mock.calls.some(([, init]) => init?.method === "POST")).toBe(false);
  });

  it("'Marcar todas como leídas' hace el POST y deja el contador en 0", async () => {
    const { fetchMock } = stubApi({ cantidad: 3 });
    const { container } = render(<CampanaNotificaciones />);
    await screen.findByRole("button", { name: "Notificaciones: 3 sin leer" });
    fireEvent.click(campana());
    await screen.findByText("Ana aprobó el presupuesto");

    fireEvent.click(screen.getByRole("button", { name: "Marcar todas como leídas" }));

    await waitFor(() =>
      expect(fetchMock.mock.calls.some(([url, init]) => init?.method === "POST" && url.endsWith("/notificaciones/leidas"))).toBe(true),
    );
    await waitFor(() => expect(campana()).toHaveAccessibleName("Notificaciones"));
    expect(container.querySelector(".notif-insignia")).toBeNull();
    expect(screen.getByText("Ana aprobó el presupuesto").closest("li")).toHaveAttribute("data-leida", "true");
    expect(screen.queryByRole("button", { name: "Marcar todas como leídas" })).toBeNull();
  });

  it("Escape cierra y devuelve el foco a la campanita", async () => {
    stubApi();
    render(<CampanaNotificaciones />);
    fireEvent.click(campana());
    await screen.findByText("Ver todas");

    fireEvent.keyDown(document, { key: "Escape" });

    expect(screen.queryByText("Ver todas")).toBeNull();
    expect(campana()).toHaveFocus();
  });

  it("un clic afuera la cierra", async () => {
    stubApi();
    render(<CampanaNotificaciones />);
    fireEvent.click(campana());
    await screen.findByText("Ver todas");

    fireEvent.mouseDown(document.body);

    expect(screen.queryByText("Ver todas")).toBeNull();
  });

  it("si falla la lista muestra el error y 'Reintentar' vuelve a pedirla", async () => {
    const { fetchMock, estado } = stubApi({ fallarLista: true });
    render(<CampanaNotificaciones />);
    fireEvent.click(campana());

    expect(await screen.findByText("No se pudieron cargar las notificaciones.")).toBeInTheDocument();
    estado.fallarLista = false;
    fireEvent.click(screen.getByRole("button", { name: "Reintentar" }));

    expect(await screen.findByText("Ana aprobó el presupuesto")).toBeInTheDocument();
    expect(fetchMock.mock.calls.filter(([url]) => url.includes("/api/v1/notificaciones?"))).toHaveLength(2);
  });
});

describe("CampanaNotificaciones — consulta periódica", () => {
  // Respuesta mínima resuelta con microtareas, para no depender de timers reales con los falsos activos.
  const respuesta = (cuerpo: unknown) => ({ ok: true, status: 200, json: () => Promise.resolve(cuerpo) }) as unknown as Response;

  function stubContador() {
    const fetchMock = vi.fn<(...args: Llamada) => Promise<Response>>(() => Promise.resolve(respuesta({ cantidad: 1 })));
    vi.stubGlobal("fetch", fetchMock);
    return fetchMock;
  }

  const avanzar = (ms: number) => act(() => vi.advanceTimersByTimeAsync(ms));

  it("vuelve a pedir el contador cada 30 s con la pestaña visible", async () => {
    vi.useFakeTimers();
    const fetchMock = stubContador();
    render(<CampanaNotificaciones />);
    await avanzar(0);
    expect(fetchMock).toHaveBeenCalledTimes(1);

    await avanzar(29_000);
    expect(fetchMock).toHaveBeenCalledTimes(1);
    await avanzar(1_000);
    expect(fetchMock).toHaveBeenCalledTimes(2);
    expect(fetchMock.mock.calls[1][0].endsWith("/api/v1/notificaciones/no-leidas")).toBe(true);
  });

  it("con la pestaña oculta no pide, y al volver a verla pide enseguida", async () => {
    vi.useFakeTimers();
    const fetchMock = stubContador();
    render(<CampanaNotificaciones />);
    await avanzar(0);
    expect(fetchMock).toHaveBeenCalledTimes(1);

    visibilidad = "hidden";
    document.dispatchEvent(new Event("visibilitychange"));
    await avanzar(60_000);
    expect(fetchMock).toHaveBeenCalledTimes(1);

    visibilidad = "visible";
    document.dispatchEvent(new Event("visibilitychange"));
    await avanzar(0);
    expect(fetchMock).toHaveBeenCalledTimes(2);
  });

  it("no superpone consultas: si una sigue en vuelo, el intervalo no dispara otra", async () => {
    vi.useFakeTimers();
    const fetchMock = vi.fn<(...args: Llamada) => Promise<Response>>(() => new Promise(() => {}));
    vi.stubGlobal("fetch", fetchMock);
    render(<CampanaNotificaciones />);
    await avanzar(0);

    await avanzar(90_000);

    expect(fetchMock).toHaveBeenCalledTimes(1);
  });

  it("al desmontar cancela la consulta en vuelo y deja de consultar", async () => {
    vi.useFakeTimers();
    let senal: AbortSignal | undefined;
    const fetchMock = vi.fn<(...args: Llamada) => Promise<Response>>((_url, init) => {
      senal = init?.signal ?? undefined;
      return new Promise(() => {});
    });
    vi.stubGlobal("fetch", fetchMock);
    const { unmount } = render(<CampanaNotificaciones />);
    await avanzar(0);

    unmount();
    await avanzar(60_000);

    expect(senal?.aborted).toBe(true);
    expect(fetchMock).toHaveBeenCalledTimes(1);
  });
});
