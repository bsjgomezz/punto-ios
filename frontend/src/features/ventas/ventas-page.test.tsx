import { act, cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn().mockResolvedValue("t");
  return { getIdToken, user: { uid: "u", email: "a@b.com", getIdToken } };
});

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: vi.fn(), push: vi.fn() }),
  usePathname: () => "/ventas",
}));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user, signOut: vi.fn() }) }));

import { sumarDias } from "@/features/finanzas/periodo";
import { formatearMonto } from "@/features/reparaciones/api";
import type { Canal, VentaDelDia, VentasDelDia, VentasDelPeriodo } from "./api";
import { VentasPage } from "./ventas-page";

/** Monto como lo deja el normalizador de Testing Library (espacio común en vez del no separable). */
const m = (n: number) => formatearMonto(n).replace(/\u00a0/g, " ");
const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });

const TODOS = ["finanzas.ver", "pedidos.ver", "celulares.ver", "ventas_mostrador.registrar"];

type VentaBase = Pick<VentaDelDia, "id" | "fuente" | "descripcion" | "fecha" | "monto" | "costo"> &
  Partial<Pick<VentaDelDia, "numero" | "celularId" | "celularesSinCosto">>;

/** Ventas del local de prueba, ya en orden de hora. El 22/12 es "hoy" y no tuvo ventas. */
const VENTAS: VentaBase[] = [
  { id: "a1", fuente: "mostrador", numero: "V-000040", descripcion: "Cable USB-C", fecha: "2026-12-02T14:00:00Z", monto: 15000, costo: 20000 },
  { id: "b1", fuente: "mostrador", numero: "V-000045", descripcion: "Funda de silicona × 2", fecha: "2026-12-05T13:12:00Z", monto: 30000, costo: 21000 },
  { id: "b2", fuente: "mostrador", numero: "V-000046", descripcion: "Vidrio templado", fecha: "2026-12-05T15:30:00Z", monto: 12000, costo: null },
  { id: "b3", fuente: "pedido_web", numero: "PED-000012", descripcion: "iPhone 13 128 GB Azul", fecha: "2026-12-05T19:40:00Z", monto: 850000, costo: 620000 },
  { id: "c1", fuente: "venta_celular", numero: null, celularId: "cel9", descripcion: "iPhone 11 64 GB Negro", fecha: "2026-12-18T21:05:00Z", monto: 400000, costo: 310000 },
];

const canalDe = (v: VentaBase) => (v.fuente === "pedido_web" ? ("web" as const) : ("locales" as const));
const diaDe = (v: VentaBase) => sumarDias(v.fecha.slice(0, 10), 0);
const del = (canal: Canal) => (v: VentaBase) => canal === "todas" || canalDe(v) === canal;
const suma = (xs: number[]) => xs.reduce((a, b) => a + b, 0);

/** Lo mismo que hace el servidor con el contrato de la Tarea 1. */
function periodoDe(ventas: VentaBase[], desde: string, hasta: string, canal: Canal): VentasDelPeriodo {
  const mias = ventas.filter(del(canal)).filter((v) => diaDe(v) >= desde && diaDe(v) <= hasta);
  const conCosto = mias.filter((v) => v.costo !== null);
  const sin = mias.filter((v) => v.costo === null);
  const serieDiaria: VentasDelPeriodo["serieDiaria"] = [];
  for (let d = desde; d <= hasta; d = sumarDias(d, 1)) {
    const hoy = mias.filter((v) => diaDe(v) === d);
    serieDiaria.push({
      fecha: d,
      vendidoLocales: suma(hoy.filter((v) => canalDe(v) === "locales").map((v) => v.monto)),
      vendidoWeb: suma(hoy.filter((v) => canalDe(v) === "web").map((v) => v.monto)),
      ganancia: suma(hoy.filter((v) => v.costo !== null).map((v) => v.monto - v.costo!)),
      cantidad: hoy.length,
      sinCosto: hoy.filter((v) => v.costo === null).length,
    });
  }
  return {
    desde,
    hasta,
    canal,
    vendido: suma(mias.map((v) => v.monto)),
    costo: suma(conCosto.map((v) => v.costo!)),
    ganancia: suma(conCosto.map((v) => v.monto - v.costo!)),
    cantidad: mias.length,
    sinCosto: { cantidad: sin.length, monto: suma(sin.map((v) => v.monto)) },
    serieDiaria,
  };
}

