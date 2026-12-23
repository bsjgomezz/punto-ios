import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  // Referencia estable, como el `user` real del AuthProvider (los efectos dependen de [user]).
  return { getIdToken, user: { email: "a@b.com", getIdToken }, consulta: "" };
});

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: vi.fn(), push: vi.fn() }),
  useSearchParams: () => new URLSearchParams(mocks.consulta),
}));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user, signOut: vi.fn() }) }));

import { formatearMonto } from "@/features/reparaciones/api";
import type { Celular } from "./api";
import { CelularDetalle } from "./celular-detalle";
import type { Reserva, Venta } from "./reservas-api";

const HORA = 3_600_000;

const base: Celular = {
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
  estado: "disponible",
  estadosDisponibles: ["oculto", "borrador"],
  editable: true,
  fotos: [],
  creadoEn: "2026-11-29T12:00:00Z",
  costos: null,
  reservaActiva: null,
  venta: null,
  reservas: [],
};

function reserva(extra: Partial<Reserva> = {}): Reserva {
  return {
    id: "r1",
    cliente: { id: "cl1", nombre: "Ana Pérez", telefono: "3498 123456" },
    precioAcordado: 900000,
    montoSena: 180000,
    metodoPagoSena: "efectivo",
    creadaEn: new Date(Date.now() - 2 * HORA).toISOString(),
    venceEn: new Date(Date.now() + 5 * HORA + 10 * 60_000).toISOString(),
    estado: "activa",
    destinoSena: "pendiente",
    nota: "Pasa el viernes",
    motivoCancelacion: null,
    ...extra,
  };
}

const reservado = (r: Reserva = reserva()): Celular => ({
  ...base,
  estado: "reservado",
  estadosDisponibles: [],
  editable: false,
  reservaActiva: r,
  reservas: [r],
});

const venta: Venta = {
  id: "v1",
  cliente: { id: "cl1", nombre: "Ana Pérez", telefono: "3498 123456" },
  precioFinal: 900000,
  senaAplicada: 180000,
  saldo: 720000,
  metodoPagoSaldo: "transferencia_bancaria",
  garantia: "30_dias",
  garantiaVenceEn: "2027-01-05T12:00:00Z",
  vendidaEn: "2026-12-06T12:00:00Z",
};

const VER = ["celulares.ver"];
const VENDER = ["celulares.ver", "celulares.vender", "precios.definir"];
/** Como Recepción: vende, pero al precio que puso Gestión. */
const SIN_PRECIOS = ["celulares.ver", "celulares.vender"];

/** Monto como se lee en pantalla: el espacio duro de Intl queda como espacio común (así normaliza Testing Library). */
const pesos = (monto: number) => formatearMonto(monto).replace(/\s/g, " ");

function me(permisos: string[]) {
  return { uid: "u", email: "a@b.com", emailVerificado: true, nombre: null, usuarioId: "id", rol: "Ventas", permisos };
}

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });
const pagina = (items: unknown[]) => ({ items, page: 1, pageSize: 20, totalCount: items.length, totalPages: 1 });
const problema = (codigo: string, status = 409) => json({ title: `Título de ${codigo}`, codigo }, status);

type Extra = (url: string, init?: RequestInit) => Response | undefined;

const fichaAna = { id: "cl1", nombre: "Ana", apellido: "Pérez", telefono: "3498 123456", email: null, direccion: null, observaciones: null, creadoEn: "2026-01-01T00:00:00Z" };

/**
 * Responde /me, la ficha (la última de `celulares` en cada lectura: la primera vez la primera, después la siguiente),
 * su historial, los ajustes de reservas y la búsqueda de clientes; `extra` atiende primero.
 */
