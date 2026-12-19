import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn().mockResolvedValue("t");
  return { getIdToken, user: { email: "a@b.com", getIdToken } };
});

vi.mock("next/navigation", () => ({ useRouter: () => ({ replace: vi.fn(), push: vi.fn() }) }));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user, signOut: vi.fn() }) }));

import { ConexionContext } from "@/features/pwa/use-conexion";
import { MOTIVO_SIN_CONEXION } from "@/features/pwa/use-puede-guardar";
import { CajaPage } from "./caja-page";

const me = (permisos: string[]) => ({
  uid: "u",
  email: "a@b.com",
  emailVerificado: true,
  nombre: "Lucía Ferreyra",
  usuarioId: "us1",
  rol: "Recepción",
  permisos,
});

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });
const problema = (status: number, codigo: string, title: string, extra: Record<string, unknown> = {}) =>
  json({ status, title, codigo, ...extra }, status);

const cajaAbierta = {
  id: "caja1",
  estado: "abierta",
  cuentaId: "efectivo",
  abiertaEn: "2026-12-19T11:05:00Z",
  abiertaPorUsuarioId: "us1",
  efectivoInicial: 20000,
  ingresos: 45000,
  egresos: 15000,
  esperado: 50000,
  cerradaEn: null,
  cerradaPorUsuarioId: null,
  efectivoContado: null,
  diferencia: null,
  notaCierre: null,
};

const actualAbierta = {
  abierta: true,
  caja: cajaAbierta,
  movimientos: [
    {
      id: "m1",
      fecha: "2026-12-19T13:30:00Z",
      cuentaId: "efectivo",
      cuentaNombre: "Efectivo",
      tipo: "ingreso",
      categoria: "Reparación",
      monto: 45000,
      efectoSobreSaldo: 45000,
      origen: "reparacion",
      origenId: "o1",
      descripcion: "Reparación 1041",
      usuarioId: "us1",
      cajaId: "caja1",
    },
    {
      id: "m2",
      fecha: "2026-12-19T14:00:00Z",
      cuentaId: "efectivo",
      cuentaNombre: "Efectivo",
      tipo: "egreso",
      categoria: "Insumos",
      monto: 15000,
      efectoSobreSaldo: -15000,
      origen: "gasto",
      origenId: "g1",
      descripcion: "Alcohol isopropílico",
      usuarioId: "us1",
      cajaId: "caja1",
    },
  ],
  cantidadDeMovimientos: 2,
  sugerenciaEfectivoInicial: 20000,
};

const actualCerrada = {
  abierta: false,
  caja: null,
  movimientos: [],
  cantidadDeMovimientos: 0,
  sugerenciaEfectivoInicial: 15000,
};

type Ruta = (url: string, init?: RequestInit) => Response | undefined;