function diaDelServidor(ventas: VentaBase[], fecha: string, canal: Canal): VentasDelDia {
  let acumulado = 0;
  const filas = ventas
    .filter(del(canal))
    .filter((v) => diaDe(v) === fecha)
    .map((v): VentaDelDia => {
      const ganancia = v.costo === null ? null : v.monto - v.costo;
      const gananciaAntes = acumulado;
      acumulado += ganancia ?? 0;
      return {
        numero: null,
        celularId: null,
        ...v,
        canal: canalDe(v),
        ganancia,
        costoFaltante: v.costo === null,
        gananciaAntes,
        gananciaDespues: acumulado,
      };
    });
  return { fecha, canal, vendido: suma(filas.map((v) => v.monto)), ganancia: acumulado, ventas: filas };
}

type Interceptar = (ruta: string) => Response | Promise<Response> | undefined;

function stubApi({
  permisos = TODOS,
  ventas = VENTAS,
  interceptar = () => undefined,
}: { permisos?: string[]; ventas?: VentaBase[]; interceptar?: Interceptar } = {}) {
  const pedidos: string[] = [];
  vi.stubGlobal(
    "fetch",
    vi.fn(async (url: string) => {
      const u = new URL(url);
      const p = u.searchParams;
      if (u.pathname === "/api/v1/me") {
        return json({ uid: "u", email: "a@b.com", emailVerificado: true, nombre: "Bautista", usuarioId: "u0", rol: "Dueño", permisos });
      }
      if (!u.pathname.startsWith("/api/v1/finanzas/ventas")) return json({}, 404);
      const canal = p.get("canal") as Canal;
      const esDia = u.pathname.endsWith("/dia");
      const ruta = esDia ? `dia ${p.get("fecha")} ${canal}` : `periodo ${p.get("desde")} ${p.get("hasta")} ${canal}`;
      pedidos.push(ruta);
      const otra = await interceptar(ruta);
      if (otra) return otra;
      return json(
        esDia ? diaDelServidor(ventas, p.get("fecha")!, canal) : periodoDe(ventas, p.get("desde")!, p.get("hasta")!, canal),
      );
    }),
  );
  return pedidos;
}

/** Retiene las respuestas que coinciden hasta soltarlas, para mezclar el orden de llegada. */
function retener(...rutas: string[]) {
  const soltar = new Map<string, () => void>();
  const interceptar: Interceptar = (ruta) =>
    rutas.includes(ruta)
      ? new Promise<undefined>((r) => soltar.set(ruta, () => r(undefined))).then((x) => x as unknown as Response)
      : undefined;
  return {
    interceptar,
    soltar: async (ruta: string) => {
      await waitFor(() => expect(soltar.has(ruta)).toBe(true));
      await act(async () => soltar.get(ruta)!());
    },
  };
}

const boton = (nombre: string | RegExp) => screen.getByRole("button", { name: nombre });
const heroe = () => screen.getByRole("region", { name: "Ganancia neta" });
const tituloDia = () => screen.getByRole("heading", { level: 2, name: /^(Lun|Mar|Mié|Jue|Vie|Sáb|Dom) / });
const listaDia = () => screen.getByRole("list", { name: /^Ventas del/ });
const filasDia = () => within(listaDia()).getAllByRole("button");
const cargada = () => screen.findByRole("list", { name: /^Ventas del/ });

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

