import { cleanup, render, screen, waitFor } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  // Referencia estable, como el `user` real del AuthProvider (los efectos dependen de [user]).
  return { getIdToken, user: { email: "a@b.com", getIdToken } };
});

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: vi.fn(), push: vi.fn() }),
  usePathname: () => "/celulares",
  useSearchParams: () => new URLSearchParams(),
}));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user, signOut: vi.fn() }) }));

import { CelularesPage } from "./celulares-page";

const HORA = 3_600_000;

const celular = (id: string, estado: string, modelo: string) => ({
  id,
  marca: "Apple",
  modelo,
  almacenamiento: "128 GB",
  color: null,
  estadoFisico: "bueno",
  imeiEnmascarado: "•••••••••••7518",
  estado,
  precioVenta: 900000,
  portadaFotoId: null,
  cantidadFotos: 0,
  creadoEn: "2026-11-29T12:00:00Z",
});

const pagina = (items: unknown[]) => ({ items, page: 1, pageSize: 20, totalCount: items.length, totalPages: 1 });
const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });
const me = { uid: "u", email: "a@b.com", emailVerificado: true, nombre: null, usuarioId: "id", rol: "Ventas", permisos: ["celulares.ver"] };

const reservaDe = (celularId: string, venceEn: string) => ({
  id: `r-${celularId}`,
  celularId,
  marca: "Apple",
  modelo: "x",
  almacenamiento: "128 GB",
  color: null,
  cliente: { id: "cl1", nombre: "Ana Pérez", telefono: "3498 123456" },
  precioAcordado: 900000,
  montoSena: 180000,
  metodoPagoSena: "efectivo",
  creadaEn: "2026-12-01T12:00:00Z",
  venceEn,
  estado: "activa",
  destinoSena: "pendiente",
  nota: null,
  motivoCancelacion: null,
});

function stubApi(celulares: unknown[], reservas: Response | (() => Response)) {
  const fetchMock = vi.fn((url: string) => {
    if (url.includes("/api/v1/me")) return Promise.resolve(json(me));
    if (url.includes("/api/v1/celulares/reservas")) return Promise.resolve(typeof reservas === "function" ? reservas() : reservas);
    return Promise.resolve(json(pagina(celulares)));
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
  vi.clearAllMocks();
});

describe("CelularesPage con reservas", () => {
  it('el chip "Reservado" muestra "vence en X h" o "vencida"', async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(
      [celular("c1", "reservado", "iPhone 13"), celular("c2", "reservado", "iPhone 12"), celular("c3", "disponible", "iPhone 11")],
      () =>
        json(
          pagina([
            reservaDe("c1", new Date(Date.now() + 5 * HORA + 10 * 60_000).toISOString()),
            reservaDe("c2", new Date(Date.now() - HORA).toISOString()),
          ]),
        ),
    );
    render(<CelularesPage />);

    const fila13 = await screen.findByRole("link", { name: /Apple iPhone 13 128 GB/ });
    expect(fila13).toHaveTextContent("Reservado · vence en 5 h");
    const fila12 = screen.getByRole("link", { name: /Apple iPhone 12 128 GB/ });
    expect(fila12).toHaveTextContent("Reservado · vencida");
    expect(screen.getByRole("link", { name: /Apple iPhone 11 128 GB/ })).toHaveTextContent("Disponible");
    expect(screen.getByRole("link", { name: /Apple iPhone 11 128 GB/ })).not.toHaveTextContent("vence");
    expect(fetchMock.mock.calls.some(([url]) => url.includes("/api/v1/celulares/reservas?estado=activas&page=1&pageSize=100"))).toBe(
      true,
    );
  });

  it("sin reservados en la página no pide las reservas", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi([celular("c3", "disponible", "iPhone 11")], json(pagina([])));
    render(<CelularesPage />);

    await screen.findByRole("link", { name: /Apple iPhone 11 128 GB/ });
    expect(fetchMock.mock.calls.some(([url]) => url.includes("/reservas"))).toBe(false);
  });

  it("si las reservas no se pueden leer, la lista se muestra igual sin el vencimiento", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi([celular("c1", "reservado", "iPhone 13")], () => json({ title: "Error" }, 500));
    render(<CelularesPage />);

    const fila = await screen.findByRole("link", { name: /Apple iPhone 13 128 GB/ });
    expect(fila).toHaveTextContent("Reservado");
    expect(fila).not.toHaveTextContent("vence");
  });

  it("tiene el enlace a Reservas y ventas", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi([], json(pagina([])));
    render(<CelularesPage />);

    await waitFor(() => expect(screen.getByRole("link", { name: "Reservas y ventas" })).toHaveAttribute("href", "/celulares/reservas"));
  });
});
