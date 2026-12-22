import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  return { getIdToken, user: { email: "a@b.com", getIdToken } };
});

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: vi.fn(), push: vi.fn() }),
  useSearchParams: () => new URLSearchParams(),
}));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user, signOut: vi.fn() }) }));

import { formatearMonto } from "@/features/reparaciones/api";
import type { Celular, CostosCelular } from "./api";
import { CelularDetalle } from "./celular-detalle";
import type { Venta } from "./reservas-api";

const GESTION = ["celulares.ver", "celulares.gestionar", "celulares.ver_costos"];
const pesos = (monto: number) => formatearMonto(monto).replace(/\s/g, " ");
const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });

const venta: Venta = {
  id: "v1",
  cliente: null,
  precioFinal: 880000,
  senaAplicada: 0,
  saldo: 880000,
  metodoPagoSaldo: "efectivo",
  garantia: "30_dias",
  garantiaVenceEn: null,
  vendidaEn: "2026-12-10T21:05:00Z",
  costoTotal: null,
  ganancia: null,
};

const sinCostos: CostosCelular = {
  costoCompra: null,
  gastos: [],
  totalGastos: 0,
  costoTotal: 0,
  gananciaEstimada: null,
  margenSobreCosto: null,
  editables: true,
};

/** Compra 600.000 + batería 20.000,50, contra los 880.000 de la venta (la lista decía 900.000). */
const cargados: CostosCelular = {
  ...sinCostos,
  costoCompra: 600000,
  gastos: [{ id: "g1", concepto: "Batería", monto: 20000.5, creadoEn: "2026-12-22T12:00:00Z" }],
  totalGastos: 20000.5,
  costoTotal: 620000.5,
  gananciaEstimada: 259999.5,
  margenSobreCosto: 41.9,
};

const conPerdida: CostosCelular = { ...cargados, costoCompra: 900000, costoTotal: 920000.5, gananciaEstimada: -40000.5, margenSobreCosto: -4.3 };

function vendido(costos: CostosCelular | null, v: Partial<Venta> = {}): Celular {
  return {
    id: "c1",
    marca: "Apple",
    modelo: "iPhone 13",
    almacenamiento: "128 GB",
    color: "Azul",
    estadoFisico: "muy_bueno",
    saludBateria: 87,
    imeiEnmascarado: "•••••••••••7518",
    defectos: null,
    accesorios: [],
    otrosAccesorios: null,
    precioVenta: 900000,
    estado: "vendido",
    estadosDisponibles: [],
    editable: false,
    fotos: [],
    creadoEn: "2026-11-29T12:00:00Z",
    costos,
    venta: { ...venta, ...v },
  };
}

const recalculado = (costos: CostosCelular) =>
  vendido({ ...costos, editables: false }, { costoTotal: costos.costoTotal, ganancia: costos.gananciaEstimada });

/** `ficha()` es lo que responde el GET en cada momento; `alRecalcular`, lo que responde el POST. */
function stubApi(ficha: () => Celular, { permisos = GESTION, alRecalcular }: { permisos?: string[]; alRecalcular?: () => Response | Promise<Response> } = {}) {
  const fetchMock = vi.fn(async (url: string, init?: RequestInit) => {
    if (url.includes("/api/v1/me")) {
      return json({ uid: "u", email: "a@b.com", emailVerificado: true, nombre: null, usuarioId: "id", rol: "Gestión", permisos });
    }
    if (url.endsWith("/venta/recalcular-ganancia") && init?.method === "POST" && alRecalcular) return alRecalcular();
    if (url.includes("/historial")) return json({ items: [], page: 1, pageSize: 50, totalCount: 0, totalPages: 1 });
    if (init?.method === "PUT") return json(ficha().costos);
    return json(ficha());
  });
  vi.stubGlobal("fetch", fetchMock);
  return {
    recalculos: () =>
      fetchMock.mock.calls.filter(([url]) => url.endsWith("/c1/venta/recalcular-ganancia")).map(([, i]) => JSON.parse(String(i!.body))),
    lecturas: () => fetchMock.mock.calls.filter(([url, i]) => url.endsWith("/api/v1/celulares/c1") && i?.method === "GET").length,
  };
}

const seccion = () => screen.findByRole("region", { name: "Costos y ganancia" });
const boton = (nombre: string) => screen.getByRole("button", { name: nombre });
const AVISO = /Esta venta todavía no suma a la ganancia/;