describe("VentasPage: al abrir", () => {
  it("arranca en Este mes, Todas y el último día con ventas, con los números del servidor", async () => {
    const pedidos = stubApi();
    render(<VentasPage />);
    await cargada();

    expect(boton("Todas")).toHaveAttribute("aria-pressed", "true");
    expect(boton("Este mes")).toHaveAttribute("aria-pressed", "true");
    expect(pedidos).toEqual(["periodo 2026-12-01 2026-12-22 todas", "dia 2026-12-18 todas"]);

    // 1.307.000 vendido − 12.000 sin costo − 971.000 de costo = 324.000.
    expect(heroe()).toHaveTextContent(m(324000));
    expect(heroe()).toHaveTextContent(`Vendido${m(1307000)}`);
    expect(heroe()).toHaveTextContent(`Costo${m(971000)}`);
    expect(heroe()).toHaveTextContent("Del 1 al 22 de dic");
    expect(heroe()).toHaveTextContent("No descuenta alquiler ni otros gastos.");
    expect(screen.getByRole("note")).toHaveTextContent(
      `1 venta por ${m(12000)} sin costo cargado: no suma a la ganancia.`,
    );
    expect(tituloDia()).toHaveTextContent("Vie 18 de dic");
    expect(filasDia()).toHaveLength(1);
    expect(filasDia()[0]).toHaveTextContent("18:05");
  });

  it("la ganancia sale tal cual del servidor: no se recalcula en la pantalla", async () => {
    stubApi({
      interceptar: (ruta) =>
        ruta.startsWith("periodo")
          ? json({ ...periodoDe(VENTAS, "2026-12-01", "2026-12-22", "todas"), ganancia: 777, costo: 5 })
          : json({ ...diaDelServidor(VENTAS, "2026-12-18", "todas"), ganancia: 888 }),
    });
    render(<VentasPage />);
    await cargada();
    expect(heroe()).toHaveTextContent(m(777));
    expect(screen.getByRole("region", { name: "Vie 18 de dic" })).toHaveTextContent(`Ganancia ${m(888)}`);
  });

  it("sin finanzas.ver no muestra ni pide nada", async () => {
    const pedidos = stubApi({ permisos: ["pedidos.ver", "ventas_mostrador.registrar"] });
    render(<VentasPage />);
    expect(await screen.findByRole("alert")).toHaveTextContent("Tu rol no permite ver las ventas.");
    expect(screen.queryByRole("button", { name: "Todas" })).toBeNull();
    expect(pedidos).toEqual([]);
  });

  it("si el servidor dice 403, tampoco queda nada a la vista", async () => {
    stubApi({ interceptar: () => json({ title: "No" }, 403) });
    render(<VentasPage />);
    expect(await screen.findByRole("alert")).toHaveTextContent("Tu rol no permite ver las ventas.");
    expect(screen.queryByRole("region")).toBeNull();
  });

  it("si no se pudo saber el rol lo dice, en vez de culpar al permiso", async () => {
    vi.stubGlobal("fetch", vi.fn(() => Promise.resolve(json({}, 401))));
    render(<VentasPage />);
    expect(await screen.findByRole("alert")).toHaveTextContent("No se pudo verificar tu rol.");
  });
});

