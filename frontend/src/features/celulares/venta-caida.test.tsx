import { act, cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  // Referencia estable, como el `user` real del AuthProvider (los efectos dependen de [user]).
  return { getIdToken, user: { email: "a@b.com", getIdToken } };
});

// Como el router de Next: `useSearchParams` sigue a `window.history.replaceState` (acá, avisado con un popstate).
vi.mock("next/navigation", async () => {
  const { useSyncExternalStore } = await import("react");
  const suscribir = (alCambiar: () => void) => {
    window.addEventListener("popstate", alCambiar);
    return () => window.removeEventListener("popstate", alCambiar);
  };
  return {
    useRouter: () => ({ replace: vi.fn(), push: vi.fn() }),
    usePathname: () => "/celulares",
    useSearchParams: () => new URLSearchParams(useSyncExternalStore(suscribir, () => window.location.search)),
  };
});
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user, signOut: vi.fn() }) }));

import { ConexionContext } from "@/features/pwa/use-conexion";
import { MOTIVO_SIN_CONEXION } from "@/features/pwa/use-puede-guardar";
import { CelularDetalle } from "./celular-detalle";
import { CelularesPage } from "./celulares-page";

const AVISO = "La venta no se concretó: está fuera de la tienda.";
const GRUPO = "Venta caída de Apple iPhone 13 128 GB";
const GESTIONAR = ["celulares.ver", "celulares.gestionar", "precios.definir"];

const comun = {
  marca: "Apple",
  modelo: "iPhone 13",
  almacenamiento: "128 GB",
  color: "Azul",
  estadoFisico: "muy_bueno",
  imeiEnmascarado: "•••••••••••7518",
  precioVenta: 450000,
  creadoEn: "2026-11-29T12:00:00Z",
};

const caido = {
  ...comun,
  id: "c1",
  saludBateria: 87,
  defectos: null,
  accesorios: ["caja"],
  otrosAccesorios: null,
  estado: "oculto",
  estadosDisponibles: ["disponible", "archivado"],
  editable: true,
  fotos: [],
  costos: null,
  ventaCaida: true,
};
const publicado = { ...caido, estado: "disponible", estadosDisponibles: ["oculto", "borrador"], ventaCaida: false };

const fila = { ...comun, id: "c1", estado: "oculto", portadaFotoId: null, cantidadFotos: 0, ventaCaida: true };
const filaPublicada = { ...fila, estado: "disponible", ventaCaida: false };
const filaOculta = { ...fila, id: "c2", modelo: "iPhone 12", ventaCaida: false };

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });
const pagina = (items: unknown[]) => ({ items, page: 1, pageSize: 20, totalCount: items.length, totalPages: 1 });
const me = (permisos: string[]) => ({
  uid: "u",
  email: "a@b.com",
  emailVerificado: true,
  nombre: null,
  usuarioId: "id",
  rol: "Gestión",
  permisos,
});

