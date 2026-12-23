import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  // Referencia estable, como el `user` real del AuthProvider (los efectos dependen de [user]).
  return { getIdToken, signOut: vi.fn(), push: vi.fn(), user: { email: "dueno@puntoios.com", getIdToken } };
});

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: vi.fn(), push: mocks.push }),
  usePathname: () => "/celulares",
  useSearchParams: () => new URLSearchParams(),
}));
vi.mock("@/features/auth/auth-provider", () => ({
  useAuth: () => ({ user: mocks.user, signOut: mocks.signOut }),
}));

import { formatearMonto } from "@/features/reparaciones/api";
import { CelularesPage } from "./celulares-page";

const iphone = {
  id: "c1",
  marca: "Apple",
  modelo: "iPhone 13",
  almacenamiento: "128 GB",
  color: "Azul",
  estadoFisico: "muy_bueno",
  imeiEnmascarado: "•••••••••••7518",
  estado: "disponible",
  precioVenta: 450000 as number | null,
  portadaFotoId: null,
  cantidadFotos: 0,
  creadoEn: "2026-11-29T12:00:00Z",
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

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
  vi.clearAllMocks();
});

describe("CelularesPage", () => {
  it("lista los celulares con la fila entera como enlace a la ficha", async () => {
    mocks.getIdToken.mockResolvedValue("token-1");
    const fetchMock = stubApi((url) => (url.includes("/api/v1/me") ? json(me(["celulares.ver"])) : json(pagina([iphone]))));

    render(<CelularesPage />);

    const fila = await screen.findByRole("link", { name: /Apple iPhone 13 128 GB/ });
    expect(fila).toHaveAttribute("href", "/celulares/c1");
    expect(fila).toHaveTextContent("Azul");
    expect(fila).toHaveTextContent("Estado físico: Muy bueno");
    expect(fila).toHaveTextContent(formatearMonto(450000).replace(/\s/g, " "));
    expect(fila).toHaveTextContent("Disponible");
    expect(fila).not.toHaveTextContent("7518");
    expect(screen.getByText("1 celular")).toBeInTheDocument();
    const llamada = fetchMock.mock.calls.find(([url]) => url.includes("/api/v1/celulares"))!;
    expect((llamada[1]!.headers as Record<string, string>).Authorization).toBe("Bearer token-1");
  });

  it("muestra la portada descargada con el token", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    vi.spyOn(URL, "createObjectURL").mockReturnValue("blob:portada");
    vi.spyOn(URL, "revokeObjectURL").mockImplementation(() => {});
    const fetchMock = stubApi((url) => {
      if (url.includes("/api/v1/me")) return json(me(["celulares.ver"]));
      // Cuerpo como texto: un Blob de jsdom no sirve como cuerpo de Response en todas las versiones de Node.
      if (url.includes("/fotos/f1")) return new Response("jpeg", { status: 200 });
      return json(pagina([{ ...iphone, portadaFotoId: "f1", cantidadFotos: 2 }]));
    });

    const { container } = render(<CelularesPage />);

    await waitFor(() => expect(container.querySelector("img")).toHaveAttribute("src", "blob:portada"));
    expect(fetchMock.mock.calls.some(([url]) => url.endsWith("/api/v1/celulares/c1/fotos/f1"))).toBe(true);
  });

  it("busca y filtra por estado", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi((url) => (url.includes("/api/v1/me") ? json(me(["celulares.ver"])) : json(pagina([iphone]))));
    render(<CelularesPage />);
    await screen.findByRole("link", { name: /iPhone 13/ });

    fireEvent.change(screen.getByLabelText("Buscar celulares"), { target: { value: "7518" } });
    fireEvent.click(screen.getByRole("button", { name: "Buscar" }));
    await waitFor(() => expect(fetchMock.mock.calls.some(([url]) => url.includes("q=7518"))).toBe(true));

    fireEvent.change(screen.getByLabelText("Estado"), { target: { value: "archivado" } });
    await waitFor(() =>
      expect(fetchMock.mock.calls.some(([url]) => url.includes("estado=archivado") && url.includes("q=7518"))).toBe(true),
    );
  });

  it("explica cuando no hay celulares y pagina", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi((url) => {
      if (url.includes("/api/v1/me")) return json(me(["celulares.ver"]));
      return url.includes("page=2") ? json(pagina([iphone], 21, 2, 2)) : json(pagina([iphone], 21, 1, 2));
    });

    render(<CelularesPage />);
    await screen.findByText("Página 1 de 2");
    fireEvent.click(screen.getByRole("button", { name: "Siguiente" }));

    await screen.findByText("Página 2 de 2");
    expect(fetchMock.mock.calls.some(([url]) => url.includes("page=2"))).toBe(true);
  });

  it("sin celulares.gestionar no ofrece cargar", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi((url) => (url.includes("/api/v1/me") ? json(me(["celulares.ver"])) : json(pagina([]))));

    render(<CelularesPage />);

    expect(await screen.findByText("Todavía no hay celulares cargados.")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Cargar celular" })).not.toBeInTheDocument();
  });

  it("avisa si el rol no permite verlos (403)", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi((url) => (url.includes("/api/v1/me") ? json(me([])) : new Response("", { status: 403 })));

    render(<CelularesPage />);

    expect(await screen.findByText("Tu rol no permite ver los celulares en venta.")).toBeInTheDocument();
  });

  it("el alta valida IMEI y estado físico antes de enviar", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi((url) =>
      url.includes("/api/v1/me") ? json(me(["celulares.ver", "celulares.gestionar"])) : json(pagina([])),
    );
    render(<CelularesPage />);
    fireEvent.click(await screen.findByRole("button", { name: "Cargar celular" }));

    const form = screen.getByRole("form", { name: "Cargar celular" });
    expect(screen.getByLabelText("Marca")).toHaveValue("Apple");
    fireEvent.change(screen.getByLabelText("Modelo"), { target: { value: "iPhone 13" } });
    fireEvent.change(screen.getByLabelText("Almacenamiento"), { target: { value: "128 GB" } });
    fireEvent.submit(form);
    expect(await screen.findByText("El IMEI es obligatorio.")).toBeInTheDocument();

    fireEvent.change(screen.getByLabelText("IMEI"), { target: { value: "490154203237518" } });
    fireEvent.submit(form);
    expect(await screen.findByText("Elegí el estado físico del equipo.")).toBeInTheDocument();

    fireEvent.change(screen.getByLabelText("Estado físico"), { target: { value: "bueno" } });
    fireEvent.change(screen.getByLabelText("Salud de batería en % (opcional)"), { target: { value: "130" } });
    fireEvent.submit(form);
    expect(await screen.findByText("La salud de la batería va de 0 a 100 %.")).toBeInTheDocument();

    expect(fetchMock.mock.calls.some(([, init]) => init?.method === "POST")).toBe(false);
  });

  it("carga un celular con sus accesorios y abre la ficha", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi((url, init) => {
      if (url.includes("/api/v1/me")) return json(me(["celulares.ver", "celulares.gestionar"]));
      if (init?.method === "POST") return json({ ...iphone, id: "nuevo", estado: "borrador" }, 201);
      return json(pagina([]));
    });
    render(<CelularesPage />);
    fireEvent.click(await screen.findByRole("button", { name: "Cargar celular" }));

    fireEvent.change(screen.getByLabelText("Modelo"), { target: { value: "iPhone 13" } });
    fireEvent.change(screen.getByLabelText("Almacenamiento"), { target: { value: "128 GB" } });
    fireEvent.change(screen.getByLabelText("Estado físico"), { target: { value: "excelente" } });
    fireEvent.change(screen.getByLabelText("Salud de batería en % (opcional)"), { target: { value: "88" } });
    fireEvent.change(screen.getByLabelText("IMEI"), { target: { value: "490154203237518" } });
    fireEvent.click(screen.getByRole("checkbox", { name: "Caja" }));
    fireEvent.click(screen.getByRole("checkbox", { name: "Cargador" }));
    fireEvent.click(screen.getByRole("button", { name: "Guardar celular" }));

    await waitFor(() => expect(mocks.push).toHaveBeenCalledWith("/celulares/nuevo"));
    const [url, init] = fetchMock.mock.calls.find(([, i]) => i?.method === "POST")!;
    expect(url).toMatch(/\/api\/v1\/celulares$/);
    expect(JSON.parse(String(init!.body))).toEqual({
      marca: "Apple",
      modelo: "iPhone 13",
      almacenamiento: "128 GB",
      estadoFisico: "excelente",
      saludBateria: 88,
      accesorios: ["caja", "cargador"],
      imei: "490154203237518",
    });
  });

  it("si el IMEI ya está en otro celular indica cuál es", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi((url, init) => {
      if (url.includes("/api/v1/me")) return json(me(["celulares.ver", "celulares.gestionar"]));
      if (init?.method === "POST") {
        return json(
          {
            title: "Ese IMEI ya está cargado en otro celular en venta.",
            codigo: "imei_duplicado",
            celular: { id: "otro", marca: "Apple", modelo: "iPhone 12", almacenamiento: "64 GB", estado: "oculto" },
          },
          409,
        );
      }
      return json(pagina([]));
    });
    render(<CelularesPage />);
    fireEvent.click(await screen.findByRole("button", { name: "Cargar celular" }));
    fireEvent.change(screen.getByLabelText("Modelo"), { target: { value: "iPhone 13" } });
    fireEvent.change(screen.getByLabelText("Almacenamiento"), { target: { value: "128 GB" } });
    fireEvent.change(screen.getByLabelText("Estado físico"), { target: { value: "bueno" } });
    fireEvent.change(screen.getByLabelText("IMEI"), { target: { value: "490154203237518" } });
    fireEvent.click(screen.getByRole("button", { name: "Guardar celular" }));

    const enlace = await screen.findByRole("link", { name: "Apple iPhone 12 64 GB" });
    expect(enlace).toHaveAttribute("href", "/celulares/otro");
    expect(screen.getByRole("alert")).toHaveTextContent("(Oculto)");
    expect(mocks.push).not.toHaveBeenCalled();
  });

  it("una fila sin precio de venta dice Sin precio", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi((url) =>
      url.includes("/api/v1/me") ? json(me(["celulares.ver"])) : json(pagina([{ ...iphone, precioVenta: null }])),
    );

    render(<CelularesPage />);

    const fila = await screen.findByRole("link", { name: /Apple iPhone 13 128 GB/ });
    expect(fila).toHaveTextContent("Sin precio");
    expect(fila).not.toHaveTextContent("$");
  });

  it("el alta manda el precio de venta y valida que sea mayor a cero", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi((url, init) => {
      if (url.includes("/api/v1/me")) return json(me(["celulares.ver", "celulares.gestionar", "precios.definir"]));
      if (init?.method === "POST") return json({ ...iphone, id: "nuevo", estado: "borrador" }, 201);
      return json(pagina([]));
    });
    render(<CelularesPage />);
    fireEvent.click(await screen.findByRole("button", { name: "Cargar celular" }));

    const form = screen.getByRole("form", { name: "Cargar celular" });
    fireEvent.change(screen.getByLabelText("Modelo"), { target: { value: "iPhone 13" } });
    fireEvent.change(screen.getByLabelText("Almacenamiento"), { target: { value: "128 GB" } });
    fireEvent.change(screen.getByLabelText("Estado físico"), { target: { value: "excelente" } });
    fireEvent.change(screen.getByLabelText("IMEI"), { target: { value: "490154203237518" } });
    fireEvent.change(screen.getByLabelText("Precio de venta"), { target: { value: "-5" } });
    fireEvent.submit(form);
    expect(await screen.findByRole("alert")).toHaveTextContent("El precio de venta tiene que ser mayor a cero");
    expect(fetchMock.mock.calls.some(([, init]) => init?.method === "POST")).toBe(false);

    fireEvent.change(screen.getByLabelText("Precio de venta"), { target: { value: "450000" } });
    fireEvent.submit(form);

    await waitFor(() => expect(mocks.push).toHaveBeenCalledWith("/celulares/nuevo"));
    const [, init] = fetchMock.mock.calls.find(([, i]) => i?.method === "POST")!;
    expect(JSON.parse(String(init!.body))).toMatchObject({ modelo: "iPhone 13", precioVenta: 450000 });
  });

  it("sin permiso de precios carga el celular sin precio y dice quién lo pone", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi((url, init) => {
      if (url.includes("/api/v1/me")) return json(me(["celulares.ver", "celulares.gestionar"]));
      if (init?.method === "POST") return json({ ...iphone, id: "nuevo", estado: "borrador" }, 201);
      return json(pagina([]));
    });
    render(<CelularesPage />);
    fireEvent.click(await screen.findByRole("button", { name: "Cargar celular" }));

    const form = screen.getByRole("form", { name: "Cargar celular" });
    expect(screen.getByRole("group", { name: "Precio de venta" })).toHaveTextContent("Sin precioLo pone Gestión.");
    fireEvent.change(screen.getByLabelText("Modelo"), { target: { value: "iPhone 13" } });
    fireEvent.change(screen.getByLabelText("Almacenamiento"), { target: { value: "128 GB" } });
    fireEvent.change(screen.getByLabelText("Estado físico"), { target: { value: "excelente" } });
    fireEvent.change(screen.getByLabelText("IMEI"), { target: { value: "490154203237518" } });
    fireEvent.submit(form);

    await waitFor(() => expect(mocks.push).toHaveBeenCalledWith("/celulares/nuevo"));
    const [, init] = fetchMock.mock.calls.find(([, i]) => i?.method === "POST")!;
    expect(JSON.parse(String(init!.body))).not.toHaveProperty("precioVenta");
  });
});