describe("VentasPage: canal, período y día", () => {
  it("cambiar de canal conserva el período y el día elegido", async () => {
    const pedidos = stubApi();
    render(<VentasPage />);
    await cargada();
    fireEvent.click(boton("Día anterior"));
    await waitFor(() => expect(tituloDia()).toHaveTextContent("Sáb 5 de dic"));
    await waitFor(() => expect(filasDia()).toHaveLength(3));

    fireEvent.click(boton("Web"));
    await waitFor(() => expect(pedidos).toContain("dia 2026-12-05 web"));
    await waitFor(() => expect(filasDia()).toHaveLength(1));
    expect(pedidos).toContain("periodo 2026-12-01 2026-12-22 web");
    expect(tituloDia()).toHaveTextContent("Sáb 5 de dic");
    expect(boton("Web")).toHaveAttribute("aria-pressed", "true");
    expect(boton("Todas")).toHaveAttribute("aria-pressed", "false");
    expect(heroe()).toHaveTextContent(m(230000));
  });

  it("el día que se abrió solo también se conserva, y si ahí el canal no vendió lo dice", async () => {
    stubApi();
    render(<VentasPage />);
    await cargada();
    fireEvent.click(boton("Web"));
    expect(await screen.findByText("No hubo ventas web este día.")).toBeInTheDocument();
    expect(tituloDia()).toHaveTextContent("Vie 18 de dic");
    fireEvent.click(boton("Día anterior"));
    await waitFor(() => expect(tituloDia()).toHaveTextContent("Sáb 5 de dic"));
  });

  it("cambiar de período elige el último día con ventas del nuevo", async () => {
    const pedidos = stubApi();
    render(<VentasPage />);
    await cargada();
    fireEvent.click(boton("Día anterior"));
    await waitFor(() => expect(tituloDia()).toHaveTextContent("Sáb 5 de dic"));
    await waitFor(() => expect(filasDia()).toHaveLength(3));

    pedidos.length = 0;
    fireEvent.click(boton("7 días"));
    await waitFor(() => expect(tituloDia()).toHaveTextContent("Vie 18 de dic"));
    await waitFor(() => expect(filasDia()).toHaveLength(1));
    // Nunca se pidió el 5, que quedó fuera de los últimos 7 días.
    expect(pedidos).toEqual(["periodo 2026-12-16 2026-12-22 todas", "dia 2026-12-18 todas"]);
  });

  it("con Hoy va directo a la lista, sin gráfico", async () => {
    stubApi({ ventas: [...VENTAS, { id: "h1", fuente: "mostrador", numero: "V-000050", descripcion: "Cargador", fecha: "2026-12-22T12:00:00Z", monto: 9000, costo: 4000 }] });
    render(<VentasPage />);
    await cargada();
    expect(screen.getByRole("region", { name: "Ventas por día" })).toBeInTheDocument();
    fireEvent.click(boton("Hoy"));
    await waitFor(() => expect(heroe()).toHaveTextContent(m(5000)));
    expect(screen.queryByRole("region", { name: "Ventas por día" })).toBeNull();
    expect(tituloDia()).toHaveTextContent("Mar 22 de dic");
    expect(screen.queryByRole("button", { name: "Día anterior" })).toBeNull();
    expect(heroe()).toHaveTextContent("El 22 de dic");
  });

  it("Elegir fechas arranca del período que se veía, valida el rango y no pide uno inválido", async () => {
    const pedidos = stubApi();
    render(<VentasPage />);
    await cargada();
    fireEvent.click(boton("Elegir fechas"));
    expect(screen.getByLabelText("Desde")).toHaveValue("2026-12-01");
    expect(screen.getByLabelText("Hasta")).toHaveValue("2026-12-22");
    pedidos.length = 0;

    fireEvent.change(screen.getByLabelText("Desde"), { target: { value: "2025-01-01" } });
    expect(await screen.findByRole("alert")).toHaveTextContent("El rango puede tener hasta 366 días.");
    expect(screen.queryByRole("region")).toBeNull();
    await new Promise((r) => setTimeout(r, 20));
    expect(pedidos).toEqual([]);

    fireEvent.change(screen.getByLabelText("Desde"), { target: { value: "2026-12-01" } });
    fireEvent.change(screen.getByLabelText("Hasta"), { target: { value: "2026-12-06" } });
    await waitFor(() => expect(tituloDia()).toHaveTextContent("Sáb 5 de dic"));
    expect(screen.queryByRole("alert")).toBeNull();
  });

  it("Día anterior y Día siguiente saltean los días sin ventas y se frenan en la punta", async () => {
    stubApi();
    render(<VentasPage />);
    await cargada();
    expect(boton("Día siguiente")).toHaveAttribute("aria-disabled", "true");
    fireEvent.click(boton("Día siguiente"));
    expect(tituloDia()).toHaveTextContent("Vie 18 de dic");
    fireEvent.click(boton("Día anterior"));
    expect(tituloDia()).toHaveTextContent("Sáb 5 de dic");
    fireEvent.click(boton("Día anterior"));
    expect(tituloDia()).toHaveTextContent("Mié 2 de dic");
    expect(boton("Día anterior")).toHaveAttribute("aria-disabled", "true");
    fireEvent.click(boton("Día siguiente"));
    expect(tituloDia()).toHaveTextContent("Sáb 5 de dic");
    await waitFor(() => expect(filasDia()).toHaveLength(3));
  });

  it("tocar un día del gráfico muestra sus ventas, y uno vacío lo dice", async () => {
    const pedidos = stubApi();
    render(<VentasPage />);
    await cargada();
    const zona = document.querySelector(".ven-zona")!;
    const x = (dia: number) => (Number(zona.getAttribute("width")) / 22) * (dia - 0.5);
    fireEvent.click(zona, { clientX: x(5) });
    await waitFor(() => expect(filasDia()).toHaveLength(3));
    expect(tituloDia()).toHaveTextContent("Sáb 5 de dic");
    fireEvent.click(zona, { clientX: x(9) });
    expect(await screen.findByText("No hubo ventas este día.")).toBeInTheDocument();
    expect(tituloDia()).toHaveTextContent("Mié 9 de dic");
    expect(pedidos.filter((p) => p.startsWith("periodo"))).toHaveLength(1);
  });
});

