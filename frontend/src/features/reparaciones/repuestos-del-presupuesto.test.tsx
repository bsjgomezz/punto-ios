import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { renderConservada } from "@/lib/pantalla-conservada.test-utils";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  // Referencia estable, como el `user` real del AuthProvider.
  return { getIdToken, user: { email: "a@b.com", getIdToken } };
});

vi.mock("next/navigation", () => ({ useRouter: () => ({ replace: vi.fn(), push: vi.fn() }) }));
vi.mock("@/features/auth/auth-provider", () => ({
  useAuth: () => ({ user: mocks.user, signOut: vi.fn() }),
}));

import { formatearMonto, type AjustesDePresupuesto } from "./api";
import { OrdenDetalle } from "./orden-detalle";
import { AjustesDePrecio, RepuestosReservados } from "./repuestos-del-presupuesto";

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });
const montoEnPantalla = (monto: number) => formatearMonto(monto).replace(/\s/g, " ");

const orden = {
  id: "o1",
  numero: 25,
  estado: "diagnosticando",
  cliente: { id: "c1", nombre: "Ana", apellido: "Pérez", telefono: "3498 111111" },
  equipo: {
    id: "d1",
    clienteId: "c1",
    marca: "Apple",
    modelo: "iPhone 13",
    almacenamiento: null,
    color: null,
    imeiSerieEnmascarado: null,
    observaciones: null,
    creadoEn: "2026-11-07T12:00:00Z",
  },
  problemaInformado: "Pantalla rota",
  tiposReparacion: ["pantalla"],
  otroTipoDescripcion: null,
  tecnico: null,
  fechaEstimadaEntrega: null,
  desbloqueoTipo: null,
  creadoPor: "Recepción 1",
  creadoEn: "2026-11-07T12:00:00Z",
  presupuestoVigente: null,
};

const me = (permisos: string[]) => ({
  uid: "u",
  email: "a@b.com",
  emailVerificado: true,
  nombre: null,
  usuarioId: "id",
  rol: "Técnico",
  permisos,
});

const AJUSTES: AjustesDePresupuesto = {
  multiplicadorRepuesto: 2,
  manoDeObraBase: 20000,
  bloqueado: false,
  actualizadoPor: null,
  actualizadoEn: null,
};

/** Un repuesto en la sección Repuestos con dos variantes (una inactiva, que no se ofrece). */
const PANTALLA = {
  id: "r1",
  tipo: "repuesto",
  tipoNombre: "Repuesto",
  nombre: "Pantalla iPhone 13",
  marca: "Genérica",
  estado: "publicado",
  fotos: [],
  variantes: [
    {
      id: "var1",
      nombre: "OLED",
      sku: "ACC-000010",
      precio: 50000,
      costo: 15000,
      stockActual: 3,
      stockReservado: 1,
      disponible: 2,
      stockMinimo: 0,
      activa: true,
      stockBajo: false,
    },
    {
      id: "var2",
      nombre: "Incell",
      sku: "ACC-000011",
      precio: 30000,
      costo: 9000,
      stockActual: 5,
      stockReservado: 0,
      disponible: 5,
      stockMinimo: 0,
      activa: false,
      stockBajo: false,
    },
  ],
};

