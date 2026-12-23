import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn().mockResolvedValue("t");
  return { getIdToken, user: { email: "a@b.com", getIdToken } };
});

vi.mock("next/navigation", () => ({ useRouter: () => ({ replace: vi.fn(), push: vi.fn() }) }));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user, signOut: vi.fn() }) }));

import { hoyEnArgentina } from "@/features/compras/api";
import { GastosPage } from "./gastos-page";

const me = (permisos: string[]) => ({
  uid: "u",
  email: "a@b.com",
  emailVerificado: true,
  nombre: "Bautista",
  usuarioId: "us0",
  rol: "Gestión",
  permisos,
});

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });
const pagina = (items: unknown[]) => ({ items, page: 1, pageSize: 20, totalCount: items.length, totalPages: 1 });
const problema = (status: number, codigo: string, title: string) => json({ status, title, codigo }, status);

const cuentas = [
  { id: "cta-efe", nombre: "Efectivo", codigo: "efectivo", esEfectivo: true, activa: true, saldo: 50000 },
  { id: "cta-ban", nombre: "Banco", codigo: "banco", esEfectivo: false, activa: true, saldo: 900000 },
  { id: "cta-mp", nombre: "Mercado Pago", codigo: "mercado_pago", esEfectivo: false, activa: true, saldo: 120000 },
];

const gasto = (extra: Record<string, unknown> = {}) => ({
  id: "g1",
  fecha: "2026-12-18T15:00:00Z",
  cuentaId: "cta-ban",
  cuentaNombre: "Banco",
  categoria: "Servicios",
  monto: 32000,
  nota: "Luz de noviembre",
  usuarioId: "us0",
  registradoEn: "2026-12-18T15:00:00Z",
  anulado: false,
  anuladoEn: null,
  anuladoPorUsuarioId: null,
  motivoAnulacion: null,
  ...extra,
});

const TODOS = ["finanzas.ver", "finanzas.gastos", "finanzas.retiros"];

type Ruta = (url: string, init?: RequestInit) => Response | undefined;

