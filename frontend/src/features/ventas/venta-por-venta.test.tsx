import { act, cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn().mockResolvedValue("t");
  return { getIdToken, user: { uid: "u", email: "a@b.com", getIdToken } };
});

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: vi.fn(), push: vi.fn() }),
  usePathname: () => "/finanzas",
}));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user, signOut: vi.fn() }) }));

import { FinanzasPage } from "@/features/finanzas/finanzas-page";
import { NEGOCIO, diaDe, periodoDe, responderPlata, type VentaDePrueba } from "@/features/finanzas/servidor.test-utils";
import { formatearMonto } from "@/features/reparaciones/api";

/*
 * La parte "Venta por venta" de Cuánto quedó, montada en su pantalla: el período se elige arriba y acá el canal y el día.
 */

/** Monto como lo deja el normalizador de Testing Library (espacio común en vez del no separable). */
const m = (n: number) => formatearMonto(n).replace(/\u00a0/g, " ");
const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });

const TODOS = ["finanzas.ver", "pedidos.ver", "celulares.ver", "ventas_mostrador.registrar"];
const VENTAS = NEGOCIO.ventas;
const DICIEMBRE = "2026-12-01 2026-12-22";

type Interceptar = (pedido: string) => Response | Promise<Response | undefined> | undefined;

/** Los pedidos de ventas que se hicieron, en orden. El resumen siempre contesta bien. */
function stubApi({
  permisos = TODOS,
  ventas = VENTAS,
  interceptar = () => undefined,
}: { permisos?: string[]; ventas?: VentaDePrueba[]; interceptar?: Interceptar } = {}) {
  const pedidos: string[] = [];
  vi.stubGlobal(
    "fetch",
    vi.fn(async (url: string) => {
      const u = new URL(url);
      if (u.pathname === "/api/v1/me") {
        return json({ uid: "u", email: "a@b.com", emailVerificado: true, nombre: "Bautista", usuarioId: "u0", rol: "Dueño", permisos });
      }
      const respuesta = responderPlata({ ...NEGOCIO, ventas }, u);
      if (!respuesta) return json({}, 404);
      if (respuesta.pedido.startsWith("resumen")) return json(respuesta.cuerpo);
      pedidos.push(respuesta.pedido);
      return (await interceptar(respuesta.pedido)) ?? json(respuesta.cuerpo);
    }),
  );
  return pedidos;
}

/** Retiene las respuestas que coinciden hasta soltarlas, para mezclar el orden de llegada. */
function retener(...rutas: string[]) {
  const soltar = new Map<string, () => void>();
  const interceptar: Interceptar = (ruta) =>
    rutas.includes(ruta) ? new Promise<undefined>((r) => soltar.set(ruta, () => r(undefined))) : undefined;
  return {
    interceptar,
    soltar: async (ruta: string) => {
      await waitFor(() => expect(soltar.has(ruta)).toBe(true));
      await act(async () => soltar.get(ruta)!());
    },
  };
}

const seccion = () => screen.getByRole("region", { name: "Venta por venta" });
const boton = (nombre: string | RegExp) => screen.getByRole("button", { name: nombre });
const totales = () => within(seccion()).getByLabelText("Totales de estas ventas");
const tituloDia = () => screen.getByRole("heading", { level: 3, name: /^(Lun|Mar|Mié|Jue|Vie|Sáb|Dom) / });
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

describe("Venta por venta: al abrir", () => {
  it("arranca en Todas y el último día con ventas, y aclara que no están las reparaciones", async () => {
    const pedidos = stubApi();
    render(<FinanzasPage />);
    await cargada();

    expect(boton("Todas")).toHaveAttribute("aria-pressed", "true");
    expect(pedidos).toEqual([`periodo ${DICIEMBRE} todas`, "dia 2026-12-18 todas"]);
    expect(seccion()).toHaveTextContent("Las reparaciones no están en esta lista.");
    // 1.307.000 vendido − 12.000 sin costo − 971.000 de costo = 324.000.
    expect(totales()).toHaveTextContent(
      `5 ventas Vendiste ${m(1307000)} Te costó ${m(971000)} Sin costo ${m(12000)} Te dejó ${m(324000)}`,
    );
    expect(tituloDia()).toHaveTextContent("Vie 18 de dic");
    expect(filasDia()).toHaveLength(1);
    expect(filasDia()[0]).toHaveTextContent("18:05");
  });

  it("los montos salen tal cual del servidor: no se recalculan en la pantalla", async () => {
    stubApi({
      interceptar: (ruta) =>
        ruta.startsWith("periodo")
          ? json({ ...periodoDe(NEGOCIO, "2026-12-01", "2026-12-22", "todas"), ganancia: 777, costo: 5 })
          : json({ ...diaDe(NEGOCIO, "2026-12-18", "todas"), ganancia: 888 }),
    });
    render(<FinanzasPage />);
    await cargada();
    expect(totales()).toHaveTextContent(`Te dejó ${m(777)}`);
    expect(screen.getByRole("region", { name: "Vie 18 de dic" })).toHaveTextContent(`Te dejó ${m(888)}`);
  });
});

