import { act, cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn().mockResolvedValue("t");
  return { getIdToken, user: { uid: "u", email: "a@b.com", getIdToken } };
});

vi.mock("next/navigation", () => ({ useRouter: () => ({ replace: vi.fn(), push: vi.fn() }), usePathname: () => "/finanzas" }));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user, signOut: vi.fn() }) }));

import { formatearMonto } from "@/features/reparaciones/api";
import { nombreDeArchivoDe } from "./api";
import { FinanzasPage } from "./finanzas-page";
import { NEGOCIO, SIN_MOVIMIENTOS, responderPlata, type Negocio } from "./servidor.test-utils";

/** Monto como lo deja el normalizador de Testing Library (espacio común en vez del no separable). */
const m = (n: number) => formatearMonto(n).replace(/\u00a0/g, " ");
const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });

const TODOS = [
  "finanzas.ver",
  "caja.operar",
  "pedidos.ver",
  "celulares.ver",
  "celulares.gestionar",
  "celulares.ver_costos",
  "ventas_mostrador.registrar",
];
const DICIEMBRE = "2026-12-01 2026-12-22";

type Interceptar = (pedido: string, cuerpo: unknown) => unknown;

/** Contesta como el servidor. `interceptar` puede cambiar la respuesta, demorarla o devolver una propia. */
function stubApi({
  permisos = TODOS,
  negocio = NEGOCIO,
  interceptar = () => undefined,
}: { permisos?: string[]; negocio?: Negocio; interceptar?: Interceptar } = {}) {
  const pedidos: string[] = [];
  vi.stubGlobal(
    "fetch",
    vi.fn(async (url: string) => {
      const u = new URL(url);
      if (u.pathname === "/api/v1/me") {
        return json({ uid: "u", email: "a@b.com", emailVerificado: true, nombre: "Bautista", usuarioId: "u0", rol: "Dueño", permisos });
      }
      if (!u.pathname.startsWith("/api/v1/finanzas/")) return json({}, 404);
      const { pedido, cuerpo } = responderPlata(negocio, u) ?? { pedido: `${u.pathname.split("/").pop()}${u.search}`, cuerpo: null };
      pedidos.push(pedido);
      const otra = await interceptar(pedido, cuerpo);
      if (otra instanceof Response) return otra;
      return cuerpo === null ? json({}, 404) : json(otra ?? cuerpo);
    }),
  );
  return pedidos;
}

/** Retiene las respuestas que coinciden hasta soltarlas, para mezclar el orden de llegada. */
function retener(...pedidos: string[]) {
  const soltar = new Map<string, () => void>();
  return {
    interceptar: (pedido: string) =>
      pedidos.includes(pedido) ? new Promise<undefined>((r) => soltar.set(pedido, () => r(undefined))) : undefined,
    soltar: async (pedido: string) => {
      await waitFor(() => expect(soltar.has(pedido)).toBe(true));
      await act(async () => soltar.get(pedido)!());
    },
  };
}

const boton = (nombre: string | RegExp) => screen.getByRole("button", { name: nombre });
const cuenta = () => screen.getByRole("region", { name: "La cuenta" });
/** Los renglones como los lee un lector de pantalla, sin lo que está oculto para él. */
const renglones = () =>
  within(cuenta())
    .getAllByRole("listitem")
    .map((li) => {
      const copia = li.cloneNode(true) as HTMLElement;
      for (const x of copia.querySelectorAll("[aria-hidden='true']")) x.remove();
      return copia.textContent!.replace(/\s+/g, " ").trim();
    });
const lista = () => waitFor(() => expect(cuenta()).toHaveAttribute("aria-busy", "false"));
const ventas = () => screen.getByRole("region", { name: "Venta por venta" });
const detalle = () => screen.getByText("Más detalle").closest("details")!;

beforeEach(() => {
  vi.useFakeTimers({ toFake: ["Date"], shouldAdvanceTime: true });
  // 23 dic 2026 a las 01:30 UTC = 22 dic a las 22:30 en Argentina.
  vi.setSystemTime(new Date("2026-12-23T01:30:00Z"));
});

