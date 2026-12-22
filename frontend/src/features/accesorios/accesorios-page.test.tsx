import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  // Referencia estable, como el `user` real del AuthProvider (los efectos dependen de [user]).
  return { getIdToken, signOut: vi.fn(), push: vi.fn(), user: { email: "dueno@puntoios.com", getIdToken } };
});

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: vi.fn(), push: mocks.push }),
  usePathname: () => "/accesorios",
  useSearchParams: () => new URLSearchParams(),
}));
vi.mock("@/features/auth/auth-provider", () => ({
  useAuth: () => ({ user: mocks.user, signOut: mocks.signOut }),
}));

import { formatearMonto } from "@/features/reparaciones/api";
import { AccesoriosPage } from "./accesorios-page";

const funda = {
  id: "p1",
  tipo: "funda",
  tipoNombre: "Funda",
  nombre: "Funda de silicona MagSafe",
  marca: "Apple",
  estado: "publicado",
  portadaFotoId: null as string | null,
  cantidadVariantes: 2,
  stockTotal: 3,
  precioDesde: 15000 as number | null,
  precioHasta: 18000 as number | null,
  stockBajo: true,
};

function pagina(items: unknown[], totalCount = items.length, page = 1, totalPages = 1) {
  return { items, page, pageSize: 20, totalCount, totalPages };
}

function me(permisos: string[]) {
  return { uid: "u", email: "dueno@puntoios.com", emailVerificado: true, nombre: null, usuarioId: "id", rol: "Gestión", permisos };
}

type Handler = (url: string, init?: RequestInit) => Response | Promise<Response>;

function stubApi(handler: Handler) {
  const fetchMock = vi.fn((url: string, init?: RequestInit) => Promise.resolve(handler(url, init)));
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });
const pesos = (monto: number) => formatearMonto(monto).replace(/\s/g, " ");

/** URLs del listado pedidas hasta ahora (sin /me). */
const listados = (fetchMock: ReturnType<typeof stubApi>) =>
  fetchMock.mock.calls.map(([url]) => String(url)).filter((url) => url.includes("/api/v1/accesorios?"));

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
  vi.clearAllMocks();
});

