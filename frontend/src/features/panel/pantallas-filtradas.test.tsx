import { act, cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import type { ReactElement } from "react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn(async () => "t");
  return { user: { uid: "u", email: "a@b.com", getIdToken } };
});
vi.mock("next/navigation", () => import("./navegacion.test-utils"));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user, signOut: vi.fn() }) }));

import { AccesoriosPage } from "@/features/accesorios/accesorios-page";
import { SECCION_REPUESTOS } from "@/features/accesorios/seccion";
import { CanjesPage } from "@/features/canjes/panel/canjes-page";
import { CelularesPage } from "@/features/celulares/celulares-page";
import { VER_TAMBIEN } from "@/features/mostrador/ver-tambien";
import { PedidosPage } from "@/features/pedidos/pedidos-page";
import { ReparacionesPage } from "@/features/reparaciones/reparaciones-page";
import { abrir, visitaActual, volverA } from "./navegacion.test-utils";
import { HREFS_DE_PENDIENTES } from "./pendientes";

type Caso = {
  href: string;
  pantalla: ReactElement;
  /** Lo que tiene que pedir al servidor. */
  pide: Record<string, string>;
  aviso: string;
  vacio: string;
  verTodo: string;
  /** Filtros que no tienen que viajar después de "Ver todo". */
  sinPedir: string[];
};

const PEDIDOS = <PedidosPage />;
const REPUESTOS = <AccesoriosPage seccion={SECCION_REPUESTOS} />;
const CASOS: Caso[] = [
  {
    href: "/pedidos?pago=informado",
    pantalla: PEDIDOS,
    pide: { pago: "informado" },
    aviso: "Estás viendo solo los pedidos con un comprobante para revisar.",
    vacio: "No hay comprobantes para revisar.",
    verTodo: "Ver todos los pedidos",
    sinPedir: ["pago", "estado", "pendiente"],
  },
  {
    href: "/pedidos?pago=a_devolver",
    pantalla: PEDIDOS,
    pide: { pago: "a_devolver" },
    aviso: "Estás viendo solo los pedidos con un pago para devolver.",
    vacio: "No hay pagos para devolver.",
    verTodo: "Ver todos los pedidos",
    sinPedir: ["pago", "estado", "pendiente"],
  },
  {
    href: "/pedidos?pendiente=entregar",
    pantalla: PEDIDOS,
    pide: { pendiente: "entregar" },
    aviso: "Estás viendo solo los pedidos pagados para entregar.",
    vacio: "No hay pedidos pagados para entregar.",
    verTodo: "Ver todos los pedidos",
    sinPedir: ["pago", "estado", "pendiente"],
  },
  {
    href: "/canjes?estado=nueva",
    pantalla: <CanjesPage />,
    pide: { estado: "nueva" },
    aviso: "Estás viendo solo los canjes para cotizar.",
    vacio: "No hay canjes para cotizar.",
    verTodo: "Ver todos los canjes",
    sinPedir: ["estado"],
  },
  {
    href: "/reparaciones?pendiente=entregar",
    pantalla: <ReparacionesPage />,
    pide: { pendiente: "entregar" },
    aviso: "Estás viendo solo los equipos listos para entregar.",
    vacio: "No hay equipos listos para entregar.",
    verTodo: "Ver todas las reparaciones",
    sinPedir: ["pendiente", "plazoVencido"],
  },
  {
    href: "/celulares?pendiente=publicar",
    pantalla: <CelularesPage />,
    pide: { pendiente: "publicar" },
    aviso: "Estás viendo solo los celulares para volver a publicar.",
    vacio: "No hay celulares para volver a publicar.",
    verTodo: "Ver todos los celulares",
    sinPedir: ["pendiente", "estado"],
  },
  {
    href: "/celulares?pendiente=costo",
    pantalla: <CelularesPage />,
    pide: { pendiente: "costo" },
    aviso: "Estás viendo solo los celulares vendidos sin costo cargado.",
    vacio: "No hay celulares vendidos sin costo cargado.",
    verTodo: "Ver todos los celulares",
    sinPedir: ["pendiente", "estado"],
  },
  ...(["reservado", "vendido", "oculto"] as const).map((estado) => ({
    href: `/celulares?estado=${estado}`,
    pantalla: <CelularesPage />,
    pide: { estado },
    aviso: `Estás viendo solo los celulares ${estado}s.`,
    vacio: `No hay celulares ${estado}s.`,
    verTodo: "Ver todos los celulares",
    sinPedir: ["pendiente", "estado"],
  })),
  {
    href: "/repuestos?stockBajo=true",
    pantalla: REPUESTOS,
    pide: { stockBajo: "true" },
    aviso: "Estás viendo solo los repuestos con stock bajo.",
    vacio: "No hay repuestos con stock bajo.",
    verTodo: "Ver todos los repuestos",
    sinPedir: ["stockBajo"],
  },
  {
    href: "/accesorios?stockBajo=true",
    pantalla: <AccesoriosPage />,
    pide: { stockBajo: "true" },
    aviso: "Estás viendo solo los accesorios con stock bajo.",
    vacio: "No hay accesorios con stock bajo.",
    verTodo: "Ver todos los accesorios",
    sinPedir: ["stockBajo"],
  },
];