describe("VentasPage: respuestas que llegan tarde", () => {
  it("una respuesta vieja del canal anterior no pisa a la nueva", async () => {
    const lento = retener("periodo 2026-12-01 2026-12-22 web", "dia 2026-12-18 web");
    stubApi({ interceptar: lento.interceptar });
    render(<VentasPage />);
    await cargada();
    fireEvent.click(boton("Web"));
    fireEvent.click(boton("Locales"));
    await waitFor(() => expect(heroe()).toHaveTextContent(m(94000)));
    await lento.soltar("periodo 2026-12-01 2026-12-22 web");
    await lento.soltar("dia 2026-12-18 web");
    expect(heroe()).toHaveTextContent(m(94000));
    expect(heroe()).not.toHaveTextContent(m(230000));
    expect(filasDia()).toHaveLength(1);
    expect(boton("Locales")).toHaveAttribute("aria-pressed", "true");
  });

  it("mientras llega lo nuevo no se ven los números de antes", async () => {
    const lento = retener("periodo 2026-12-01 2026-12-22 web", "dia 2026-12-18 web");
    stubApi({ interceptar: lento.interceptar });
    render(<VentasPage />);
    await cargada();
    fireEvent.click(boton("Web"));
    expect(heroe()).not.toHaveTextContent(m(324000));
    expect(heroe()).toHaveTextContent("Calculando…");
    expect(screen.queryByRole("note")).toBeNull();
    expect(document.querySelectorAll(".ven-barra")).toHaveLength(0);
    // La lista vieja guarda el lugar para que la página no salte, pero no se ve ni la lee un lector de pantalla.
    expect(screen.queryByRole("list", { name: /^Ventas del/ })).toBeNull();
    for (const x of screen.queryAllByText("iPhone 11 64 GB Negro")) expect(x).not.toBeVisible();
    await lento.soltar("dia 2026-12-18 web");
    await lento.soltar("periodo 2026-12-01 2026-12-22 web");
    expect(await screen.findByText("No hubo ventas web este día.")).toBeVisible();
    expect(heroe()).toHaveTextContent(m(230000));
  });

  it("la lista de un día que se dejó atrás no aparece en el nuevo", async () => {
    const lento = retener("dia 2026-12-05 todas");
    stubApi({ interceptar: lento.interceptar });
    render(<VentasPage />);
    await cargada();
    fireEvent.click(boton("Día anterior"));
    fireEvent.click(boton("Día anterior"));
    await waitFor(() => expect(filasDia()[0]).toHaveTextContent("Cable USB-C"));
    await lento.soltar("dia 2026-12-05 todas");
    expect(tituloDia()).toHaveTextContent("Mié 2 de dic");
    expect(filasDia()).toHaveLength(1);
    expect(filasDia()[0]).toHaveTextContent("Cable USB-C");
  });

  it("cambiar de período con otro en camino nunca deja elegido un día de afuera", async () => {
    const lento = retener("periodo 2026-12-16 2026-12-22 todas");
    const pedidos = stubApi({ interceptar: lento.interceptar });
    render(<VentasPage />);
    await cargada();
    fireEvent.click(boton("Día anterior"));
    await waitFor(() => expect(filasDia()).toHaveLength(3));
    fireEvent.click(boton("7 días"));
    // Con el período nuevo todavía en camino no queda a la vista el día viejo.
    expect(screen.queryByRole("heading", { level: 2, name: /5 de dic/ })).toBeNull();
    fireEvent.click(boton("Web"));
    fireEvent.click(boton("Todas"));
    await waitFor(() => expect(pedidos.filter((p) => p === "periodo 2026-12-16 2026-12-22 todas")).toHaveLength(2));
    await lento.soltar("periodo 2026-12-16 2026-12-22 todas");
    await waitFor(() => expect(tituloDia()).toHaveTextContent("Vie 18 de dic"));
    expect(pedidos.filter((p) => p.startsWith("dia 2026-12-05"))).toHaveLength(1);
  });
});