function stubApi(permisos: string[], celulares: Celular | Celular[], extra?: Extra) {
  const fichas = Array.isArray(celulares) ? celulares : [celulares];
  let lecturas = 0;
  const fetchMock = vi.fn((url: string, init?: RequestInit) => {
    const propia = extra?.(url, init);
    if (propia) return Promise.resolve(propia);
    if (url.includes("/api/v1/me")) return Promise.resolve(json(me(permisos)));
    if (url.includes("/ajustes-reservas")) return Promise.resolve(json({ porcentajeSena: 20, horasDeReserva: 72 }));
    if (url.includes("/api/v1/clientes")) return Promise.resolve(json(pagina([fichaAna])));
    if (url.includes("/historial")) return Promise.resolve(json(pagina([])));
    if (url.endsWith("/api/v1/celulares/c1") && (init?.method ?? "GET") === "GET") {
      const ficha = fichas[Math.min(lecturas, fichas.length - 1)];
      lecturas += 1;
      return Promise.resolve(json(ficha));
    }
    return Promise.resolve(json({ title: "No esperado" }, 500));
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

const llamada = (fetchMock: ReturnType<typeof stubApi>, metodo: string, final: string) =>
  fetchMock.mock.calls.find(([url, init]) => init?.method === metodo && url.endsWith(final));

const cuerpo = (fetchMock: ReturnType<typeof stubApi>, metodo: string, final: string) =>
  JSON.parse(String(llamada(fetchMock, metodo, final)![1]!.body));

async function seccion() {
  return screen.findByRole("region", { name: "Reserva y venta" });
}

async function elegirClienteAna(contenedor: HTMLElement) {
  fireEvent.change(within(contenedor).getByLabelText("Buscar cliente"), { target: { value: "Ana" } });
  fireEvent.click(within(contenedor).getByRole("button", { name: "Buscar" }));
  fireEvent.click(await within(contenedor).findByRole("button", { name: "Pérez, Ana" }));
}

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
  vi.clearAllMocks();
  mocks.consulta = "";
});

describe("Reserva y venta: disponible", () => {
  it("con celulares.vender y precio ofrece Reservar y Vender", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(VENDER, base);
    render(<CelularDetalle id="c1" />);

    const s = await seccion();
    expect(await within(s).findByRole("button", { name: "Reservar" })).toBeInTheDocument();
    expect(within(s).getByRole("button", { name: "Vender" })).toBeInTheDocument();
  });

  it("a quien usa el mostrador, Vender lo lleva a Vender con el celular agregado", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi([...VENDER, "ventas_mostrador.registrar"], base);
    render(<CelularDetalle id="c1" />);

    const s = await seccion();
    expect(await within(s).findByRole("link", { name: "Vender" })).toHaveAttribute("href", "/mostrador?celular=c1");
    expect(within(s).getByRole("button", { name: "Reservar" })).toBeInTheDocument();
    expect(within(s).queryByRole("button", { name: "Vender" })).not.toBeInTheDocument();
  });

  it("si Vender lo manda de vuelta (servidor anterior), se vende acá con el formulario", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    mocks.consulta = "vender=1";
    stubApi([...VENDER, "ventas_mostrador.registrar"], base);
    render(<CelularDetalle id="c1" />);

    fireEvent.click(await within(await seccion()).findByRole("button", { name: "Vender" }));
    expect(screen.getByRole("form", { name: "Vender celular" })).toBeInTheDocument();
  });

  it("un reservado se vende desde su ficha, aunque use el mostrador", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi([...VENDER, "ventas_mostrador.registrar"], reservado());
    render(<CelularDetalle id="c1" />);

    fireEvent.click(await within(await seccion()).findByRole("button", { name: "Vender" }));
    expect(screen.getByRole("form", { name: "Vender celular" })).toBeInTheDocument();
  });

  it("sin celulares.vender no muestra la sección", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(["celulares.ver", "celulares.gestionar", "celulares.ver_costos"], base);
    render(<CelularDetalle id="c1" />);

    await screen.findByRole("heading", { name: "Apple iPhone 13 128 GB" });
    await screen.findByRole("button", { name: "Editar datos" }); // el perfil ya cargó
    expect(screen.queryByRole("region", { name: "Reserva y venta" })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Reservar" })).not.toBeInTheDocument();
  });

  it("sin precio avisa que hace falta para reservar o vender", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(VENDER, { ...base, precioVenta: null });
    render(<CelularDetalle id="c1" />);

    const s = await seccion();
    expect(within(s).getByText("Para reservarlo o venderlo hace falta el precio de venta.")).toBeInTheDocument();
    expect(within(s).queryByRole("button", { name: "Reservar" })).not.toBeInTheDocument();
  });

  it("reservar precarga la seña con el porcentaje de los ajustes y manda la reserva", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(VENDER, [base, reservado()], (url, init) =>
      init?.method === "POST" && url.endsWith("/c1/reserva") ? json(reservado(), 201) : undefined,
    );
    render(<CelularDetalle id="c1" />);

    fireEvent.click(await within(await seccion()).findByRole("button", { name: "Reservar" }));
    const form = await screen.findByRole("form", { name: "Reservar celular" });
    const sena = await within(form).findByLabelText("Seña");
    expect(sena).toHaveValue("180.000");
    expect(form).toHaveTextContent(`20 % de ${pesos(900000)} = ${pesos(180000)}`);
    expect(form).toHaveTextContent(`Saldo a cobrar al vender: ${pesos(720000)}`);

    // La seña se edita como monto argentino y el saldo se recalcula en vivo.
    fireEvent.change(sena, { target: { value: "200.000" } });
    expect(form).toHaveTextContent(`Se guarda como ${pesos(200000)}`);
    expect(form).toHaveTextContent(`Saldo a cobrar al vender: ${pesos(700000)}`);

    await elegirClienteAna(form);
    expect(within(form).getByText("Pérez, Ana")).toBeInTheDocument();
    fireEvent.change(within(form).getByLabelText("Método de pago de la seña"), { target: { value: "efectivo" } });
    fireEvent.change(within(form).getByLabelText("Nota (opcional)"), { target: { value: "  Lo retira el lunes " } });
    const antes = Date.now();
    fireEvent.click(within(form).getByRole("button", { name: "Reservar" }));

    expect(await screen.findByText(`Celular reservado para Pérez, Ana, con una seña de ${pesos(200000)}.`)).toBeInTheDocument();
    const enviado = cuerpo(fetchMock, "POST", "/c1/reserva");
    expect(enviado).toMatchObject({ clienteId: "cl1", montoSena: 200000, metodoPagoSena: "efectivo", nota: "Lo retira el lunes" });
    // Vencimiento precargado: 72 h desde que llegaron los ajustes (el campo va sin segundos).
    const vence = new Date(enviado.venceEn).getTime();
    expect(vence).toBeGreaterThan(antes + 71 * HORA);
    expect(vence).toBeLessThanOrEqual(antes + 72 * HORA);
    // La ficha se vuelve a leer y muestra la reserva.
    expect(await screen.findByLabelText("Reserva activa")).toBeInTheDocument();
  });

  it("reservar valida cliente, seña y método antes de mandar", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(VENDER, base);
    render(<CelularDetalle id="c1" />);

    fireEvent.click(await within(await seccion()).findByRole("button", { name: "Reservar" }));
    const form = await screen.findByRole("form", { name: "Reservar celular" });
    await within(form).findByLabelText("Seña");

    fireEvent.click(within(form).getByRole("button", { name: "Reservar" }));
    expect(within(form).getByRole("alert")).toHaveTextContent("Elegí el cliente que reserva.");

    await elegirClienteAna(form);
    fireEvent.change(within(form).getByLabelText("Seña"), { target: { value: "950.000" } });
    fireEvent.click(within(form).getByRole("button", { name: "Reservar" }));
    expect(within(form).getByRole("alert")).toHaveTextContent("La seña tiene que ser mayor a cero y no puede superar el precio del celular.");

    fireEvent.change(within(form).getByLabelText("Seña"), { target: { value: "12,345" } });
    expect(form).toHaveTextContent('Escribilo como "40.000" o "1.500,50".');
    fireEvent.click(within(form).getByRole("button", { name: "Reservar" }));
    expect(within(form).getByRole("alert")).toHaveTextContent('Escribí la seña como "40.000" o "1.500,50".');

    fireEvent.change(within(form).getByLabelText("Seña"), { target: { value: "100.000" } });
    fireEvent.click(within(form).getByRole("button", { name: "Reservar" }));
    expect(within(form).getByRole("alert")).toHaveTextContent("Elegí el método de pago de la seña.");

    fireEvent.change(within(form).getByLabelText("Método de pago de la seña"), { target: { value: "efectivo" } });
    fireEvent.change(within(form).getByLabelText("Vence"), { target: { value: "2020-01-01T10:00" } });
    fireEvent.click(within(form).getByRole("button", { name: "Reservar" }));
    expect(within(form).getByRole("alert")).toHaveTextContent("Elegí un vencimiento posterior a ahora");

    expect(llamada(fetchMock, "POST", "/c1/reserva")).toBeUndefined();
  });

  it.each([
    ["sena_invalida", 400, "La seña tiene que ser mayor a cero y no puede superar el precio del celular."],
    ["vencimiento_invalido", 400, "El vencimiento tiene que ser posterior a ahora y dentro de los 30 días"],
    ["ficha_anulada", 409, "La ficha de ese cliente está anulada por duplicada: buscá y elegí la ficha vigente."],
    ["sin_precio", 409, "El celular no tiene precio de venta: hay que ponérselo antes de reservarlo o venderlo."],
    ["metodo_pago_requerido", 400, "Elegí el método de pago."],
  ])("reservar con %s deja el formulario abierto con un mensaje claro", async (codigo, status, mensaje) => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(VENDER, base, (url, init) => (init?.method === "POST" && url.endsWith("/c1/reserva") ? problema(codigo, status) : undefined));
    render(<CelularDetalle id="c1" />);

    fireEvent.click(await within(await seccion()).findByRole("button", { name: "Reservar" }));
    const form = await screen.findByRole("form", { name: "Reservar celular" });
    await within(form).findByLabelText("Seña");
    await elegirClienteAna(form);
    fireEvent.change(within(form).getByLabelText("Método de pago de la seña"), { target: { value: "efectivo" } });
    fireEvent.click(within(form).getByRole("button", { name: "Reservar" }));

    expect(await within(form).findByRole("alert")).toHaveTextContent(mensaje);
  });

  it("reservar un celular que otra persona reservó cierra el formulario, avisa y vuelve a leer la ficha", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(VENDER, [base, reservado()], (url, init) =>
      init?.method === "POST" && url.endsWith("/c1/reserva") ? problema("celular_no_disponible") : undefined,
    );
    render(<CelularDetalle id="c1" />);

    fireEvent.click(await within(await seccion()).findByRole("button", { name: "Reservar" }));
    const form = await screen.findByRole("form", { name: "Reservar celular" });
    await within(form).findByLabelText("Seña");
    await elegirClienteAna(form);
    fireEvent.change(within(form).getByLabelText("Método de pago de la seña"), { target: { value: "transferencia_bancaria" } });
    fireEvent.click(within(form).getByRole("button", { name: "Reservar" }));

    expect(await screen.findByText(/El celular ya no está disponible: se reservó, se vendió o venció su reserva/)).toBeInTheDocument();
    expect(screen.queryByRole("form", { name: "Reservar celular" })).not.toBeInTheDocument();
    await waitFor(() => expect(fetchMock.mock.calls.filter(([url]) => url.endsWith("/api/v1/celulares/c1")).length).toBe(2));
    expect(await screen.findByLabelText("Reserva activa")).toBeInTheDocument();
  });

  it("vender sin reserva: consumidor final, saldo igual al precio y confirmación con resumen", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(VENDER, [base, { ...base, estado: "vendido", estadosDisponibles: [], editable: false, venta: { ...venta, cliente: null, senaAplicada: 0, saldo: 850000, precioFinal: 850000 } }], (url, init) =>
      init?.method === "POST" && url.endsWith("/c1/venta") ? json(base, 201) : undefined,
    );
    render(<CelularDetalle id="c1" />);

    fireEvent.click(await within(await seccion()).findByRole("button", { name: "Vender" }));
    const form = screen.getByRole("form", { name: "Vender celular" });
    expect(within(form).getByText("Consumidor final")).toBeInTheDocument();
    const precio = within(form).getByLabelText("Precio final");
    expect(precio).toHaveValue("900.000");
    const cuentas = within(form).getByLabelText("Cuentas de la venta");
    expect(cuentas).toHaveTextContent(`Seña aplicada${pesos(0)}`);
    expect(cuentas).toHaveTextContent(`Saldo a cobrar${pesos(900000)}`);

    fireEvent.change(precio, { target: { value: "850.000" } });
    expect(cuentas).toHaveTextContent(`Saldo a cobrar${pesos(850000)}`);

    fireEvent.click(within(form).getByRole("button", { name: "Revisar venta" }));
    expect(within(form).getByRole("alert")).toHaveTextContent("Elegí con qué se paga el saldo.");
    fireEvent.change(within(form).getByLabelText("Método de pago del saldo"), { target: { value: "tarjeta_debito" } });
    fireEvent.click(within(form).getByRole("button", { name: "Revisar venta" }));
    expect(within(form).getByRole("alert")).toHaveTextContent("Elegí la garantía.");
    fireEvent.change(within(form).getByLabelText("Garantía"), { target: { value: "15_dias" } });
    fireEvent.click(within(form).getByRole("button", { name: "Revisar venta" }));

    const dialogo = screen.getByRole("dialog", { name: "¿Confirmar la venta del Apple iPhone 13 128 GB?" });
    const resumen = within(dialogo).getByLabelText("Resumen de la venta");
    expect(resumen).toHaveTextContent("ClienteConsumidor final");
    expect(resumen).toHaveTextContent(`Precio final${pesos(850000)}`);
    expect(resumen).toHaveTextContent(`Saldo a cobrar${pesos(850000)} · Tarjeta de débito`);
    expect(resumen).toHaveTextContent("Garantía15 días");
    expect(resumen).not.toHaveTextContent("Seña ya cobrada");
    expect(llamada(fetchMock, "POST", "/c1/venta")).toBeUndefined();

    fireEvent.click(within(dialogo).getByRole("button", { name: "Sí, vender" }));
    expect(await screen.findByText(`Celular vendido en ${pesos(850000)}: se cobró un saldo de ${pesos(850000)}.`)).toBeInTheDocument();
    expect(cuerpo(fetchMock, "POST", "/c1/venta")).toEqual({ precioFinal: 850000, metodoPagoSaldo: "tarjeta_debito", garantia: "15_dias" });
  });

  it("sin permiso de precios vende al publicado: el precio se lee, no es un campo", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(SIN_PRECIOS, base, (url, init) => (init?.method === "POST" && url.endsWith("/c1/venta") ? json(base, 201) : undefined));
    render(<CelularDetalle id="c1" />);

    fireEvent.click(await within(await seccion()).findByRole("button", { name: "Vender" }));
    const form = screen.getByRole("form", { name: "Vender celular" });
    const precio = within(form).getByRole("group", { name: "Precio final" });
    expect(precio).toHaveTextContent(`${pesos(900000)}El precio lo cambia Gestión.`);
    expect(within(precio).queryByRole("textbox")).not.toBeInTheDocument();
    fireEvent.change(within(form).getByLabelText("Método de pago del saldo"), { target: { value: "efectivo" } });
    fireEvent.change(within(form).getByLabelText("Garantía"), { target: { value: "15_dias" } });
    fireEvent.click(within(form).getByRole("button", { name: "Revisar venta" }));
    fireEvent.click(screen.getByRole("button", { name: "Sí, vender" }));
    await waitFor(() => expect(llamada(fetchMock, "POST", "/c1/venta")).toBeDefined());
    expect(cuerpo(fetchMock, "POST", "/c1/venta")).toMatchObject({ precioFinal: 900000 });
  });

  it("si el precio cambió con la ficha abierta dice cuál es y la vuelve a leer", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(SIN_PRECIOS, [base, { ...base, precioVenta: 950000 }], (url, init) =>
      init?.method === "POST" && url.endsWith("/c1/venta")
        ? json({ title: "El precio lo cambia Gestión.", codigo: "precio_no_permitido", precio: 950000 }, 403)
        : undefined,
    );
    render(<CelularDetalle id="c1" />);

    fireEvent.click(await within(await seccion()).findByRole("button", { name: "Vender" }));
    const form = screen.getByRole("form", { name: "Vender celular" });
    fireEvent.change(within(form).getByLabelText("Método de pago del saldo"), { target: { value: "efectivo" } });
    fireEvent.change(within(form).getByLabelText("Garantía"), { target: { value: "15_dias" } });
    fireEvent.click(within(form).getByRole("button", { name: "Revisar venta" }));
    fireEvent.click(screen.getByRole("button", { name: "Sí, vender" }));

    expect(await screen.findByRole("alert")).toHaveTextContent(`El precio que corresponde es ${pesos(950000)}.`);
    expect(await screen.findByText(pesos(950000))).toBeInTheDocument();
  });

  it("vender sin reserva con un cliente elegido manda su ficha", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(VENDER, base, (url, init) => (init?.method === "POST" && url.endsWith("/c1/venta") ? json(base, 201) : undefined));
    render(<CelularDetalle id="c1" />);

    fireEvent.click(await within(await seccion()).findByRole("button", { name: "Vender" }));
    const form = screen.getByRole("form", { name: "Vender celular" });
    await elegirClienteAna(form);
    fireEvent.change(within(form).getByLabelText("Método de pago del saldo"), { target: { value: "efectivo" } });
    fireEvent.change(within(form).getByLabelText("Garantía"), { target: { value: "sin_garantia" } });
    fireEvent.click(within(form).getByRole("button", { name: "Revisar venta" }));
    const dialogo = screen.getByRole("dialog");
    expect(within(dialogo).getByLabelText("Resumen de la venta")).toHaveTextContent("ClientePérez, Ana");
    fireEvent.click(within(dialogo).getByRole("button", { name: "Sí, vender" }));

    await waitFor(() => expect(llamada(fetchMock, "POST", "/c1/venta")).toBeDefined());
    expect(cuerpo(fetchMock, "POST", "/c1/venta")).toEqual({
      clienteId: "cl1",
      precioFinal: 900000,
      metodoPagoSaldo: "efectivo",
      garantia: "sin_garantia",
    });
  });
});