describe("Venta por venta: canal, período y día", () => {
  it("cambiar de canal conserva el período y el día elegido", async () => {
    const pedidos = stubApi();
    render(<FinanzasPage />);
    await cargada();
    fireEvent.click(boton("Día anterior"));
    await waitFor(() => expect(tituloDia()).toHaveTextContent("Sáb 5 de dic"));
    await waitFor(() => expect(filasDia()).toHaveLength(3));

    fireEvent.click(boton("Por la web"));
    await waitFor(() => expect(pedidos).toContain("dia 2026-12-05 web"));
    await waitFor(() => expect(filasDia()).toHaveLength(1));
    expect(pedidos).toContain(`periodo ${DICIEMBRE} web`);
    expect(tituloDia()).toHaveTextContent("Sáb 5 de dic");
    expect(boton("Por la web")).toHaveAttribute("aria-pressed", "true");
    expect(boton("Todas")).toHaveAttribute("aria-pressed", "false");
    expect(totales()).toHaveTextContent(`Te dejó ${m(230000)}`);
  });

  it("el día que se abrió solo también se conserva, y si ahí el canal no vendió lo dice", async () => {
    stubApi();
    render(<FinanzasPage />);
    await cargada();
    fireEvent.click(boton("Por la web"));
    expect(await screen.findByText("No hubo ventas por la web este día.")).toBeInTheDocument();
    expect(tituloDia()).toHaveTextContent("Vie 18 de dic");
    fireEvent.click(boton("Día anterior"));
    await waitFor(() => expect(tituloDia()).toHaveTextContent("Sáb 5 de dic"));
  });

  it("cambiar de período conserva el canal y elige el último día con ventas del nuevo", async () => {
    const pedidos = stubApi();
    render(<FinanzasPage />);
    await cargada();
    fireEvent.click(boton("En el local"));
    await cargada();
    fireEvent.click(boton("Día anterior"));
    await waitFor(() => expect(tituloDia()).toHaveTextContent("Sáb 5 de dic"));
    await waitFor(() => expect(filasDia()).toHaveLength(2));

    pedidos.length = 0;
    fireEvent.click(boton("7 días"));
    await waitFor(() => expect(tituloDia()).toHaveTextContent("Vie 18 de dic"));
    await waitFor(() => expect(filasDia()).toHaveLength(1));
    // Nunca se pidió el 5, que quedó fuera de los últimos 7 días.
    expect(pedidos).toEqual(["periodo 2026-12-16 2026-12-22 locales", "dia 2026-12-18 locales"]);

    // Y al volver no queda elegido el 5 de antes.
    fireEvent.click(boton("Este mes"));
    await waitFor(() => expect(pedidos).toContain("dia 2026-12-18 locales"));
    await waitFor(() => expect(filasDia()).toHaveLength(1));
    expect(tituloDia()).toHaveTextContent("Vie 18 de dic");
  });

  it("con Hoy va directo a la lista, sin gráfico", async () => {
    stubApi({ ventas: [...VENTAS, { id: "h1", fuente: "mostrador", numero: "V-000050", descripcion: "Cargador", fecha: "2026-12-22T12:00:00Z", renglones: [[9000, 4000]] }] });
    render(<FinanzasPage />);
    await cargada();
    expect(screen.getByRole("group", { name: /Gráfico de ventas por día/ })).toBeInTheDocument();
    fireEvent.click(boton("Hoy"));
    await waitFor(() => expect(totales()).toHaveTextContent(`Te dejó ${m(5000)}`));
    expect(screen.queryByRole("group", { name: /Gráfico de ventas por día/ })).toBeNull();
    expect(tituloDia()).toHaveTextContent("Mar 22 de dic");
    expect(screen.queryByRole("button", { name: "Día anterior" })).toBeNull();
  });

  it("Día anterior y Día siguiente saltean los días sin ventas y se frenan en la punta", async () => {
    stubApi();
    render(<FinanzasPage />);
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
    render(<FinanzasPage />);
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

describe("Venta por venta: respuestas que llegan tarde", () => {
  it("una respuesta vieja del canal anterior no pisa a la nueva", async () => {
    const lento = retener(`periodo ${DICIEMBRE} web`, "dia 2026-12-18 web");
    stubApi({ interceptar: lento.interceptar });
    render(<FinanzasPage />);
    await cargada();
    fireEvent.click(boton("Por la web"));
    fireEvent.click(boton("En el local"));
    await waitFor(() => expect(totales()).toHaveTextContent(`Te dejó ${m(94000)}`));
    await lento.soltar(`periodo ${DICIEMBRE} web`);
    await lento.soltar("dia 2026-12-18 web");
    expect(totales()).toHaveTextContent(`Te dejó ${m(94000)}`);
    expect(totales()).not.toHaveTextContent(m(230000));
    expect(filasDia()).toHaveLength(1);
    expect(boton("En el local")).toHaveAttribute("aria-pressed", "true");
  });

  it("mientras llega lo nuevo no se ven los números de antes", async () => {
    const lento = retener(`periodo ${DICIEMBRE} web`, "dia 2026-12-18 web");
    stubApi({ interceptar: lento.interceptar });
    render(<FinanzasPage />);
    await cargada();
    fireEvent.click(boton("Por la web"));
    expect(totales()).toHaveTextContent("Calculando…");
    expect(totales()).not.toHaveTextContent("$");
    expect(document.querySelectorAll(".ven-barra")).toHaveLength(0);
    // La lista vieja guarda el lugar para que la página no salte, pero no se ve ni la lee un lector de pantalla.
    expect(screen.queryByRole("list", { name: /^Ventas del/ })).toBeNull();
    for (const x of screen.queryAllByText("iPhone 11 64 GB Negro")) expect(x).not.toBeVisible();
    await lento.soltar("dia 2026-12-18 web");
    await lento.soltar(`periodo ${DICIEMBRE} web`);
    expect(await screen.findByText("No hubo ventas por la web este día.")).toBeVisible();
    expect(totales()).toHaveTextContent(`Te dejó ${m(230000)}`);
  });

  it("la lista de un día que se dejó atrás no aparece en el nuevo", async () => {
    const lento = retener("dia 2026-12-05 todas");
    stubApi({ interceptar: lento.interceptar });
    render(<FinanzasPage />);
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
    render(<FinanzasPage />);
    await cargada();
    fireEvent.click(boton("Día anterior"));
    await waitFor(() => expect(filasDia()).toHaveLength(3));
    fireEvent.click(boton("7 días"));
    // Con el período nuevo todavía en camino no queda a la vista el día viejo.
    expect(screen.queryByRole("heading", { level: 3, name: /5 de dic/ })).toBeNull();
    fireEvent.click(boton("Por la web"));
    fireEvent.click(boton("Todas"));
    await waitFor(() => expect(pedidos.filter((p) => p === "periodo 2026-12-16 2026-12-22 todas")).toHaveLength(2));
    await lento.soltar("periodo 2026-12-16 2026-12-22 todas");
    await waitFor(() => expect(tituloDia()).toHaveTextContent("Vie 18 de dic"));
    expect(pedidos.filter((p) => p.startsWith("dia 2026-12-05"))).toHaveLength(1);
  });
});

describe("Venta por venta: cada venta", () => {
  const abrirDia5 = async (opciones: Parameters<typeof stubApi>[0] = {}) => {
    stubApi(opciones);
    render(<FinanzasPage />);
    await cargada();
    fireEvent.click(boton("Día anterior"));
    await waitFor(() => expect(filasDia()).toHaveLength(3));
  };
  const abrir = (fila: HTMLElement) => {
    fireEvent.click(fila);
    return document.getElementById(fila.getAttribute("aria-controls")!)!;
  };

  it("al tocarla dice cuánto llevabas, cuánto dejó y en cuánto quedaste", async () => {
    await abrirDia5();
    const [funda, , iphone] = filasDia();
    expect(funda).toHaveTextContent("10:12");
    expect(funda).toHaveTextContent("Local");
    expect(funda).toHaveTextContent(`Vendiste ${m(30000)}`);
    expect(funda).toHaveTextContent(`Te dejó + ${m(9000)}`);
    expect(iphone).toHaveTextContent("Web");
    expect(iphone).toHaveAttribute("aria-expanded", "false");
    const cuenta = abrir(iphone);
    expect(iphone).toHaveAttribute("aria-expanded", "true");
    expect(cuenta).toBeVisible();
    expect(cuenta).toHaveTextContent(`Antes de esta venta llevabas (en todas)${m(9000)}`);
    expect(cuenta).toHaveTextContent(`Esta venta dejó${m(230000)}`);
    expect(cuenta).toHaveTextContent(`Quedaste en${m(239000)}`);
    expect(within(cuenta).getByRole("link", { name: "Ver pedido PED-000012" })).toHaveAttribute("href", "/pedidos/b3");
    fireEvent.click(iphone);
    expect(iphone).toHaveAttribute("aria-expanded", "false");
    expect(cuenta).not.toBeVisible();
  });

  it("el acumulado es el del canal elegido y lo dice", async () => {
    await abrirDia5();
    fireEvent.click(boton("Por la web"));
    await waitFor(() => expect(filasDia()).toHaveLength(1));
    fireEvent.click(filasDia()[0]);
    expect(listaDia()).toHaveTextContent(`Antes de esta venta llevabas (por la web)${m(0)}`);
  });

  it("sin costo cargado: se marca, no figura como ganancia y no mueve el acumulado", async () => {
    await abrirDia5();
    const vidrio = filasDia()[1];
    expect(vidrio).toHaveTextContent("Sin costo cargado");
    expect(vidrio).not.toHaveTextContent("Te dejó");
    const cuenta = abrir(vidrio);
    expect(cuenta).toHaveTextContent("No suma porque no tiene el costo cargado.");
    expect(cuenta).toHaveTextContent(`Quedaste en${m(9000)}`);
    expect(cuenta).not.toHaveTextContent("Esta venta dejó");
    expect(within(cuenta).getByRole("link", { name: "Ver venta V-000046" })).toHaveAttribute("href", "/mostrador?venta=b2");
  });

  it("si a una parte le falta el costo, se ve lo que dejó el resto y cuánto queda aparte", async () => {
    const mixta: VentaDePrueba = { ...VENTAS[1], descripcion: "iPhone 12 y vidrio templado", renglones: [[520000, 390000], [12000, null]] };
    stubApi({ ventas: [mixta, VENTAS[3]] });
    render(<FinanzasPage />);
    await cargada();
    const [fila, siguiente] = filasDia();
    expect(fila).toHaveTextContent(`Vendiste ${m(532000)}`);
    expect(fila).toHaveTextContent(`Te dejó + ${m(130000)}`);
    expect(fila).toHaveTextContent("Falta un costo");
    const cuenta = abrir(fila);
    expect(cuenta).toHaveTextContent(`Esta venta dejó${m(130000)}`);
    expect(cuenta).toHaveTextContent(`Quedaste en${m(130000)}`);
    expect(cuenta).toHaveTextContent(`Aparte quedan ${m(12000)} de algo que no tiene el costo cargado.`);
    // El acumulado sigue con la parte conocida.
    expect(abrir(siguiente)).toHaveTextContent(`Antes de esta venta llevabas (en todas)${m(130000)}`);
  });

  it("un servidor anterior manda la venta incompleta sin ganancia y sin decir cuánto queda aparte", async () => {
    const vieja = diaDe(NEGOCIO, "2026-12-05", "todas");
    const ventas = vieja.ventas.map(({ montoSinCosto, ...v }) => (void montoSinCosto, v));
    stubApi({ ventas: VENTAS.slice(0, 4), interceptar: (ruta) => (ruta.startsWith("dia") ? json({ ...vieja, ventas }) : undefined) });
    render(<FinanzasPage />);
    await cargada();
    expect(filasDia()[1]).toHaveTextContent("Sin costo cargado");
    expect(abrir(filasDia()[1])).not.toHaveTextContent(/NaN|undefined/);
  });

  it("una pérdida lleva el signo a la vista y la palabra menos para el lector de pantalla", async () => {
    stubApi({ ventas: [VENTAS[0]] });
    render(<FinanzasPage />);
    await cargada();
    const perdida = `menos ${m(5000)}`;
    expect(totales()).toHaveTextContent(perdida);
    const fila = filasDia()[0];
    expect(fila).toHaveAccessibleName(/Te dejó\s?menos\s?\$\s5\.000,00/);
    // El signo que se ve no se lee dos veces.
    expect(fila.querySelector("[aria-hidden='true'].ven-signo")).toHaveTextContent("−");
    fireEvent.click(fila);
    expect(listaDia()).toHaveTextContent(new RegExp(`Esta venta dejó pérdida− ?${perdida.replace(/[$.]/g, "\\$&")}`));
    expect(listaDia()).toHaveTextContent(new RegExp(`Quedaste en− ?${perdida.replace(/[$.]/g, "\\$&")}`));
  });

  it("un celular enlaza a su ficha y sin permiso no hay enlace", async () => {
    stubApi({ permisos: ["finanzas.ver", "celulares.ver"] });
    render(<FinanzasPage />);
    await cargada();
    fireEvent.click(filasDia()[0]);
    expect(screen.getByRole("link", { name: "Ver ficha del celular" })).toHaveAttribute("href", "/celulares/cel9");
    fireEvent.click(boton("Día anterior"));
    await waitFor(() => expect(filasDia()).toHaveLength(3));
    for (const f of filasDia()) fireEvent.click(f);
    expect(within(listaDia()).queryAllByRole("link")).toHaveLength(0);
  });

  it("a la que le falta el costo de un celular ofrece cargarlo, solo con los dos permisos", async () => {
    const pedido: VentaDePrueba = {
      ...VENTAS[3],
      renglones: [[850000, null]],
      celularesSinCosto: [
        { id: "cel1", nombre: "iPhone 13 128 GB Azul" },
        { id: "cel2", nombre: "iPhone 11 64 GB Negro" },
      ],
    };
    stubApi({ permisos: [...TODOS, "celulares.gestionar", "celulares.ver_costos"], ventas: [VENTAS[2], pedido] });
    const { unmount } = render(<FinanzasPage />);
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
    render(<FinanzasPage />);
    await cargada();
    fireEvent.click(filasDia()[0]);
    expect(within(listaDia()).queryByRole("link", { name: /^Cargar el costo/ })).not.toBeInTheDocument();
    expect(listaDia()).not.toHaveTextContent("Recalcular");
  });
});

describe("Venta por venta: vacío y errores", () => {
  it("sin ventas lo dice, por canal, y volver a Todas recupera el día", async () => {
    stubApi({ ventas: VENTAS.filter((v) => v.fuente !== "pedido_web") });
    render(<FinanzasPage />);
    await cargada();
    fireEvent.click(boton("Por la web"));
    expect(await screen.findByText("No hubo ventas por la web en este período.")).toBeInTheDocument();
    expect(within(seccion()).queryByRole("region")).toBeNull();
    fireEvent.click(boton("Todas"));
    await cargada();
    expect(tituloDia()).toHaveTextContent("Vie 18 de dic");
    fireEvent.click(boton("Hoy"));
    expect(await screen.findByText("No hubo ventas en este período.")).toBeInTheDocument();
    fireEvent.click(boton("En el local"));
    expect(await screen.findByText("No hubo ventas en el local en este período.")).toBeInTheDocument();
  });

  it("si falla solo el día, el período sigue a la vista y se reintenta ese día", async () => {
    let falla = true;
    const pedidos = stubApi({ interceptar: (ruta) => (falla && ruta.startsWith("dia") ? json({}, 500) : undefined) });
    render(<FinanzasPage />);
    expect(await screen.findByRole("alert")).toHaveTextContent("No se pudieron cargar las ventas de este día.");
    expect(totales()).toHaveTextContent(`Te dejó ${m(324000)}`);
    falla = false;
    fireEvent.click(boton("Reintentar"));
    await cargada();
    expect(pedidos.filter((p) => p.startsWith("periodo"))).toHaveLength(1);
    expect(filasDia()).toHaveLength(1);
  });
});