const json = (cuerpo: unknown) => new Response(JSON.stringify(cuerpo), { status: 200 });
const ME = { uid: "u", email: "a@b.com", emailVerificado: true, nombre: null, usuarioId: "id", rol: "Rol", permisos: ["reparaciones.recepcion"] };

let pedidas: URL[] = [];
/** Los pedidos de la lista de `ruta` (sin la copia completa del stock, que va de a 100). */
const lista = (ruta: string) =>
  pedidas
    .filter((u) => u.pathname === `/api/v1${ruta}` && u.searchParams.get("pageSize") !== "100")
    .map((u) => Object.fromEntries(u.searchParams) as Record<string, string>);

beforeEach(() => {
  pedidas = [];
  vi.stubGlobal(
    "fetch",
    vi.fn(async (direccion: string) => {
      const url = new URL(direccion, "http://x");
      pedidas.push(url);
      if (url.pathname.endsWith("/me")) return json(ME);
      return json({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 });
    }),
  );
});
afterEach(() => {
  cleanup();
  localStorage.clear();
  vi.unstubAllGlobals();
  vi.clearAllMocks();
});

it("hay un caso para cada dirección de 'Para hacer hoy' (la caja no lleva filtro) y de 'Ver también' de Vender", () => {
  const verTambien = Object.values(VER_TAMBIEN).flatMap((enlaces) => enlaces.map((e) => e.href));
  const filtradas = [...HREFS_DE_PENDIENTES, ...verTambien].filter((href) => href !== "/caja" && !href.endsWith("?ver=todos"));
  expect(CASOS.map((c) => c.href).sort()).toEqual([...new Set(filtradas)].sort());
});

describe.each(CASOS)("$href", ({ href, pantalla, pide, aviso, vacio, verTodo, sinPedir }) => {
  const ruta = href.split("?")[0];

  it("abre la lista ya filtrada y dice qué se está viendo", async () => {
    abrir(href);
    render(pantalla);
    expect(screen.getByText(aviso)).toBeInTheDocument();
    expect(await screen.findByText(vacio)).toBeInTheDocument();
    expect(lista(ruta)).toHaveLength(1);
    expect(lista(ruta)[0]).toMatchObject({ ...pide, page: "1" });
  });

  it("'Ver todo' saca el filtro, también de la dirección", async () => {
    abrir(href);
    render(pantalla);
    await screen.findByText(vacio);
    fireEvent.click(screen.getByRole("button", { name: verTodo }));

    expect(screen.queryByText(aviso)).not.toBeInTheDocument();
    expect(window.location.pathname + window.location.search).toBe(ruta);
    await waitFor(() => expect(lista(ruta)).toHaveLength(2));
    for (const parametro of sinPedir) expect(lista(ruta)[1]).not.toHaveProperty(parametro);
    await waitFor(() => expect(screen.queryByText(vacio)).not.toBeInTheDocument());
    expect(screen.queryByText(aviso)).not.toBeInTheDocument();
  });

  it("volver a entrar desde el panel aplica el filtro otra vez, aunque Next haya conservado la pantalla", async () => {
    abrir(href);
    render(pantalla);
    await screen.findByText(vacio);
    fireEvent.click(screen.getByRole("button", { name: verTodo }));
    await waitFor(() => expect(lista(ruta)).toHaveLength(2));

    act(() => abrir("/panel"));
    expect(screen.queryByText(aviso)).not.toBeInTheDocument();
    act(() => abrir(href));
    expect(screen.getByText(aviso)).toBeInTheDocument();
    await waitFor(() => expect(lista(ruta)).toHaveLength(3));
    expect(lista(ruta)[2]).toMatchObject(pide);
  });

  it("un valor desconocido se ignora", async () => {
    const parametro = href.split("?")[1].split("=")[0];
    abrir(`${ruta}?${parametro}=otra_cosa`);
    render(pantalla);
    await waitFor(() => expect(lista(ruta)).toHaveLength(1));
    expect(screen.queryByText(/^Estás viendo solo/)).not.toBeInTheDocument();
    expect(Object.values(lista(ruta)[0])).not.toContain("otra_cosa");
  });
});