describe("Reserva y venta: reservado", () => {
  it("muestra la tarjeta con cliente, WhatsApp, seña, vencimiento y nota; sin vender no hay acciones", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(["celulares.ver", "celulares.gestionar"], reservado());
    render(<CelularDetalle id="c1" />);

    const tarjeta = await screen.findByLabelText("Reserva activa");
    await screen.findByText('Un celular en estado "Reservado" no se puede editar.'); // los permisos ya cargaron
    expect(within(tarjeta).getByRole("link", { name: "Ana Pérez" })).toHaveAttribute("href", "/clientes/cl1");
    const whatsapp = within(tarjeta).getByRole("link", { name: "Escribir por WhatsApp" });
    expect(whatsapp.getAttribute("href")).toMatch(/^https:\/\/wa\.me\/5493498123456\?text=/);
    expect(tarjeta).toHaveTextContent(`Seña${pesos(180000)} · Efectivo`);
    expect(tarjeta).toHaveTextContent(`Precio acordado${pesos(900000)}`);
    expect(within(tarjeta).getByText("vence en 5 h")).toBeInTheDocument();
    expect(tarjeta).toHaveTextContent("Pasa el viernes");
    await screen.findByText("Reservado: el estado lo maneja el sistema con las reservas y ventas.");
    expect(screen.queryByRole("button", { name: "Extender" })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Cancelar reserva" })).not.toBeInTheDocument();
  });

  it("una reserva activa ya pasada se marca como vencida", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(VER, reservado(reserva({ venceEn: new Date(Date.now() - HORA).toISOString() })));
    render(<CelularDetalle id="c1" />);

    const tarjeta = await screen.findByLabelText("Reserva activa");
    expect(within(tarjeta).getByText("vencida")).toHaveAttribute("data-vencido", "true");
  });

  it("con celulares.vender ofrece Vender, Extender y Cancelar reserva", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(VENDER, reservado());
    render(<CelularDetalle id="c1" />);

    const s = await seccion();
    expect(await within(s).findByRole("button", { name: "Vender" })).toBeInTheDocument();
    expect(within(s).getByRole("button", { name: "Extender" })).toBeInTheDocument();
    expect(within(s).getByRole("button", { name: "Cancelar reserva" })).toBeInTheDocument();
  });

  it("sin permiso de precios, un reservado se vende al precio acordado aunque el publicado haya cambiado", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(SIN_PRECIOS, { ...reservado(), precioVenta: 999000 });
    render(<CelularDetalle id="c1" />);

    fireEvent.click(await within(await seccion()).findByRole("button", { name: "Vender" }));
    const precio = within(screen.getByRole("form", { name: "Vender celular" })).getByRole("group", { name: "Precio final" });
    expect(precio).toHaveTextContent(`${pesos(900000)}Es el acordado en la reserva. El precio lo cambia Gestión.`);
  });

  it("vender con reserva: cliente y seña de la reserva, saldo en vivo y aviso si el precio queda debajo de la seña", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(VENDER, reservado(), (url, init) =>
      init?.method === "POST" && url.endsWith("/c1/venta") ? json(reservado(), 201) : undefined,
    );
    render(<CelularDetalle id="c1" />);

    fireEvent.click(await within(await seccion()).findByRole("button", { name: "Vender" }));
    const form = screen.getByRole("form", { name: "Vender celular" });
    expect(form).toHaveTextContent("Cliente: Ana Pérez (el de la reserva)");
    expect(within(form).queryByLabelText("Buscar cliente")).not.toBeInTheDocument();
    const cuentas = within(form).getByLabelText("Cuentas de la venta");
    expect(cuentas).toHaveTextContent(`Seña aplicada${pesos(180000)}`);
    expect(cuentas).toHaveTextContent(`Saldo a cobrar${pesos(720000)}`);

    // Saldo 0: no hace falta método de pago.
    fireEvent.change(within(form).getByLabelText("Precio final"), { target: { value: "180.000" } });
    expect(cuentas).toHaveTextContent(`Saldo a cobrar${pesos(0)}`);
    expect(within(form).queryByLabelText("Método de pago del saldo")).not.toBeInTheDocument();
    expect(form).toHaveTextContent("La seña cubre el precio: no queda saldo por cobrar.");

    // Precio menor que la seña: aviso y no se puede confirmar.
    fireEvent.change(within(form).getByLabelText("Precio final"), { target: { value: "150.000,50" } });
    expect(form).toHaveTextContent(`El precio final no puede ser menor que la seña ya cobrada (${pesos(180000)}).`);
    fireEvent.change(within(form).getByLabelText("Garantía"), { target: { value: "30_dias" } });
    fireEvent.click(within(form).getByRole("button", { name: "Revisar venta" }));
    expect(within(form).getByRole("alert")).toHaveTextContent("El precio final no puede ser menor que la seña ya cobrada.");
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();

    fireEvent.change(within(form).getByLabelText("Precio final"), { target: { value: "880.000,50" } });
    expect(cuentas).toHaveTextContent(`Saldo a cobrar${pesos(700000.5)}`);
    fireEvent.change(within(form).getByLabelText("Método de pago del saldo"), { target: { value: "tarjeta_credito" } });
    fireEvent.click(within(form).getByRole("button", { name: "Revisar venta" }));
    const resumen = within(screen.getByRole("dialog")).getByLabelText("Resumen de la venta");
    expect(resumen).toHaveTextContent("ClienteAna Pérez");
    expect(resumen).toHaveTextContent(`Seña ya cobrada${pesos(180000)}`);
    expect(resumen).toHaveTextContent(`Saldo a cobrar${pesos(700000.5)} · Tarjeta de crédito`);
    fireEvent.click(screen.getByRole("button", { name: "Sí, vender" }));

    await waitFor(() => expect(llamada(fetchMock, "POST", "/c1/venta")).toBeDefined());
    expect(cuerpo(fetchMock, "POST", "/c1/venta")).toEqual({
      clienteId: "cl1",
      precioFinal: 880000.5,
      metodoPagoSaldo: "tarjeta_credito",
      garantia: "30_dias",
    });
  });

  it("vender con saldo 0 no manda método de pago", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(VENDER, reservado(), (url, init) =>
      init?.method === "POST" && url.endsWith("/c1/venta") ? json(reservado(), 201) : undefined,
    );
    render(<CelularDetalle id="c1" />);

    fireEvent.click(await within(await seccion()).findByRole("button", { name: "Vender" }));
    const form = screen.getByRole("form", { name: "Vender celular" });
    fireEvent.change(within(form).getByLabelText("Precio final"), { target: { value: "180.000" } });
    fireEvent.change(within(form).getByLabelText("Garantía"), { target: { value: "sin_garantia" } });
    fireEvent.click(within(form).getByRole("button", { name: "Revisar venta" }));
    fireEvent.click(screen.getByRole("button", { name: "Sí, vender" }));

    expect(await screen.findByText(`Celular vendido en ${pesos(180000)}: la seña cubrió el total.`)).toBeInTheDocument();
    expect(cuerpo(fetchMock, "POST", "/c1/venta")).toEqual({ clienteId: "cl1", precioFinal: 180000, garantia: "sin_garantia" });
  });

  it.each([
    ["precio_menor_que_sena", 400, "El precio final no puede ser menor que la seña ya cobrada."],
    ["metodo_pago_requerido", 400, "Elegí el método de pago."],
    ["garantia_invalida", 400, "Elegí una garantía de la lista."],
  ])("vender con %s vuelve al formulario con un mensaje claro", async (codigo, status, mensaje) => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(VENDER, reservado(), (url, init) => (init?.method === "POST" && url.endsWith("/c1/venta") ? problema(codigo, status) : undefined));
    render(<CelularDetalle id="c1" />);

    fireEvent.click(await within(await seccion()).findByRole("button", { name: "Vender" }));
    const form = screen.getByRole("form", { name: "Vender celular" });
    fireEvent.change(within(form).getByLabelText("Método de pago del saldo"), { target: { value: "efectivo" } });
    fireEvent.change(within(form).getByLabelText("Garantía"), { target: { value: "30_dias" } });
    fireEvent.click(within(form).getByRole("button", { name: "Revisar venta" }));
    fireEvent.click(screen.getByRole("button", { name: "Sí, vender" }));

    expect(await within(form).findByRole("alert")).toHaveTextContent(mensaje);
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    expect(within(form).getByRole("button", { name: "Revisar venta" })).toBeInTheDocument();
  });

  it("vender cuando la reserva ya no está activa avisa y vuelve a leer la ficha", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const disponibleOtraVez = { ...base, reservas: [reserva({ estado: "vencida", destinoSena: "por_decidir" })] };
    stubApi(VENDER, [reservado(), disponibleOtraVez], (url, init) =>
      init?.method === "POST" && url.endsWith("/c1/venta") ? problema("reserva_no_activa") : undefined,
    );
    render(<CelularDetalle id="c1" />);

    fireEvent.click(await within(await seccion()).findByRole("button", { name: "Vender" }));
    const form = screen.getByRole("form", { name: "Vender celular" });
    fireEvent.change(within(form).getByLabelText("Método de pago del saldo"), { target: { value: "efectivo" } });
    fireEvent.change(within(form).getByLabelText("Garantía"), { target: { value: "30_dias" } });
    fireEvent.click(within(form).getByRole("button", { name: "Revisar venta" }));
    fireEvent.click(screen.getByRole("button", { name: "Sí, vender" }));

    expect(await screen.findByText(/La reserva ya no está activa: venció, se canceló o se vendió el celular/)).toBeInTheDocument();
    expect(await screen.findByRole("group", { name: "Seña por decidir de Ana Pérez" })).toBeInTheDocument();
  });

  it("extender precarga el vencimiento con las horas de los ajustes y manda el nuevo", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const r = reserva();
    const fetchMock = stubApi(VENDER, reservado(r), (url, init) =>
      init?.method === "PUT" && url.endsWith("/c1/reserva/vencimiento") ? json(reservado(r)) : undefined,
    );
    render(<CelularDetalle id="c1" />);

    fireEvent.click(await within(await seccion()).findByRole("button", { name: "Extender" }));
    const form = await screen.findByRole("form", { name: "Extender reserva" });
    const campo = await within(form).findByLabelText("Nuevo vencimiento");
    fireEvent.click(within(form).getByRole("button", { name: "Guardar vencimiento" }));

    expect(await screen.findByText(/^Reserva extendida hasta el /)).toBeInTheDocument();
    const { venceEn } = cuerpo(fetchMock, "PUT", "/c1/reserva/vencimiento");
    // Vencimiento actual + 72 h (el campo va sin segundos).
    const esperado = new Date(r.venceEn).getTime() + 72 * HORA;
    expect(Math.abs(new Date(venceEn).getTime() - esperado)).toBeLessThan(60_000);
    expect(campo).toHaveAttribute("max");
  });

  it("extender más allá de 30 días desde la reserva no se manda", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(VENDER, reservado());
    render(<CelularDetalle id="c1" />);

    fireEvent.click(await within(await seccion()).findByRole("button", { name: "Extender" }));
    const form = await screen.findByRole("form", { name: "Extender reserva" });
    fireEvent.change(await within(form).findByLabelText("Nuevo vencimiento"), { target: { value: "2099-01-01T10:00" } });
    fireEvent.click(within(form).getByRole("button", { name: "Guardar vencimiento" }));

    expect(within(form).getByRole("alert")).toHaveTextContent("Elegí un vencimiento posterior a ahora y dentro de los 30 días");
    expect(llamada(fetchMock, "PUT", "/c1/reserva/vencimiento")).toBeUndefined();
  });

  it("extender con vencimiento_invalido del backend muestra el mensaje", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(VENDER, reservado(), (url, init) =>
      init?.method === "PUT" && url.endsWith("/c1/reserva/vencimiento") ? problema("vencimiento_invalido", 400) : undefined,
    );
    render(<CelularDetalle id="c1" />);

    fireEvent.click(await within(await seccion()).findByRole("button", { name: "Extender" }));
    const form = await screen.findByRole("form", { name: "Extender reserva" });
    await within(form).findByLabelText("Nuevo vencimiento");
    fireEvent.click(within(form).getByRole("button", { name: "Guardar vencimiento" }));

    expect(await within(form).findByRole("alert")).toHaveTextContent(
      "El vencimiento tiene que ser posterior a ahora y dentro de los 30 días desde que se hizo la reserva.",
    );
  });

  it("cancelar pide el motivo, avisa que la seña queda por decidir y manda la cancelación", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const cancelada = { ...base, reservas: [reserva({ estado: "cancelada", destinoSena: "por_decidir", motivoCancelacion: "Se arrepintió" })] };
    const fetchMock = stubApi(VENDER, [reservado(), cancelada], (url, init) =>
      init?.method === "POST" && url.endsWith("/c1/reserva/cancelar") ? json(cancelada) : undefined,
    );
    render(<CelularDetalle id="c1" />);

    fireEvent.click(await within(await seccion()).findByRole("button", { name: "Cancelar reserva" }));
    const dialogo = screen.getByRole("dialog", { name: "¿Cancelar la reserva de Ana Pérez?" });
    expect(dialogo).toHaveTextContent("El celular queda fuera de la tienda hasta que se vuelva a publicar");
    expect(dialogo).toHaveTextContent(`la seña de ${pesos(180000)} queda por decidir`);

    fireEvent.change(within(dialogo).getByLabelText("Motivo"), { target: { value: " x " } });
    fireEvent.click(within(dialogo).getByRole("button", { name: "Sí, cancelar reserva" }));
    expect(within(dialogo).getByRole("alert")).toHaveTextContent("Escribí el motivo de la cancelación (entre 3 y 200 caracteres).");
    expect(llamada(fetchMock, "POST", "/c1/reserva/cancelar")).toBeUndefined();

    fireEvent.change(within(dialogo).getByLabelText("Motivo"), { target: { value: "  Se arrepintió " } });
    fireEvent.click(within(dialogo).getByRole("button", { name: "Sí, cancelar reserva" }));

    expect(
      await screen.findByText("Reserva cancelada: el celular quedó fuera de la tienda y la seña queda por decidir."),
    ).toBeInTheDocument();
    expect(cuerpo(fetchMock, "POST", "/c1/reserva/cancelar")).toEqual({ motivo: "Se arrepintió" });
    const aviso = await screen.findByRole("group", { name: "Seña por decidir de Ana Pérez" });
    expect(aviso).toHaveTextContent("La reserva de Ana Pérez se canceló");
    expect(aviso).toHaveTextContent("Motivo: Se arrepintió");
  });

  it.each([
    ["reserva_inexistente", "La reserva ya no existe. Actualizamos la ficha."],
    ["reserva_no_activa", "La reserva ya no está activa: venció, se canceló o se vendió el celular. Actualizamos la ficha."],
  ])("cancelar con %s cierra el diálogo y avisa", async (codigo, mensaje) => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(VENDER, [reservado(), base], (url, init) =>
      init?.method === "POST" && url.endsWith("/c1/reserva/cancelar") ? problema(codigo, codigo === "reserva_inexistente" ? 404 : 409) : undefined,
    );
    render(<CelularDetalle id="c1" />);

    fireEvent.click(await within(await seccion()).findByRole("button", { name: "Cancelar reserva" }));
    fireEvent.change(screen.getByLabelText("Motivo"), { target: { value: "Cambio de idea" } });
    fireEvent.click(screen.getByRole("button", { name: "Sí, cancelar reserva" }));

    expect(await screen.findByText(mensaje)).toBeInTheDocument();
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
  });

  it("sin permiso (403) lo dice claro", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(VENDER, reservado(), (url, init) =>
      init?.method === "POST" && url.endsWith("/c1/reserva/cancelar") ? json({ title: "Forbidden" }, 403) : undefined,
    );
    render(<CelularDetalle id="c1" />);

    fireEvent.click(await within(await seccion()).findByRole("button", { name: "Cancelar reserva" }));
    fireEvent.change(screen.getByLabelText("Motivo"), { target: { value: "Cambio de idea" } });
    fireEvent.click(screen.getByRole("button", { name: "Sí, cancelar reserva" }));

    expect(await screen.findByText("Tu rol no permite reservar ni vender celulares.")).toBeInTheDocument();
  });
});

