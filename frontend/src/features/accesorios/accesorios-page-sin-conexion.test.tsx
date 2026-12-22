import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  // Referencia estable, como el `user` real del AuthProvider (los efectos dependen de [user]).
  return { getIdToken, user: { uid: "u1", email: "tec@puntoios.com", getIdToken } };
});

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: vi.fn(), push: vi.fn() }),
  usePathname: () => "/repuestos",
  useSearchParams: () => new URLSearchParams(),
}));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user, signOut: vi.fn() }) }));

import { ConexionContext, type EstadoConexion } from "@/features/pwa/use-conexion";
import { INTERVALO_COPIA_MS, claveStock, guardarCopiaStock, leerCopiaStock } from "@/features/pwa/copia-stock";
import { AccesoriosPage } from "./accesorios-page";
import type { ProductoResumen } from "./api";
import { SECCION_REPUESTOS } from "./seccion";

const repuesto = (id: string, cambios: Partial<ProductoResumen> = {}): ProductoResumen => ({
  id,
  tipo: "repuesto",
  tipoNombre: "Repuesto",
  nombre: `Repuesto ${id}`,
  marca: "Incell",
  estado: "publicado",
  portadaFotoId: "f1",
  cantidadVariantes: 1,
  stockTotal: 4,
  precioDesde: 50000,
  precioHasta: 50000,
  stockBajo: false,
  ...cambios,
});

const pantalla = repuesto("r1", { nombre: "Pantalla iPhone 13" });
const bateria = repuesto("r2", { nombre: "Batería iPhone 11", marca: "Original", stockTotal: 2 });

const pagina = (items: ProductoResumen[], page = 1, totalPages = 1, pageSize = 20) => ({
  items,
  page,
  pageSize,
  totalCount: items.length,
  totalPages,
});
const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });
const me = { uid: "u1", email: "tec@puntoios.com", emailVerificado: true, nombre: null, usuarioId: "us1", rol: "Gestión", permisos: ["repuestos.ver", "repuestos.gestionar"] };

