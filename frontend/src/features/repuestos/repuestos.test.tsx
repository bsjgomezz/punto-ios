import { cleanup, fireEvent, render, screen, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  // Referencia estable, como el `user` real del AuthProvider (los efectos dependen de [user]).
  return { getIdToken, user: { email: "a@b.com", getIdToken } };
});

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: vi.fn(), push: vi.fn() }),
  usePathname: () => "/repuestos",
  useSearchParams: () => new URLSearchParams(),
}));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user, signOut: vi.fn() }) }));

import { AccesorioDetalle } from "@/features/accesorios/accesorio-detalle";
import { AccesoriosPage } from "@/features/accesorios/accesorios-page";
import type { Producto, ProductoResumen } from "@/features/accesorios/api";
import { SECCION_REPUESTOS } from "@/features/accesorios/seccion";
import { formatearMonto } from "@/features/reparaciones/api";

const resumen: ProductoResumen = {
  id: "r1",
  tipo: "repuesto",
  tipoNombre: "Repuesto",
  nombre: "Módulo de pantalla iPhone 13",
  marca: "OEM",
  estado: "publicado",
  portadaFotoId: null,
  cantidadVariantes: 1,
  stockTotal: 3,
  precioDesde: 90000,
  precioHasta: 90000,
  stockBajo: false,
};

const ficha = (costo: number | null): Producto => ({
  id: "r1",
  tipo: "repuesto",
  tipoNombre: "Repuesto",
  nombre: "Módulo de pantalla iPhone 13",
  marca: "OEM",
  descripcion: null,
  modelosCompatibles: ["iPhone 13"],
  estado: "publicado",
  fotos: [],
  variantes: [
    {
      id: "v1",
      nombre: "Incell",
      sku: "REP-000001",
      precio: 90000,
      costo,
      stockActual: 3,
      stockReservado: 1,
      disponible: 2,
      stockMinimo: 1,
      activa: true,
      stockBajo: false,
    },
  ],
  creadoEn: "2026-12-01T12:00:00Z",
});

const TECNICO = ["repuestos.ver"];
const GESTION = ["repuestos.ver", "repuestos.ver_costos", "repuestos.gestionar", "compras.ver", "compras.gestionar"];

function me(permisos: string[]) {
  return { uid: "u", email: "a@b.com", emailVerificado: true, nombre: null, usuarioId: "id", rol: "Técnico", permisos };
}

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });
const pagina = (items: unknown[]) => ({ items, page: 1, pageSize: 20, totalCount: items.length, totalPages: 1 });
const pesos = (monto: number) => formatearMonto(monto).replace(/\s/g, " ");