describe("Reserva y venta: seña por decidir", () => {
  const vencida = () => reserva({ estado: "vencida", destinoSena: "por_decidir", venceEn: "2026-12-01T15:00:00Z" });

  it("avisa la seña de una reserva vencida y la marca como devuelta tras confirmar", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const conAviso = { ...base, reservas: [vencida()] };
    const fetchMock = stubApi(VENDER, [conAviso, { ...base, reservas: [{ ...vencida(), destinoSena: "devuelta" }] }], (url, init) =>
      init?.method === "POST" && url.endsWith("/reservas/r1/sena") ? json({ ...vencida(), destinoSena: "devuelta" }) : undefined,
    );
    render(<CelularDetalle id="c1" />);

    const aviso = await screen.findByRole("group", { name: "Seña por decidir de Ana Pérez" });
    expect(aviso).toHaveTextContent("La reserva de Ana Pérez venció el");
    expect(aviso).toHaveTextContent(`decidí qué hacer con la seña de ${pesos(180000)} (Efectivo)`);
    // Sigue disponible: también se puede reservar o vender.
    expect(await screen.findByRole("button", { name: "Reservar" })).toBeInTheDocument();

    fireEvent.click(within(aviso).getByRole("button", { name: "Seña devuelta" }));
    const dialogo = within(aviso).getByRole("dialog", { name: `¿Marcar la seña de ${formatearMonto(180000)} como devuelta?` });
    fireEvent.click(within(dialogo).getByRole("button", { name: "Sí, marcar devuelta" }));

    expect(await screen.findByText("Seña marcada como devuelta.")).toBeInTheDocument();
    expect(cuerpo(fetchMock, "POST", "/reservas/r1/sena")).toEqual({ destino: "devuelta" });
    await waitFor(() => expect(screen.queryByRole("group", { name: "Seña por decidir de Ana Pérez" })).not.toBeInTheDocument());
  });

  it("marcar retenida manda ese destino", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(VENDER, { ...base, reservas: [vencida()] }, (url, init) =>
      init?.method === "POST" && url.endsWith("/reservas/r1/sena") ? json({ ...vencida(), destinoSena: "retenida" }) : undefined,
    );
    render(<CelularDetalle id="c1" />);

    const aviso = await screen.findByRole("group", { name: "Seña por decidir de Ana Pérez" });
    fireEvent.click(within(aviso).getByRole("button", { name: "Seña retenida" }));
    fireEvent.click(within(aviso).getByRole("button", { name: "Sí, marcar retenida" }));

    expect(await screen.findByText("Seña marcada como retenida.")).toBeInTheDocument();
    expect(cuerpo(fetchMock, "POST", "/reservas/r1/sena")).toEqual({ destino: "retenida" });
  });

  it("si otra persona ya la decidió avisa con sena_ya_decidida", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(VENDER, { ...base, reservas: [vencida()] }, (url, init) =>
      init?.method === "POST" && url.endsWith("/reservas/r1/sena") ? problema("sena_ya_decidida") : undefined,
    );
    render(<CelularDetalle id="c1" />);

    const aviso = await screen.findByRole("group", { name: "Seña por decidir de Ana Pérez" });
    fireEvent.click(within(aviso).getByRole("button", { name: "Seña retenida" }));
    fireEvent.click(within(aviso).getByRole("button", { name: "Sí, marcar retenida" }));

    expect(await screen.findByText("Ya se había marcado qué pasó con esa seña. Actualizamos la ficha.")).toBeInTheDocument();
  });

  it("sin celulares.vender el aviso se ve pero sin botones", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(["celulares.ver", "celulares.gestionar"], { ...base, reservas: [vencida()] });
    render(<CelularDetalle id="c1" />);

    const aviso = await screen.findByRole("group", { name: "Seña por decidir de Ana Pérez" });
    await screen.findByRole("button", { name: "Editar datos" }); // los permisos ya cargaron
    expect(within(aviso).queryByRole("button", { name: "Seña devuelta" })).not.toBeInTheDocument();
  });
});