/** `antes` y `despues`: lo que devuelve la ficha o la lista antes y después de un cambio de estado que salió bien. */
function stubApi(permisos: string[], antes: unknown, despues: unknown = antes, errorAlPublicar?: () => Response) {
  let cambiado = false;
  const fetchMock = vi.fn((url: string, init?: RequestInit) => {
    if (url.includes("/api/v1/me")) return Promise.resolve(json(me(permisos)));
    if (url.includes("/historial")) return Promise.resolve(json(pagina([])));
    if (init?.method === "POST" && url.endsWith("/estado")) {
      if (errorAlPublicar) return Promise.resolve(errorAlPublicar());
      cambiado = true;
      return Promise.resolve(json(publicado));
    }
    return Promise.resolve(json(cambiado ? despues : antes));
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

const cambiosDeEstado = (fetchMock: ReturnType<typeof stubApi>) =>
  fetchMock.mock.calls.filter(([url, init]) => init?.method === "POST" && url.endsWith("/estado"));

/** Cambia la dirección sin desmontar la pantalla (Next conserva las pantallas visitadas con su estado). */
function irA(direccion: string) {
  act(() => window.history.replaceState(null, "", direccion));
}

beforeEach(() => {
  mocks.getIdToken.mockResolvedValue("t");
  const original = window.history.replaceState.bind(window.history);
  vi.spyOn(window.history, "replaceState").mockImplementation((...args) => {
    original(...args);
    window.dispatchEvent(new PopStateEvent("popstate"));
  });
  irA("/celulares/c1");
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
  vi.clearAllMocks();
});

describe("un equipo que volvió al local", () => {
  const recomprado = { ...publicado, ventaAnterior: { celularId: "c0", vendidoEn: "2026-12-10T15:00:00Z" } };

  it("la ficha nueva avisa que ese IMEI ya se vendió y lleva a la de esa venta", async () => {
    stubApi(GESTIONAR, recomprado);
    render(<CelularDetalle id="c1" />);
    const aviso = await screen.findByRole("note");
    expect(aviso).toHaveTextContent(/Este IMEI ya se vendió antes, el 10 dic 2026/);
    expect(within(aviso).getByRole("link", { name: "Ver la ficha de esa venta" })).toHaveAttribute("href", "/celulares/c0");
  });

  it("sin venta anterior no dice nada", async () => {
    stubApi(GESTIONAR, { ...publicado, ventaAnterior: null });
    render(<CelularDetalle id="c1" />);
    await screen.findByRole("heading", { name: /iPhone 13/ });
    expect(screen.queryByRole("note")).not.toBeInTheDocument();
  });
});

describe("venta caída en la ficha", () => {
  it("avisa y con un toque vuelve a publicarlo", async () => {
    const fetchMock = stubApi(GESTIONAR, caido, publicado);
    render(<CelularDetalle id="c1" />);

    const grupo = await screen.findByRole("group", { name: GRUPO });
    expect(grupo).toHaveTextContent(AVISO);
    fireEvent.click(await within(grupo).findByRole("button", { name: "Volver a publicar" }));

    expect(await screen.findByText("Estado actualizado: Disponible.")).toBeInTheDocument();
    expect(JSON.parse(String(cambiosDeEstado(fetchMock)[0][1]!.body))).toEqual({ nuevoEstado: "disponible" });
    await waitFor(() => expect(screen.queryByText(AVISO)).not.toBeInTheDocument());
  });

  it("el botón de publicar está una sola vez y archivar sigue en Estado", async () => {
    stubApi(GESTIONAR, caido);
    render(<CelularDetalle id="c1" />);

    expect(await screen.findAllByRole("button", { name: "Volver a publicar" })).toHaveLength(1);
    const estado = screen.getByRole("region", { name: "Estado del celular" });
    expect(within(estado).getByRole("button", { name: "Archivar" })).toBeInTheDocument();
  });

  it('el lápiz "Editar" abre el formulario con los datos cargados', async () => {
    stubApi(GESTIONAR, caido);
    render(<CelularDetalle id="c1" />);

    fireEvent.click(await screen.findByRole("button", { name: "Editar" }));

    const form = screen.getByRole("form", { name: "Editar celular" });
    expect(within(form).getByLabelText("Modelo")).toHaveValue("iPhone 13");
    expect(within(form).getByLabelText(/^Color/)).toHaveValue("Azul");
  });

  it("si no se puede publicar, el error queda en el aviso", async () => {
    stubApi(GESTIONAR, caido, caido, () => json({ title: "Falta el precio.", codigo: "celular_sin_precio" }, 409));
    render(<CelularDetalle id="c1" />);

    fireEvent.click(await screen.findByRole("button", { name: "Volver a publicar" }));

    expect(await within(screen.getByRole("group", { name: GRUPO })).findByRole("alert")).toHaveTextContent("Falta el precio de venta");
    expect(screen.getAllByRole("alert")).toHaveLength(1);

    // Cargado lo que faltaba, el error se va.
    fireEvent.click(screen.getByRole("button", { name: "Editar" }));
    fireEvent.click(within(screen.getByRole("form", { name: "Editar celular" })).getByRole("button", { name: "Guardar cambios" }));
    await screen.findByText("Cambios guardados: Apple iPhone 13.");
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
  });

  it("uno oculto a propósito no lleva el aviso y se vuelve a publicar desde Estado, como siempre", async () => {
    stubApi(GESTIONAR, { ...caido, ventaCaida: false });
    render(<CelularDetalle id="c1" />);

    const estado = await screen.findByRole("region", { name: "Estado del celular" });
    expect(await within(estado).findByRole("button", { name: "Volver a publicar" })).toBeInTheDocument();
    expect(screen.queryByText(AVISO)).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Editar" })).not.toBeInTheDocument();
  });

  it("sin celulares.gestionar se ve el aviso sin acciones", async () => {
    stubApi(["celulares.ver"], caido);
    render(<CelularDetalle id="c1" />);

    expect(await screen.findByText(AVISO)).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Volver a publicar" })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Editar" })).not.toBeInTheDocument();
  });

  it("con ?editar=1 (desde la lista) abre el formulario; al cancelar limpia la dirección y se puede volver a abrir", async () => {
    irA("/celulares/c1?editar=1");
    stubApi(GESTIONAR, caido);
    render(<CelularDetalle id="c1" />);

    const form = await screen.findByRole("form", { name: "Editar celular" });
    expect(within(form).getByLabelText("Modelo")).toHaveValue("iPhone 13");
    fireEvent.click(within(form).getByRole("button", { name: "Cancelar" }));

    expect(screen.queryByRole("form", { name: "Editar celular" })).not.toBeInTheDocument();
    expect(window.location.search).toBe("");

    irA("/celulares/c1?editar=1");
    expect(screen.getByRole("form", { name: "Editar celular" })).toBeInTheDocument();
  });

  it.each([
    ["sin permiso", ["celulares.ver"], caido],
    ["vendido", GESTIONAR, { ...caido, estado: "vendido", estadosDisponibles: [], editable: false, ventaCaida: false }],
  ])("con ?editar=1 pero %s no abre el formulario", async (_caso, permisos, celular) => {
    irA("/celulares/c1?editar=1");
    stubApi(permisos, celular);
    render(<CelularDetalle id="c1" />);

    expect(await screen.findByRole("region", { name: "Datos del celular" })).toBeInTheDocument();
    expect(screen.queryByRole("form", { name: "Editar celular" })).not.toBeInTheDocument();
  });
});