/** API de la ficha con ajustes, búsqueda de repuestos y el POST del presupuesto que responde la orden actualizada. */
function stubApi(ajustes: AjustesDePresupuesto = AJUSTES, ordenInicial: unknown = orden) {
  const fetchMock = vi.fn<(url: string, init?: RequestInit) => Promise<Response>>((url, init) => {
    if (url.includes("/api/v1/me")) return Promise.resolve(json(me(["reparaciones.ver", "presupuestos.gestionar"])));
    if (url.includes("/presupuesto/ajustes")) return Promise.resolve(json(ajustes));
    if (url.match(/\/api\/v1\/repuestos\/r1$/)) return Promise.resolve(json(PANTALLA));
    if (url.includes("/api/v1/repuestos")) {
      return Promise.resolve(json({ items: [{ ...PANTALLA, cantidadVariantes: 2 }], page: 1, pageSize: 5, totalCount: 1 }));
    }
    if (init?.method === "POST" && url.endsWith("/presupuestos")) {
      return Promise.resolve(json({ ...orden, estado: "esperando_aprobacion" }));
    }
    if (url.endsWith("/presupuestos")) return Promise.resolve(json([]));
    if (url.includes("/historial")) return Promise.resolve(json({ items: [] }));
    if (url.endsWith("/fotos")) return Promise.resolve(json([]));
    return Promise.resolve(json(ordenInicial));
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

const postDePresupuesto = (fetchMock: ReturnType<typeof stubApi>) =>
  fetchMock.mock.calls.find(([url, init]) => init?.method === "POST" && url.endsWith("/reparaciones/o1/presupuestos"));

async function abrirCrear() {
  fireEvent.click(await screen.findByRole("button", { name: "Crear presupuesto" }));
  return within(screen.getByRole("group", { name: "Crear presupuesto" }));
}

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.clearAllMocks();
  vi.restoreAllMocks();
});

describe("presupuesto con repuestos del stock (S30a)", () => {
  it("busca un repuesto del stock, muestra lo disponible y el precio sugerido, y lo manda con variante y cantidad", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi();
    render(<OrdenDetalle id="o1" />);

    const form = await abrirCrear();
    fireEvent.click(form.getByRole("button", { name: "Agregar ítem" }));
    const item2 = within(form.getByRole("group", { name: "Ítem 2" }));
    fireEvent.change(item2.getByRole("combobox", { name: "Tipo" }), { target: { value: "repuesto" } });
    fireEvent.change(item2.getByRole("combobox", { name: "Origen del repuesto" }), { target: { value: "stock" } });

    fireEvent.change(item2.getByRole("searchbox", { name: "Buscar repuesto del stock" }), { target: { value: "iphone 13" } });
    fireEvent.click(item2.getByRole("button", { name: "Buscar" }));

    const resultados = within(await item2.findByRole("list", { name: "Repuestos del stock encontrados" }));
    expect(resultados.getByText(/disponible 2/)).toBeInTheDocument();
    // La variante inactiva no se ofrece.
    expect(resultados.queryByText(/Incell/)).not.toBeInTheDocument();
    fireEvent.click(resultados.getByRole("button", { name: "Elegir Pantalla iPhone 13 · OLED" }));

    expect(item2.getByText("Pantalla iPhone 13 · OLED")).toBeInTheDocument();
    fireEvent.change(item2.getByRole("spinbutton", { name: "Cantidad" }), { target: { value: "2" } });
    // 15.000 × 2 unidades × 2 = 60.000, más la mano de obra base de 20.000.
    expect(item2.getByText(new RegExp(`Precio al cliente: ${montoEnPantalla(60000).replace(/\$/g, "\\$")}`))).toBeInTheDocument();
    expect(form.getByText(montoEnPantalla(80000), { selector: "strong" })).toBeInTheDocument();

    fireEvent.click(form.getByRole("button", { name: "Guardar y enviar" }));

    await waitFor(() => expect(postDePresupuesto(fetchMock)).toBeDefined());
    expect(JSON.parse(String(postDePresupuesto(fetchMock)![1]!.body))).toEqual({
      items: [
        { tipo: "mano_obra", monto: 20000 },
        { tipo: "repuesto", monto: 0, varianteId: "var1", cantidad: 2 },
      ],
      enviar: true,
    });
  });

  it("un repuesto del stock sin elegir lo marca en la fila y no llama a la API", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi();
    render(<OrdenDetalle id="o1" />);

    const form = await abrirCrear();
    fireEvent.click(form.getByRole("button", { name: "Agregar ítem" }));
    const item2 = within(form.getByRole("group", { name: "Ítem 2" }));
    fireEvent.change(item2.getByRole("combobox", { name: "Tipo" }), { target: { value: "repuesto" } });
    fireEvent.change(item2.getByRole("combobox", { name: "Origen del repuesto" }), { target: { value: "stock" } });
    fireEvent.change(item2.getByRole("textbox", { name: "Monto" }), { target: { value: "5000" } });
    fireEvent.click(form.getByRole("button", { name: "Guardar y enviar" }));

    expect(await item2.findByText(/Falta elegir el repuesto del stock/)).toBeInTheDocument();
    expect(postDePresupuesto(fetchMock)).toBeUndefined();
  });

  it("un repuesto a comprar con costo sugiere el precio y manda el costo", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi();
    const proveedores = [{ id: "p1", nombre: "Repuestos Ñandú" }];
    fetchMock.mockImplementation((url, init) => {
      if (url.includes("/api/v1/proveedores")) return Promise.resolve(json(proveedores));
      if (url.includes("/api/v1/me")) return Promise.resolve(json(me(["reparaciones.ver", "presupuestos.gestionar"])));
      if (url.includes("/presupuesto/ajustes")) return Promise.resolve(json(AJUSTES));
      if (init?.method === "POST" && url.endsWith("/presupuestos")) return Promise.resolve(json({ ...orden, estado: "esperando_aprobacion" }));
      if (url.endsWith("/presupuestos")) return Promise.resolve(json([]));
      if (url.includes("/historial")) return Promise.resolve(json({ items: [] }));
      if (url.endsWith("/fotos")) return Promise.resolve(json([]));
      return Promise.resolve(json(orden));
    });
    render(<OrdenDetalle id="o1" />);

    const form = await abrirCrear();
    const item1 = within(form.getByRole("group", { name: "Ítem 1" }));
    fireEvent.change(item1.getByRole("combobox", { name: "Tipo" }), { target: { value: "repuesto" } });
    fireEvent.change(item1.getByRole("textbox", { name: "Monto" }), { target: { value: "" } });
    fireEvent.change(item1.getByRole("textbox", { name: "Descripción" }), { target: { value: "Batería" } });
    fireEvent.change(item1.getByRole("textbox", { name: "Marca" }), { target: { value: "Genérica" } });
    fireEvent.change(item1.getByRole("textbox", { name: "Costo" }), { target: { value: "8000" } });
    const proveedor = item1.getByRole("combobox", { name: "Proveedor" });
    fireEvent.change(proveedor, { target: { value: "nandu" } });
    fireEvent.click(await item1.findByRole("option", { name: "Repuestos Ñandú" }));

    expect(item1.getByRole("textbox", { name: "Monto" })).toHaveAttribute("placeholder", "16.000");
    expect(form.getByText(montoEnPantalla(16000), { selector: "strong" })).toBeInTheDocument();
    fireEvent.click(form.getByRole("button", { name: "Guardar y enviar" }));

    await waitFor(() => expect(postDePresupuesto(fetchMock)).toBeDefined());
    expect(JSON.parse(String(postDePresupuesto(fetchMock)![1]!.body)).items).toEqual([
      { tipo: "repuesto", descripcion: "Batería", monto: 16000, marca: "Genérica", proveedorId: "p1", costoUnitario: 8000 },
    ]);
  });

  it("con los montos regulados no deja cambiar los montos: la mano de obra es la base", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi({ ...AJUSTES, bloqueado: true, manoDeObraBase: 25000 });
    render(<OrdenDetalle id="o1" />);

    const form = await abrirCrear();
    const item1 = within(form.getByRole("group", { name: "Ítem 1" }));
    await waitFor(() => expect(item1.getByRole("textbox", { name: "Monto" })).toHaveValue("25.000"));
    expect(item1.getByRole("textbox", { name: "Monto" })).toBeDisabled();
  });
});

