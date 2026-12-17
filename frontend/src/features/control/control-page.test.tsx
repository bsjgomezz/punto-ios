import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  return { getIdToken, user: { email: "a@b.com", getIdToken } };
});

vi.mock("next/navigation", () => ({ useRouter: () => ({ replace: vi.fn(), push: vi.fn() }) }));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user, getIdToken: mocks.getIdToken, signOut: vi.fn() }) }));
vi.mock("@/features/auth/use-me", () => ({
  useMe: () => ({ kind: "listo", me: { email: "a@b.com", permisos: ["control.ver"] } }),
}));

import { ControlPage } from "./control-page";

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });

const tablero = {
  tecnicos: [
    {
      tecnicoUsuarioId: "t1",
      nombre: "Ana",
      porEstado: [
        { estado: "recibido", cantidad: 2 },
        { estado: "diagnosticando", cantidad: 1 },
      ],
      totalActivas: 3,
      atrasadas: 1,
      promedio: { dias30: 2.5, muestras30: 2, dias90: 3.1, muestras90: 4 },
    },
    {
      tecnicoUsuarioId: null,
      nombre: "Sin técnico",
      porEstado: [{ estado: "aprobado", cantidad: 1 }],
      totalActivas: 1,
      atrasadas: 0,
      promedio: { dias30: null, muestras30: 0, dias90: null, muestras90: 0 },
    },
  ],
  totalActivas: 4,
  totalAtrasadas: 1,
};