describe("VentasPage: cada venta", () => {
  const abrirDia5 = async (opciones: Parameters<typeof stubApi>[0] = {}) => {
    stubApi(opciones);
    render(<VentasPage />);
    await cargada();
    fireEvent.click(boton("Día anterior"));
    await waitFor(() => expect(filasDia()).toHaveLength(3));
  };

  it("al tocarla dice cuánto llevabas, cuánto dejó y en cuánto quedaste", async () => {
    await abrirDia5();
    const [funda, , iphone] = filasDia();
    expect(funda).toHaveTextContent("10:12");
    expect(funda).toHaveTextContent("Local");
    expect(funda).toHaveTextContent(`Vendido ${m(30000)}`);
    expect(funda).toHaveTextContent(`Ganancia + ${m(9000)}`);
    expect(iphone).toHaveTextContent("Web");
    expect(iphone).toHaveAttribute("aria-expanded", "false");
    fireEvent.click(iphone);
    expect(iphone).toHaveAttribute("aria-expanded", "true");
    const cuenta = document.getElementById(iphone.getAttribute("aria-controls")!)!;
    expect(cuenta).toBeVisible();
    expect(cuenta).toHaveTextContent(`Antes de esta venta llevabas (en Todas)${m(9000)}`);
    expect(cuenta).toHaveTextContent(`Esta venta dejó${m(230000)}`);
    expect(cuenta).toHaveTextContent(`Quedaste en${m(239000)}`);
    expect(within(cuenta).getByRole("link", { name: "Ver pedido PED-000012" })).toHaveAttribute("href", "/pedidos/b3");
    fireEvent.click(iphone);
    expect(iphone).toHaveAttribute("aria-expanded", "false");
    expect(cuenta).not.toBeVisible();
  });

  it("el acumulado es el del canal elegido y lo dice", async () => {
    await abrirDia5();
    fireEvent.click(boton("Web"));
    await waitFor(() => expect(filasDia()).toHaveLength(1));
    fireEvent.click(filasDia()[0]);
    expect(listaDia()).toHaveTextContent(`Antes de esta venta llevabas (en Web)${m(0)}`);
  });

  it("sin costo cargado: se marca, no figura como ganancia y no mueve el acumulado", async () => {
    await abrirDia5();
    const vidrio = filasDia()[1];
    expect(vidrio).toHaveTextContent("Sin costo cargado");
    expect(vidrio).not.toHaveTextContent("Ganancia");
    fireEvent.click(vidrio);
    const cuenta = document.getElementById(vidrio.getAttribute("aria-controls")!)!;
    expect(cuenta).toHaveTextContent("No suma a la ganancia porque no tiene costo cargado.");
    expect(cuenta).toHaveTextContent(`Quedaste en${m(9000)}`);
    expect(cuenta).not.toHaveTextContent("Esta venta dejó");
    expect(within(cuenta).getByRole("link", { name: "Ver venta V-000046" })).toHaveAttribute("href", "/mostrador?venta=b2");
  });

  it("una pérdida lleva el signo a la vista y la palabra menos para el lector de pantalla", async () => {
    stubApi({ ventas: [VENTAS[0]] });
    render(<VentasPage />);
    await cargada();
    const perdida = `menos ${m(5000)}`;
    expect(heroe()).toHaveTextContent(perdida);
    const fila = filasDia()[0];
    expect(fila).toHaveAccessibleName(/Ganancia\s?menos\s?\$\s5\.000,00/);
    // El signo que se ve no se lee dos veces.
    expect(fila.querySelector("[aria-hidden='true'].ven-signo")).toHaveTextContent("−");
    fireEvent.click(fila);
    expect(listaDia()).toHaveTextContent(new RegExp(`Esta venta dejó pérdida− ?${perdida.replace(/[$.]/g, "\\$&")}`));
    expect(listaDia()).toHaveTextContent(new RegExp(`Quedaste en− ?${perdida.replace(/[$.]/g, "\\$&")}`));
  });

  it("un celular enlaza a su ficha y sin permiso no hay enlace", async () => {
    stubApi({ permisos: ["finanzas.ver", "celulares.ver"] });
    render(<VentasPage />);
    await cargada();
    fireEvent.click(filasDia()[0]);
    expect(screen.getByRole("link", { name: "Ver ficha del celular" })).toHaveAttribute("href", "/celulares/cel9");
    fireEvent.click(boton("Día anterior"));
    await waitFor(() => expect(filasDia()).toHaveLength(3));
    for (const f of filasDia()) fireEvent.click(f);
    expect(within(listaDia()).queryAllByRole("link")).toHaveLength(0);
  });

  it("a la que le falta el costo de un celular ofrece cargarlo, solo con los dos permisos", async () => {
    const pedido: VentaBase = {
      ...VENTAS[3],
      costo: null,
      celularesSinCosto: [
        { id: "cel1", nombre: "iPhone 13 128 GB Azul" },
        { id: "cel2", nombre: "iPhone 11 64 GB Negro" },
      ],
    };
    stubApi({ permisos: [...TODOS, "celulares.gestionar", "celulares.ver_costos"], ventas: [VENTAS[2], pedido] });
    const { unmount } = render(<VentasPage />);
    await cargada();
    for (const f of filasDia()) fireEvent.click(f);
    const enlaces = within(listaDia()).getAllByRole("link", { name: /^Cargar el costo/ });
    expect(enlaces.map((a) => [a.textContent, a.getAttribute("href")])).toEqual([
      ["Cargar el costo del iPhone 13 128 GB Azul", "/celulares/cel1#costos"],
      ["Cargar el costo del iPhone 11 64 GB Negro", "/celulares/cel2#costos"],
    ]);
    expect(listaDia()).toHaveTextContent("Cargalo en la ficha y tocá “Recalcular ganancia”.");
    unmount();

    stubApi({ permisos: [...TODOS, "celulares.gestionar"], ventas: [pedido] });
    render(<VentasPage />);
    await cargada();
    fireEvent.click(filasDia()[0]);
    expect(screen.queryByRole("link", { name: /^Cargar el costo/ })).not.toBeInTheDocument();
    expect(listaDia()).not.toHaveTextContent("Recalcular");
  });
});