async function abrirConfirmacion() {
  fireEvent.click(await screen.findByRole("button", { name: "Recalcular ganancia" }));
  return screen.getByRole("dialog", { name: "¿Recalcular la ganancia de esta venta?" });
}

beforeEach(() => mocks.getIdToken.mockResolvedValue("t"));

afterEach(() => {
  cleanup();
  window.history.replaceState(null, "", "/");
  Reflect.deleteProperty(Element.prototype, "scrollIntoView");
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

describe("Celular vendido sin costo", () => {
  it("se puede cargar el costo, dice que la venta no suma y todavía no ofrece recalcular", async () => {
    stubApi(() => vendido(sinCostos));
    render(<CelularDetalle id="c1" />);

    const costos = await seccion();
    expect(costos).toHaveTextContent("Se vendió sin costo cargado, así que esta venta no suma a la ganancia.");
    expect(costos).toHaveTextContent("Cargá el costo de compra y los gastos, y después tocá “Recalcular ganancia”.");
    expect(within(costos).getByRole("button", { name: "Editar costo" })).toBeInTheDocument();
    expect(within(costos).getByRole("form", { name: "Agregar gasto" })).toBeInTheDocument();
    expect(within(costos).queryByRole("button", { name: "Recalcular ganancia" })).not.toBeInTheDocument();
    expect(within(costos).queryByText("Ganancia estimada")).not.toBeInTheDocument();
    expect(screen.getByLabelText("Venta")).toHaveTextContent("Costo totalSin costo cargado");
  });

  it("con el costo cargado muestra vendido − costo total = ganancia con el precio de la venta, y avisa que falta el botón", async () => {
    stubApi(() => vendido(cargados));
    render(<CelularDetalle id="c1" />);

    const costos = await seccion();
    expect(within(costos).getByRole("status")).toHaveTextContent(AVISO);
    expect(within(costos).getByRole("status")).toHaveTextContent("tocá “Recalcular ganancia”");
    const cuenta = within(costos).getByLabelText("Cuenta de la venta");
    expect(cuenta).toHaveTextContent(`Vendido${pesos(880000)}`);
    expect(cuenta).toHaveTextContent(`Costo total− ${pesos(620000.5)}`);
    expect(cuenta).toHaveTextContent(`Ganancia${pesos(259999.5)}`);
    expect(costos).toHaveTextContent("Una vez recalculada, no se puede cambiar.");
    expect(costos).not.toHaveTextContent(pesos(900000));
    expect(costos).not.toHaveTextContent("Ganancia estimada");
    // El bloque de la venta no dice "sin costo" con el costo ya cargado al lado.
    const resumen = screen.getByLabelText("Venta");
    expect(resumen).toHaveTextContent("Costo totalFalta recalcular la ganancia");
    expect(resumen).not.toHaveTextContent("Sin costo cargado");
  });

  it("después de guardar el costo aparece el aviso sin tocar nada más", async () => {
    let costos = sinCostos;
    stubApi(() => vendido(costos));
    render(<CelularDetalle id="c1" />);

    fireEvent.click(await screen.findByRole("button", { name: "Editar costo" }));
    fireEvent.change(screen.getByLabelText("Costo de compra"), { target: { value: "600000" } });
    costos = { ...cargados, gastos: [], totalGastos: 0, costoTotal: 600000, gananciaEstimada: 280000 };
    fireEvent.submit(screen.getByRole("form", { name: "Editar costo de compra" }));

    expect(await screen.findByText(AVISO)).toBeInTheDocument();
    expect(boton("Recalcular ganancia")).toBeEnabled();
  });

  it("una pérdida se lee como pérdida en la cuenta y al confirmar", async () => {
    stubApi(() => vendido(conPerdida));
    render(<CelularDetalle id="c1" />);

    const perdida = new RegExp(`Pérdida−\\s?menos ${pesos(40000.5).replace(/[$.]/g, "\\$&")}`);
    expect(within(await seccion()).getByLabelText("Cuenta de la venta")).toHaveTextContent(perdida);
    expect(await abrirConfirmacion()).toHaveTextContent(perdida);
  });

  it("confirmar manda el costo que se vio, muestra lo que quedó y cierra los costos", async () => {
    let ficha = vendido(cargados);
    const api = stubApi(() => ficha, {
      alRecalcular: () => {
        ficha = recalculado(cargados);
        return json(ficha);
      },
    });
    render(<CelularDetalle id="c1" />);

    const dialogo = await abrirConfirmacion();
    expect(dialogo).toHaveTextContent(`Vendido${pesos(880000)}`);
    expect(dialogo).toHaveTextContent(`Costo total− ${pesos(620000.5)}`);
    expect(dialogo).toHaveTextContent("Después no vas a poder cambiar el costo, los gastos ni la ganancia de esta venta.");
    expect(api.recalculos()).toEqual([]);
    fireEvent.click(within(dialogo).getByRole("button", { name: "Sí, recalcular" }));

    const costos = await seccion();
    await waitFor(() => expect(within(costos).getByRole("status")).toHaveTextContent("Listo: esta venta ya suma a la ganancia, en Ventas y en Finanzas."));
    expect(api.recalculos()).toEqual([{ costoTotal: 620000.5 }]);
    expect(costos).not.toHaveTextContent(AVISO);
    const totales = within(costos).getByLabelText("Totales");
    expect(totales).toHaveTextContent(`Costo total${pesos(620000.5)}`);
    expect(totales).toHaveTextContent(`Vendido${pesos(880000)}`);
    expect(totales).toHaveTextContent(`Ganancia${pesos(259999.5)}`);
    expect(screen.getByLabelText("Venta")).toHaveTextContent(`Ganancia${pesos(259999.5)}`);
    for (const nombre of ["Recalcular ganancia", "Editar costo", "Agregar gasto"]) {
      expect(within(costos).queryByRole("button", { name: nombre })).not.toBeInTheDocument();
    }
  });

  it("de un pedido web no promete que ya suma: puede faltar el costo de otra cosa del pedido", async () => {
    const pedido = { id: "p1", numero: "PED-000012" };
    let ficha = vendido(cargados, { pedido });
    stubApi(() => ficha, {
      alRecalcular: () => {
        ficha = { ...recalculado(cargados), venta: { ...recalculado(cargados).venta!, pedido } };
        return json(ficha);
      },
    });
    render(<CelularDetalle id="c1" />);
    fireEvent.click(within(await abrirConfirmacion()).getByRole("button", { name: "Sí, recalcular" }));

    const costos = await seccion();
    await waitFor(() =>
      expect(within(costos).getByRole("status")).toHaveTextContent(
        "Listo: la ganancia de este celular quedó calculada. En Ventas, el pedido suma a la ganancia cuando todo lo que lleva tiene costo.",
      ),
    );
    expect(costos).not.toHaveTextContent("ya suma");
  });

  it("Volver no manda nada", async () => {
    const api = stubApi(() => vendido(cargados));
    render(<CelularDetalle id="c1" />);
    fireEvent.click(within(await abrirConfirmacion()).getByRole("button", { name: "Volver" }));
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    expect(api.recalculos()).toEqual([]);
  });

  it("si el costo cambió, no recalcula, relee la ficha y pide mirar la cuenta de nuevo", async () => {
    let ficha = vendido(cargados);
    const api = stubApi(() => ficha, {
      alRecalcular: () => {
        ficha = vendido(conPerdida);
        return json({ title: "El costo cambió mientras tanto: revisá la cuenta y volvé a confirmar.", codigo: "costo_cambio" }, 409);
      },
    });
    render(<CelularDetalle id="c1" />);
    const dialogo = await abrirConfirmacion();
    const antes = api.lecturas();
    fireEvent.click(within(dialogo).getByRole("button", { name: "Sí, recalcular" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("El costo cambió mientras tanto: revisá la cuenta y volvé a confirmar.");
    await waitFor(() => expect(api.lecturas()).toBeGreaterThan(antes));
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    await waitFor(() => expect(screen.getByLabelText("Cuenta de la venta")).toHaveTextContent("Pérdida"));
  });

  it("si otra persona ya la recalculó, lo dice y muestra lo que quedó", async () => {
    let ficha = vendido(cargados);
    stubApi(() => ficha, {
      alRecalcular: () => {
        ficha = recalculado(cargados);
        return json({ title: "La ganancia de esta venta ya está calculada: no se puede cambiar.", codigo: "ganancia_ya_calculada" }, 409);
      },
    });
    render(<CelularDetalle id="c1" />);
    fireEvent.click(within(await abrirConfirmacion()).getByRole("button", { name: "Sí, recalcular" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("La ganancia de esta venta ya está calculada: no se puede cambiar.");
    await waitFor(() => expect(screen.getByLabelText("Totales")).toHaveTextContent(`Ganancia${pesos(259999.5)}`));
  });

  it("con un gasto o un costo escrito y sin guardar no deja recalcular", async () => {
    stubApi(() => vendido(cargados));
    render(<CelularDetalle id="c1" />);
    await screen.findByRole("button", { name: "Recalcular ganancia" });

    const gasto = screen.getByRole("form", { name: "Agregar gasto" });
    fireEvent.change(within(gasto).getByLabelText("Monto"), { target: { value: "15000" } });
    fireEvent.click(boton("Recalcular ganancia"));
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    expect(screen.getByRole("alert")).toHaveTextContent("Tenés un gasto sin agregar: agregalo o borralo antes de recalcular.");

    fireEvent.change(within(gasto).getByLabelText("Monto"), { target: { value: "" } });
    fireEvent.click(boton("Editar costo"));
    fireEvent.change(screen.getByLabelText("Costo de compra"), { target: { value: "650000" } });
    fireEvent.click(boton("Recalcular ganancia"));
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    expect(screen.getByRole("alert")).toHaveTextContent("Tenés un costo sin guardar: guardalo o cancelalo antes de recalcular.");
  });

  it("sin celulares.gestionar ve la cuenta y que falta recalcular, sin botones", async () => {
    stubApi(() => vendido(cargados), { permisos: ["celulares.ver", "celulares.ver_costos"] });
    render(<CelularDetalle id="c1" />);
    const costos = await seccion();
    expect(costos).toHaveTextContent(AVISO);
    expect(costos).not.toHaveTextContent("tocá “Recalcular ganancia”");
    expect(within(costos).queryAllByRole("button")).toEqual([]);
  });

  it("sin celulares.ver_costos no aparece nada de costos", async () => {
    stubApi(() => vendido(null), { permisos: ["celulares.ver", "celulares.gestionar"] });
    render(<CelularDetalle id="c1" />);
    await screen.findByLabelText("Venta");
    await waitFor(() => expect(screen.getByText(/no se puede editar/)).toBeInTheDocument());
    expect(document.body).not.toHaveTextContent(/recalcular/i);
  });

  it("desde Ventas (#costos) abre la ficha en la sección de costos", async () => {
    // jsdom no lo tiene: se agrega solo para esta prueba.
    const acercar = vi.fn();
    Element.prototype.scrollIntoView = acercar;
    window.history.replaceState(null, "", "/celulares/c1#costos");
    const api = stubApi(() => vendido(sinCostos));
    render(<CelularDetalle id="c1" />);
    const costos = await seccion();
    expect(costos).toHaveAttribute("id", "costos");
    await waitFor(() => expect(acercar.mock.contexts).toContain(costos));
    // Guardar un costo relee la ficha: no tiene que volver a mover la página.
    const veces = acercar.mock.calls.length;
    const leidas = api.lecturas();
    fireEvent.click(await screen.findByRole("button", { name: "Editar costo" }));
    fireEvent.submit(screen.getByRole("form", { name: "Editar costo de compra" }));
    await waitFor(() => expect(api.lecturas()).toBeGreaterThan(leidas));
    await waitFor(() => expect(screen.queryByRole("form", { name: "Editar costo de compra" })).not.toBeInTheDocument());
    expect(acercar).toHaveBeenCalledTimes(veces);
  });
});

describe("Celular vendido con costo", () => {
  it("muestra el precio y la ganancia de la venta, no los de lista, y una pérdida igual en los dos bloques", async () => {
    stubApi(() => recalculado(conPerdida));
    render(<CelularDetalle id="c1" />);
    const costos = await seccion();
    const totales = within(costos).getByLabelText("Totales");
    expect(totales).toHaveTextContent(`Vendido${pesos(880000)}`);
    expect(totales).toHaveTextContent(/Pérdida−\s?menos/);
    expect(screen.getByLabelText("Venta")).toHaveTextContent(/Pérdida−\s?menos/);
    expect(costos).not.toHaveTextContent("Ganancia estimada");
    expect(costos).toHaveTextContent('Un celular en estado "Vendido" no admite cambios de costo ni de gastos.');
  });
});