describe("ControlPage", () => {
  afterEach(() => { cleanup(); vi.unstubAllGlobals(); mocks.getIdToken.mockReset(); });

  it("muestra el tablero con tarjetas por técnico y barra por estado", async () => {
    mocks.getIdToken.mockResolvedValue("tok");
    vi.stubGlobal("fetch", vi.fn().mockImplementation((url: string) => {
      if (url.includes("/api/v1/control/tablero")) return Promise.resolve(json(tablero));
      return Promise.resolve(json({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 }));
    }));

    render(<ControlPage />);
    await waitFor(() => {
      expect(screen.getByRole("heading", { name: "Ana" })).toBeInTheDocument();
    });

    expect(screen.getByText("Control del taller")).toBeInTheDocument();
    expect(screen.getByLabelText(/Resumen: 4 activas, 1 atrasadas/)).toBeInTheDocument();
    expect(screen.getByText("Sin técnico")).toBeInTheDocument();

    // Barra por estado con aria-label en texto
    const barraAna = screen.getByRole("img", { name: /Ana: Recibido 2, Diagnosticando 1/ });
    expect(barraAna).toBeInTheDocument();

    // Leyenda / conteos
    expect(screen.getAllByText(/Recibido/).length).toBeGreaterThan(0);
    expect(screen.getByText(/2,5 días \(30 días, 2 órdenes\)/)).toBeInTheDocument();
    expect(screen.getByText(/sin datos/i)).toBeInTheDocument(); // Sin técnico

    // Tabs accesibles
    const tablist = screen.getByRole("tablist", { name: /Secciones de control del taller/ });
    const tabs = within(tablist).getAllByRole("tab");
    expect(tabs).toHaveLength(3);
    expect(tabs[0]).toHaveAttribute("aria-selected", "true");
    expect(screen.getByRole("tabpanel", { name: "Tablero" })).toBeVisible();
  });

  it("navega pestañas con flechas y muestra consumos con enlace a la orden y paginación", async () => {
    mocks.getIdToken.mockResolvedValue("tok");
    const consumosP1 = {
      items: [{
        movimientoId: "m1",
        fecha: "2026-12-10T15:30:00Z",
        tecnicoUsuarioId: "t1",
        tecnicoNombre: "Tomás",
        ordenId: "o-1040",
        numeroOrden: 1040,
        productoId: "p1",
        productoNombre: "Pantalla iPhone 13",
        varianteId: "v1",
        varianteNombre: "Negro",
        sku: "P13-N",
        cantidad: 2,
        costoUnitario: 30000,
        costoTotal: 60000,
      }],
      page: 1,
      pageSize: 20,
      totalCount: 21,
      totalPages: 2,
    };
    const consumosP2 = { ...consumosP1, page: 2, items: [{ ...consumosP1.items[0], movimientoId: "m2", numeroOrden: 1041, ordenId: "o-1041" }] };

    const fetchMock = vi.fn().mockImplementation((url: string) => {
      if (url.includes("/api/v1/control/tablero")) return Promise.resolve(json(tablero));
      if (url.includes("/api/v1/control/consumos")) {
        if (url.includes("page=2")) return Promise.resolve(json(consumosP2));
        return Promise.resolve(json(consumosP1));
      }
      return Promise.resolve(json({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 }));
    });
    vi.stubGlobal("fetch", fetchMock);

    render(<ControlPage />);
    await screen.findByRole("heading", { name: "Ana" });

    const tabConsumos = screen.getByRole("tab", { name: "Uso de repuestos" });
    fireEvent.keyDown(screen.getByRole("tab", { name: "Tablero" }), { key: "ArrowRight" });
    expect(tabConsumos).toHaveAttribute("aria-selected", "true");

    await screen.findByText(/Pantalla iPhone 13/);
    const linkOrden = screen.getByRole("link", { name: "Orden 1040" });
    expect(linkOrden).toHaveAttribute("href", "/reparaciones/o-1040");
    expect(screen.getByText(/Resumen por técnico \(en esta página\)/)).toBeInTheDocument();
    expect(screen.getAllByText("Tomás").length).toBeGreaterThan(0);

    // Paginación
    expect(screen.getByText("Página 1 de 2")).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Siguiente" }));
    await screen.findByRole("link", { name: "Orden 1041" });
    expect(fetchMock).toHaveBeenCalledWith(expect.stringContaining("consumos?page=2"), expect.anything());
  });

  it("aplica filtros de consumos al cambiar la fecha (sin botón)", async () => {
    mocks.getIdToken.mockResolvedValue("tok");
    const consumos = { items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 };
    const fetchMock = vi.fn().mockImplementation((url: string) => {
      if (url.includes("/api/v1/control/tablero")) return Promise.resolve(json(tablero));
      if (url.includes("/api/v1/control/consumos")) return Promise.resolve(json(consumos));
      return Promise.resolve(json(consumos));
    });
    vi.stubGlobal("fetch", fetchMock);

    render(<ControlPage />);
    await screen.findByRole("heading", { name: "Ana" });
    fireEvent.click(screen.getByRole("tab", { name: "Uso de repuestos" }));
    await screen.findByText("No hay consumos de repuestos para el filtro.");

    fireEvent.change(screen.getByLabelText("Desde"), { target: { value: "2026-12-01" } });
    await waitFor(() => {
      expect(fetchMock).toHaveBeenCalledWith(expect.stringContaining("consumos?desde=2026-12-01"), expect.anything());
    });
    // no hay botón Filtrar
    expect(screen.queryByRole("button", { name: "Filtrar" })).not.toBeInTheDocument();
  });

  it("muestra historial con filtros que se aplican solos y chips de movimiento", async () => {
    mocks.getIdToken.mockResolvedValue("tok");
    const movimientos = {
      items: [{
        id: "mov1",
        fecha: "2026-12-10T15:30:00Z",
        tipo: "consumo_reparacion",
        tipoNombre: "Consumo en reparación",
        cantidad: 2,
        stockResultante: 14,
        motivo: "Orden 1040",
        costoUnitario: null,
        productoId: "p1",
        productoNombre: "Pantalla iPhone 13",
        tipoProducto: "repuesto",
        varianteId: "v1",
        varianteNombre: "Negro",
        sku: "P13-N",
        usuarioId: "u1",
        usuarioNombre: "Tomás",
      }],
      page: 1, pageSize: 20, totalCount: 1, totalPages: 1,
    };
    const fetchMock = vi.fn().mockImplementation((url: string) => {
      if (url.includes("/api/v1/control/tablero")) return Promise.resolve(json(tablero));
      if (url.includes("/api/v1/control/movimientos")) return Promise.resolve(json(movimientos));
      return Promise.resolve(json({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 }));
    });
    vi.stubGlobal("fetch", fetchMock);

    render(<ControlPage />);
    await screen.findByRole("heading", { name: "Ana" });
    fireEvent.click(screen.getByRole("tab", { name: "Historial de stock" }));
    await screen.findByText(/Pantalla iPhone 13/);

    expect(screen.getAllByText(/Consumo en reparación/).length).toBeGreaterThan(0);
    expect(screen.getByText("Repuesto")).toBeInTheDocument();
    expect(screen.getByText("−2")).toBeInTheDocument();
    expect(screen.getByText(/queda 14/)).toBeInTheDocument();

    fireEvent.change(screen.getByLabelText("Tipo"), { target: { value: "compra" } });
    await waitFor(() => {
      expect(fetchMock).toHaveBeenCalledWith(expect.stringContaining("movimientos?tipo=compra"), expect.anything());
    });
  });
});
