import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  return { getIdToken, user: { email: "a@b.com", getIdToken }, me: {} as unknown };
});

vi.mock("next/navigation", () => ({ useRouter: () => ({ replace: vi.fn(), push: vi.fn() }) }));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user, getIdToken: mocks.getIdToken, signOut: vi.fn() }) }));
vi.mock("@/features/auth/use-me", () => ({ useMe: () => mocks.me }));

import { MovimientosPage } from "./movimientos-page";
import { TableroPage } from "./tablero-page";
import { UsoPage } from "./uso-page";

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

const conPermiso = { kind: "listo", me: { email: "a@b.com", permisos: ["control.ver"] } };

describe("Control del taller, repartido en tres pantallas", () => {
  beforeEach(() => { mocks.me = conPermiso; });
  afterEach(() => { cleanup(); vi.unstubAllGlobals(); mocks.getIdToken.mockReset(); });

  it("muestra el tablero con tarjetas por técnico y barra por estado", async () => {
    mocks.getIdToken.mockResolvedValue("tok");
    vi.stubGlobal("fetch", vi.fn().mockImplementation((url: string) => {
      if (url.includes("/api/v1/control/tablero")) return Promise.resolve(json(tablero));
      return Promise.resolve(json({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 }));
    }));

    render(<TableroPage />);
    await waitFor(() => {
      expect(screen.getByRole("heading", { name: "Ana" })).toBeInTheDocument();
    });

    expect(screen.getByRole("heading", { level: 1, name: "Tablero" })).toBeInTheDocument();
    expect(screen.getByLabelText(/Resumen: 4 activas, 1 atrasadas/)).toBeInTheDocument();
    expect(screen.getByText("Sin técnico")).toBeInTheDocument();

    // Barra por estado con aria-label en texto
    const barraAna = screen.getByRole("img", { name: /Ana: Recibido 2, Diagnosticando 1/ });
    expect(barraAna).toBeInTheDocument();

    // Leyenda / conteos
    expect(screen.getAllByText(/Recibido/).length).toBeGreaterThan(0);
    expect(screen.getByText(/2,5 días \(30 días, 2 órdenes\)/)).toBeInTheDocument();
    expect(screen.getByText(/sin datos/i)).toBeInTheDocument(); // Sin técnico
  });

  it("muestra consumos con enlace a la orden y paginación, sin pedir el tablero", async () => {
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

    render(<UsoPage />);
    expect(screen.getByRole("heading", { level: 1, name: "Uso de repuestos" })).toBeInTheDocument();

    await screen.findByText(/Pantalla iPhone 13/);
    expect(fetchMock).not.toHaveBeenCalledWith(expect.stringContaining("/control/tablero"), expect.anything());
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

  it("sin ver costos el resumen por técnico no muestra un total en cero", async () => {
    mocks.getIdToken.mockResolvedValue("tok");
    const consumo = {
      movimientoId: "m1", fecha: "2026-12-10T15:30:00Z", tecnicoUsuarioId: "t1", tecnicoNombre: "Tomás", ordenId: "o1", numeroOrden: 1,
      productoId: "p1", productoNombre: "Pantalla iPhone 13", varianteId: "v1", varianteNombre: "Negro", sku: "P13-N", cantidad: 2,
      costoUnitario: null, costoTotal: null,
    };
    vi.stubGlobal("fetch", vi.fn(() => Promise.resolve(json({ items: [consumo], page: 1, pageSize: 20, totalCount: 1, totalPages: 1 }))));

    render(<UsoPage />);
    expect(await screen.findByText("2 unidades")).toBeInTheDocument();
    expect(screen.queryByText(/\$/)).not.toBeInTheDocument();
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

    render(<UsoPage />);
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

    render(<MovimientosPage />);
    expect(screen.getByRole("heading", { level: 1, name: "Movimientos de stock" })).toBeInTheDocument();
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

  describe.each([
    ["Tablero", TableroPage, "/control/tablero"],
    ["Uso de repuestos", UsoPage, "/control/consumos"],
    ["Movimientos de stock", MovimientosPage, "/control/movimientos"],
  ])("%s", (titulo, Pantalla, consulta) => {
    it("sin control.ver lo dice y no pide nada", () => {
      mocks.me = { kind: "listo", me: { email: "a@b.com", permisos: ["repuestos.ver"] } };
      const fetchMock = vi.fn(() => Promise.resolve(json({ cantidad: 0 })));
      vi.stubGlobal("fetch", fetchMock);
      render(<Pantalla />);
      expect(screen.getByRole("heading", { level: 1, name: titulo })).toBeInTheDocument();
      expect(screen.getByRole("alert")).toHaveTextContent("No tenés permiso para ver el control del taller.");
      expect(fetchMock).not.toHaveBeenCalledWith(expect.stringContaining("/control/"), expect.anything());
    });

    it("mientras carga el perfil la barra y el botón de volver ya están", () => {
      mocks.me = { kind: "cargando" };
      vi.stubGlobal("fetch", vi.fn(() => Promise.resolve(json({ cantidad: 0 }))));
      render(<Pantalla />);
      expect(screen.getByRole("link", { name: "Volver al panel" })).toHaveAttribute("href", "/panel");
      expect(screen.queryByRole("alert")).not.toBeInTheDocument();
    });

    it("si falla ofrece reintentar", async () => {
      mocks.getIdToken.mockResolvedValue("tok");
      let intentos = 0;
      vi.stubGlobal("fetch", vi.fn((url: string) => {
        if (!url.includes(consulta)) return Promise.resolve(json({ cantidad: 0 }));
        intentos++;
        if (intentos === 1) return Promise.resolve(json({ title: "Se cortó" }, 500));
        return Promise.resolve(json(consulta.endsWith("tablero") ? tablero : { items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 }));
      }));
      render(<Pantalla />);
      expect(await screen.findByRole("alert")).toHaveTextContent("Se cortó");
      fireEvent.click(screen.getByRole("button", { name: "Reintentar" }));
      await waitFor(() => expect(screen.queryByRole("alert")).not.toBeInTheDocument());
      expect(intentos).toBe(2);
    });
  });
});