describe("la pantalla conservada por Next", () => {
  it("una búsqueda vieja no achica lo que se abre desde el panel, pero al volver atrás sigue", async () => {
    abrir("/pedidos?pago=informado");
    const visita = visitaActual();
    render(<PedidosPage />);
    await screen.findByText("No hay comprobantes para revisar.");
    fireEvent.change(screen.getByLabelText("Buscar pedidos"), { target: { value: "ana" } });
    fireEvent.click(screen.getByRole("button", { name: "Buscar" }));
    await waitFor(() => expect(lista("/pedidos").at(-1)).toMatchObject({ pago: "informado", q: "ana" }));
    expect(screen.getByText(/comprobante para revisar/)).toBeInTheDocument();

    // A la ficha y atrás: la búsqueda sigue.
    act(() => abrir("/pedidos/p1"));
    act(() => volverA("/pedidos?pago=informado", visita));
    expect(screen.getByLabelText("Buscar pedidos")).toHaveValue("ana");

    // Al panel y otra vez el renglón: empieza de nuevo.
    act(() => abrir("/panel"));
    act(() => abrir("/pedidos?pago=informado"));
    expect(screen.getByLabelText("Buscar pedidos")).toHaveValue("");
    await waitFor(() => expect(lista("/pedidos").at(-1)).toEqual({ pago: "informado", page: "1" }));
  });

  it.each([
    ["/celulares?estado=vendido", "/celulares", <CelularesPage key="c" />, "Todavía no hay celulares cargados."],
    ["/accesorios?stockBajo=true", "/accesorios", <AccesoriosPage key="a" />, "Todavía no hay accesorios cargados."],
  ])("'Todos' muestra todo aunque antes se haya abierto %s", async (filtrada, ruta, pantalla, vacio) => {
    abrir(filtrada);
    render(pantalla);
    await screen.findByText(/^No hay (celulares|accesorios)/);
    act(() => abrir("/mostrador"));
    act(() => abrir(`${ruta}?ver=todos`));
    expect(await screen.findByText(vacio)).toBeInTheDocument();
    expect(screen.queryByText(/^Estás viendo solo/)).not.toBeInTheDocument();
    expect(lista(ruta).at(-1)).toEqual({ page: "1", pageSize: "20" });
  });

  it("el filtro de otra pantalla no la toca", async () => {
    abrir("/accesorios");
    render(<AccesoriosPage />);
    await waitFor(() => expect(lista("/accesorios")).toHaveLength(1));
    act(() => abrir("/repuestos?stockBajo=true"));
    expect(screen.getByLabelText("Stock bajo")).not.toBeChecked();
    expect(screen.queryByText(/^Estás viendo solo/)).not.toBeInTheDocument();
  });

  it("elegir otro filtro a mano saca el aviso y queda lo elegido", async () => {
    abrir("/pedidos?pendiente=entregar");
    render(<PedidosPage />);
    await screen.findByText("No hay pedidos pagados para entregar.");
    // Los desplegables dicen lo mismo que el aviso.
    expect(screen.getByLabelText("Estado")).toHaveDisplayValue("Activos");
    expect(screen.getByLabelText("Pago")).toHaveDisplayValue("Pagados");

    fireEvent.change(screen.getByLabelText("Estado"), { target: { value: "entregado" } });
    await waitFor(() => expect(lista("/pedidos").at(-1)).toEqual({ estado: "entregado", pago: "pagado", page: "1" }));
    expect(screen.queryByText(/^Estás viendo solo/)).not.toBeInTheDocument();
    expect(window.location.search).toBe("");
  });
});

it("sin permiso para ver costos, los vendidos sin costo dicen por qué no se ven", async () => {
  vi.stubGlobal("fetch", vi.fn(async (url: string) => (url.endsWith("/me") ? json(ME) : new Response("{}", { status: 403 }))));
  abrir("/celulares?pendiente=costo");
  render(<CelularesPage />);
  expect(await screen.findByText("Tu rol no permite ver los costos de los celulares.")).toBeInTheDocument();
});
