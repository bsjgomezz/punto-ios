import { act, cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

/** URL de prueba reactiva: router.replace cambia la consulta y useSearchParams se vuelve a leer. */
const navegacion = vi.hoisted(() => {
  const oyentes = new Set<() => void>();
  const estado = {
    consulta: "",
    replace: vi.fn((url: string) => {
      estado.consulta = url.includes("?") ? url.slice(url.indexOf("?") + 1) : "";
      for (const oyente of oyentes) oyente();
    }),
    suscribir: (oyente: () => void) => {
      oyentes.add(oyente);
      return () => oyentes.delete(oyente);
    },
  };
  return estado;
});

vi.mock("next/navigation", async () => {
  const { useMemo, useSyncExternalStore } = await import("react");
  return {
    useRouter: () => ({ replace: navegacion.replace, push: vi.fn() }),
    useSearchParams: () => {
      const consulta = useSyncExternalStore(navegacion.suscribir, () => navegacion.consulta);
      return useMemo(() => new URLSearchParams(consulta), [consulta]);
    },
  };
});

import { accesorioDeEjemplo, json } from "./ejemplos.test-utils";
import { CLAVE_MODELO } from "./modelo-recordado";
import { TiendaPublica } from "./tienda-publica";

const funda15 = accesorioDeEjemplo({ id: "a1", nombre: "Funda iPhone 15", modelosCompatibles: ["iPhone 15"] });
const vidrio13 = accesorioDeEjemplo({
  id: "a2",
  tipo: "vidrio",
  tipoNombre: "Vidrio templado",
  nombre: "Vidrio iPhone 13",
  modelosCompatibles: ["iPhone 13", "iPhone 13 Pro"],
});
const cargador = accesorioDeEjemplo({
  id: "a3",
  tipo: "cargador",
  tipoNombre: "Cargador",
  nombre: "Cargador 20 W",
  modelosCompatibles: [],
  precioDesde: 15000,
  precioHasta: 18000,
  disponibilidad: "ultimas_unidades",
});
const todos = [cargador, funda15, vidrio13];
const MODELOS = ["iPhone 13", "iPhone 13 Pro", "iPhone 15"];

/** Backend falso: /modelos, y la lista filtrada por ?modelo= (compatibles + universales), como el real. */
function stubBackend({ falla = 0 }: { falla?: number } = {}) {
  let fallasRestantes = falla;
  const fetchMock = vi.fn<(entrada: string | URL, init?: RequestInit) => Promise<Response>>(async (entrada) => {
    const url = new URL(String(entrada), "http://localhost");
    if (url.pathname.endsWith("/modelos")) return json(MODELOS);
    if (fallasRestantes > 0) {
      fallasRestantes -= 1;
      return json({ title: "Error" }, 500);
    }
    const modelo = url.searchParams.get("modelo");
    const lista = modelo
      ? todos.filter((a) => a.modelosCompatibles.length === 0 || a.modelosCompatibles.includes(modelo))
      : todos;
    return json(lista);
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

const pedidosDeLista = (fetchMock: ReturnType<typeof stubBackend>) =>
  fetchMock.mock.calls.map(([u]) => String(u)).filter((u) => !u.endsWith("/modelos"));

const tarjetas = () => within(screen.getByRole("list", { name: "Accesorios" })).getAllByRole("article");
const nombres = () => tarjetas().map((t) => within(t).getByRole("heading").textContent);
const chips = () => screen.getByRole("group", { name: "¿Qué iPhone tenés?" });

beforeEach(() => {
  navegacion.consulta = "";
  navegacion.replace.mockClear();
  window.localStorage.clear();
  vi.stubEnv("NEXT_PUBLIC_WHATSAPP_NUMERO", "5493498522613");
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.unstubAllEnvs();
});

describe("TiendaPublica", () => {
  it("pide la lista sin token y muestra las tarjetas en el orden del backend, con esqueletos mientras carga", async () => {
    const fetchMock = stubBackend();
    render(<TiendaPublica />);

    expect(screen.getByRole("heading", { level: 1, name: "Accesorios para tu iPhone." })).toBeInTheDocument();
    expect(screen.getByRole("status")).toHaveTextContent("Cargando accesorios…");
    await waitFor(() => expect(nombres()).toEqual(["Cargador 20 W", "Funda iPhone 15", "Vidrio iPhone 13"]));

    const [url, init] = fetchMock.mock.calls.find(([u]) => !String(u).endsWith("/modelos"))!;
    expect(String(url)).toMatch(/\/api\/v1\/publico\/accesorios$/);
    expect(new Headers(init?.headers).has("Authorization")).toBe(false);
    expect(screen.getByText("3 accesorios")).toBeInTheDocument();
    expect(screen.getByText("Últimas unidades")).toHaveAttribute("data-disponibilidad", "ultimas_unidades");
  });

  it("los chips de modelo vienen de /modelos con 'Todos'; elegir uno filtra (compatibles + universales), lo pone en la URL y lo recuerda", async () => {
    const fetchMock = stubBackend();
    render(<TiendaPublica />);
    await waitFor(() => expect(tarjetas()).toHaveLength(3));

    expect(within(chips()).getAllByRole("button").map((b) => b.textContent)).toEqual(["Todos", ...MODELOS]);
    expect(within(chips()).getByRole("button", { name: "Todos" })).toHaveAttribute("aria-pressed", "true");
    expect(screen.queryByText(/Mostrando accesorios para/)).not.toBeInTheDocument();

    fireEvent.click(within(chips()).getByRole("button", { name: "iPhone 13" }));

    expect(navegacion.replace).toHaveBeenLastCalledWith("/tienda?modelo=iPhone+13", { scroll: false });
    expect(window.localStorage.getItem(CLAVE_MODELO)).toBe("iPhone 13");
    await waitFor(() => expect(nombres()).toEqual(["Cargador 20 W", "Vidrio iPhone 13"]));
    expect(pedidosDeLista(fetchMock).at(-1)).toMatch(/\/api\/v1\/publico\/accesorios\?modelo=iPhone\+13$/);
    expect(within(chips()).getByRole("button", { name: "iPhone 13" })).toHaveAttribute("aria-pressed", "true");
    expect(screen.getByText(/Mostrando accesorios para/)).toHaveTextContent("Mostrando accesorios para iPhone 13");

    fireEvent.click(within(chips()).getByRole("button", { name: "Todos" }));
    expect(navegacion.replace).toHaveBeenLastCalledWith("/tienda", { scroll: false });
    expect(window.localStorage.getItem(CLAVE_MODELO)).toBeNull();
    await waitFor(() => expect(tarjetas()).toHaveLength(3));
    expect(screen.queryByText(/Mostrando accesorios para/)).not.toBeInTheDocument();
  });

  it("?modelo= de un link compartido manda: filtra desde el primer pedido y se recuerda", async () => {
    window.localStorage.setItem(CLAVE_MODELO, "iPhone 13");
    navegacion.consulta = "modelo=iPhone+15";
    const fetchMock = stubBackend();
    render(<TiendaPublica />);

    await waitFor(() => expect(nombres()).toEqual(["Cargador 20 W", "Funda iPhone 15"]));
    expect(pedidosDeLista(fetchMock)).toHaveLength(1);
    expect(pedidosDeLista(fetchMock)[0]).toMatch(/\?modelo=iPhone\+15$/);
    expect(window.localStorage.getItem(CLAVE_MODELO)).toBe("iPhone 15");
    expect(navegacion.replace).not.toHaveBeenCalled();
  });

  it("sin ?modelo=, usa el recordado y lo pasa a la URL para poder compartirlo", async () => {
    window.localStorage.setItem(CLAVE_MODELO, "iPhone 13");
    const fetchMock = stubBackend();
    render(<TiendaPublica />);

    await waitFor(() => expect(nombres()).toEqual(["Cargador 20 W", "Vidrio iPhone 13"]));
    expect(navegacion.replace).toHaveBeenCalledWith("/tienda?modelo=iPhone+13", { scroll: false });
    expect(pedidosDeLista(fetchMock).every((u) => u.endsWith("?modelo=iPhone+13"))).toBe(true);
  });

  it("con el almacenamiento bloqueado la tienda anda igual", async () => {
    const lectura = vi.spyOn(Storage.prototype, "getItem").mockImplementation(() => {
      throw new Error("bloqueado");
    });
    const escritura = vi.spyOn(Storage.prototype, "setItem").mockImplementation(() => {
      throw new Error("bloqueado");
    });
    try {
      stubBackend();
      render(<TiendaPublica />);
      await waitFor(() => expect(tarjetas()).toHaveLength(3));

      fireEvent.click(within(chips()).getByRole("button", { name: "iPhone 15" }));
      await waitFor(() => expect(nombres()).toEqual(["Cargador 20 W", "Funda iPhone 15"]));
    } finally {
      lectura.mockRestore();
      escritura.mockRestore();
    }
  });

  it("un modelo que no está en /modelos igual aparece como chip elegido, para poder soltarlo", async () => {
    navegacion.consulta = "modelo=iPhone+11";
    stubBackend();
    render(<TiendaPublica />);

    await waitFor(() => expect(nombres()).toEqual(["Cargador 20 W"]));
    expect(within(chips()).getByRole("button", { name: "iPhone 11" })).toHaveAttribute("aria-pressed", "true");
  });

  it("las pestañas de tipo salen de la lista y filtran la grilla", async () => {
    stubBackend();
    render(<TiendaPublica />);
    await waitFor(() => expect(tarjetas()).toHaveLength(3));

    const pestanas = screen.getByRole("group", { name: "Tipo de accesorio" });
    expect(within(pestanas).getAllByRole("button").map((b) => b.textContent)).toEqual([
      "Todos",
      "Cargador",
      "Funda",
      "Vidrio templado",
    ]);

    fireEvent.click(within(pestanas).getByRole("button", { name: "Vidrio templado" }));
    expect(within(pestanas).getByRole("button", { name: "Vidrio templado" })).toHaveAttribute("aria-pressed", "true");
    expect(nombres()).toEqual(["Vidrio iPhone 13"]);
    expect(screen.getByText("1 accesorio")).toBeInTheDocument();

    // Al cambiar de modelo, un tipo que ya no está vuelve a "Todos".
    fireEvent.click(within(chips()).getByRole("button", { name: "iPhone 15" }));
    await waitFor(() => expect(nombres()).toEqual(["Cargador 20 W", "Funda iPhone 15"]));
  });

  it("sin accesorios para el modelo elegido lo dice y ofrece ver todos o escribir", async () => {
    navegacion.consulta = "modelo=iPhone+15";
    vi.stubGlobal(
      "fetch",
      vi.fn(async (entrada: string) => (String(entrada).endsWith("/modelos") ? json(MODELOS) : json([]))),
    );
    render(<TiendaPublica />);

    expect(await screen.findByText(/Por ahora no tenemos accesorios para iPhone 15/)).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Escribinos por WhatsApp" }).getAttribute("href")).toMatch(
      /^https:\/\/wa\.me\/5493498522613\?text=/,
    );
    fireEvent.click(screen.getByRole("button", { name: "Ver todos los accesorios" }));
    expect(navegacion.replace).toHaveBeenLastCalledWith("/tienda", { scroll: false });
  });

  it("sin nada publicado invita a escribir por WhatsApp y no muestra chips", async () => {
    vi.stubGlobal(
      "fetch",
      vi.fn(async (entrada: string) => (String(entrada).endsWith("/modelos") ? json([]) : json([]))),
    );
    render(<TiendaPublica />);

    expect(await screen.findByText(/Ahora no tenemos accesorios publicados/)).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Escribinos por WhatsApp" })).toBeInTheDocument();
    expect(screen.queryByRole("group", { name: "¿Qué iPhone tenés?" })).not.toBeInTheDocument();
  });

  it("si falla, avisa y permite reintentar", async () => {
    stubBackend({ falla: 1 });
    render(<TiendaPublica />);

    expect(await screen.findByRole("alert")).toHaveTextContent(
      "No pudimos cargar los accesorios. Probá de nuevo en unos minutos.",
    );
    await act(async () => {
      fireEvent.click(screen.getByRole("button", { name: "Reintentar" }));
    });
    await waitFor(() => expect(tarjetas()).toHaveLength(3));
  });
});
