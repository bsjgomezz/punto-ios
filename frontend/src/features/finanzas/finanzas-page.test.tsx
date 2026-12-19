import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn().mockResolvedValue("t");
  return { getIdToken, user: { email: "a@b.com", getIdToken } };
});

vi.mock("next/navigation", () => ({ useRouter: () => ({ replace: vi.fn(), push: vi.fn() }) }));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user, signOut: vi.fn() }) }));

import { formatearMonto } from "@/features/reparaciones/api";
import { nombreDeArchivoDe, type ResumenFinanciero } from "./api";
import { FinanzasPage } from "./finanzas-page";

const me = (permisos: string[]) => ({
  uid: "u",
  email: "a@b.com",
  emailVerificado: true,
  nombre: "Bautista",
  usuarioId: "us0",
  rol: "Administrador",
  permisos,
});

/** Monto como lo deja el normalizador de Testing Library (espacio común en vez del no separable). */
const m = (n: number) => formatearMonto(n).replace(/\u00a0/g, " ");

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });

/** Cifras con la forma del contrato de SDD §9 (ResumenFinancieroDto). */
const resumen = (extra: Partial<ResumenFinanciero> = {}): ResumenFinanciero => ({
  desde: "2026-12-01",
  hasta: "2026-12-03",
  ventas: { reparaciones: 450000, celulares: 1250000, mostrador: 180000, pedidosWeb: 70000, total: 1950000 },
  ventasAnuladas: { cantidad: 2, monto: 21000 },
  costoDeLoVendido: { reparaciones: 120000, celulares: 900000, mostrador: 0, pedidosWeb: 0, total: 1020000 },
  gananciaBruta: 930000,
  gastosOperativos: {
    total: 520000,
    porCategoria: [
      { categoria: "Alquiler", monto: 450000 },
      { categoria: "Servicios", monto: 48300 },
      { categoria: "Insumos", monto: 21700 },
    ],
  },
  gananciaNeta: 410000,
  retiros: 170000,
  ajustesDeCaja: -500,
  cuentas: [
    { cuentaId: "cta-efe", nombre: "Efectivo", codigo: "efectivo", ingresos: 600000, egresos: 210000, saldoActual: 48500 },
    { cuentaId: "cta-ban", nombre: "Banco", codigo: "banco", ingresos: 1100000, egresos: 498300, saldoActual: 912300 },
    { cuentaId: "cta-mp", nombre: "Mercado Pago", codigo: "mercado_pago", ingresos: 250000, egresos: 15000, saldoActual: 134250.5 },
  ],
  serieDiaria: [
    { fecha: "2026-12-01", ventas: 650000, gastos: 450000, gananciaNeta: -100000 },
    { fecha: "2026-12-02", ventas: 0, gastos: 0, gananciaNeta: 0 },
    { fecha: "2026-12-03", ventas: 1300000, gastos: 70000, gananciaNeta: 510000 },
  ],
  advertencias: [
    { codigo: "costo_faltante", fuente: "mostrador", cantidad: 12, mensaje: "12 ítems de mostrador sin costo registrado." },
    { codigo: "costo_faltante", fuente: "pedido_web", cantidad: 3, mensaje: "3 ítems de pedidos web sin costo registrado." },
  ],
  ...extra,
});

const vacio = (): ResumenFinanciero =>
  resumen({
    ventas: { reparaciones: 0, celulares: 0, mostrador: 0, pedidosWeb: 0, total: 0 },
    ventasAnuladas: { cantidad: 0, monto: 0 },
    costoDeLoVendido: { reparaciones: 0, celulares: 0, mostrador: 0, pedidosWeb: 0, total: 0 },
    gananciaBruta: 0,
    gastosOperativos: { total: 0, porCategoria: [] },
    gananciaNeta: 0,
    retiros: 0,
    ajustesDeCaja: 0,
    cuentas: resumen().cuentas.map((c) => ({ ...c, ingresos: 0, egresos: 0 })),
    serieDiaria: [],
    advertencias: [],
  });

type Ruta = (url: string, init?: RequestInit) => Response | undefined;