describe("la mano de obra del presupuesto según el permiso", () => {
  const conManoDeObra = (...montos: number[]) => ({
    ...orden,
    presupuestoVigente: {
      id: "v1",
      numero: 1,
      total: montos.reduce((a, b) => a + b, 0),
      items: montos.map((monto) => ({ descripcion: "Mano de obra", tipo: "mano_obra", monto, marca: null, calidad: null, proveedorId: null, proveedorNombre: null })),
      enviado: true,
      enviadoEn: null,
      respuestaAprobada: null,
      respondidoEn: null,
      creadoPor: null,
      creadoEn: "2026-12-01T12:00:00Z",
    },
  });
  const LA_FIJA = "La mano de obra la fija el Administrador.";
  const abrirEditar = async () => {
    fireEvent.click(await screen.findByRole("button", { name: "Editar presupuesto" }));
    return within(screen.getByRole("group", { name: "Editar presupuesto" }));
  };
  const item = (form: ReturnType<typeof within>, n: number) => within(form.getByRole("group", { name: `Ítem ${n}` }));
  const guardar = async (form: ReturnType<typeof within>, fetchMock: ReturnType<typeof stubApi>) => {
    fireEvent.click(form.getByRole("button", { name: "Guardar borrador" }));
    await waitFor(() => expect(fetchMock.mock.calls.some(([, init]) => init?.method === "POST")).toBe(true));
    const post = fetchMock.mock.calls.find(([, init]) => init?.method === "POST")!;
    return (JSON.parse(String(post[1]!.body)) as { items: unknown[] }).items;
  };

  beforeEach(() => {
    mocks.getIdToken.mockResolvedValue("t");
  });

  it("con el permiso se escribe aunque los montos estén regulados", async () => {
    const fetchMock = stubApi({ ...AJUSTES, manoDeObraBase: 25000, bloqueado: true, puedeCambiarManoDeObra: true });
    render(<OrdenDetalle id="o1" />);

    const form = await abrirCrear();
    const monto = item(form, 1).getByRole("textbox", { name: "Monto" });
    expect(monto).toBeEnabled();
    fireEvent.change(monto, { target: { value: "41.500" } });
    expect(form.queryByText(LA_FIJA)).not.toBeInTheDocument();
    expect(await guardar(form, fetchMock)).toEqual([{ tipo: "mano_obra", monto: 41500 }]);
  });

  it("sin el permiso se ve como texto, va la base y lo que se agrega son repuestos", async () => {
    const fetchMock = stubApi({ ...AJUSTES, manoDeObraBase: 25000, puedeCambiarManoDeObra: false });
    render(<OrdenDetalle id="o1" />);

    const form = await abrirCrear();
    expect(await item(form, 1).findByText(LA_FIJA)).toBeInTheDocument();
    expect(item(form, 1).getByText(/25\.000,00/)).toBeInTheDocument();
    expect(item(form, 1).queryByRole("textbox")).not.toBeInTheDocument();
    fireEvent.click(form.getByRole("button", { name: "Agregar ítem" }));
    expect(item(form, 2).getByRole("combobox", { name: "Tipo" })).toHaveValue("repuesto");
    expect(item(form, 2).getByRole("option", { name: "Mano de obra" })).toBeDisabled();
    expect(await guardar(form, fetchMock)).toEqual([{ tipo: "mano_obra", monto: 25000 }]);
  });

  it("sin el permiso, al editar conserva la que ya tenía el presupuesto", async () => {
    const fetchMock = stubApi({ ...AJUSTES, manoDeObraBase: 25000, bloqueado: true, puedeCambiarManoDeObra: false }, conManoDeObra(40000));
    render(<OrdenDetalle id="o1" />);

    const form = await abrirEditar();
    expect(await item(form, 1).findByText(LA_FIJA)).toBeInTheDocument();
    expect(item(form, 1).getByText(/40\.000,00/)).toBeInTheDocument();
    expect(await guardar(form, fetchMock)).toEqual([{ tipo: "mano_obra", monto: 40000 }]);
  });

  it("si el Administrador lo apagó con la orden abierta, el rechazo se muestra y la mano de obra pasa a texto", async () => {
    const regla = { ...AJUSTES, puedeCambiarManoDeObra: true };
    const fetchMock = stubApi(regla);
    const normal = fetchMock.getMockImplementation()!;
    fetchMock.mockImplementation((url, init) => {
      if (init?.method !== "POST") return normal(url, init);
      regla.puedeCambiarManoDeObra = false;
      return Promise.resolve(json({ title: "La mano de obra la fija el Administrador: va una sola vez y es de $ 20.000,00.", codigo: "monto_regulado" }, 409));
    });
    render(<OrdenDetalle id="o1" />);

    const form = await abrirCrear();
    fireEvent.change(item(form, 1).getByRole("textbox", { name: "Monto" }), { target: { value: "41.500" } });
    fireEvent.click(form.getByRole("button", { name: "Guardar borrador" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("va una sola vez y es de $ 20.000,00");
    expect(await item(form, 1).findByText(LA_FIJA)).toBeInTheDocument();
    expect(item(form, 1).getByText(/20\.000,00/)).toBeInTheDocument();
  });
});

describe("presupuesto sin ver costos (multiplicador null)", () => {
  const SIN_COSTOS: AjustesDePresupuesto = { ...AJUSTES, multiplicadorRepuesto: null, manoDeObraBase: 25000 };

  /** Un presupuesto vigente con un repuesto a comprar, como lo recibe quien no ve costos. */
  const conVigente = (item: Record<string, unknown>) => ({
    ...orden,
    presupuestoVigente: {
      id: "v1",
      numero: 1,
      total: 40000,
      items: [
        {
          descripcion: "Batería",
          tipo: "repuesto",
          monto: 40000,
          marca: "Genérica",
          calidad: null,
          proveedorId: "p1",
          proveedorNombre: "Repuestos Ñandú",
          varianteId: null,
          cantidad: 1,
          costoUnitario: null,
          ...item,
        },
      ],
      creadoPor: null,
      creadoEn: "2026-11-07T12:00:00Z",
      respuestaAprobada: null,
      respondidoEn: null,
      respondidoPor: null,
      respondidoDesdePortal: false,
      enviadaEn: null,
    },
  });

  async function abrirEditar() {
    fireEvent.click(await screen.findByRole("button", { name: "Editar presupuesto" }));
    const form = within(screen.getByRole("group", { name: "Editar presupuesto" }));
    return { form, item: within(form.getByRole("group", { name: "Ítem 1" })) };
  }

  const itemsMandados = async (fetchMock: ReturnType<typeof stubApi>) => {
    await waitFor(() => expect(postDePresupuesto(fetchMock)).toBeDefined());
    return JSON.parse(String(postDePresupuesto(fetchMock)![1]!.body)).items;
  };

  it("usa la mano de obra base y los montos regulados aunque el multiplicador venga en null", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi({ ...SIN_COSTOS, bloqueado: true });
    render(<OrdenDetalle id="o1" />);

    const form = await abrirCrear();
    const item1 = within(form.getByRole("group", { name: "Ítem 1" }));
    await waitFor(() => expect(item1.getByRole("textbox", { name: "Monto" })).toHaveValue("25.000"));
    expect(item1.getByRole("textbox", { name: "Monto" })).toBeDisabled();
    fireEvent.click(form.getByRole("button", { name: "Guardar borrador" }));

    expect(await itemsMandados(fetchMock)).toEqual([{ tipo: "mano_obra", monto: 25000 }]);
  });

  it("no muestra la regla ni un precio sugerido: dice que el precio lo pone el sistema", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(SIN_COSTOS);
    render(<OrdenDetalle id="o1" />);

    const form = await abrirCrear();
    const item1 = within(form.getByRole("group", { name: "Ítem 1" }));
    fireEvent.change(item1.getByRole("combobox", { name: "Tipo" }), { target: { value: "repuesto" } });
    fireEvent.change(item1.getByRole("textbox", { name: "Monto" }), { target: { value: "" } });
    expect(item1.getByText(/Escribí el precio al cliente, o cargá el costo/)).toBeInTheDocument();

    fireEvent.change(item1.getByRole("textbox", { name: "Costo" }), { target: { value: "8000" } });
    expect(item1.getByText("El precio al cliente lo pone el sistema al guardar.")).toBeInTheDocument();
    expect(form.getByText(/Falta sumar los repuestos/)).toBeInTheDocument();
    expect(form.queryByText(/×/)).not.toBeInTheDocument();
  });

  it("con los montos regulados y un costo ya guardado no lo pide y manda monto 0", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi({ ...SIN_COSTOS, bloqueado: true }, conVigente({ tieneCosto: true }));
    render(<OrdenDetalle id="o1" />);

    const { form, item } = await abrirEditar();
    await waitFor(() => expect(item.getByRole("textbox", { name: "Costo" })).toHaveAttribute("placeholder", "Costo ya cargado"));
    expect(await item.findByRole("textbox", { name: "Monto" })).toHaveAttribute("placeholder", "Lo calcula el sistema");
    fireEvent.click(form.getByRole("button", { name: "Guardar borrador" }));

    expect(await itemsMandados(fetchMock)).toEqual([
      { tipo: "repuesto", descripcion: "Batería", monto: 0, marca: "Genérica", proveedorId: "p1" },
    ]);
  });

  it("con los montos regulados pide el costo si no hay uno guardado, o si es otro repuesto", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi({ ...SIN_COSTOS, bloqueado: true }, conVigente({ tieneCosto: false }));
    const { unmount } = render(<OrdenDetalle id="o1" />);

    const uno = await abrirEditar();
    await uno.item.findByPlaceholderText("Lo calcula el sistema");
    fireEvent.click(uno.form.getByRole("button", { name: "Guardar borrador" }));
    expect(await uno.item.findByText(/cargá el costo del repuesto/)).toBeInTheDocument();
    expect(postDePresupuesto(fetchMock)).toBeUndefined();
    unmount();

    // Tenía costo, pero al cambiarle el nombre el servidor no lo reconocería.
    stubApi({ ...SIN_COSTOS, bloqueado: true }, conVigente({ tieneCosto: true }));
    render(<OrdenDetalle id="o1" />);
    const dos = await abrirEditar();
    await dos.item.findByPlaceholderText("Lo calcula el sistema");
    fireEvent.change(dos.item.getByRole("textbox", { name: "Descripción" }), { target: { value: "Cámara" } });
    fireEvent.click(dos.form.getByRole("button", { name: "Guardar borrador" }));
    expect(await dos.item.findByText(/cargá el costo del repuesto/)).toBeInTheDocument();
  });

  it("sin montos regulados el precio que ya tenía queda como estaba", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(SIN_COSTOS, conVigente({ tieneCosto: true }));
    render(<OrdenDetalle id="o1" />);

    const { form } = await abrirEditar();
    expect(form.queryByText(/Falta sumar/)).not.toBeInTheDocument();
    fireEvent.click(form.getByRole("button", { name: "Guardar borrador" }));

    expect((await itemsMandados(fetchMock))[0]).toMatchObject({ descripcion: "Batería", monto: 40000 });
  });
});