describe("AccesoriosPage", () => {
  it("lista los accesorios con la fila entera como enlace y la marca de stock bajo", async () => {
    mocks.getIdToken.mockResolvedValue("token-1");
    const fetchMock = stubApi((url) => (url.includes("/api/v1/me") ? json(me(["accesorios.ver"])) : json(pagina([funda]))));

    render(<AccesoriosPage />);

    const fila = await screen.findByRole("link", { name: /Funda de silicona MagSafe/ });
    expect(fila).toHaveAttribute("href", "/accesorios/p1");
    expect(fila).toHaveTextContent("Apple");
    expect(fila).toHaveTextContent("Funda");
    expect(fila).toHaveTextContent(`${pesos(15000)} a ${pesos(18000)}`);
    expect(fila).toHaveTextContent("Stock: 3");
    expect(fila).toHaveTextContent("Stock bajo");
    expect(fila).toHaveTextContent("Publicado");
    expect(screen.getByText("1 accesorio")).toBeInTheDocument();
    const llamada = fetchMock.mock.calls.find(([url]) => url.includes("/api/v1/accesorios?"))!;
    expect((llamada[1]!.headers as Record<string, string>).Authorization).toBe("Bearer token-1");
  });

  it("sin variantes muestra 'Sin variantes' y sin stock bajo no pone la marca", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi((url) =>
      url.includes("/api/v1/me")
        ? json(me(["accesorios.ver"]))
        : json(pagina([{ ...funda, precioDesde: null, precioHasta: null, cantidadVariantes: 0, stockTotal: 0, stockBajo: false, estado: "borrador" }])),
    );

    render(<AccesoriosPage />);

    const fila = await screen.findByRole("link", { name: /Funda de silicona MagSafe/ });
    expect(fila).toHaveTextContent("Sin variantes");
    expect(fila).not.toHaveTextContent("Stock bajo");
    expect(fila).toHaveTextContent("Borrador");
  });

  it("busca y filtra por tipo, estado y stock bajo (vuelve a la página 1)", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi((url) => (url.includes("/api/v1/me") ? json(me(["accesorios.ver"])) : json(pagina([funda]))));

    render(<AccesoriosPage />);
    await screen.findByRole("link", { name: /Funda de silicona/ });

    fireEvent.change(screen.getByLabelText("Buscar accesorios"), { target: { value: "  iphone 13 " } });
    fireEvent.click(screen.getByRole("button", { name: "Buscar" }));
    await waitFor(() => expect(listados(fetchMock).some((u) => u.includes("buscar=iphone+13"))).toBe(true));

    fireEvent.change(screen.getByLabelText("Tipo"), { target: { value: "cargador" } });
    await waitFor(() => expect(listados(fetchMock).some((u) => u.includes("tipo=cargador"))).toBe(true));

    fireEvent.change(screen.getByLabelText("Estado"), { target: { value: "oculto" } });
    await waitFor(() => expect(listados(fetchMock).some((u) => u.includes("estado=oculto"))).toBe(true));

    fireEvent.click(screen.getByRole("checkbox", { name: "Stock bajo" }));
    await waitFor(() => expect(listados(fetchMock).some((u) => u.includes("stockBajo=true"))).toBe(true));

    const ultima = new URL(listados(fetchMock).at(-1)!, "http://x");
    expect(ultima.searchParams.get("buscar")).toBe("iphone 13");
    expect(ultima.searchParams.get("tipo")).toBe("cargador");
    expect(ultima.searchParams.get("estado")).toBe("oculto");
    expect(ultima.searchParams.get("stockBajo")).toBe("true");
    expect(ultima.searchParams.get("page")).toBe("1");
    expect(listados(fetchMock)[0]).not.toContain("stockBajo");
  });

  it("sin resultados con filtros lo dice", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi((url) => {
      if (url.includes("/api/v1/me")) return json(me(["accesorios.ver"]));
      return json(pagina(url.includes("stockBajo=true") ? [] : [funda]));
    });

    render(<AccesoriosPage />);
    await screen.findByRole("link", { name: /Funda de silicona/ });
    fireEvent.click(screen.getByRole("checkbox", { name: "Stock bajo" }));

    expect(await screen.findByText("Ningún accesorio coincide con la búsqueda.")).toBeInTheDocument();
  });

  it("pagina con Siguiente", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi((url) => {
      if (url.includes("/api/v1/me")) return json(me(["accesorios.ver"]));
      return url.includes("page=2") ? json(pagina([funda], 21, 2, 2)) : json(pagina([funda], 21, 1, 2));
    });

    render(<AccesoriosPage />);
    expect(await screen.findByText("Página 1 de 2")).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Siguiente" }));

    expect(await screen.findByText("Página 2 de 2")).toBeInTheDocument();
    expect(listados(fetchMock).some((u) => u.includes("page=2"))).toBe(true);
  });

  it("'Nuevo accesorio' solo con accesorios.gestionar", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi((url) => (url.includes("/api/v1/me") ? json(me(["accesorios.ver"])) : json(pagina([funda]))));

    render(<AccesoriosPage />);
    await screen.findByRole("link", { name: /Funda de silicona/ });
    await new Promise((r) => setTimeout(r, 0));

    expect(screen.queryByRole("button", { name: "Nuevo accesorio" })).not.toBeInTheDocument();
  });

  it("crea un accesorio con sus modelos compatibles y va a la ficha", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi((url, init) => {
      if (url.includes("/api/v1/me")) return json(me(["accesorios.ver", "accesorios.gestionar"]));
      if (init?.method === "POST") return json({ ...funda, id: "nuevo", descripcion: null, modelosCompatibles: [], fotos: [], variantes: [], creadoEn: "" }, 201);
      return json(pagina([]));
    });

    render(<AccesoriosPage />);
    fireEvent.click(await screen.findByRole("button", { name: "Nuevo accesorio" }));
    fireEvent.change(screen.getByLabelText("Tipo", { selector: "#accesorio-tipo" }), { target: { value: "funda" } });
    fireEvent.change(screen.getByLabelText("Nombre"), { target: { value: "Funda MagSafe" } });
    fireEvent.change(screen.getByRole("combobox", { name: "Modelos compatibles" }), { target: { value: "iPhone 13" } });
    fireEvent.click(screen.getByRole("button", { name: "Agregar modelo" }));
    // Lo que quedó escrito también se guarda.
    fireEvent.change(screen.getByRole("combobox", { name: "Modelos compatibles" }), { target: { value: "iPhone 13 Pro" } });
    fireEvent.click(screen.getByRole("button", { name: "Guardar accesorio" }));

    await waitFor(() => expect(mocks.push).toHaveBeenCalledWith("/accesorios/nuevo"));
    const post = fetchMock.mock.calls.find(([, init]) => init?.method === "POST")!;
    expect(post[0]).toMatch(/\/api\/v1\/accesorios$/);
    expect(JSON.parse(String(post[1]!.body))).toEqual({
      tipo: "funda",
      nombre: "Funda MagSafe",
      modelosCompatibles: ["iPhone 13", "iPhone 13 Pro"],
    });
  });

  it("sin permiso de ver avisa", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi((url) => (url.includes("/api/v1/me") ? json(me([])) : json({ title: "Prohibido" }, 403)));

    render(<AccesoriosPage />);

    expect(await screen.findByText("Tu rol no permite ver los accesorios.")).toBeInTheDocument();
  });
});