function stubApi(permisos: string[], datos: () => ResumenFinanciero | Response = () => resumen(), rutas: Ruta = () => undefined) {
  const fetchMock = vi.fn((url: string, init?: RequestInit) => {
    const respuesta = rutas(url, init);
    if (respuesta) return Promise.resolve(respuesta);
    if (url.includes("/api/v1/me")) return Promise.resolve(json(me(permisos)));
    if (url.includes("/api/v1/finanzas/resumen?")) {
      const d = datos();
      return Promise.resolve(d instanceof Response ? d : json(d));
    }
    return Promise.resolve(json({}, 404));
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

/** Parámetros desde/hasta de cada pedido al resumen, en orden. */
const pedidosDeResumen = (fetchMock: ReturnType<typeof stubApi>) =>
  fetchMock.mock.calls
    .map(([url]) => String(url))
    .filter((url) => url.includes("/api/v1/finanzas/resumen?"))
    .map((url) => {
      const p = new URL(url).searchParams;
      return `${p.get("desde")}_${p.get("hasta")}`;
    });

const TODOS = ["finanzas.ver", "finanzas.gastos", "finanzas.retiros", "caja.operar"];

afterEach(() => {
  cleanup();
  vi.useRealTimers();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
  vi.clearAllMocks();
});

describe("FinanzasPage", () => {
  it("muestra la ganancia neta y la tira Ventas − Costo = Bruta − Gastos = Neta con las cifras del contrato", async () => {
    stubApi(TODOS);
    render(<FinanzasPage />);

    const tira = await screen.findByRole("list", { name: "Cómo se calcula la ganancia neta" });
    const terminos = within(tira)
      .getAllByRole("listitem")
      .map((li) => li.textContent);
    expect(terminos).toEqual([
      `Ventas${formatearMonto(1950000)}`,
      `−menosCosto de lo vendido${formatearMonto(1020000)}`,
      `=igual aGanancia bruta${formatearMonto(930000)}`,
      `−menosGastos operativos${formatearMonto(520000)}`,
      `=igual aGanancia neta${formatearMonto(410000)}`,
    ]);
    // La cuenta cierra: 1.950.000 − 1.020.000 = 930.000; 930.000 − 520.000 = 410.000.
    const hero = screen.getByRole("region", { name: "Ganancia neta" });
    expect(within(hero).getByText(m(410000), { selector: ".fin-cifra" })).toBeInTheDocument();
    expect(within(hero).getByText("Del 1 dic 2026 al 3 dic 2026")).toBeInTheDocument();

    // Ventas por fuente con su costo y la bruta de cada una (ventas − costo).
    const fuentes = screen.getByRole("region", { name: "Ventas por fuente" });
    const celulares = within(fuentes).getByRole("row", { name: /Celulares/ });
    expect(celulares).toHaveTextContent(m(1250000));
    expect(celulares).toHaveTextContent(m(900000));
    expect(celulares).toHaveTextContent(m(350000));
    expect(within(fuentes).getByText(/2 ventas anuladas de mostrador/)).toBeInTheDocument();

    // Gastos por categoría en el orden del backend (de mayor a menor).
    const gastos = screen.getByRole("region", { name: "Gastos operativos por categoría" });
    expect(within(gastos).getAllByRole("listitem").map((li) => li.textContent)).toEqual([
      `Alquiler${formatearMonto(450000)}`,
      `Servicios${formatearMonto(48300)}`,
      `Insumos${formatearMonto(21700)}`,
    ]);

    // Retiros y ajustes aparte, explicados.
    const aparte = screen.getByRole("region", { name: "Fuera de la ganancia" });
    expect(within(aparte).getByText(m(170000))).toBeInTheDocument();
    expect(within(aparte).getByText(/No restan ganancia/)).toBeInTheDocument();
    expect(within(aparte).getByText(`−${m(500)}`)).toBeInTheDocument();
    expect(within(aparte).getByText(/faltó/)).toBeInTheDocument();

    // Cuentas con lo que entró, salió y el saldo actual.
    const cuentas = screen.getByRole("region", { name: "Cuentas" });
    const mp = within(cuentas).getByRole("row", { name: /Mercado Pago/ });
    expect(mp).toHaveTextContent(m(250000));
    expect(mp).toHaveTextContent(m(15000));
    expect(mp).toHaveTextContent(m(134250.5));

    // Enlaces a caja y gastos.
    expect(screen.getByRole("link", { name: "Caja del día" })).toHaveAttribute("href", "/caja");
    expect(screen.getByRole("link", { name: "Gastos y retiros" })).toHaveAttribute("href", "/finanzas/gastos");
  });

  it("cambiar el período manda desde y hasta en días de Argentina", async () => {
    vi.useFakeTimers({ toFake: ["Date"], shouldAdvanceTime: true });
    // 1 ene 2027 a las 02:00 UTC = 31 dic 2026 a las 23:00 en Argentina.
    vi.setSystemTime(new Date("2027-01-01T02:00:00Z"));
    const fetchMock = stubApi(TODOS);
    render(<FinanzasPage />);

    await waitFor(() => expect(pedidosDeResumen(fetchMock)).toEqual(["2026-12-01_2026-12-31"]));
    const periodo = screen.getByLabelText("Período");
    fireEvent.change(periodo, { target: { value: "mes_pasado" } });
    await waitFor(() => expect(pedidosDeResumen(fetchMock).at(-1)).toBe("2026-11-01_2026-11-30"));
    fireEvent.change(periodo, { target: { value: "ultimos_7" } });
    await waitFor(() => expect(pedidosDeResumen(fetchMock).at(-1)).toBe("2026-12-25_2026-12-31"));
    fireEvent.change(periodo, { target: { value: "ultimos_30" } });
    await waitFor(() => expect(pedidosDeResumen(fetchMock).at(-1)).toBe("2026-12-02_2026-12-31"));
    fireEvent.change(periodo, { target: { value: "este_anio" } });
    await waitFor(() => expect(pedidosDeResumen(fetchMock).at(-1)).toBe("2026-01-01_2026-12-31"));

    // Rango personalizado: arranca con el período que se veía y manda lo elegido.
    fireEvent.change(periodo, { target: { value: "personalizado" } });
    expect(screen.getByLabelText("Desde")).toHaveValue("2026-01-01");
    expect(screen.getByLabelText("Hasta")).toHaveValue("2026-12-31");
    fireEvent.change(screen.getByLabelText("Desde"), { target: { value: "2026-10-05" } });
    fireEvent.change(screen.getByLabelText("Hasta"), { target: { value: "2026-10-20" } });
    await waitFor(() => expect(pedidosDeResumen(fetchMock).at(-1)).toBe("2026-10-05_2026-10-20"));
  });

  it("un rango de más de 366 días o invertido muestra el error y no llama al backend", async () => {
    const fetchMock = stubApi(TODOS);
    render(<FinanzasPage />);
    await screen.findByRole("list", { name: "Cómo se calcula la ganancia neta" });

    fireEvent.change(screen.getByLabelText("Período"), { target: { value: "personalizado" } });
    const antes = pedidosDeResumen(fetchMock).length;

    fireEvent.change(screen.getByLabelText("Desde"), { target: { value: "2025-01-01" } });
    fireEvent.change(screen.getByLabelText("Hasta"), { target: { value: "2026-01-02" } });
    expect(await screen.findByRole("alert")).toHaveTextContent("El rango puede tener hasta 366 días.");
    expect(screen.getByRole("button", { name: "Descargar movimientos (CSV)" })).toBeDisabled();
    expect(screen.queryByRole("list", { name: "Cómo se calcula la ganancia neta" })).not.toBeInTheDocument();

    fireEvent.change(screen.getByLabelText("Desde"), { target: { value: "2026-03-10" } });
    fireEvent.change(screen.getByLabelText("Hasta"), { target: { value: "2026-03-01" } });
    expect(screen.getByRole("alert")).toHaveTextContent("La fecha “desde” no puede ser posterior a “hasta”.");

    await new Promise((r) => setTimeout(r, 30));
    expect(pedidosDeResumen(fetchMock)).toHaveLength(antes);

    // 366 días justos sí se piden.
    fireEvent.change(screen.getByLabelText("Desde"), { target: { value: "2024-01-01" } });
    fireEvent.change(screen.getByLabelText("Hasta"), { target: { value: "2024-12-31" } });
    await waitFor(() => expect(pedidosDeResumen(fetchMock).at(-1)).toBe("2024-01-01_2024-12-31"));
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
  });

  it("avisa cuántas ventas no tienen costo cargado", async () => {
    stubApi(TODOS);
    render(<FinanzasPage />);
    const aviso = await screen.findByRole("note");
    expect(aviso).toHaveTextContent("15 productos vendidos sin costo cargado: la ganancia puede estar sobrestimada.");
    expect(within(aviso).getByText("12 ítems de mostrador sin costo registrado.")).toBeInTheDocument();
  });

  it("sin advertencias no muestra el aviso", async () => {
    stubApi(TODOS, () => resumen({ advertencias: [] }));
    render(<FinanzasPage />);
    await screen.findByRole("list", { name: "Cómo se calcula la ganancia neta" });
    expect(screen.queryByRole("note")).not.toBeInTheDocument();
  });

  it("descarga el CSV de movimientos del período con el token y el nombre del Content-Disposition", async () => {
    vi.useFakeTimers({ toFake: ["Date"], shouldAdvanceTime: true });
    vi.setSystemTime(new Date("2026-12-19T15:00:00Z"));
    const fetchMock = stubApi(TODOS, () => resumen(), (url) =>
      url.includes("/movimientos/exportar?")
        ? new Response("Fecha;Cuenta\r\n", {
            status: 200,
            headers: {
              "content-type": "text/csv; charset=utf-8",
              "content-disposition":
                "attachment; filename=movimientos-2026-12-01_2026-12-19.csv; filename*=UTF-8''movimientos-2026-12-01_2026-12-19.csv",
            },
          })
        : undefined,
    );
    const crear = vi.fn(() => "blob:csv");
    const revocar = vi.fn();
    vi.stubGlobal("URL", Object.assign(URL, { createObjectURL: crear, revokeObjectURL: revocar }));
    const descargas: { download: string; href: string }[] = [];
    vi.spyOn(HTMLAnchorElement.prototype, "click").mockImplementation(function (this: HTMLAnchorElement) {
      descargas.push({ download: this.download, href: this.href });
    });

    render(<FinanzasPage />);
    await screen.findByRole("list", { name: "Cómo se calcula la ganancia neta" });
    fireEvent.click(screen.getByRole("button", { name: "Descargar movimientos (CSV)" }));

    await waitFor(() => expect(crear).toHaveBeenCalledTimes(1));
    const llamada = fetchMock.mock.calls.find(([url]) => String(url).includes("/movimientos/exportar?"));
    expect(llamada).toBeDefined();
    const url = new URL(String(llamada![0]));
    expect(url.pathname).toBe("/api/v1/finanzas/movimientos/exportar");
    expect(url.searchParams.get("desde")).toBe("2026-12-01");
    expect(url.searchParams.get("hasta")).toBe("2026-12-19");
    expect((llamada![1] as RequestInit).headers).toEqual({ Authorization: "Bearer t" });
    expect(descargas).toEqual([{ download: "movimientos-2026-12-01_2026-12-19.csv", href: "blob:csv" }]);
  });

  it("sin Content-Disposition legible, el CSV se llama movimientos-desde_hasta.csv", async () => {
    vi.useFakeTimers({ toFake: ["Date"], shouldAdvanceTime: true });
    vi.setSystemTime(new Date("2026-12-19T15:00:00Z"));
    stubApi(TODOS, () => resumen(), (url) =>
      url.includes("/movimientos/exportar?") ? new Response("x", { status: 200 }) : undefined,
    );
    vi.stubGlobal("URL", Object.assign(URL, { createObjectURL: vi.fn(() => "blob:x"), revokeObjectURL: vi.fn() }));
    const nombres: string[] = [];
    vi.spyOn(HTMLAnchorElement.prototype, "click").mockImplementation(function (this: HTMLAnchorElement) {
      nombres.push(this.download);
    });

    render(<FinanzasPage />);
    fireEvent.change(await screen.findByLabelText("Período"), { target: { value: "ultimos_7" } });
    fireEvent.click(screen.getByRole("button", { name: "Descargar movimientos (CSV)" }));
    await waitFor(() => expect(nombres).toEqual(["movimientos-2026-12-13_2026-12-19.csv"]));
  });

  it("un error al descargar el CSV se muestra", async () => {
    stubApi(TODOS, () => resumen(), (url) =>
      url.includes("/movimientos/exportar?")
        ? json({ status: 400, title: "El rango puede tener hasta 366 días.", codigo: "rango_demasiado_largo" }, 400)
        : undefined,
    );
    render(<FinanzasPage />);
    await screen.findByRole("list", { name: "Cómo se calcula la ganancia neta" });
    fireEvent.click(screen.getByRole("button", { name: "Descargar movimientos (CSV)" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("El rango puede tener hasta 366 días.");
  });

  it("el gráfico tiene su tabla equivalente y se recorre con el teclado", async () => {
    stubApi(TODOS);
    render(<FinanzasPage />);

    const tabla = await screen.findByRole("table", { name: "Ventas, gastos operativos y ganancia neta por día" });
    const filas = within(tabla).getAllByRole("row").slice(1);
    expect(filas).toHaveLength(3);
    expect(filas[0]).toHaveTextContent(m(650000));
    expect(filas[0]).toHaveTextContent(m(450000));
    expect(filas[0]).toHaveTextContent(m(-100000));

    const grafico = screen.getByRole("group", { name: /Gráfico de ventas y gastos por día/ });
    fireEvent.focus(grafico);
    expect(grafico).toHaveAccessibleDescription(
      expect.stringContaining(`ventas ${formatearMonto(1300000)}, gastos ${formatearMonto(70000)}`),
    );
    fireEvent.keyDown(grafico, { key: "ArrowLeft" });
    fireEvent.keyDown(grafico, { key: "ArrowLeft" });
    expect(grafico).toHaveAccessibleDescription(expect.stringContaining(`ventas ${formatearMonto(650000)}`));
    expect(document.querySelector(".fin-tooltip")).toHaveTextContent(m(450000));
    fireEvent.keyDown(grafico, { key: "End" });
    expect(grafico).toHaveAccessibleDescription(expect.stringContaining(formatearMonto(1300000)));
  });

  it("un período sin movimientos lo dice y muestra igual el saldo de las cuentas", async () => {
    stubApi(TODOS, vacio);
    render(<FinanzasPage />);
    expect(await screen.findByText("No hubo movimientos en este período.")).toBeInTheDocument();
    expect(screen.queryByRole("list", { name: "Cómo se calcula la ganancia neta" })).not.toBeInTheDocument();
    expect(screen.getByRole("row", { name: /Banco/ })).toHaveTextContent(m(912300));
  });

  it("si el backend falla, muestra el error y deja reintentar", async () => {
    let falla = true;
    const fetchMock = stubApi(TODOS, () => (falla ? json({}, 500) : resumen()));
    render(<FinanzasPage />);
    expect(await screen.findByRole("alert")).toHaveTextContent("No se pudo cargar el resumen.");
    falla = false;
    fireEvent.click(screen.getByRole("button", { name: "Reintentar" }));
    expect(await screen.findByRole("list", { name: "Cómo se calcula la ganancia neta" })).toBeInTheDocument();
    expect(pedidosDeResumen(fetchMock)).toHaveLength(2);
  });

  it("muestra Cargando mientras llega el resumen", async () => {
    const fetchMock = vi.fn((url: string) =>
      url.includes("/finanzas/resumen?") ? new Promise<Response>(() => {}) : Promise.resolve(json(me(TODOS))),
    );
    vi.stubGlobal("fetch", fetchMock);
    render(<FinanzasPage />);
    await waitFor(() => expect(fetchMock.mock.calls.some(([url]) => url.includes("/finanzas/resumen?"))).toBe(true));
    expect(screen.getByRole("status")).toHaveTextContent("Cargando…");
  });

  it("sin finanzas.ver no pide el resumen", async () => {
    const fetchMock = stubApi(["caja.operar"]);
    render(<FinanzasPage />);
    expect(await screen.findByRole("alert")).toHaveTextContent("Tu rol no permite ver las finanzas.");
    expect(pedidosDeResumen(fetchMock)).toHaveLength(0);
  });

  it("sin caja.operar no muestra el enlace a la caja", async () => {
    stubApi(["finanzas.ver"]);
    render(<FinanzasPage />);
    await screen.findByRole("list", { name: "Cómo se calcula la ganancia neta" });
    expect(screen.queryByRole("link", { name: "Caja del día" })).not.toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Gastos y retiros" })).toBeInTheDocument();
  });
});

describe("nombreDeArchivoDe", () => {
  it("prefiere filename*, acepta filename con o sin comillas y descarta carpetas", () => {
    expect(nombreDeArchivoDe("attachment; filename=a.csv; filename*=UTF-8''movimientos%20%C3%B1.csv")).toBe(
      "movimientos ñ.csv",
    );
    expect(nombreDeArchivoDe('attachment; filename="movimientos-1.csv"')).toBe("movimientos-1.csv");
    expect(nombreDeArchivoDe("attachment; filename=../../x.csv")).toBe("x.csv");
    expect(nombreDeArchivoDe("attachment")).toBeNull();
    expect(nombreDeArchivoDe(null)).toBeNull();
  });
});