describe("Reserva y venta: vendido", () => {
  const vendido = (v: Venta): Celular => ({ ...base, estado: "vendido", estadosDisponibles: [], editable: false, venta: v });

  it("la garantía es un día sin hora (como la manda el backend) y se muestra ese mismo día", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi([...VENDER, "celulares.gestionar"], vendido({ ...venta, garantiaVenceEn: "2027-01-05" }));
    render(<CelularDetalle id="c1" />);

    const resumen = await screen.findByLabelText("Venta");
    const esperado = new Intl.DateTimeFormat("es-AR", { dateStyle: "medium" }).format(new Date(2027, 0, 5));
    expect(resumen).toHaveTextContent(`vence el ${esperado}`);
  });

  it("muestra el resumen de solo lectura sin costo ni ganancia para quien no tiene ver_costos", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi([...VENDER, "celulares.gestionar"], vendido(venta));
    render(<CelularDetalle id="c1" />);

    const resumen = await screen.findByLabelText("Venta");
    await screen.findByText('Un celular en estado "Vendido" no se puede editar.'); // los permisos ya cargaron
    expect(within(resumen).getByRole("link", { name: "Ana Pérez" })).toHaveAttribute("href", "/clientes/cl1");
    expect(resumen).toHaveTextContent(`Precio final${pesos(900000)}`);
    expect(resumen).toHaveTextContent(`Seña aplicada${pesos(180000)}`);
    expect(resumen).toHaveTextContent(`Saldo cobrado${pesos(720000)} · Transferencia bancaria`);
    expect(resumen).toHaveTextContent("Garantía30 días · vence el");
    expect(resumen).not.toHaveTextContent("Ganancia");
    expect(resumen).not.toHaveTextContent("Costo total");
    expect(screen.queryByRole("button", { name: "Vender" })).not.toBeInTheDocument();
  });

  it("con celulares.ver_costos suma costo total y ganancia", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(["celulares.ver", "celulares.ver_costos"], vendido({ ...venta, costoTotal: 700000, ganancia: 200000 }));
    render(<CelularDetalle id="c1" />);

    const resumen = await screen.findByLabelText("Venta");
    await waitFor(() => expect(resumen).toHaveTextContent(`Costo total${pesos(700000)}`));
    expect(resumen).toHaveTextContent(`Ganancia${pesos(200000)}`);
  });

  it("consumidor final y sin costo cargado", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(
      ["celulares.ver", "celulares.ver_costos"],
      vendido({ ...venta, cliente: null, senaAplicada: 0, saldo: 900000, metodoPagoSaldo: "efectivo", costoTotal: null, ganancia: null }),
    );
    render(<CelularDetalle id="c1" />);

    const resumen = await screen.findByLabelText("Venta");
    expect(resumen).toHaveTextContent("ClienteConsumidor final");
    await waitFor(() => expect(resumen).toHaveTextContent("Costo totalSin costo cargado"));
    expect(resumen).toHaveTextContent("Ganancia—");
  });
});