/** `listado` recibe la URL del listado (la de la pantalla o las de la copia completa, con pageSize=100). */
function stubApi(listado: (url: URL) => Promise<Response>) {
  const fetchMock = vi.fn((url: string) => {
    if (url.includes("/api/v1/me")) return Promise.resolve(json(me));
    if (url.includes("/fotos/")) return Promise.reject(new TypeError("Failed to fetch"));
    return listado(new URL(url));
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

/** Pedidos de la copia completa (de a 100). */
const pedidosDeCopia = (fetchMock: { mock: { calls: unknown[][] } }) =>
  fetchMock.mock.calls.map(([url]) => new URL(String(url))).filter((u) => u.searchParams.get("pageSize") === "100");

function montar(conexion: EstadoConexion) {
  return render(
    <ConexionContext.Provider value={conexion}>
      <AccesoriosPage seccion={SECCION_REPUESTOS} />
    </ConexionContext.Provider>,
  );
}

afterEach(() => {
  cleanup();
  localStorage.clear();
  vi.unstubAllGlobals();
  vi.clearAllMocks();
});

describe("AccesoriosPage sin conexión (F12, S35d)", () => {
  it("después de una carga buena baja en segundo plano TODAS las páginas sin filtros y guarda el stock entero", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi((url) => {
      if (url.searchParams.get("pageSize") === "100") {
        const page = Number(url.searchParams.get("page"));
        return Promise.resolve(json(pagina(page === 1 ? [pantalla] : [bateria], page, 2, 100)));
      }
      return Promise.resolve(json(pagina([pantalla])));
    });
    montar("en-linea");

    await screen.findByRole("link", { name: /Pantalla iPhone 13/ });
    await waitFor(() => expect(leerCopiaStock("u1", "repuestos")?.filas.map((f) => f.id)).toEqual(["r1", "r2"]));
    const pedidos = pedidosDeCopia(fetchMock);
    expect(pedidos.map((u) => u.searchParams.get("page"))).toEqual(["1", "2"]);
    expect(pedidos.every((u) => u.pathname === "/api/v1/repuestos" && !u.searchParams.has("buscar"))).toBe(true);
    expect(localStorage.getItem(claveStock("u1", "accesorios"))).toBeNull();
  });

  it("también se baja después de una carga con filtros (la copia siempre es sin filtros)", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    guardarCopiaStock("u1", "repuestos", [pantalla], new Date(Date.now() - INTERVALO_COPIA_MS));
    const fetchMock = stubApi((url) =>
      Promise.resolve(json(url.searchParams.get("pageSize") === "100" ? pagina([pantalla, bateria], 1, 1, 100) : pagina([bateria]))),
    );
    montar("en-linea");

    await waitFor(() => expect(leerCopiaStock("u1", "repuestos")?.filas).toHaveLength(2));
    expect(pedidosDeCopia(fetchMock)).toHaveLength(1);
  });

  it("no vuelve a bajar la copia si tiene menos de 5 minutos", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    guardarCopiaStock("u1", "repuestos", [pantalla], new Date(Date.now() - INTERVALO_COPIA_MS + 60_000));
    const fetchMock = stubApi(() => Promise.resolve(json(pagina([pantalla]))));
    montar("en-linea");

    await screen.findByRole("link", { name: /Pantalla iPhone 13/ });
    await new Promise((r) => setTimeout(r, 0));
    expect(pedidosDeCopia(fetchMock)).toHaveLength(0);
  });

  it("al desmontar corta la descarga y no guarda una copia a medias", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    let senal: AbortSignal | undefined;
    const fetchMock = vi.fn((url: string, init?: RequestInit) => {
      if (url.includes("/api/v1/me")) return Promise.resolve(json(me));
      if (new URL(url).searchParams.get("pageSize") === "100") {
        senal = init?.signal ?? undefined;
        return new Promise<Response>((_, reject) =>
          senal?.addEventListener("abort", () => reject(new DOMException("Cortado", "AbortError"))),
        );
      }
      return Promise.resolve(json(pagina([pantalla])));
    });
    vi.stubGlobal("fetch", fetchMock);
    const { unmount } = montar("en-linea");

    await waitFor(() => expect(senal).toBeDefined());
    unmount();
    expect(senal?.aborted).toBe(true);
    await new Promise((r) => setTimeout(r, 0));
    expect(leerCopiaStock("u1", "repuestos")).toBeNull();
  });

  it("sin internet muestra el stock entero guardado en solo lectura, con la hora y sin alta, filtros ni fotos", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    guardarCopiaStock("u1", "repuestos", [pantalla, bateria], new Date(2026, 11, 19, 13, 40));
    const fetchMock = stubApi(() => Promise.reject(new TypeError("Failed to fetch")));
    montar("sin-internet");

    expect(screen.getByRole("status")).toHaveTextContent("Sin conexión: mostrando el stock guardado a las 13:40 del 19/12.");
    const fila = screen.getByRole("link", { name: /Pantalla iPhone 13/ });
    expect(fila).toHaveTextContent("Stock: 4");
    expect(screen.getByRole("link", { name: /Batería iPhone 11/ })).toBeInTheDocument();
    expect(screen.getByText("2 repuestos")).toBeInTheDocument();
    // Sin token: la portada es un recuadro vacío, no se pide la foto.
    expect(fila.querySelector("img")).toBeNull();
    // Solo la búsqueda local: ni filtro de estado, ni stock bajo, ni paginación.
    expect(screen.queryByRole("combobox")).not.toBeInTheDocument();
    expect(screen.queryByRole("checkbox")).not.toBeInTheDocument();
    expect(screen.queryByRole("navigation", { name: /Páginas/ })).not.toBeInTheDocument();

    await new Promise((r) => setTimeout(r, 0));
    expect(screen.queryByRole("button", { name: "Nuevo repuesto" })).not.toBeInTheDocument();
    expect(pedidosDeCopia(fetchMock)).toHaveLength(0);
  });

  it("la búsqueda local filtra la copia por nombre o marca, sin pedir nada al servidor", () => {
    mocks.getIdToken.mockResolvedValue("t");
    guardarCopiaStock("u1", "repuestos", [pantalla, bateria]);
    const fetchMock = stubApi(() => Promise.reject(new TypeError("Failed to fetch")));
    montar("sin-internet");
    const llamadasAntes = fetchMock.mock.calls.length;

    const buscador = screen.getByRole("searchbox", { name: "Buscar en los repuestos guardados" });
    fireEvent.change(buscador, { target: { value: "bateria" } });
    expect(screen.getByRole("link", { name: /Batería iPhone 11/ })).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: /Pantalla iPhone 13/ })).not.toBeInTheDocument();
    expect(screen.getByText("1 repuesto")).toBeInTheDocument();

    fireEvent.change(buscador, { target: { value: "incell" } });
    expect(screen.getByRole("link", { name: /Pantalla iPhone 13/ })).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: /Batería/ })).not.toBeInTheDocument();

    fireEvent.change(buscador, { target: { value: "samsung" } });
    expect(screen.getByText("Ningún repuesto coincide con la búsqueda.")).toBeInTheDocument();
    expect(fetchMock.mock.calls.length).toBe(llamadasAntes);
  });

  it("si la carga falla por red (aunque el sondeo diga en línea) también muestra la copia", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    guardarCopiaStock("u1", "repuestos", [pantalla], new Date(2026, 11, 19, 9, 5));
    stubApi(() => Promise.reject(new TypeError("Failed to fetch")));
    montar("en-linea");

    expect(await screen.findByText("Sin conexión: mostrando el stock guardado a las 09:05 del 19/12.")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: /Pantalla iPhone 13/ })).toBeInTheDocument();
  });

  it("si Firebase no puede renovar el token sin red, también muestra la copia", async () => {
    mocks.getIdToken.mockRejectedValue(Object.assign(new Error("network"), { code: "auth/network-request-failed" }));
    guardarCopiaStock("u1", "repuestos", [pantalla]);
    stubApi(() => Promise.reject(new TypeError("Failed to fetch")));
    montar("en-linea");

    expect(await screen.findByText(/Sin conexión: mostrando el stock guardado/)).toBeInTheDocument();
  });

  it("sin copia avisa que hay que abrir la pantalla una vez con internet", () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(() => Promise.reject(new TypeError("Failed to fetch")));
    montar("sin-servidor");

    expect(screen.getByRole("status")).toHaveTextContent(
      "Todavía no hay stock guardado en este equipo. Abrí esta pantalla una vez con internet.",
    );
  });

  it("un error del servidor (no de red) no usa la copia", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    guardarCopiaStock("u1", "repuestos", [pantalla]);
    stubApi(() => Promise.resolve(json({ title: "Error" }, 500)));
    montar("en-linea");

    expect(await screen.findByText(/No se pudo cargar la lista/)).toBeInTheDocument();
    expect(screen.queryByText(/stock guardado/)).not.toBeInTheDocument();
  });

  it("al volver la conexión vuelve a pedir la lista y reaparece el alta, sin recargar", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    guardarCopiaStock("u1", "repuestos", [pantalla]);
    const listado = vi.fn((): Promise<Response> => Promise.reject(new TypeError("Failed to fetch")));
    stubApi(listado);
    const { rerender } = montar("sin-internet");
    expect(screen.getByText(/stock guardado/)).toBeInTheDocument();

    listado.mockImplementation(() => Promise.resolve(json(pagina([{ ...pantalla, stockTotal: 7 }]))));
    rerender(
      <ConexionContext.Provider value="en-linea">
        <AccesoriosPage seccion={SECCION_REPUESTOS} />
      </ConexionContext.Provider>,
    );

    await waitFor(() => expect(screen.getByRole("link", { name: /Pantalla iPhone 13/ })).toHaveTextContent("Stock: 7"));
    expect(screen.queryByText(/stock guardado/)).not.toBeInTheDocument();
    expect(await screen.findByRole("button", { name: "Nuevo repuesto" })).toBeInTheDocument();
  });
});