describe("venta caída en la lista", () => {
  it("marca solo los que esperan volver a publicarse; los ocultos a propósito quedan igual", async () => {
    stubApi(GESTIONAR, pagina([fila, filaOculta]));
    render(<CelularesPage />);

    const grupo = await screen.findByRole("group", { name: GRUPO });
    expect(grupo).toHaveTextContent(AVISO);
    expect(await within(grupo).findByRole("link", { name: "Editar" })).toHaveAttribute("href", "/celulares/c1?editar=1");
    expect(screen.getAllByText(AVISO)).toHaveLength(1);
    expect(screen.getByRole("link", { name: /iPhone 12/ })).toHaveTextContent("Oculto");
    // La fila sigue siendo un solo enlace a la ficha: las acciones van afuera.
    expect(within(screen.getByRole("link", { name: /iPhone 13/ })).queryByRole("button")).not.toBeInTheDocument();
  });

  it("vuelve a publicarlo con un toque y actualiza la fila", async () => {
    const fetchMock = stubApi(GESTIONAR, pagina([fila]), pagina([filaPublicada]));
    render(<CelularesPage />);

    fireEvent.click(await screen.findByRole("button", { name: "Volver a publicar" }));

    expect(await screen.findByText("Apple iPhone 13 128 GB: estado actualizado a Disponible.")).toBeInTheDocument();
    await waitFor(() => expect(screen.getByRole("link", { name: /iPhone 13/ })).toHaveTextContent("Disponible"));
    expect(screen.queryByText(AVISO)).not.toBeInTheDocument();
    const [llamada] = cambiosDeEstado(fetchMock);
    expect(llamada[0]).toContain("/api/v1/celulares/c1/estado");
    expect(JSON.parse(String(llamada[1]!.body))).toEqual({ nuevoEstado: "disponible" });
  });

  it.each([
    ["celular_sin_precio", 409, 'Falta el precio de venta: tocá "Editar", cargá el precio y después publicalo.'],
    ["faltan_fotos", 409, "Título del backend"],
    [undefined, 403, "Tu rol no permite cambiar el estado del celular."],
  ])("si el backend responde %s (%s) lo explica en la fila", async (codigo, status, mensaje) => {
    stubApi(GESTIONAR, pagina([fila]), pagina([fila]), () => json({ title: "Título del backend", codigo }, status));
    render(<CelularesPage />);

    fireEvent.click(await screen.findByRole("button", { name: "Volver a publicar" }));

    expect(await within(screen.getByRole("group", { name: GRUPO })).findByRole("alert")).toHaveTextContent(mensaje);
    await waitFor(() => expect(screen.getByRole("button", { name: "Volver a publicar" })).toBeEnabled());
  });

  it("sin celulares.gestionar se ve el aviso sin acciones", async () => {
    stubApi(["celulares.ver"], pagina([fila]));
    render(<CelularesPage />);

    expect(await screen.findByText(AVISO)).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Volver a publicar" })).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Editar" })).not.toBeInTheDocument();
  });

  it.each([
    ["la lista", <CelularesPage key="lista" />, pagina([fila])],
    ["la ficha", <CelularDetalle key="ficha" id="c1" />, caido],
  ])("sin conexión no se publica desde %s", async (_donde, pantalla, datos) => {
    stubApi(GESTIONAR, datos);
    render(<ConexionContext.Provider value="sin-internet">{pantalla}</ConexionContext.Provider>);

    const boton = await screen.findByRole("button", { name: "Volver a publicar" });
    expect(boton).toBeDisabled();
    expect(boton).toHaveAttribute("title", MOTIVO_SIN_CONEXION);
  });
});