describe("RepuestosReservados", () => {
  const base = { creadaEn: "2026-12-01T12:00:00Z", cerradaEn: null };

  it("muestra cada reserva con su LED y avisa si falta stock", () => {
    render(
      <RepuestosReservados
        reservas={[
          { id: "a", descripcion: "Pantalla", cantidad: 1, cantidadReservada: 1, estado: "reservada", faltante: false, ...base },
          { id: "b", descripcion: "Batería", cantidad: 3, cantidadReservada: 1, estado: "reservada", faltante: true, ...base },
          { id: "c", descripcion: "Flex", cantidad: 1, cantidadReservada: 1, estado: "consumida", faltante: false, ...base },
          { id: "d", descripcion: "Cámara", cantidad: 1, cantidadReservada: 0, estado: "liberada", faltante: true, ...base },
        ]}
      />,
    );

    const bloque = within(screen.getByRole("group", { name: "Repuestos reservados" }));
    expect(bloque.getByText("Reservada")).toHaveAttribute("data-estado", "reservada");
    expect(bloque.getByText("Falta stock: hay 1 de 3")).toHaveAttribute("data-estado", "faltante");
    expect(bloque.getByText("Consumida")).toHaveAttribute("data-estado", "consumida");
    // Una liberada ya no falta: LED gris aunque no se haya podido reservar.
    expect(bloque.getByText("Liberada")).toHaveAttribute("data-estado", "liberada");
    expect(bloque.getByText(/cargá la compra/)).toBeInTheDocument();
  });

  it("sin reservas no muestra nada", () => {
    const { container } = render(<RepuestosReservados reservas={[]} />);
    expect(container).toBeEmptyDOMElement();
  });
});