describe("Reserva y venta: pedido de la tienda", () => {
  const PEDIDO = { id: "p12", numero: "PED-000012" };
  const GESTION = [...VENDER, "celulares.gestionar"];
  const porPedido: Celular = { ...reservado(), reservaActiva: null, reservas: [], reservadoPorPedido: PEDIDO };
  const ventaPorPedido: Venta = { ...venta, cliente: null, senaAplicada: 0, saldo: 900000, metodoPagoSaldo: null, pedido: PEDIDO };
  const vendido = (v: Venta): Celular => ({ ...base, estado: "vendido", estadosDisponibles: [], editable: false, venta: v });
  const AVISO = "Un cliente lo compró desde la tienda: está reservado por un pedido. Actualizamos la ficha.";

  beforeEach(() => {
    mocks.getIdToken.mockResolvedValue("t");
  });

  function sinAccionesAMano(s: HTMLElement) {
    for (const name of ["Reservar", "Vender", "Extender", "Cancelar reserva"]) {
      expect(within(s).queryByRole("button", { name })).not.toBeInTheDocument();
    }
    expect(s).not.toHaveTextContent("No se pudo leer la reserva activa");
  }

  it("un celular reservado por un pedido lo dice con enlace y sin acciones", async () => {
    stubApi([...GESTION, "pedidos.ver"], porPedido);
    render(<CelularDetalle id="c1" />);

    const s = await seccion();
    const enlace = await within(s).findByRole("link", { name: "PED-000012" });
    expect(enlace).toHaveAttribute("href", "/pedidos/p12");
    // Se nota que es un enlace: sin clase queda igual que el texto (el estilo base de Tailwind los iguala).
    expect(enlace).toHaveClass("enlace-en-texto");
    expect(within(s).getByText(/^Reservado por el pedido/)).toHaveTextContent(/^Reservado por el pedido PED-000012\.$/);
    expect(within(s).getByText("Se entrega o se cancela desde ese pedido.")).toBeInTheDocument();
    sinAccionesAMano(s);
  });

  it("sin pedidos.ver el número no es un enlace", async () => {
    stubApi(GESTION, porPedido);
    render(<CelularDetalle id="c1" />);

    const s = await seccion();
    await screen.findByText('Un celular en estado "Reservado" no se puede editar.'); // los permisos ya cargaron
    expect(s).toHaveTextContent("Reservado por el pedido PED-000012.");
    expect(within(s).queryByRole("link")).not.toBeInTheDocument();
    sinAccionesAMano(s);
  });

  it.each([
    ["con reservadoPorPedido en null", { ...reservado(), reservadoPorPedido: null }],
    ["sin reservadoPorPedido (una API anterior)", reservado()],
  ])("una reserva con seña sigue igual %s", async (_, celular) => {
    stubApi([...VENDER, "pedidos.ver"], celular);
    render(<CelularDetalle id="c1" />);

    const s = await seccion();
    expect(await within(s).findByRole("button", { name: "Vender" })).toBeInTheDocument();
    expect(within(s).getByRole("button", { name: "Extender" })).toBeInTheDocument();
    expect(within(s).getByRole("button", { name: "Cancelar reserva" })).toBeInTheDocument();
    expect(within(s).getByLabelText("Reserva activa")).toHaveTextContent("Ana Pérez");
    expect(s).not.toHaveTextContent("Reservado por el pedido");
  });

  it("un reservado sin reserva ni pedido sigue avisando que no se pudo leer", async () => {
    stubApi(VENDER, { ...reservado(), reservaActiva: null });
    render(<CelularDetalle id="c1" />);

    expect(await seccion()).toHaveTextContent("No se pudo leer la reserva activa. Actualizá la página.");
  });

  it("una venta por pedido muestra el pedido y no el saldo", async () => {
    stubApi([...GESTION, "pedidos.ver"], vendido({ ...ventaPorPedido, costoTotal: 700000, ganancia: 200000 }));
    render(<CelularDetalle id="c1" />);

    const resumen = await screen.findByLabelText("Venta");
    expect(await within(resumen).findByRole("link", { name: "PED-000012" })).toHaveAttribute("href", "/pedidos/p12");
    expect(resumen).toHaveTextContent("ClienteCompra en la tienda");
    expect(resumen).toHaveTextContent("PedidoPED-000012");
    expect(resumen).toHaveTextContent(`Precio final${pesos(900000)}`);
    expect(resumen).toHaveTextContent("Garantía30 días");
    for (const texto of ["Consumidor final", "Seña aplicada", "Saldo cobrado", "Costo total", "Ganancia"]) {
      expect(resumen).not.toHaveTextContent(texto);
    }
  });

  it("una venta por pedido con ficha de cliente y ver_costos: el cliente, el costo y la ganancia; sin pedidos.ver, sin enlace", async () => {
    stubApi(
      ["celulares.ver", "celulares.ver_costos"],
      vendido({ ...ventaPorPedido, cliente: venta.cliente, costoTotal: 700000, ganancia: 200000 }),
    );
    render(<CelularDetalle id="c1" />);

    const resumen = await screen.findByLabelText("Venta");
    await waitFor(() => expect(resumen).toHaveTextContent(`Costo total${pesos(700000)}`));
    expect(resumen).toHaveTextContent(`Ganancia${pesos(200000)}`);
    expect(within(resumen).getByRole("link", { name: "Ana Pérez" })).toHaveAttribute("href", "/clientes/cl1");
    expect(resumen).toHaveTextContent("PedidoPED-000012");
    expect(within(resumen).queryByRole("link", { name: "PED-000012" })).not.toBeInTheDocument();
  });

  it("reservar uno que se acaba de comprar avisa y relee la ficha", async () => {
    const fetchMock = stubApi([...VENDER, "pedidos.ver"], [base, porPedido], (url, init) =>
      init?.method === "POST" && url.endsWith("/c1/reserva") ? problema("reservado_por_pedido") : undefined,
    );
    render(<CelularDetalle id="c1" />);

    fireEvent.click(await within(await seccion()).findByRole("button", { name: "Reservar" }));
    const form = await screen.findByRole("form", { name: "Reservar celular" });
    await within(form).findByLabelText("Seña");
    await elegirClienteAna(form);
    fireEvent.change(within(form).getByLabelText("Método de pago de la seña"), { target: { value: "efectivo" } });
    fireEvent.click(within(form).getByRole("button", { name: "Reservar" }));

    expect(await screen.findByText(AVISO)).toBeInTheDocument();
    const s = await seccion();
    expect(await within(s).findByRole("link", { name: "PED-000012" })).toBeInTheDocument();
    sinAccionesAMano(s);
    expect(fetchMock.mock.calls.filter(([url]) => url.endsWith("/api/v1/celulares/c1"))).toHaveLength(2);
  });
});

describe("Cambio de estado genérico", () => {
  it.each([
    ["usar_reserva", 'Para reservar el celular usá "Reservar" en la sección Reserva y venta.'],
    ["usar_venta", 'Para vender el celular usá "Vender" en la sección Reserva y venta.'],
  ])("%s lleva a la sección Reserva y venta", async (codigo, mensaje) => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(["celulares.ver", "celulares.gestionar"], base, (url, init) =>
      init?.method === "POST" && url.endsWith("/c1/estado") ? problema(codigo) : undefined,
    );
    render(<CelularDetalle id="c1" />);

    fireEvent.click(await screen.findByRole("button", { name: "Ocultar" }));
    expect(await screen.findByRole("alert")).toHaveTextContent(mensaje);
  });
});