describe("VentasPage: vacío y errores", () => {
  it("sin ventas lo dice, por canal, y volver a Todas recupera el día", async () => {
    stubApi({ ventas: VENTAS.filter((v) => v.fuente !== "pedido_web") });
    render(<VentasPage />);
    await cargada();
    fireEvent.click(boton("Web"));
    expect(await screen.findByText("No hubo ventas web en este período.")).toBeInTheDocument();
    expect(screen.queryByRole("region")).toBeNull();
    fireEvent.click(boton("Todas"));
    await cargada();
    expect(tituloDia()).toHaveTextContent("Vie 18 de dic");
    fireEvent.click(boton("Hoy"));
    expect(await screen.findByText("No hubo ventas en este período.")).toBeInTheDocument();
    fireEvent.click(boton("Locales"));
    expect(await screen.findByText("No hubo ventas locales en este período.")).toBeInTheDocument();
  });

  it("si falla el período, avisa y Reintentar lo vuelve a pedir", async () => {
    let falla = true;
    stubApi({ interceptar: () => (falla ? json({}, 500) : undefined) });
    render(<VentasPage />);
    expect(await screen.findByRole("alert")).toHaveTextContent("No se pudieron cargar las ventas.");
    expect(screen.queryByRole("region")).toBeNull();
    falla = false;
    fireEvent.click(boton("Reintentar"));
    await cargada();
    expect(heroe()).toHaveTextContent(m(324000));
    expect(screen.queryByRole("alert")).toBeNull();
  });

  it("si falla solo el día, el período sigue a la vista y se reintenta ese día", async () => {
    let falla = true;
    const pedidos = stubApi({ interceptar: (ruta) => (falla && ruta.startsWith("dia") ? json({}, 500) : undefined) });
    render(<VentasPage />);
    expect(await screen.findByRole("alert")).toHaveTextContent("No se pudieron cargar las ventas de este día.");
    expect(heroe()).toHaveTextContent(m(324000));
    falla = false;
    fireEvent.click(boton("Reintentar"));
    await cargada();
    expect(pedidos.filter((p) => p.startsWith("periodo"))).toHaveLength(1);
    expect(filasDia()).toHaveLength(1);
  });
});