describe("AjustesDePrecio", () => {
  const obtenerToken = () => Promise.resolve("t");

  function stubAjustes(ajustes: AjustesDePresupuesto) {
    const fetchMock = vi.fn<(url: string, init?: RequestInit) => Promise<Response>>((_url, init) =>
      Promise.resolve(json(init?.method === "PUT" ? { ...ajustes, ...JSON.parse(String(init.body)) } : ajustes)),
    );
    vi.stubGlobal("fetch", fetchMock);
    return fetchMock;
  }

  it("quien puede bloquear cambia los valores y prende la regulación", async () => {
    const fetchMock = stubAjustes(AJUSTES);
    render(<AjustesDePrecio obtenerToken={obtenerToken} puedeBloquear />);

    const multiplicador = await screen.findByLabelText("Multiplicador de los repuestos");
    expect(multiplicador).toHaveValue("2");
    fireEvent.change(multiplicador, { target: { value: "2,5" } });
    fireEvent.change(screen.getByLabelText("Mano de obra base"), { target: { value: "25.000" } });
    fireEvent.click(screen.getByRole("checkbox", { name: /Regular yo los montos/ }));
    fireEvent.click(screen.getByRole("button", { name: "Guardar ajustes" }));

    expect(await screen.findByText("Ajustes guardados.")).toBeInTheDocument();
    const put = fetchMock.mock.calls.find(([, init]) => init?.method === "PUT");
    expect(JSON.parse(String(put![1]!.body))).toEqual({ multiplicadorRepuesto: 2.5, manoDeObraBase: 25000, bloqueado: true });
  });

  it("sin permiso de bloqueo no ofrece la regulación y no manda el bloqueo", async () => {
    const fetchMock = stubAjustes(AJUSTES);
    render(<AjustesDePrecio obtenerToken={obtenerToken} puedeBloquear={false} />);

    fireEvent.change(await screen.findByLabelText("Multiplicador de los repuestos"), { target: { value: "3" } });
    expect(screen.queryByRole("checkbox")).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Guardar ajustes" }));

    await screen.findByText("Ajustes guardados.");
    const put = fetchMock.mock.calls.find(([, init]) => init?.method === "PUT");
    expect(JSON.parse(String(put![1]!.body))).toEqual({ multiplicadorRepuesto: 3, manoDeObraBase: 20000 });
  });

  it("con los montos regulados, quien no puede bloquear los ve sin poder cambiarlos", async () => {
    stubAjustes({ ...AJUSTES, bloqueado: true });
    render(<AjustesDePrecio obtenerToken={obtenerToken} puedeBloquear={false} />);

    expect(await screen.findByLabelText("Multiplicador de los repuestos")).toBeDisabled();
    expect(screen.getByText(/estos ajustes están regulados/)).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Guardar ajustes" })).not.toBeInTheDocument();
  });

  it("sin ver costos no muestra el multiplicador ni lo manda, y deja cambiar la mano de obra", async () => {
    const fetchMock = stubAjustes({ ...AJUSTES, multiplicadorRepuesto: null });
    render(<AjustesDePrecio obtenerToken={obtenerToken} puedeBloquear={false} />);

    fireEvent.change(await screen.findByLabelText("Mano de obra base"), { target: { value: "30.000" } });
    expect(screen.queryByLabelText("Multiplicador de los repuestos")).not.toBeInTheDocument();
    expect(screen.queryByText(/×/)).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Guardar ajustes" }));

    await screen.findByText("Ajustes guardados.");
    const put = fetchMock.mock.calls.find(([, init]) => init?.method === "PUT");
    expect(JSON.parse(String(put![1]!.body))).toEqual({ manoDeObraBase: 30000 });
  });

  it("un multiplicador fuera de rango no se puede guardar", async () => {
    stubAjustes(AJUSTES);
    render(<AjustesDePrecio obtenerToken={obtenerToken} puedeBloquear />);

    fireEvent.change(await screen.findByLabelText("Multiplicador de los repuestos"), { target: { value: "0.5" } });
    expect(screen.getByRole("button", { name: "Guardar ajustes" })).toBeDisabled();
    expect(screen.getByText('Escribí un número de 1 a 10, como "1,5".')).toBeInTheDocument();
  });

  it("al volver a la pantalla, lo escrito sin guardar queda y lo demás se actualiza", async () => {
    stubAjustes(AJUSTES);
    const { irse, volver } = renderConservada(() => <AjustesDePrecio obtenerToken={obtenerToken} puedeBloquear />);
    fireEvent.change(await screen.findByLabelText("Multiplicador de los repuestos"), { target: { value: "3" } });
    irse();
    stubAjustes({ ...AJUSTES, manoDeObraBase: 30000 });
    volver();
    await waitFor(() => expect(screen.getByLabelText("Mano de obra base")).toHaveValue("30.000"));
    expect(screen.getByLabelText("Multiplicador de los repuestos")).toHaveValue("3");
  });

  it("sin poder cambiar la mano de obra ve la base como texto y guarda el multiplicador sin tocarla", async () => {
    const fetchMock = stubAjustes({ ...AJUSTES, puedeCambiarManoDeObra: false });
    render(<AjustesDePrecio obtenerToken={obtenerToken} puedeBloquear={false} />);

    fireEvent.change(await screen.findByLabelText("Multiplicador de los repuestos"), { target: { value: "3" } });
    expect(screen.queryByRole("textbox", { name: "Mano de obra base" })).not.toBeInTheDocument();
    expect(screen.getByRole("group", { name: "Mano de obra base" })).toHaveTextContent("La mano de obra la fija el Administrador.");
    fireEvent.click(screen.getByRole("button", { name: "Guardar ajustes" }));

    await screen.findByText("Ajustes guardados.");
    const put = fetchMock.mock.calls.find(([, init]) => init?.method === "PUT");
    expect(JSON.parse(String(put![1]!.body))).toEqual({ multiplicadorRepuesto: 3, manoDeObraBase: 20000 });
  });

  it("si no puede cambiar nada no ofrece guardar", async () => {
    stubAjustes({ ...AJUSTES, multiplicadorRepuesto: null, puedeCambiarManoDeObra: false });
    render(<AjustesDePrecio obtenerToken={obtenerToken} puedeBloquear={false} />);
    await screen.findByRole("group", { name: "Mano de obra base" });
    expect(screen.queryByRole("button", { name: "Guardar ajustes" })).not.toBeInTheDocument();
  });

  it("quien puede bloquear cambia la base aunque su rol no escriba la mano de obra", async () => {
    stubAjustes({ ...AJUSTES, bloqueado: true, puedeCambiarManoDeObra: false });
    render(<AjustesDePrecio obtenerToken={obtenerToken} puedeBloquear />);
    expect(await screen.findByLabelText("Mano de obra base")).toBeEnabled();
  });
});

