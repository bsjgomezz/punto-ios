import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { renderConservada } from "@/lib/pantalla-conservada.test-utils";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  // Referencia estable, como el `user` real del AuthProvider (los efectos dependen de [user]).
  return { getIdToken, user: { email: "a@b.com", getIdToken } };
});

vi.mock("next/navigation", () => ({ useRouter: () => ({ replace: vi.fn(), push: vi.fn() }) }));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user, signOut: vi.fn() }) }));

import { formatearMonto } from "@/features/reparaciones/api";
import type { ReservaResumen, VentaResumen } from "./reservas-api";
import { ReservasPage } from "./reservas-page";

const HORA = 3_600_000;
const pesos = (monto: number) => formatearMonto(monto).replace(/\s/g, " ");

const equipo = { celularId: "c1", marca: "Apple", modelo: "iPhone 13", almacenamiento: "128 GB", color: "Azul" };

function reserva(extra: Partial<ReservaResumen> = {}): ReservaResumen {
  return {
    ...equipo,
    id: "r1",
    cliente: { id: "cl1", nombre: "Ana Pérez", telefono: "3498 123456" },
    precioAcordado: 900000,
    montoSena: 180000,
    metodoPagoSena: "efectivo",
    creadaEn: new Date(Date.now() - HORA).toISOString(),
    venceEn: new Date(Date.now() + 3 * HORA + 10 * 60_000).toISOString(),
    estado: "activa",
    destinoSena: "pendiente",
    nota: null,
    motivoCancelacion: null,
    ...extra,
  };
}

const venta: VentaResumen = {
  ...equipo,
  celularId: "c2",
  modelo: "iPhone 12",
  id: "v1",
  cliente: null,
  precioFinal: 650000,
  senaAplicada: 0,
  saldo: 650000,
  metodoPagoSaldo: "efectivo",
  garantia: "30_dias",
  garantiaVenceEn: null,
  vendidaEn: "2026-12-05T15:00:00Z",
  costoTotal: 500000,
  ganancia: 150000,
};

function me(permisos: string[]) {
  return { uid: "u", email: "a@b.com", emailVerificado: true, nombre: null, usuarioId: "id", rol: "Ventas", permisos };
}

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });
const pagina = (items: unknown[], totalPages = 1, page = 1) => ({ items, page, pageSize: 20, totalCount: items.length, totalPages });

type Extra = (url: string, init?: RequestInit) => Response | undefined;