function stubApi(rutas: Ruta, permisos = ["caja.operar"]) {
  const fetchMock = vi.fn((url: string, init?: RequestInit) => {
    if (url.includes("/api/v1/me")) return Promise.resolve(json(me(permisos)));
    const respuesta = rutas(url, init);
    return Promise.resolve(respuesta ?? json({}, 404));
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

const posts = (fetchMock: ReturnType<typeof stubApi>, parte: string) =>
  fetchMock.mock.calls
    .filter(([url, init]) => String(url).includes(parte) && (init as RequestInit | undefined)?.method === "POST")
    .map(([, init]) => JSON.parse(String((init as RequestInit).body)));

const gets = (fetchMock: ReturnType<typeof stubApi>, sufijo: string) =>
  fetchMock.mock.calls.filter(
    ([url, init]) => String(url).endsWith(sufijo) && ((init as RequestInit | undefined)?.method ?? "GET") === "GET",
  );

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.clearAllMocks();
});

describe("CajaPage", () => {
  it("con la caja cerrada precarga lo contado en el último cierre y abrir manda el efectivo inicial", async () => {
    let abierta = false;
    const fetchMock = stubApi((url, init) => {
      if (url.endsWith("/api/v1/finanzas/caja/abrir") && init?.method === "POST") {
        abierta = true;
        return json(cajaAbierta, 201);
      }
      if (url.endsWith("/api/v1/finanzas/caja")) return json(abierta ? actualAbierta : actualCerrada);
    });

    render(<CajaPage />);

    expect(await screen.findByRole("heading", { name: "La caja está cerrada" })).toBeInTheDocument();
    const campo = screen.getByLabelText("Efectivo inicial");
    expect(campo).toHaveValue("15.000");

    fireEvent.change(campo, { target: { value: "20.000,50" } });
    fireEvent.click(screen.getByRole("button", { name: "Abrir caja" }));

    await waitFor(() => expect(posts(fetchMock, "/caja/abrir")).toEqual([{ efectivoInicial: 20000.5 }]));
    expect(await screen.findByText("Efectivo esperado")).toBeInTheDocument();
    expect(screen.getByText("Caja abierta.")).toBeInTheDocument();
  });

  it("409 caja_ya_abierta: avisa y recarga la caja que abrió otra persona", async () => {
    let llamadas = 0;
    const fetchMock = stubApi((url, init) => {
      if (url.endsWith("/caja/abrir") && init?.method === "POST") {
        return problema(409, "caja_ya_abierta", "Ya hay una caja abierta en el local.");
      }
      if (url.endsWith("/api/v1/finanzas/caja")) {
        llamadas++;
        return json(llamadas === 1 ? actualCerrada : actualAbierta);
      }
    });

    render(<CajaPage />);
    await screen.findByRole("heading", { name: "La caja está cerrada" });
    fireEvent.click(screen.getByRole("button", { name: "Abrir caja" }));

    expect(await screen.findByText(/Otra persona ya abrió la caja/)).toBeInTheDocument();
    expect(await screen.findByText("Efectivo esperado")).toBeInTheDocument();
    expect(gets(fetchMock, "/api/v1/finanzas/caja")).toHaveLength(2);
  });

  it("muestra el esperado con su desglose, quién abrió y los movimientos con signo", async () => {
    stubApi((url) => (url.endsWith("/api/v1/finanzas/caja") ? json(actualAbierta) : undefined));

    render(<CajaPage />);

    expect(await screen.findByText("Efectivo esperado")).toBeInTheDocument();
    expect(screen.getByText(/Abierta por Lucía Ferreyra/)).toBeInTheDocument();
    const desglose = screen.getByLabelText("Cómo se calcula el esperado");
    expect(desglose).toHaveTextContent(/Inicial\s*\$\s*20\.000,00/);
    expect(desglose).toHaveTextContent(/Ingresos\s*\+\s*\$\s*45\.000,00/);
    expect(desglose).toHaveTextContent(/Egresos\s*−\s*\$\s*15\.000,00/);
    const ingreso = screen.getByText("Reparación 1041").closest("li")!;
    expect(within(ingreso).getByText(/\+/)).toHaveClass("es-suma");
    const egreso = screen.getByText("Alcohol isopropílico").closest("li")!;
    expect(within(egreso).getByText(/−/)).toHaveClass("es-resta");
    expect(within(egreso).getByText(/Gasto/)).toBeInTheDocument();
  });

  it("cerrar sin diferencia no pide nota y muestra el resumen del cierre", async () => {
    let cerrada = false;
    const fetchMock = stubApi((url, init) => {
      if (url.endsWith("/caja/cerrar") && init?.method === "POST") {
        cerrada = true;
        return json({ ...cajaAbierta, estado: "cerrada", efectivoContado: 50000, diferencia: 0, cerradaEn: "2026-12-19T23:00:00Z" });
      }
      if (url.endsWith("/api/v1/finanzas/caja")) return json(cerrada ? { ...actualCerrada, sugerenciaEfectivoInicial: 50000 } : actualAbierta);
    });

    render(<CajaPage />);
    fireEvent.click(await screen.findByRole("button", { name: "Cerrar caja" }));
    const dialogo = screen.getByRole("dialog", { name: "Cerrar la caja" });
    fireEvent.change(within(dialogo).getByLabelText("Efectivo contado"), { target: { value: "50.000" } });

    expect(within(dialogo).getByText("Coincide")).toHaveAttribute("data-signo", "coincide");
    expect(within(dialogo).getByLabelText("Nota (opcional)")).not.toBeRequired();

    fireEvent.click(within(dialogo).getByRole("button", { name: "Cerrar caja" }));

    await waitFor(() => expect(posts(fetchMock, "/caja/cerrar")).toEqual([{ cajaId: "caja1", efectivoContado: 50000, nota: null }]));
    const resumen = await screen.findByRole("heading", { name: "Caja cerrada" });
    expect(resumen.closest("section")).toHaveTextContent("Coincide");
    expect(await screen.findByRole("heading", { name: "La caja está cerrada" })).toBeInTheDocument();
  });

  it("con faltante muestra la diferencia en rojo y exige la nota antes de cerrar", async () => {
    const fetchMock = stubApi((url, init) => {
      if (url.endsWith("/caja/cerrar") && init?.method === "POST") {
        return json({ ...cajaAbierta, estado: "cerrada", efectivoContado: 49500, diferencia: -500, notaCierre: "Faltó el vuelto" });
      }
      if (url.endsWith("/api/v1/finanzas/caja")) return json(actualAbierta);
    });

    render(<CajaPage />);
    fireEvent.click(await screen.findByRole("button", { name: "Cerrar caja" }));
    const dialogo = screen.getByRole("dialog", { name: "Cerrar la caja" });
    fireEvent.change(within(dialogo).getByLabelText("Efectivo contado"), { target: { value: "49.500" } });

    const dif = within(dialogo).getByText(/Faltante de/);
    expect(dif).toHaveAttribute("data-signo", "faltante");
    expect(dif).toHaveTextContent("500,00");
    const nota = within(dialogo).getByLabelText("Nota (obligatoria)");
    expect(nota).toBeRequired();
    expect(within(dialogo).getByText(/Hay diferencia: contá qué pasó/)).toBeInTheDocument();

    fireEvent.click(within(dialogo).getByRole("button", { name: "Cerrar caja" }));
    expect(within(dialogo).getByRole("alert")).toHaveTextContent("escribí una nota");
    expect(posts(fetchMock, "/caja/cerrar")).toEqual([]);

    fireEvent.change(nota, { target: { value: "ab" } });
    fireEvent.click(within(dialogo).getByRole("button", { name: "Cerrar caja" }));
    expect(within(dialogo).getByRole("alert")).toHaveTextContent("entre 3 y 300");

    fireEvent.change(nota, { target: { value: "Faltó el vuelto" } });
    fireEvent.click(within(dialogo).getByRole("button", { name: "Cerrar caja" }));
    await waitFor(() =>
      expect(posts(fetchMock, "/caja/cerrar")).toEqual([{ cajaId: "caja1", efectivoContado: 49500, nota: "Faltó el vuelto" }]),
    );
    expect(await screen.findByRole("heading", { name: "Caja cerrada" })).toBeInTheDocument();
  });

  it("con sobrante muestra la diferencia en verde", async () => {
    stubApi((url) => (url.endsWith("/api/v1/finanzas/caja") ? json(actualAbierta) : undefined));

    render(<CajaPage />);
    fireEvent.click(await screen.findByRole("button", { name: "Cerrar caja" }));
    const dialogo = screen.getByRole("dialog", { name: "Cerrar la caja" });
    fireEvent.change(within(dialogo).getByLabelText("Efectivo contado"), { target: { value: "50.200" } });

    const dif = within(dialogo).getByText(/Sobrante de/);
    expect(dif).toHaveAttribute("data-signo", "sobrante");
    expect(dif).toHaveTextContent("200,00");
    expect(within(dialogo).getByLabelText("Nota (obligatoria)")).toBeRequired();
  });

  it("un rechazo del backend queda visible dentro del diálogo, que sigue abierto, con el esperado al día", async () => {
    stubApi((url, init) => {
      if (url.endsWith("/caja/cerrar") && init?.method === "POST") {
        return problema(400, "nota_obligatoria", "Hay diferencia entre lo contado y lo esperado: escribí una nota.", {
          esperado: 51000,
          diferencia: -1000,
        });
      }
      if (url.endsWith("/api/v1/finanzas/caja")) return json(actualAbierta);
    });

    render(<CajaPage />);
    fireEvent.click(await screen.findByRole("button", { name: "Cerrar caja" }));
    const dialogo = screen.getByRole("dialog", { name: "Cerrar la caja" });
    fireEvent.change(within(dialogo).getByLabelText("Efectivo contado"), { target: { value: "50.000" } });
    fireEvent.click(within(dialogo).getByRole("button", { name: "Cerrar caja" }));

    expect(await within(dialogo).findByRole("alert")).toHaveTextContent("Hay diferencia entre lo contado y lo esperado");
    expect(screen.getByRole("dialog", { name: "Cerrar la caja" })).toBeInTheDocument();
    expect(within(dialogo).getByText(/Faltante de/)).toHaveTextContent("1.000,00");
    expect(within(dialogo).getByLabelText("Nota (obligatoria)")).toBeRequired();
  });

  it("lista los cierres anteriores con la diferencia y la nota", async () => {
    stubApi((url) => {
      if (url.endsWith("/api/v1/finanzas/caja")) return json(actualCerrada);
      if (url.includes("/caja/historial")) {
        return json({
          items: [
            {
              ...cajaAbierta,
              id: "c0",
              estado: "cerrada",
              cerradaEn: "2026-12-18T23:00:00Z",
              cerradaPorUsuarioId: "us1",
              efectivoContado: 49500,
              diferencia: -500,
              notaCierre: "Faltó el vuelto",
            },
          ],
          page: 1,
          pageSize: 20,
          totalCount: 1,
          totalPages: 1,
        });
      }
    });

    render(<CajaPage />);
    fireEvent.click(await screen.findByRole("tab", { name: "Cierres anteriores" }));

    const fila = (await screen.findByText("Faltó el vuelto")).closest("tr")!;
    expect(within(fila).getByText(/Faltante/)).toHaveAttribute("data-signo", "faltante");
    expect(fila).toHaveTextContent("Abrió Lucía Ferreyra");
  });

  it("sin caja.operar no muestra la caja", async () => {
    stubApi(() => undefined, ["finanzas.ver"]);
    render(<CajaPage />);
    expect(await screen.findByText("Tu rol no permite operar la caja.")).toBeInTheDocument();
  });
});

describe("CajaPage sin conexión (F12)", () => {
  it("con la caja cerrada, Abrir caja queda desactivado con el motivo", async () => {
    const fetchMock = stubApi((url) => (url.endsWith("/api/v1/finanzas/caja") ? json(actualCerrada) : undefined));
    render(
      <ConexionContext.Provider value="sin-internet">
        <CajaPage />
      </ConexionContext.Provider>,
    );

    const abrir = await screen.findByRole("button", { name: "Abrir caja" });
    expect(abrir).toBeDisabled();
    expect(abrir).toHaveAttribute("title", MOTIVO_SIN_CONEXION);
    fireEvent.submit(abrir.closest("form")!);
    expect(posts(fetchMock, "/caja/abrir")).toEqual([]);
  });

  it("con la caja abierta, Cerrar caja queda desactivado y se reactiva al volver la conexión", async () => {
    stubApi((url) => (url.endsWith("/api/v1/finanzas/caja") ? json(actualAbierta) : undefined));
    const { rerender } = render(
      <ConexionContext.Provider value="sin-servidor">
        <CajaPage />
      </ConexionContext.Provider>,
    );

    const cerrar = await screen.findByRole("button", { name: "Cerrar caja" });
    expect(cerrar).toBeDisabled();
    expect(cerrar).toHaveAttribute("title", MOTIVO_SIN_CONEXION);

    rerender(
      <ConexionContext.Provider value="en-linea">
        <CajaPage />
      </ConexionContext.Provider>,
    );
    expect(screen.getByRole("button", { name: "Cerrar caja" })).toBeEnabled();
  });

  it("si se corta con el diálogo de cierre abierto, su botón de confirmar queda desactivado", async () => {
    stubApi((url) => (url.endsWith("/api/v1/finanzas/caja") ? json(actualAbierta) : undefined));
    const { rerender } = render(
      <ConexionContext.Provider value="en-linea">
        <CajaPage />
      </ConexionContext.Provider>,
    );
    fireEvent.click(await screen.findByRole("button", { name: "Cerrar caja" }));
    const dialogo = screen.getByRole("dialog", { name: "Cerrar la caja" });

    rerender(
      <ConexionContext.Provider value="sin-internet">
        <CajaPage />
      </ConexionContext.Provider>,
    );
    expect(within(dialogo).getByRole("button", { name: "Cerrar caja" })).toBeDisabled();
  });
});