afterEach(() => {
  cleanup();
  vi.useRealTimers();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

describe("Cuánto quedó: la cuenta", () => {
  it("se suma de arriba a abajo y termina en Te quedó, con la operación de cada renglón", async () => {
    stubApi();
    render(<FinanzasPage />);
    await screen.findByRole("heading", { level: 1, name: "Cuánto quedó" });
    await lista();
    // 1.407.000,50 − 1.011.000,25 − 170.000 − 12.000 = 214.000,25.
    expect(renglones()).toEqual([
      `Vendiste ${m(1407000.5)}`,
      `menos Te costó ${m(1011000.25)} Lo que pagaste por lo que vendiste`,
      `menos Gastaste ${m(170000)} Alquiler, luz y otros gastos`,
      `menos Sin costo cargado ${m(12000)} Va aparte: no sabemos cuánto te dejó`,
      `igual a Te quedó ${m(214000.25)}`,
    ]);
    expect(cuenta()).toHaveTextContent("Del 1 al 22 de dic");
    expect(within(cuenta()).getByRole("status")).toHaveTextContent(`Te quedó ${m(214000.25)}.`);
  });

  it("Gastaste abre Gastos", async () => {
    stubApi();
    render(<FinanzasPage />);
    await screen.findByRole("region", { name: "La cuenta" });
    await lista();
    expect(within(cuenta()).getByRole("link", { name: /Gastaste/ })).toHaveAttribute("href", "/finanzas/gastos");
  });

  it("si es negativo dice Te faltó, con el monto sin signo", async () => {
    stubApi({ negocio: { ...NEGOCIO, gastos: [{ fecha: "2026-12-04T12:00:00Z", categoria: "Alquiler", monto: 500000 }] } });
    render(<FinanzasPage />);
    await screen.findByRole("region", { name: "La cuenta" });
    await lista();
    expect(renglones().at(-1)).toBe(`igual a Te faltó ${m(115999.75)}`);
    expect(cuenta()).not.toHaveTextContent("Te quedó");
    expect(within(cuenta()).getByRole("status")).toHaveTextContent(`Te faltó ${m(115999.75)}.`);
  });

  it("los montos salen tal cual del servidor", async () => {
    stubApi({
      interceptar: (pedido, cuerpo) => (pedido.startsWith("resumen") ? { ...(cuerpo as object), gananciaNeta: 777 } : undefined),
    });
    render(<FinanzasPage />);
    await screen.findByRole("region", { name: "La cuenta" });
    await lista();
    expect(renglones().at(-1)).toBe(`igual a Te quedó ${m(777)}`);
  });

  it("un período sin movimientos lo dice en vez de una cuenta de ceros, y el saldo de las cuentas sigue estando", async () => {
    stubApi({ negocio: SIN_MOVIMIENTOS });
    render(<FinanzasPage />);
    expect(await screen.findByText("No hubo movimientos en este período.")).toBeInTheDocument();
    expect(screen.queryByRole("region", { name: "La cuenta" })).toBeNull();
    expect(screen.queryByRole("region", { name: "De dónde salió" })).toBeNull();
    fireEvent.click(screen.getByText("Más detalle"));
    expect(within(detalle()).getByRole("row", { name: /Banco/ })).toHaveTextContent(m(912300));
  });
});

describe("Cuánto quedó: lo que no tiene costo cargado", () => {
  const aviso = () => screen.getByRole("region", { name: /^A \d+ productos? les? falta el costo$/ });

  it("dice cuántos son, cuánta plata es y cómo se arregla", async () => {
    stubApi();
    render(<FinanzasPage />);
    await waitFor(() => expect(aviso()).toHaveAccessibleName("A 1 producto le falta el costo"));
    expect(aviso()).toHaveTextContent(`Son ${m(12000)} que cobraste, pero no sabemos cuánto te dejaron.`);
    expect(aviso()).toHaveTextContent("Si es un celular: cargá el costo en su ficha y tocá “Recalcular ganancia”.");
    expect(aviso()).toHaveTextContent("Si son accesorios: lo ya cobrado queda así. Cargales el costo para la próxima vez.");
    expect(within(aviso()).getByRole("link", { name: "Ver celulares sin costo" })).toHaveAttribute("href", "/celulares?pendiente=costo");
  });

  it("sin permiso para cargar costos no ofrece ir a los celulares", async () => {
    stubApi({ permisos: ["finanzas.ver", "celulares.ver", "celulares.gestionar"] });
    render(<FinanzasPage />);
    await waitFor(() => expect(aviso()).toBeInTheDocument());
    expect(within(aviso()).queryByRole("link")).toBeNull();
  });

  it("si solo falta en reparaciones habla de repuestos, no de celulares ni accesorios", async () => {
    stubApi({ negocio: { ...SIN_MOVIMIENTOS, reparaciones: [{ fecha: "2026-12-10T15:00:00Z", monto: 60000, costo: null }] } });
    render(<FinanzasPage />);
    await waitFor(() => expect(aviso()).toBeInTheDocument());
    expect(aviso()).toHaveTextContent(m(60000));
    expect(aviso()).toHaveTextContent("Son repuestos: lo ya cobrado queda así. Cargales el costo para la próxima vez.");
    expect(aviso()).not.toHaveTextContent(/celular|accesorio/i);
  });

  it("si no falta ninguno no hay ni renglón ni aviso", async () => {
    stubApi({ negocio: { ...NEGOCIO, ventas: NEGOCIO.ventas.filter((v) => v.id !== "b2") } });
    render(<FinanzasPage />);
    await screen.findByRole("region", { name: "La cuenta" });
    await lista();
    expect(renglones()).toHaveLength(4);
    expect(document.body).not.toHaveTextContent("Sin costo cargado");
    expect(screen.queryByRole("region", { name: /falta el costo/ })).toBeNull();
  });

  it("con todo sin costo lo que quedó es cero y se entiende por qué", async () => {
    stubApi({ negocio: { ...SIN_MOVIMIENTOS, ventas: [NEGOCIO.ventas[2]] } });
    render(<FinanzasPage />);
    await screen.findByRole("region", { name: "La cuenta" });
    await lista();
    expect(renglones()).toEqual([
      `Vendiste ${m(12000)}`,
      `menos Te costó ${m(0)} Lo que pagaste por lo que vendiste`,
      `menos Gastaste ${m(0)} Alquiler, luz y otros gastos`,
      `menos Sin costo cargado ${m(12000)} Va aparte: no sabemos cuánto te dejó`,
      `igual a Te quedó ${m(0)}`,
    ]);
    expect(aviso()).toBeInTheDocument();
  });

  it("un servidor anterior no manda el sin costo: se toma como cero", async () => {
    stubApi({
      interceptar: (pedido, cuerpo) =>
        pedido.startsWith("resumen")
          ? { ...(cuerpo as object), sinCosto: undefined, sinCostoPorFuente: undefined, gananciaBruta: 396000.25, gananciaNeta: 226000.25 }
          : undefined,
    });
    render(<FinanzasPage />);
    await screen.findByRole("region", { name: "La cuenta" });
    await lista();
    expect(renglones()).toHaveLength(4);
    expect(renglones().at(-1)).toBe(`igual a Te quedó ${m(226000.25)}`);
    expect(screen.queryByRole("region", { name: /falta el costo/ })).toBeNull();
    expect(screen.getByRole("region", { name: "De dónde salió" })).toHaveTextContent(m(396000.25));
  });
});

describe("Cuánto quedó: de dónde salió", () => {
  it("tres orígenes con lo vendido y lo que dejó cada uno, que suman la cuenta antes de los gastos", async () => {
    stubApi();
    render(<FinanzasPage />);
    const origenes = await screen.findByRole("region", { name: "De dónde salió" });
    await lista();
    const filas = within(origenes).getAllByRole("listitem");
    expect(filas).toHaveLength(4);
    expect(filas[0]).toHaveTextContent(`Reparaciones te dejó ${m(60000.25)} Vendiste ${m(100000.5)} Te costó ${m(40000.25)}`);
    expect(filas[1]).toHaveTextContent(`En el local te dejó ${m(94000)} Vendiste ${m(457000)} Te costó ${m(351000)} Sin costo ${m(12000)}`);
    expect(filas[2]).toHaveTextContent(`Por la web te dejó ${m(230000)} Vendiste ${m(850000)} Te costó ${m(620000)}`);
    // 60.000,25 + 94.000 + 230.000 = 384.000,25; menos 170.000 de gastos, 214.000,25.
    expect(filas[3]).toHaveTextContent(`Antes de los gastos ${m(384000.25)}`);
  });

  it("un origen que dio pérdida lleva el signo a la vista y la palabra menos", async () => {
    stubApi({ negocio: { ...NEGOCIO, ventas: [NEGOCIO.ventas[0]] } });
    render(<FinanzasPage />);
    const origenes = await screen.findByRole("region", { name: "De dónde salió" });
    await lista();
    expect(within(origenes).getAllByRole("listitem")[1]).toHaveTextContent(`En el local te dejó − menos ${m(5000)}`);
  });
});

describe("Cuánto quedó: un solo período", () => {
  it("arranca en Este mes y pide el resumen y las ventas de las mismas fechas", async () => {
    const pedidos = stubApi();
    render(<FinanzasPage />);
    await screen.findByRole("region", { name: "La cuenta" });
    await lista();
    expect(boton("Este mes")).toHaveAttribute("aria-pressed", "true");
    await waitFor(() => expect(pedidos).toContain("dia 2026-12-18 todas"));
    expect([...pedidos].sort()).toEqual(["dia 2026-12-18 todas", `periodo ${DICIEMBRE} todas`, `resumen ${DICIEMBRE}`]);
  });

  it.each([
    ["Hoy", "2026-12-22 2026-12-22"],
    ["7 días", "2026-12-16 2026-12-22"],
    ["Mes pasado", "2026-11-01 2026-11-30"],
  ])("%s cambia las dos cuentas a la vez", async (nombre, rango) => {
    const pedidos = stubApi();
    render(<FinanzasPage />);
    await screen.findByRole("region", { name: "La cuenta" });
    await lista();
    pedidos.length = 0;
    fireEvent.click(boton(nombre));
    await waitFor(() => expect(pedidos).toEqual(expect.arrayContaining([`resumen ${rango}`, `periodo ${rango} todas`])));
    expect(boton(nombre)).toHaveAttribute("aria-pressed", "true");
    expect(boton("Este mes")).toHaveAttribute("aria-pressed", "false");
  });

  it("el filtro de Venta por venta no vuelve a pedir ni toca la cuenta", async () => {
    const pedidos = stubApi();
    render(<FinanzasPage />);
    await screen.findByRole("region", { name: "La cuenta" });
    await lista();
    const antes = renglones();
    fireEvent.click(within(ventas()).getByRole("button", { name: "Por la web" }));
    await waitFor(() => expect(pedidos).toContain(`periodo ${DICIEMBRE} web`));
    expect(renglones()).toEqual(antes);
    expect(pedidos.filter((p) => p.startsWith("resumen"))).toHaveLength(1);
  });

  it("Elegir fechas arranca del período que se veía; un rango que no sirve se explica y no pide nada", async () => {
    const pedidos = stubApi();
    render(<FinanzasPage />);
    await screen.findByRole("region", { name: "La cuenta" });
    await lista();
    fireEvent.click(boton("Elegir fechas"));
    expect(screen.getByLabelText("Desde")).toHaveValue("2026-12-01");
    expect(screen.getByLabelText("Hasta")).toHaveValue("2026-12-22");
    // Venta por venta pide su primer día recién cuando llega el período: si no se espera, cae después de vaciar la lista.
    await waitFor(() => expect(pedidos).toContain("dia 2026-12-18 todas"));
    pedidos.length = 0;

    fireEvent.change(screen.getByLabelText("Desde"), { target: { value: "2025-01-01" } });
    expect(await screen.findByRole("alert")).toHaveTextContent("El rango puede tener hasta 366 días.");
    expect(screen.getByLabelText("Desde")).toHaveAccessibleDescription("El rango puede tener hasta 366 días.");
    expect(screen.queryByRole("region")).toBeNull();
    fireEvent.change(screen.getByLabelText("Hasta"), { target: { value: "2024-12-01" } });
    expect(screen.getByRole("alert")).toHaveTextContent("La fecha “desde” no puede ser posterior a “hasta”.");
    await new Promise((r) => setTimeout(r, 20));
    expect(pedidos).toEqual([]);

    // 366 días justos sí se piden.
    fireEvent.change(screen.getByLabelText("Desde"), { target: { value: "2024-01-01" } });
    fireEvent.change(screen.getByLabelText("Hasta"), { target: { value: "2024-12-31" } });
    await waitFor(() => expect(pedidos).toEqual(expect.arrayContaining(["resumen 2024-01-01 2024-12-31", "periodo 2024-01-01 2024-12-31 todas"])));
    expect(screen.queryByRole("alert")).toBeNull();
  });
});

describe("Cuánto quedó: respuestas que llegan tarde", () => {
  it("una respuesta vieja no pisa a la nueva", async () => {
    const lento = retener("resumen 2026-12-16 2026-12-22");
    stubApi({ interceptar: lento.interceptar });
    render(<FinanzasPage />);
    await screen.findByRole("region", { name: "La cuenta" });
    await lista();
    fireEvent.click(boton("7 días"));
    fireEvent.click(boton("Este mes"));
    await lista();
    await lento.soltar("resumen 2026-12-16 2026-12-22");
    expect(renglones().at(-1)).toBe(`igual a Te quedó ${m(214000.25)}`);
    expect(cuenta()).toHaveTextContent("Del 1 al 22 de dic");
  });

  it("mientras llega lo nuevo no se ve ningún número de antes", async () => {
    const lento = retener("resumen 2026-12-16 2026-12-22", "periodo 2026-12-16 2026-12-22 todas");
    stubApi({ interceptar: lento.interceptar });
    render(<FinanzasPage />);
    await screen.findByRole("region", { name: "La cuenta" });
    await lista();
    fireEvent.click(screen.getByText("Más detalle"));
    fireEvent.click(boton("7 días"));
    expect(cuenta()).toHaveAttribute("aria-busy", "true");
    expect(cuenta()).toHaveTextContent("Calculando…");
    expect(cuenta()).toHaveTextContent("Del 16 al 22 de dic");
    expect(cuenta()).not.toHaveTextContent("$");
    expect(screen.getByRole("region", { name: "De dónde salió" })).not.toHaveTextContent("$");
    expect(screen.queryByRole("region", { name: /falta el costo/ })).toBeNull();
    expect(within(detalle()).queryByRole("table")).toBeNull();
    await lento.soltar("resumen 2026-12-16 2026-12-22");
    // La única venta de esos días dejó 90.000.
    expect(renglones().at(-1)).toBe(`igual a Te quedó ${m(90000)}`);
    // Lo abierto sigue abierto.
    expect(detalle().open).toBe(true);
    const totales = within(ventas()).getByLabelText("Totales de estas ventas");
    expect(totales).not.toHaveTextContent("$");
    await lento.soltar("periodo 2026-12-16 2026-12-22 todas");
    await waitFor(() => expect(within(ventas()).getByLabelText("Totales de estas ventas")).toHaveTextContent(m(400000)));
  });
});

describe("Cuánto quedó: un error no tapa lo demás", () => {
  it("si falla la cuenta, las ventas se ven igual y Reintentar pide solo la cuenta", async () => {
    let falla = true;
    const pedidos = stubApi({ interceptar: (pedido) => (falla && pedido.startsWith("resumen") ? json({}, 500) : undefined) });
    render(<FinanzasPage />);
    expect(await screen.findByRole("alert")).toHaveTextContent("No se pudo hacer la cuenta. Revisá la conexión e intentá de nuevo.");
    expect(screen.queryByRole("region", { name: "La cuenta" })).toBeNull();
    expect(await within(ventas()).findByRole("list", { name: /^Ventas del/ })).toBeInTheDocument();
    expect(boton("Descargar planilla")).toBeInTheDocument();
    falla = false;
    pedidos.length = 0;
    fireEvent.click(boton("Reintentar"));
    await screen.findByRole("region", { name: "La cuenta" });
    await lista();
    expect(screen.queryByRole("alert")).toBeNull();
    expect(pedidos).toEqual([`resumen ${DICIEMBRE}`]);
  });

  it("si fallan las ventas, la cuenta se ve igual y Reintentar pide solo las ventas", async () => {
    let falla = true;
    const pedidos = stubApi({ interceptar: (pedido) => (falla && pedido.startsWith("periodo") ? json({}, 500) : undefined) });
    render(<FinanzasPage />);
    const alerta = await screen.findByRole("alert");
    expect(ventas()).toContainElement(alerta);
    expect(alerta).toHaveTextContent("No se pudieron cargar las ventas.");
    await lista();
    expect(renglones().at(-1)).toBe(`igual a Te quedó ${m(214000.25)}`);
    falla = false;
    pedidos.length = 0;
    fireEvent.click(boton("Reintentar"));
    expect(await within(ventas()).findByRole("list", { name: /^Ventas del/ })).toBeInTheDocument();
    expect(pedidos).toEqual([`periodo ${DICIEMBRE} todas`, "dia 2026-12-18 todas"]);
  });
});

describe("Cuánto quedó: más detalle", () => {
  it("entra cerrado y tiene cuentas, gastos, retiros, ajustes y anuladas", async () => {
    stubApi();
    render(<FinanzasPage />);
    await screen.findByRole("region", { name: "La cuenta" });
    await lista();
    expect(detalle().open).toBe(false);
    fireEvent.click(screen.getByText("Más detalle"));
    const d = within(detalle());

    const mp = d.getByRole("row", { name: /Mercado Pago/ });
    for (const monto of [250000, 15000, 134250.5]) expect(mp).toHaveTextContent(m(monto));
    expect(within(d.getByRole("region", { name: "En qué gastaste" })).getAllByRole("listitem").map((li) => li.textContent)).toEqual([
      `Alquiler${formatearMonto(150000)}`,
      `Servicios${formatearMonto(20000)}`,
    ]);
    const aparte = d.getByRole("region", { name: "No entra en la cuenta" });
    expect(aparte).toHaveTextContent(`Retiros${m(170000)}`);
    expect(aparte).toHaveTextContent(/Al contar la plata− ?menos \$ 500,00 faltó/);
    expect(aparte).toHaveTextContent(`Ventas anuladas${m(21000)}Fueron 2 en el mostrador.`);
  });

  it("lo puesto en equipos va aparte de los gastos; sin permiso o con un servidor anterior no hay renglón", async () => {
    let pusiste: { pusisteEnEquipos?: number | null } = { pusisteEnEquipos: 620000 };
    const interceptar = (pedido: string, cuerpo: unknown) =>
      pedido.startsWith("resumen") ? { ...(cuerpo as object), ...pusiste } : undefined;
    stubApi({ interceptar });
    render(<FinanzasPage />);
    await screen.findByRole("region", { name: "La cuenta" });
    await lista();
    const aparte = () => within(detalle()).getByRole("region", { name: "No entra en la cuenta" });
    expect(aparte()).toHaveTextContent(`Pusiste en equipos${m(620000)}Lo que pagaste por celulares y arreglos. No es un gasto`);
    expect(within(detalle()).getByRole("region", { name: "En qué gastaste" })).not.toHaveTextContent(/equipos/);
    expect(renglones().join(" ")).not.toContain("equipos");

    for (const sin of [{ pusisteEnEquipos: null }, {}]) {
      cleanup();
      pusiste = sin;
      render(<FinanzasPage />);
      await screen.findByRole("region", { name: "La cuenta" });
      await lista();
      expect(detalle()).not.toHaveTextContent(/Pusiste en equipos/);
    }
  });

  it("quien no ve los retiros no tiene el renglón, y una sola línea dice que hay algo que no ve", async () => {
    stubApi({
      interceptar: (pedido, cuerpo) =>
        pedido.startsWith("resumen") ? { ...(cuerpo as object), retiros: null, hayMovimientosOcultos: true } : undefined,
    });
    render(<FinanzasPage />);
    await screen.findByRole("region", { name: "La cuenta" });
    await lista();
    expect(renglones().at(-1)).toContain("Te quedó");
    expect(detalle()).not.toHaveTextContent(/retiro/i);
    expect(within(detalle()).getAllByText("Hay movimientos que no podés ver.")).toHaveLength(1);
    expect(detalle()).toHaveTextContent("Entró y salió: en estas fechas, contando compras.");
  });

  it("si lo único del período no se puede ver, no dice que no hubo movimientos", async () => {
    stubApi({
      negocio: SIN_MOVIMIENTOS,
      interceptar: (pedido, cuerpo) =>
        pedido.startsWith("resumen") ? { ...(cuerpo as object), retiros: null, hayMovimientosOcultos: true } : undefined,
    });
    render(<FinanzasPage />);
    expect(await screen.findByText("Hay movimientos que no podés ver.")).toBeInTheDocument();
    expect(screen.queryByText(/No hubo movimientos en este período/)).not.toBeInTheDocument();
  });

  it("sin gastos ni anuladas lo dice", async () => {
    stubApi({ negocio: { ...NEGOCIO, gastos: [], ventasAnuladas: { cantidad: 0, monto: 0 } } });
    render(<FinanzasPage />);
    await screen.findByRole("region", { name: "La cuenta" });
    await lista();
    expect(detalle()).toHaveTextContent("No hubo gastos en este período.");
    expect(detalle()).toHaveTextContent("No hubo ninguna.");
  });

  function conDescarga(respuesta: () => Response) {
    const pedidos = stubApi({ interceptar: (pedido) => (pedido.startsWith("exportar") ? respuesta() : undefined) });
    vi.stubGlobal("URL", Object.assign(URL, { createObjectURL: vi.fn(() => "blob:planilla"), revokeObjectURL: vi.fn() }));
    const archivos: string[] = [];
    vi.spyOn(HTMLAnchorElement.prototype, "click").mockImplementation(function (this: HTMLAnchorElement) {
      archivos.push(this.download);
    });
    return { pedidos, archivos };
  }

  it("descarga la planilla del período elegido, con el nombre que manda el servidor", async () => {
    const { pedidos, archivos } = conDescarga(
      () => new Response("Fecha;Cuenta\r\n", { headers: { "content-disposition": "attachment; filename=\"Punto iOS - plata del 16-12-2026 al 22-12-2026.csv\"; filename*=UTF-8''Punto%20iOS%20-%20plata%20del%2016-12-2026%20al%2022-12-2026.csv" } }),
    );
    render(<FinanzasPage />);
    fireEvent.click(await screen.findByRole("button", { name: "7 días" }));
    fireEvent.click(screen.getByText("Más detalle"));
    fireEvent.click(boton("Descargar planilla"));
    await waitFor(() => expect(archivos).toEqual(["Punto iOS - plata del 16-12-2026 al 22-12-2026.csv"]));
    expect(pedidos).toContain("exportar?desde=2026-12-16&hasta=2026-12-22");
  });

  it("si el servidor no dice el nombre, lleva las fechas", async () => {
    const { archivos } = conDescarga(() => new Response("x"));
    render(<FinanzasPage />);
    fireEvent.click(await screen.findByRole("button", { name: "Descargar planilla", hidden: true }));
    await waitFor(() => expect(archivos).toEqual(["Punto iOS - plata del 01-12-2026 al 22-12-2026.csv"]));
    fireEvent.click(boton("Hoy"));
    fireEvent.click(await screen.findByRole("button", { name: "Descargar planilla", hidden: true }));
    await waitFor(() => expect(archivos.at(-1)).toBe("Punto iOS - plata del 22-12-2026.csv"));
  });

  it("un error al descargar se muestra al lado del botón y se va al cambiar de período", async () => {
    conDescarga(() => json({}, 500));
    render(<FinanzasPage />);
    fireEvent.click(await screen.findByRole("button", { name: "Descargar planilla", hidden: true }));
    await waitFor(() => expect(detalle()).toHaveTextContent("No se pudo descargar la planilla. Intentá de nuevo."));
    fireEvent.click(boton("7 días"));
    expect(detalle()).not.toHaveTextContent("No se pudo descargar");
  });
});

describe("Cuánto quedó: permisos y palabras", () => {
  it("sin finanzas.ver no muestra ni pide nada", async () => {
    const pedidos = stubApi({ permisos: ["caja.operar"] });
    render(<FinanzasPage />);
    expect(await screen.findByRole("alert")).toHaveTextContent("Tu rol no permite ver las cuentas del negocio.");
    expect(screen.queryByRole("button", { name: "Hoy" })).toBeNull();
    expect(pedidos).toEqual([]);
  });

  it("si el servidor dice 403, tampoco queda nada a la vista", async () => {
    stubApi({ interceptar: () => json({ title: "No" }, 403) });
    render(<FinanzasPage />);
    await waitFor(() => expect(screen.getByRole("alert")).toHaveTextContent("Tu rol no permite ver las cuentas del negocio."));
    expect(screen.queryByRole("region")).toBeNull();
  });

  it("si no se pudo saber el rol lo dice, en vez de culpar al permiso", async () => {
    vi.stubGlobal("fetch", vi.fn(() => Promise.resolve(json({}, 401))));
    render(<FinanzasPage />);
    expect(await screen.findByRole("alert")).toHaveTextContent("No se pudo verificar tu rol.");
  });

  it("no usa palabras de contador, ni a la vista ni para el lector de pantalla", async () => {
    stubApi();
    render(<FinanzasPage />);
    await screen.findByRole("list", { name: /^Ventas del/ });
    await lista();
    fireEvent.click(screen.getByText("Más detalle"));
    fireEvent.click(within(screen.getByRole("list", { name: /^Ventas del/ })).getAllByRole("button")[0]);
    const etiquetas = [...document.querySelectorAll("[aria-label]")].map((e) => e.getAttribute("aria-label"));
    expect(`${document.body.textContent} ${etiquetas.join(" ")}`).not.toMatch(
      /ganancia (neta|bruta)|\bneto|\bbruta|operativ|flujo|fuente|costo de lo vendido|csv/i,
    );
  });
});

describe("nombreDeArchivoDe", () => {
  it("prefiere filename*, acepta filename con o sin comillas y descarta carpetas", () => {
    expect(nombreDeArchivoDe("attachment; filename=a.csv; filename*=UTF-8''movimientos%20%C3%B1.csv")).toBe(
      "movimientos ñ.csv",
    );
    expect(nombreDeArchivoDe('attachment; filename="movimientos-1.csv"')).toBe("movimientos-1.csv");
    expect(nombreDeArchivoDe("attachment; filename=../../x.csv")).toBe("x.csv");
    const nombre = "Punto iOS - plata del 01-12-2026 al 23-12-2026.csv";
    const extendido = `filename*=UTF-8''${encodeURIComponent(nombre)}`;
    expect(nombreDeArchivoDe(`attachment; filename="${nombre}"; ${extendido}`)).toBe(nombre);
    expect(nombreDeArchivoDe(`attachment; ${extendido}`)).toBe(nombre);
    expect(nombreDeArchivoDe(`attachment; filename="${nombre}"`)).toBe(nombre);
    expect(nombreDeArchivoDe(`attachment; Filename*=utf-8'es'${encodeURIComponent(nombre)}`)).toBe(nombre);
    expect(nombreDeArchivoDe("attachment")).toBeNull();
    expect(nombreDeArchivoDe(null)).toBeNull();
  });
});