function stubApi(permisos: string[], extra?: Extra) {
  const fetchMock = vi.fn((url: string, init?: RequestInit) => {
    const propia = extra?.(url, init);
    if (propia) return Promise.resolve(propia);
    if (url.includes("/api/v1/me")) return Promise.resolve(json(me(permisos)));
    if (url.includes("/ajustes-reservas")) return Promise.resolve(json({ porcentajeSena: 20, horasDeReserva: 72 }));
    if (url.includes("/reservas?estado=activas")) return Promise.resolve(json(pagina([reserva()])));
    if (url.includes("/reservas?estado=por_decidir")) {
      return Promise.resolve(
        json(pagina([reserva({ id: "r2", estado: "cancelada", destinoSena: "por_decidir", motivoCancelacion: "Se arrepintió" })])),
      );
    }
    if (url.includes("/ventas?")) return Promise.resolve(json(pagina([venta])));
    return Promise.resolve(json({ title: "No esperado" }, 500));
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

const VER = ["celulares.ver"];
const TODO = ["celulares.ver", "celulares.vender", "celulares.ver_costos"];

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
  vi.clearAllMocks();
});

describe("ReservasPage", () => {
  it("arranca en Activas con la reserva, su vencimiento y el enlace al celular", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(VER);
    render(<ReservasPage />);

    expect(screen.getByRole("heading", { name: "Reservas y ventas" })).toBeInTheDocument();
    expect(screen.getByRole("tab", { name: "Activas" })).toHaveAttribute("aria-selected", "true");
    const fila = await screen.findByRole("link", { name: /Apple iPhone 13 128 GB/ });
    expect(fila).toHaveAttribute("href", "/celulares/c1");
    expect(fila).toHaveTextContent(`Ana Pérez · Seña ${pesos(180000)} de ${pesos(900000)}`);
    expect(fila).toHaveTextContent("vence en 3 h");
    expect(screen.getByText("1 reserva activa")).toBeInTheDocument();
    expect(fetchMock.mock.calls.some(([url]) => url.includes("/api/v1/celulares/reservas?estado=activas&page=1"))).toBe(true);
  });

  it("Señas por decidir lista las vencidas o canceladas y, con vender, las decide", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(TODO, (url, init) =>
      init?.method === "POST" && url.endsWith("/reservas/r2/sena") ? json(reserva({ id: "r2", destinoSena: "retenida" })) : undefined,
    );
    render(<ReservasPage />);
    await screen.findByText("1 reserva activa");

    fireEvent.click(screen.getByRole("tab", { name: "Señas por decidir" }));
    const panel = screen.getByRole("tabpanel");
    expect(await within(panel).findByText("1 seña por decidir")).toBeInTheDocument();
    expect(panel).toHaveTextContent("Ana Pérez · Cancelada");
    expect(panel).toHaveTextContent(`Seña de ${pesos(180000)} (Efectivo) · Motivo: Se arrepintió`);
    expect(within(panel).getByRole("link", { name: "Apple iPhone 13 128 GB" })).toHaveAttribute("href", "/celulares/c1");

    fireEvent.click(within(panel).getByRole("button", { name: "Seña retenida" }));
    fireEvent.click(within(panel).getByRole("button", { name: "Sí, marcar retenida" }));

    expect(await within(panel).findByText("Seña marcada como retenida. Apple iPhone 13 128 GB de Ana Pérez.")).toBeInTheDocument();
    const [, init] = fetchMock.mock.calls.find(([url, i]) => i?.method === "POST" && url.endsWith("/reservas/r2/sena"))!;
    expect(JSON.parse(String(init!.body))).toEqual({ destino: "retenida" });
    // Se vuelve a pedir la lista.
    await waitFor(() => expect(fetchMock.mock.calls.filter(([url]) => url.includes("estado=por_decidir")).length).toBe(2));
  });

  it("sin celulares.vender las señas por decidir se ven pero sin botones", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(VER);
    render(<ReservasPage />);
    await screen.findByText("1 reserva activa");

    fireEvent.click(screen.getByRole("tab", { name: "Señas por decidir" }));
    expect(await screen.findByText("1 seña por decidir")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Seña devuelta" })).not.toBeInTheDocument();
  });

  it("Ventas lista por fecha, filtra por desde y hasta y muestra la ganancia solo con ver_costos", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(TODO);
    render(<ReservasPage />);
    await screen.findByText("1 reserva activa");

    fireEvent.click(screen.getByRole("tab", { name: "Ventas" }));
    const fila = await screen.findByRole("link", { name: /Apple iPhone 12 128 GB/ });
    expect(fila).toHaveAttribute("href", "/celulares/c2");
    expect(fila).toHaveTextContent("Consumidor final");
    expect(fila).toHaveTextContent(pesos(650000));
    expect(fila).toHaveTextContent(`Ganancia ${pesos(150000)}`);

    fireEvent.change(screen.getByLabelText("Desde"), { target: { value: "2026-12-01" } });
    fireEvent.change(screen.getByLabelText("Hasta"), { target: { value: "2026-12-06" } });
    await waitFor(() =>
      expect(
        fetchMock.mock.calls.some(([url]) => url.includes("/api/v1/celulares/ventas?desde=2026-12-01&hasta=2026-12-06&page=1")),
      ).toBe(true),
    );
  });

  it("la lista de ventas dice de qué pedido salió", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const pedido = { id: "p12", numero: "PED-000012" };
    const cliente = { id: "cl1", nombre: "Ana Pérez", telefono: "3498 123456" };
    stubApi(VER, (url) =>
      url.includes("/ventas?")
        ? json(
            pagina([
              { ...venta, pedido },
              { ...venta, id: "v2", modelo: "iPhone 14", cliente, pedido },
              { ...venta, id: "v3", modelo: "iPhone 15", pedido: null },
            ]),
          )
        : undefined,
    );
    render(<ReservasPage />);
    await screen.findByText("1 reserva activa");

    fireEvent.click(screen.getByRole("tab", { name: "Ventas" }));
    const sinFicha = await screen.findByRole("link", { name: /iPhone 12/ });
    expect(sinFicha).toHaveTextContent("Pedido PED-000012 · ");
    expect(sinFicha).not.toHaveTextContent("Consumidor final");
    const conFicha = screen.getByRole("link", { name: /iPhone 14/ });
    expect(conFicha).toHaveTextContent("Ana Pérez · ");
    expect(conFicha).not.toHaveTextContent("PED-000012");
    expect(screen.getByRole("link", { name: /iPhone 15/ })).toHaveTextContent("Consumidor final · ");
  });

  it("sin ver_costos las ventas no muestran ganancia ni aparece la tarjeta de ajustes", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(["celulares.ver", "celulares.vender"]);
    render(<ReservasPage />);
    await screen.findByText("1 reserva activa");
    fireEvent.click(screen.getByRole("tab", { name: "Señas por decidir" }));
    await screen.findByRole("button", { name: "Seña devuelta" }); // los permisos ya cargaron

    fireEvent.click(screen.getByRole("tab", { name: "Ventas" }));
    const fila = await screen.findByRole("link", { name: /Apple iPhone 12 128 GB/ });
    expect(fila).not.toHaveTextContent("Ganancia");
    expect(screen.queryByRole("region", { name: "Ajustes de reservas" })).not.toBeInTheDocument();
  });

  it("las flechas cambian de pestaña", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(VER);
    render(<ReservasPage />);
    await screen.findByText("1 reserva activa");

    fireEvent.keyDown(screen.getByRole("tab", { name: "Activas" }), { key: "ArrowRight" });
    expect(screen.getByRole("tab", { name: "Señas por decidir" })).toHaveAttribute("aria-selected", "true");
    expect(screen.getByRole("tab", { name: "Señas por decidir" })).toHaveFocus();
    fireEvent.keyDown(screen.getByRole("tab", { name: "Señas por decidir" }), { key: "End" });
    expect(screen.getByRole("tab", { name: "Ventas" })).toHaveAttribute("aria-selected", "true");
  });

  it("sin permiso para ver lo dice claro", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi([], (url) => (url.includes("/reservas?") ? json({ title: "Forbidden" }, 403) : undefined));
    render(<ReservasPage />);

    expect(await screen.findByRole("alert")).toHaveTextContent("Tu rol no permite ver las reservas ni las ventas de celulares.");
  });

  it("pagina las reservas activas", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(VER, (url) =>
      url.includes("/reservas?estado=activas")
        ? json({ ...pagina([reserva()], 2, url.includes("page=2") ? 2 : 1), totalCount: 21 })
        : undefined,
    );
    render(<ReservasPage />);

    fireEvent.click(await screen.findByRole("button", { name: "Siguiente" }));
    expect(await screen.findByText("Página 2 de 2")).toBeInTheDocument();
    expect(fetchMock.mock.calls.some(([url]) => url.includes("estado=activas&page=2"))).toBe(true);
  });
});