describe("quién puede cambiar la mano de obra", () => {
  const obtenerToken = () => Promise.resolve("t");
  const MANO_DE_OBRA = "presupuestos.mano_de_obra";
  const rol = (id: string, nombre: string, permisos: string[], version = "1") => ({
    id,
    nombre,
    descripcion: `Rol ${nombre}`,
    esDeSistema: true,
    esAdministrador: nombre === "Administrador",
    permisos,
    cantidadUsuarios: 1,
    version,
  });
  const ROLES = [
    rol("a", "Administrador", ["presupuestos.gestionar", MANO_DE_OBRA]),
    rol("t", "Técnico", ["presupuestos.gestionar", MANO_DE_OBRA]),
    rol("r", "Recepción/Ventas", ["presupuestos.gestionar"]),
    rol("c", "Cadete", ["clientes.ver"]),
  ];

  /** Responde los ajustes, los roles (`roles()` en cada lectura) y el PUT del rol. */
  function stubRoles(roles: () => typeof ROLES = () => ROLES, put?: () => Response) {
    const fetchMock = vi.fn<(url: string, init?: RequestInit) => Promise<Response>>((url, init) => {
      if (init?.method === "PUT") {
        const id = url.split("/").at(-1);
        return Promise.resolve(put?.() ?? json({ ...roles().find((r) => r.id === id), ...JSON.parse(String(init.body)), version: "9" }));
      }
      if (url.endsWith("/api/v1/roles")) return Promise.resolve(json(roles()));
      return Promise.resolve(json({ ...AJUSTES, puedeCambiarManoDeObra: true }));
    });
    vi.stubGlobal("fetch", fetchMock);
    return fetchMock;
  }
  const puts = (fetchMock: ReturnType<typeof stubRoles>) => fetchMock.mock.calls.filter(([, init]) => init?.method === "PUT");
  const mostrar = () => render(<AjustesDePrecio obtenerToken={obtenerToken} puedeBloquear puedeEditarRoles />);
  const bloque = async () => within(await screen.findByRole("group", { name: "Quién puede cambiar la mano de obra" }));

  it("lista los roles que arman presupuestos, sin el Administrador, con su casilla", async () => {
    stubRoles();
    mostrar();
    const casillas = await bloque();
    expect(await casillas.findByRole("checkbox", { name: "Técnico" })).toBeChecked();
    expect(casillas.getByRole("checkbox", { name: "Recepción/Ventas" })).not.toBeChecked();
    expect(casillas.getAllByRole("checkbox")).toHaveLength(2);
  });

  it("guarda sobre el rol recién leído, sin pisar un permiso que cambió mientras tanto", async () => {
    let lecturas = 0;
    const cambiado = rol("t", "Técnico", ["presupuestos.gestionar", MANO_DE_OBRA, "clientes.crear"], "7");
    const fetchMock = stubRoles(() => (++lecturas === 1 ? ROLES : [cambiado]));
    mostrar();
    const casillas = await bloque();
    fireEvent.click(await casillas.findByRole("checkbox", { name: "Técnico" }));

    expect(await screen.findByText("Listo: Técnico no puede cambiar la mano de obra. Vale desde ahora.")).toBeInTheDocument();
    expect(puts(fetchMock)).toHaveLength(1);
    expect(puts(fetchMock)[0][0]).toMatch(/\/api\/v1\/roles\/t$/);
    expect(JSON.parse(String(puts(fetchMock)[0][1]!.body))).toEqual({
      nombre: "Técnico",
      descripcion: "Rol Técnico",
      permisos: ["presupuestos.gestionar", "clientes.crear"],
      version: "7",
    });
    expect(casillas.getByRole("checkbox", { name: "Técnico" })).not.toBeChecked();
  });

  it("si otro ya lo había dejado así, no lo manda de nuevo", async () => {
    let lecturas = 0;
    const fetchMock = stubRoles(() =>
      ++lecturas === 1 ? ROLES : [rol("r", "Recepción/Ventas", ["presupuestos.gestionar", MANO_DE_OBRA])],
    );
    mostrar();
    fireEvent.click(await (await bloque()).findByRole("checkbox", { name: "Recepción/Ventas" }));
    expect(await screen.findByText(/Recepción\/Ventas puede cambiar la mano de obra/)).toBeInTheDocument();
    expect(puts(fetchMock)).toHaveLength(0);
  });

  it("si se rechaza lo dice y la casilla vuelve a como está guardada", async () => {
    stubRoles(undefined, () => json({ codigo: "permiso_que_no_tenes", permiso: MANO_DE_OBRA }, 403));
    mostrar();
    const casillas = await bloque();
    fireEvent.click(await casillas.findByRole("checkbox", { name: "Recepción/Ventas" }));
    expect(await casillas.findByRole("alert")).toHaveTextContent('"Cambiar la mano de obra del presupuesto"');
    expect(casillas.getByRole("checkbox", { name: "Recepción/Ventas" })).not.toBeChecked();
  });

  it("no aparece para quien no edita roles ni con un servidor anterior", async () => {
    const fetchMock = stubRoles();
    render(<AjustesDePrecio obtenerToken={obtenerToken} puedeBloquear />);
    await screen.findByLabelText("Mano de obra base");
    expect(screen.queryByText("Quién puede cambiar la mano de obra")).not.toBeInTheDocument();
    cleanup();

    fetchMock.mockImplementation(() => Promise.resolve(json(AJUSTES)));
    mostrar();
    await screen.findByLabelText("Mano de obra base");
    expect(screen.queryByText("Quién puede cambiar la mano de obra")).not.toBeInTheDocument();
  });
});