function stubApi(permisos: string[], producto: Producto) {
  const fetchMock = vi.fn((url: string) => {
    if (url.includes("/api/v1/me")) return Promise.resolve(json(me(permisos)));
    if (url.includes("/api/v1/repuestos?")) return Promise.resolve(json(pagina([resumen])));
    if (url.includes("/movimientos")) return Promise.resolve(json(pagina([])));
    if (url.includes("/api/v1/repuestos/r1")) return Promise.resolve(json(producto));
    return Promise.resolve(json({ title: "inesperado" }, 500));
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

const urls = (fetchMock: ReturnType<typeof stubApi>) => fetchMock.mock.calls.map(([url]) => String(url));

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.clearAllMocks();
});

describe("Repuestos", () => {
  it("lista los repuestos desde /api/v1/repuestos, sin filtro de tipo y sin alta para el técnico", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(TECNICO, ficha(null));

    render(<AccesoriosPage seccion={SECCION_REPUESTOS} />);

    const fila = await screen.findByRole("link", { name: /Módulo de pantalla iPhone 13/ });
    expect(fila).toHaveAttribute("href", "/repuestos/r1");
    expect(fila).toHaveTextContent("Stock: 3");
    expect(fila).not.toHaveTextContent("Repuesto ·");
    expect(within(fila).getByText("En uso")).toHaveAttribute("data-estado", "publicado");
    const estados = within(screen.getByLabelText("Estado")).getAllByRole("option").map((o) => o.textContent);
    expect(estados).toEqual(["Todos los estados", "Borrador", "En uso", "Pausado", "Archivado"]);
    expect(screen.getByRole("heading", { level: 1 })).toHaveTextContent("Repuestos");
    expect(screen.getByText(/El stock del taller/)).toBeInTheDocument();
    expect(screen.getByText("1 repuesto")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Volver al panel" })).toHaveAttribute("href", "/panel");
    expect(screen.queryByLabelText("Tipo")).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Nuevo repuesto" })).not.toBeInTheDocument();
    expect(urls(fetchMock).some((u) => u.includes("/api/v1/accesorios"))).toBe(false);
  });

  it("con repuestos.gestionar ofrece Nuevo repuesto, sin selector de tipo", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(GESTION, ficha(null));

    render(<AccesoriosPage seccion={SECCION_REPUESTOS} />);

    fireEvent.click(await screen.findByRole("button", { name: "Nuevo repuesto" }));
    const form = screen.getByRole("form", { name: "Nuevo repuesto" });
    expect(within(form).queryByLabelText("Tipo")).not.toBeInTheDocument();
    expect(within(form).getByRole("button", { name: "Guardar repuesto" })).toBeInTheDocument();
  });

  it("la ficha del técnico muestra stock y reservas, sin costos ni acciones", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(TECNICO, ficha(null));

    render(<AccesorioDetalle id="r1" seccion={SECCION_REPUESTOS} />);

    const tabla = await screen.findByRole("table", { name: /Variantes de Módulo de pantalla/ });
    expect(within(tabla).getByText("Incell")).toBeInTheDocument();
    expect(within(tabla).getByText("(1 reservada)")).toBeInTheDocument();
    expect(within(tabla).queryByRole("columnheader", { name: "Costo" })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /Editar/ })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /Mover stock/ })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Agregar variante" })).not.toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Volver a repuestos" })).toHaveAttribute("href", "/repuestos");
    expect(screen.queryByText(/tienda/i)).not.toBeInTheDocument();
    expect(urls(fetchMock).some((u) => u.endsWith("/api/v1/repuestos/r1"))).toBe(true);
    expect(urls(fetchMock).some((u) => u.includes("/api/v1/accesorios"))).toBe(false);

    fireEvent.click(screen.getByRole("button", { name: "Ver movimientos de Incell" }));
    await vi.waitFor(() =>
      expect(urls(fetchMock).some((u) => u.includes("/api/v1/repuestos/r1/variantes/v1/movimientos"))).toBe(true),
    );
  });

  it("con repuestos.ver_costos y repuestos.gestionar muestra el costo y las acciones", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(GESTION, ficha(45000));

    render(<AccesorioDetalle id="r1" seccion={SECCION_REPUESTOS} />);

    const tabla = await screen.findByRole("table", { name: /Variantes de Módulo de pantalla/ });
    expect(await within(tabla).findByRole("columnheader", { name: "Costo" })).toBeInTheDocument();
    expect(within(tabla).getByText(pesos(45000))).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Editar Incell" })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Mover stock de Incell" })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Editar datos" })).toBeInTheDocument();
    expect(screen.getByText("En uso", { selector: ".estado-chip" })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Pausar" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Ocultar" })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /Publicar/ })).not.toBeInTheDocument();
  });

  it("un repuesto pausado se vuelve a usar y uno en borrador se pone en uso", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(GESTION, { ...ficha(45000), estado: "oculto" });

    const { unmount } = render(<AccesorioDetalle id="r1" seccion={SECCION_REPUESTOS} />);
    expect(await screen.findByRole("button", { name: "Volver a usar" })).toBeInTheDocument();
    expect(screen.getByText("Pausado", { selector: ".estado-chip" })).toBeInTheDocument();
    unmount();

    stubApi(GESTION, { ...ficha(45000), estado: "borrador" });
    render(<AccesorioDetalle id="r1" seccion={SECCION_REPUESTOS} />);
    expect(await screen.findByRole("button", { name: "Poner en uso" })).toBeInTheDocument();
    expect(screen.getByRole("list", { name: "Para ponerlo en uso" })).toBeInTheDocument();
  });
});

describe("Accesorios sin repuestos", () => {
  it("el filtro de tipo de Accesorios ya no ofrece Repuesto", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    vi.stubGlobal(
      "fetch",
      vi.fn((url: string) => Promise.resolve(url.includes("/api/v1/me") ? json(me(["accesorios.ver"])) : json(pagina([])))),
    );

    render(<AccesoriosPage />);

    const tipo = await screen.findByLabelText("Tipo");
    const opciones = within(tipo).getAllByRole("option").map((o) => o.textContent);
    expect(opciones).toContain("Funda");
    expect(opciones).not.toContain("Repuesto");
  });
});