describe("Ajustes de reservas", () => {
  it("con vender y ver_costos carga los ajustes y los guarda", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(TODO, (url, init) =>
      init?.method === "PUT" && url.endsWith("/ajustes-reservas") ? json({ porcentajeSena: 25, horasDeReserva: 48 }) : undefined,
    );
    render(<ReservasPage />);

    const tarjeta = await screen.findByRole("region", { name: "Ajustes de reservas" });
    const porcentaje = await within(tarjeta).findByLabelText("Seña (% del precio)");
    expect(porcentaje).toHaveValue(20);
    expect(within(tarjeta).getByLabelText("Duración de la reserva (horas)")).toHaveValue(72);

    fireEvent.change(porcentaje, { target: { value: "25" } });
    fireEvent.change(within(tarjeta).getByLabelText("Duración de la reserva (horas)"), { target: { value: "48" } });
    fireEvent.click(within(tarjeta).getByRole("button", { name: "Guardar ajustes" }));

    expect(await within(tarjeta).findByText("Ajustes guardados: seña del 25 % y reservas de 48 h.")).toBeInTheDocument();
    const [, init] = fetchMock.mock.calls.find(([url, i]) => i?.method === "PUT" && url.endsWith("/ajustes-reservas"))!;
    expect(JSON.parse(String(init!.body))).toEqual({ porcentajeSena: 25, horasDeReserva: 48 });
  });

  it("al ir y volver queda lo escrito sin guardar y se actualiza lo demás", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    let horas = 72;
    stubApi(TODO, (url) => (url.includes("/ajustes-reservas") ? json({ porcentajeSena: 20, horasDeReserva: horas }) : undefined));
    const { irse, volver } = renderConservada(() => <ReservasPage />);
    fireEvent.change(await screen.findByLabelText("Seña (% del precio)"), { target: { value: "35" } });
    irse();
    horas = 24;
    volver();
    await waitFor(() => expect(screen.getByLabelText("Duración de la reserva (horas)")).toHaveValue(24));
    expect(screen.getByLabelText("Seña (% del precio)")).toHaveValue(35);
  });

  it("valida los rangos antes de mandar", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(TODO);
    render(<ReservasPage />);

    const tarjeta = await screen.findByRole("region", { name: "Ajustes de reservas" });
    fireEvent.change(await within(tarjeta).findByLabelText("Seña (% del precio)"), { target: { value: "120" } });
    fireEvent.change(within(tarjeta).getByLabelText("Duración de la reserva (horas)"), { target: { value: "0" } });
    fireEvent.click(within(tarjeta).getByRole("button", { name: "Guardar ajustes" }));

    expect(within(tarjeta).getByText("Escribí un porcentaje entero entre 0 y 100.")).toBeInTheDocument();
    expect(within(tarjeta).getByText("Escribí una cantidad entera de horas entre 1 y 720 (30 días).")).toBeInTheDocument();
    expect(within(tarjeta).getByLabelText("Seña (% del precio)")).toHaveAttribute("aria-invalid", "true");
    expect(fetchMock.mock.calls.some(([, i]) => i?.method === "PUT")).toBe(false);
  });

  it("muestra los errores por campo del 400 del backend", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(TODO, (url, init) =>
      init?.method === "PUT"
        ? json({ title: "Datos inválidos", errors: { HorasDeReserva: ["Fuera de rango."] } }, 400)
        : undefined,
    );
    render(<ReservasPage />);

    const tarjeta = await screen.findByRole("region", { name: "Ajustes de reservas" });
    await within(tarjeta).findByLabelText("Seña (% del precio)");
    fireEvent.click(within(tarjeta).getByRole("button", { name: "Guardar ajustes" }));

    expect(await within(tarjeta).findByText("Escribí una cantidad entera de horas entre 1 y 720 (30 días).")).toBeInTheDocument();
    expect(within(tarjeta).getByLabelText("Duración de la reserva (horas)")).toHaveAttribute("aria-invalid", "true");
    expect(within(tarjeta).queryByText("Escribí un porcentaje entero entre 0 y 100.")).not.toBeInTheDocument();
  });

  it("un 403 al guardar lo dice claro", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(TODO, (url, init) => (init?.method === "PUT" ? json({ title: "Forbidden" }, 403) : undefined));
    render(<ReservasPage />);

    const tarjeta = await screen.findByRole("region", { name: "Ajustes de reservas" });
    await within(tarjeta).findByLabelText("Seña (% del precio)");
    fireEvent.click(within(tarjeta).getByRole("button", { name: "Guardar ajustes" }));

    expect(await within(tarjeta).findByRole("alert")).toHaveTextContent("Tu rol no permite cambiar los ajustes de reservas.");
  });

  it("con vender pero sin ver_costos no aparece", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(["celulares.ver", "celulares.vender"]);
    render(<ReservasPage />);
    await screen.findByText("1 reserva activa");
    fireEvent.click(screen.getByRole("tab", { name: "Señas por decidir" }));
    await screen.findByRole("button", { name: "Seña devuelta" }); // los permisos ya cargaron

    expect(screen.queryByRole("region", { name: "Ajustes de reservas" })).not.toBeInTheDocument();
    expect(fetchMock.mock.calls.some(([url]) => url.includes("/ajustes-reservas"))).toBe(false);
  });

  it("con ver_costos pero sin vender no aparece", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(["celulares.ver", "celulares.ver_costos"]);
    render(<ReservasPage />);
    await screen.findByText("1 reserva activa");
    fireEvent.click(screen.getByRole("tab", { name: "Ventas" }));
    await screen.findByText(/Ganancia/); // los permisos ya cargaron

    expect(screen.queryByRole("region", { name: "Ajustes de reservas" })).not.toBeInTheDocument();
  });
});