function stubApi(permisos: string[], rutas: Ruta = () => undefined, items: unknown[] = []) {
  const fetchMock = vi.fn((url: string, init?: RequestInit) => {
    const respuesta = rutas(url, init);
    if (respuesta) return Promise.resolve(respuesta);
    if (url.includes("/api/v1/me")) return Promise.resolve(json(me(permisos)));
    if (url.endsWith("/api/v1/finanzas/cuentas")) return Promise.resolve(json(cuentas));
    if (url.endsWith("/api/v1/finanzas/gastos/categorias")) return Promise.resolve(json(["Alquiler", "Servicios", "Insumos"]));
    if (url.includes("/api/v1/finanzas/gastos?") || url.includes("/api/v1/finanzas/retiros?")) {
      return Promise.resolve(json(pagina(items)));
    }
    return Promise.resolve(json({}, 404));
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

const posts = (fetchMock: ReturnType<typeof stubApi>, parte: string) =>
  fetchMock.mock.calls
    .filter(([url, init]) => String(url).includes(parte) && (init as RequestInit | undefined)?.method === "POST")
    .map(([, init]) => JSON.parse(String((init as RequestInit).body)));

/** Un uuid: el id de operación que acompaña a cada carga. */
const operacionId = expect.stringMatching(/^[0-9a-f-]{36}$/);

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.clearAllMocks();
});

describe("GastosPage", () => {
  it("cargar gasto manda fecha, cuenta, categoría, monto y nota", async () => {
    const fetchMock = stubApi(TODOS, (url, init) =>
      url.endsWith("/api/v1/finanzas/gastos") && init?.method === "POST" ? json(gasto(), 201) : undefined,
    );

    render(<GastosPage />);
    fireEvent.click(await screen.findByRole("button", { name: "Cargar gasto" }));
    const dialogo = screen.getByRole("dialog", { name: "Cargar gasto" });
    await within(dialogo).findByRole("option", { name: "Banco" });
    await within(dialogo).findByRole("option", { name: "Servicios" });

    expect(within(dialogo).getByLabelText("Fecha")).toHaveValue(hoyEnArgentina());
    fireEvent.change(within(dialogo).getByLabelText("Fecha"), { target: { value: "2026-12-18" } });
    fireEvent.change(within(dialogo).getByLabelText("Cuenta"), { target: { value: "cta-ban" } });
    fireEvent.change(within(dialogo).getByLabelText("Categoría"), { target: { value: "Servicios" } });
    fireEvent.change(within(dialogo).getByLabelText("Monto"), { target: { value: "32.000" } });
    fireEvent.change(within(dialogo).getByLabelText("Nota (opcional)"), { target: { value: "  Luz de noviembre " } });
    fireEvent.click(within(dialogo).getByRole("button", { name: "Cargar gasto" }));

    await waitFor(() =>
      expect(posts(fetchMock, "/api/v1/finanzas/gastos")).toEqual([
        { fecha: "2026-12-18", cuentaId: "cta-ban", categoria: "Servicios", monto: 32000, nota: "Luz de noviembre", operacionId },
      ]),
    );
    expect(await screen.findByText("Gasto cargado.")).toBeInTheDocument();
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
  });

  it("si se corta la conexión, reintentar manda el mismo id; al abrirlo de nuevo es otro", async () => {
    let cortes = 1;
    const fetchMock = stubApi(TODOS, (url, init) => {
      if (!url.endsWith("/api/v1/finanzas/gastos") || init?.method !== "POST") return undefined;
      return cortes-- > 0 ? problema(503, "", "Sin servicio") : json(gasto(), 201);
    });
    const cargar = async () => {
      fireEvent.click(await screen.findByRole("button", { name: "Cargar gasto" }));
      const dialogo = within(screen.getByRole("dialog", { name: "Cargar gasto" }));
      await dialogo.findByRole("option", { name: "Banco" });
      await dialogo.findByRole("option", { name: "Servicios" });
      fireEvent.change(dialogo.getByLabelText("Cuenta"), { target: { value: "cta-ban" } });
      fireEvent.change(dialogo.getByLabelText("Categoría"), { target: { value: "Servicios" } });
      fireEvent.change(dialogo.getByLabelText("Monto"), { target: { value: "32.000" } });
      fireEvent.click(dialogo.getByRole("button", { name: "Cargar gasto" }));
      return dialogo;
    };

    render(<GastosPage />);
    const dialogo = await cargar();
    expect(await dialogo.findByRole("alert")).toHaveTextContent("No sabemos si llegó a guardarse.");
    fireEvent.click(dialogo.getByRole("button", { name: "Cargar gasto" }));
    await screen.findByText("Gasto cargado.");
    await cargar();
    await waitFor(() => expect(posts(fetchMock, "/api/v1/finanzas/gastos")).toHaveLength(3));

    const ids = posts(fetchMock, "/api/v1/finanzas/gastos").map((p) => p.operacionId);
    expect(ids[1]).toBe(ids[0]);
    expect(ids[2]).not.toBe(ids[0]);
  }, 15_000);

  it("no deja cargar un gasto con fecha futura ni sin cuenta", async () => {
    const fetchMock = stubApi(TODOS);
    render(<GastosPage />);
    fireEvent.click(await screen.findByRole("button", { name: "Cargar gasto" }));
    const dialogo = screen.getByRole("dialog", { name: "Cargar gasto" });

    fireEvent.change(within(dialogo).getByLabelText("Fecha"), { target: { value: "2999-01-01" } });
    fireEvent.click(within(dialogo).getByRole("button", { name: "Cargar gasto" }));
    expect(within(dialogo).getByRole("alert")).toHaveTextContent("La fecha no puede ser futura.");

    fireEvent.change(within(dialogo).getByLabelText("Fecha"), { target: { value: hoyEnArgentina() } });
    fireEvent.click(within(dialogo).getByRole("button", { name: "Cargar gasto" }));
    expect(within(dialogo).getByRole("alert")).toHaveTextContent("Elegí la cuenta");
    expect(posts(fetchMock, "/api/v1/finanzas/gastos")).toEqual([]);
  });

  it("un 409 de la API se ve dentro del diálogo, que sigue abierto", async () => {
    stubApi(TODOS, (url, init) =>
      url.endsWith("/api/v1/finanzas/gastos") && init?.method === "POST"
        ? problema(409, "cuenta_inactiva", "La cuenta está inactiva.")
        : undefined,
    );

    render(<GastosPage />);
    fireEvent.click(await screen.findByRole("button", { name: "Cargar gasto" }));
    const dialogo = screen.getByRole("dialog", { name: "Cargar gasto" });
    await within(dialogo).findByRole("option", { name: "Servicios" });
    fireEvent.change(within(dialogo).getByLabelText("Cuenta"), { target: { value: "cta-efe" } });
    fireEvent.change(within(dialogo).getByLabelText("Categoría"), { target: { value: "Insumos" } });
    fireEvent.change(within(dialogo).getByLabelText("Monto"), { target: { value: "1.500" } });
    fireEvent.click(within(dialogo).getByRole("button", { name: "Cargar gasto" }));

    const alerta = await within(dialogo).findByRole("alert");
    expect(alerta).toHaveTextContent("La cuenta está inactiva.");
    expect(alerta).toHaveClass("form-error");
    expect(screen.getByRole("dialog", { name: "Cargar gasto" })).toBeInTheDocument();
  });

  it("sin finanzas.retiros la pantalla es solo de gastos: ni los nombra ni los pide", async () => {
    const fetchMock = stubApi(["finanzas.ver", "finanzas.gastos"], undefined, [gasto()]);
    render(<GastosPage />);

    expect(await screen.findByRole("button", { name: "Cargar gasto" })).toBeInTheDocument();
    expect(await screen.findByText("Luz de noviembre")).toBeInTheDocument();
    expect(screen.getByRole("heading", { level: 1, name: "Gastos" })).toBeInTheDocument();
    expect(screen.queryByRole("tab")).not.toBeInTheDocument();
    expect(document.body).not.toHaveTextContent(/retir/i);
    expect(fetchMock.mock.calls.some(([url]) => String(url).includes("/finanzas/retiros"))).toBe(false);
  });

  it("con finanzas.retiros registra el retiro con la aclaración de que no es gasto", async () => {
    const fetchMock = stubApi(TODOS, (url, init) =>
      url.endsWith("/api/v1/finanzas/retiros") && init?.method === "POST" ? json(gasto(), 201) : undefined,
    );
    render(<GastosPage />);

    fireEvent.click(await screen.findByRole("button", { name: "Registrar retiro" }));
    const dialogo = screen.getByRole("dialog", { name: "Registrar retiro" });
    expect(within(dialogo).getByText("Los retiros no cuentan como gasto del negocio.")).toBeInTheDocument();
    expect(within(dialogo).queryByLabelText("Categoría")).not.toBeInTheDocument();
    await within(dialogo).findByRole("option", { name: "Efectivo" });
    fireEvent.change(within(dialogo).getByLabelText("Cuenta"), { target: { value: "cta-efe" } });
    fireEvent.change(within(dialogo).getByLabelText("Monto"), { target: { value: "10.000" } });
    fireEvent.click(within(dialogo).getByRole("button", { name: "Registrar retiro" }));

    await waitFor(() =>
      expect(posts(fetchMock, "/api/v1/finanzas/retiros")).toEqual([
        { fecha: hoyEnArgentina(), cuentaId: "cta-efe", monto: 10000, nota: null, operacionId },
      ]),
    );
    expect(await screen.findByText("Retiro registrado.")).toBeInTheDocument();
    expect(screen.getByRole("tab", { name: "Retiros" })).toHaveAttribute("aria-selected", "true");
  });

  it("anular exige un motivo de 3 a 300 caracteres y lo manda", async () => {
    const fetchMock = stubApi(
      TODOS,
      (url, init) =>
        url.endsWith("/api/v1/finanzas/gastos/g1/anular") && init?.method === "POST"
          ? json(gasto({ anulado: true, motivoAnulacion: "Se cargó dos veces" }))
          : undefined,
      [gasto()],
    );
    render(<GastosPage />);

    fireEvent.click(await screen.findByRole("button", { name: /^Anular gasto de/ }));
    const dialogo = screen.getByRole("dialog", { name: "Anular el gasto" });
    fireEvent.click(within(dialogo).getByRole("button", { name: "Anular gasto" }));
    expect(within(dialogo).getByRole("alert")).toHaveTextContent("entre 3 y 300");

    fireEvent.change(within(dialogo).getByLabelText("Motivo"), { target: { value: "no" } });
    fireEvent.click(within(dialogo).getByRole("button", { name: "Anular gasto" }));
    expect(within(dialogo).getByRole("alert")).toHaveTextContent("entre 3 y 300");
    expect(posts(fetchMock, "/anular")).toEqual([]);

    fireEvent.change(within(dialogo).getByLabelText("Motivo"), { target: { value: "Se cargó dos veces" } });
    fireEvent.click(within(dialogo).getByRole("button", { name: "Anular gasto" }));
    await waitFor(() => expect(posts(fetchMock, "/gastos/g1/anular")).toEqual([{ motivo: "Se cargó dos veces" }]));
    expect(await screen.findByText("Gasto anulado.")).toBeInTheDocument();
  });

  it("un gasto anulado se ve tachado con su motivo y sin botón de anular", async () => {
    stubApi(TODOS, undefined, [
      gasto({ anulado: true, anuladoEn: "2026-12-18T18:00:00Z", motivoAnulacion: "Se cargó dos veces" }),
    ]);
    render(<GastosPage />);

    const motivo = await screen.findByText(/Se cargó dos veces/);
    const fila = motivo.closest("li")!;
    expect(fila).toHaveAttribute("data-anulado", "true");
    expect(within(fila).getByText("Servicios")).toHaveClass("fin-tachable");
    expect(within(fila).queryByRole("button", { name: /^Anular/ })).not.toBeInTheDocument();
  });

  it("la transferencia no deja elegir la misma cuenta como destino", async () => {
    const fetchMock = stubApi(TODOS, (url, init) =>
      url.endsWith("/api/v1/finanzas/transferencias") && init?.method === "POST" ? json({ id: "t1" }, 201) : undefined,
    );
    render(<GastosPage />);

    fireEvent.click(await screen.findByRole("button", { name: "Transferir entre cuentas" }));
    const dialogo = screen.getByRole("dialog", { name: "Transferir entre cuentas" });
    await within(dialogo).findAllByRole("option", { name: "Banco" });

    fireEvent.change(within(dialogo).getByLabelText("A la cuenta"), { target: { value: "cta-efe" } });
    fireEvent.change(within(dialogo).getByLabelText("Desde la cuenta"), { target: { value: "cta-efe" } });
    // Elegir como origen la que estaba de destino la saca del destino.
    expect(within(dialogo).getByLabelText("A la cuenta")).toHaveValue("");
    const destino = within(dialogo).getByLabelText("A la cuenta");
    expect(within(destino).getByRole("option", { name: /Efectivo/ })).toBeDisabled();
    expect(within(destino).getByRole("option", { name: "Banco" })).not.toBeDisabled();

    fireEvent.change(destino, { target: { value: "cta-ban" } });
    fireEvent.change(within(dialogo).getByLabelText("Monto"), { target: { value: "100.000" } });
    fireEvent.click(within(dialogo).getByRole("button", { name: "Transferir" }));

    await waitFor(() =>
      expect(posts(fetchMock, "/transferencias")).toEqual([
        { cuentaOrigenId: "cta-efe", cuentaDestinoId: "cta-ban", monto: 100000, nota: null, operacionId },
      ]),
    );
    expect(await screen.findByText(/Transferencia registrada: .* de Efectivo a Banco\./)).toBeInTheDocument();
  });

  it("filtra por fechas, cuenta y categoría", async () => {
    const fetchMock = stubApi(TODOS);
    render(<GastosPage />);
    await screen.findByRole("option", { name: "Servicios" });
    await screen.findByRole("option", { name: "Banco" });

    fireEvent.change(screen.getByLabelText("Desde"), { target: { value: "2026-12-01" } });
    fireEvent.change(screen.getByLabelText("Hasta"), { target: { value: "2026-12-18" } });
    fireEvent.change(screen.getByLabelText("Cuenta"), { target: { value: "cta-ban" } });
    fireEvent.change(screen.getByLabelText("Categoría"), { target: { value: "Servicios" } });

    await waitFor(() => {
      const ultima = fetchMock.mock.calls
        .map(([url]) => String(url))
        .filter((url) => url.includes("/api/v1/finanzas/gastos?"))
        .at(-1)!;
      expect(Object.fromEntries(new URL(ultima).searchParams)).toEqual({
        page: "1",
        pageSize: "20",
        desde: "2026-12-01",
        hasta: "2026-12-18",
        cuentaId: "cta-ban",
        categoria: "Servicios",
      });
    });
  });

  it("sin finanzas.ver no muestra la pantalla", async () => {
    stubApi(["caja.operar"]);
    render(<GastosPage />);
    expect(await screen.findByText("Tu rol no permite ver los gastos.")).toBeInTheDocument();
  });
});
