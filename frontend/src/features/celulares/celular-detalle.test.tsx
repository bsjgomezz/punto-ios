import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  // Referencia estable, como el `user` real del AuthProvider (los efectos dependen de [user]).
  return { getIdToken, user: { email: "a@b.com", getIdToken } };
});

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: vi.fn(), push: vi.fn() }),
  useSearchParams: () => new URLSearchParams(),
}));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user, signOut: vi.fn() }) }));

import { formatearMonto } from "@/features/reparaciones/api";
import type { CostosCelular } from "./api";
import { CelularDetalle } from "./celular-detalle";

const base = {
  id: "c1",
  marca: "Apple",
  modelo: "iPhone 13",
  almacenamiento: "128 GB",
  color: "Azul",
  estadoFisico: "muy_bueno",
  saludBateria: 87,
  imeiEnmascarado: "•••••••••••7518",
  defectos: "Rayón en el marco",
  accesorios: ["caja", "cable"],
  otrosAccesorios: "Funda de regalo",
  precioVenta: 450000 as number | null,
  estado: "borrador",
  estadosDisponibles: ["disponible", "archivado"],
  editable: true,
  fotos: [] as { id: string; creadoEn: string }[],
  creadoEn: "2026-11-29T12:00:00Z",
  costos: null as CostosCelular | null,
};

const costos: CostosCelular = {
  costoCompra: 400000,
  gastos: [
    { id: "g1", concepto: "Batería", monto: 25000, creadoEn: "2026-11-29T12:00:00Z" },
    { id: "g2", concepto: "Pantalla", monto: 60000, creadoEn: "2026-11-29T12:10:00Z" },
  ],
  totalGastos: 85000,
  costoTotal: 485000,
  gananciaEstimada: -35000,
  margenSobreCosto: -7.2,
  editables: true,
};

const VER_COSTOS = ["celulares.ver", "celulares.gestionar", "celulares.ver_costos"];

/** Monto como se lee en pantalla: el espacio duro de Intl queda como espacio común (así normaliza Testing Library). */
const pesos = (monto: number) => formatearMonto(monto).replace(/\s/g, " ");

const porcentaje = (valor: number) =>
  `${new Intl.NumberFormat("es-AR", { minimumFractionDigits: 1, maximumFractionDigits: 1 }).format(valor)} %`;

const fotos = (n: number) => Array.from({ length: n }, (_, i) => ({ id: `f${i + 1}`, creadoEn: "2026-11-29T12:00:00Z" }));

function me(permisos: string[]) {
  return { uid: "u", email: "a@b.com", emailVerificado: true, nombre: null, usuarioId: "id", rol: "Gestión", permisos };
}

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });
const pagina = (items: unknown[]) => ({ items, page: 1, pageSize: 50, totalCount: items.length, totalPages: 1 });

type Extra = (url: string, init?: RequestInit) => Response | undefined;

/** Responde /me, la ficha, su historial y las fotos; `extra` atiende primero (POST, PUT, DELETE…). */
function stubApi(permisos: string[], celular: typeof base, extra?: Extra, historial: unknown[] = []) {
  const fetchMock = vi.fn((url: string, init?: RequestInit) => {
    const propia = extra?.(url, init);
    if (propia) return Promise.resolve(propia);
    if (url.includes("/api/v1/me")) return Promise.resolve(json(me(permisos)));
    if (url.includes("/historial")) return Promise.resolve(json(pagina(historial)));
    // Cuerpo como texto: un Blob de jsdom no sirve como cuerpo de Response en todas las versiones de Node.
    if (url.includes("/fotos/")) return Promise.resolve(new Response("jpeg", { status: 200 }));
    return Promise.resolve(json(celular));
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

function stubMiniaturas() {
  // Las fotos usan URL.createObjectURL, que depende del entorno (Node/jsdom): se fija para el test.
  vi.spyOn(URL, "createObjectURL").mockReturnValue("blob:foto");
  vi.spyOn(URL, "revokeObjectURL").mockImplementation(() => {});
}

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
  vi.clearAllMocks();
});

describe("CelularDetalle", () => {
  it("muestra la ficha con el IMEI enmascarado y sin acciones para quien solo ve", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(["celulares.ver"], base);

    render(<CelularDetalle id="c1" />);

    expect(await screen.findByRole("heading", { name: "Apple iPhone 13 128 GB" })).toBeInTheDocument();
    expect(screen.getByLabelText("IMEI enmascarado")).toHaveTextContent("•••••••••••7518");
    expect(screen.getByText("Muy bueno")).toBeInTheDocument();
    expect(screen.getByText("87 %")).toBeInTheDocument();
    expect(screen.getByText("Caja, Cable, Funda de regalo")).toBeInTheDocument();
    expect(screen.getByText("0 de 6 fotos")).toBeInTheDocument();
    await waitFor(() => expect(screen.queryByRole("button", { name: "Ver IMEI" })).not.toBeInTheDocument());
    expect(screen.queryByRole("button", { name: "Editar datos" })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Publicar" })).not.toBeInTheDocument();
    expect(screen.queryByText("Agregar fotos")).not.toBeInTheDocument();
  });

  it("con celulares.ver_imei revela el IMEI completo y lo vuelve a ocultar", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(["celulares.ver", "celulares.ver_imei"], base, (url, init) =>
      init?.method === "POST" && url.endsWith("/api/v1/celulares/c1/imei") ? json({ imei: "490154203237518" }) : undefined,
    );
    render(<CelularDetalle id="c1" />);

    fireEvent.click(await screen.findByRole("button", { name: "Ver IMEI" }));

    expect(await screen.findByLabelText("IMEI completo")).toHaveTextContent("490154203237518");
    expect(fetchMock.mock.calls.some(([url, init]) => url.endsWith("/c1/imei") && init?.method === "POST")).toBe(true);
    fireEvent.click(screen.getByRole("button", { name: "Ocultar" }));
    expect(screen.getByLabelText("IMEI enmascarado")).toHaveTextContent("•••••••••••7518");
  });

  it("publicar sin fotos muestra el aviso del backend", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(["celulares.ver", "celulares.gestionar"], base, (url, init) =>
      init?.method === "POST" && url.endsWith("/estado")
        ? json({ title: "Cargá al menos una foto antes de publicarlo.", codigo: "faltan_fotos" }, 409)
        : undefined,
    );
    render(<CelularDetalle id="c1" />);

    expect(await screen.findByText("Para publicarlo hace falta al menos una foto.")).toBeInTheDocument();
    expect(await screen.findByRole("button", { name: "Archivar" })).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Publicar" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("Cargá al menos una foto antes de publicarlo.");
  });

  it("publicar manda el nuevo estado y avisa el resultado", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubMiniaturas();
    const conFoto = { ...base, fotos: fotos(1) };
    const fetchMock = stubApi(["celulares.ver", "celulares.gestionar"], conFoto, (url, init) =>
      init?.method === "POST" && url.endsWith("/estado")
        ? json({ ...conFoto, estado: "disponible", estadosDisponibles: ["oculto", "borrador"] })
        : undefined,
    );
    render(<CelularDetalle id="c1" />);

    fireEvent.click(await screen.findByRole("button", { name: "Publicar" }));

    expect(await screen.findByText("Estado actualizado: Disponible.")).toBeInTheDocument();
    const [, init] = fetchMock.mock.calls.find(([url, i]) => url.endsWith("/c1/estado") && i?.method === "POST")!;
    expect(JSON.parse(String(init!.body))).toEqual({ nuevoEstado: "disponible" });
  });

  it("un archivado no se edita y ofrece restaurarlo", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(["celulares.ver", "celulares.gestionar"], {
      ...base,
      estado: "archivado",
      estadosDisponibles: ["borrador"],
      editable: false,
    });
    render(<CelularDetalle id="c1" />);

    expect(await screen.findByText('Un celular en estado "Archivado" no se puede editar.')).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Restaurar" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Editar datos" })).not.toBeInTheDocument();
    expect(screen.queryByText("Agregar fotos")).not.toBeInTheDocument();
  });

  it("vendido o reservado no tienen cambios de estado manuales", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(["celulares.ver", "celulares.gestionar"], { ...base, estado: "vendido", estadosDisponibles: [], editable: false });
    render(<CelularDetalle id="c1" />);

    expect(await screen.findByText("Vendido: el estado lo maneja el sistema con las reservas y ventas.")).toBeInTheDocument();
    expect(await screen.findByText('Un celular en estado "Vendido" no se puede editar.')).toBeInTheDocument();
  });

  it("con 6 fotos no ofrece agregar más", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubMiniaturas();
    stubApi(["celulares.ver", "celulares.gestionar"], { ...base, fotos: fotos(6) });
    render(<CelularDetalle id="c1" />);

    expect(await screen.findByText("6 de 6 fotos · arrastrá para ordenarlas; la primera es la foto principal")).toBeInTheDocument();
    await screen.findByRole("button", { name: "Quitar la foto 1" }); // el perfil ya cargó: puede gestionar
    expect(screen.queryByText("Agregar fotos")).not.toBeInTheDocument();
    expect(await screen.findByRole("img", { name: "Portada del celular" })).toBeInTheDocument();
  });

  it("si el backend rechaza la foto por el límite muestra su mensaje", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubMiniaturas();
    stubApi(["celulares.ver", "celulares.gestionar"], { ...base, fotos: fotos(5) }, (url, init) =>
      init?.method === "POST" && url.endsWith("/c1/fotos")
        ? json({ title: "Cada celular admite hasta 6 fotos.", codigo: "maximo_fotos" }, 409)
        : undefined,
    );
    const { container } = render(<CelularDetalle id="c1" />);
    await screen.findByText("5 de 6 fotos · arrastrá para ordenarlas; la primera es la foto principal");
    await screen.findByText("Agregar fotos");

    const entrada = container.querySelector<HTMLInputElement>('input[type="file"]')!;
    fireEvent.change(entrada, { target: { files: [new File(["x"], "a.jpg", { type: "image/jpeg" })] } });

    expect(await screen.findByRole("alert")).toHaveTextContent("Cada celular admite hasta 6 fotos.");
  });

  it("quitar una foto pide confirmación y llama al DELETE", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubMiniaturas();
    const fetchMock = stubApi(["celulares.ver", "celulares.gestionar"], { ...base, fotos: fotos(2) }, (url, init) =>
      init?.method === "DELETE" ? new Response(null, { status: 204 }) : undefined,
    );
    render(<CelularDetalle id="c1" />);

    fireEvent.click(await screen.findByRole("button", { name: "Quitar la foto 2" }));
    fireEvent.click(screen.getByRole("button", { name: "Sí, quitar" }));

    await waitFor(() =>
      expect(fetchMock.mock.calls.some(([url, init]) => init?.method === "DELETE" && url.endsWith("/c1/fotos/f2"))).toBe(true),
    );
  });

  it("editar deja el IMEI como está si no se escribe uno nuevo y muestra el bloqueo del backend", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(["celulares.ver", "celulares.gestionar"], base, (url, init) =>
      init?.method === "PUT"
        ? json({ title: 'Un celular en estado "Vendido" no se puede editar.', codigo: "celular_no_editable" }, 409)
        : undefined,
    );
    render(<CelularDetalle id="c1" />);

    fireEvent.click(await screen.findByRole("button", { name: "Editar datos" }));
    const form = screen.getByRole("form", { name: "Editar celular" });
    expect(within(form).getByLabelText("IMEI nuevo (opcional)")).toHaveAttribute("placeholder", "Sin cambios (termina en 7518)");
    expect(within(form).getByRole("checkbox", { name: "Caja" })).toBeChecked();
    fireEvent.change(within(form).getByLabelText("Modelo"), { target: { value: "iPhone 13 Pro" } });
    fireEvent.click(within(form).getByRole("button", { name: "Guardar cambios" }));

    expect(await within(form).findByRole("alert")).toHaveTextContent('Un celular en estado "Vendido" no se puede editar.');
    const [, init] = fetchMock.mock.calls.find(([, i]) => i?.method === "PUT")!;
    const cuerpo = JSON.parse(String(init!.body));
    expect(cuerpo).toMatchObject({ modelo: "iPhone 13 Pro", actualizarImei: false, accesorios: ["caja", "cable"] });
    expect(cuerpo.imei).toBeUndefined();
  });

  it("el historial muestra los cambios de estado y de datos con nombres legibles", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(["celulares.ver"], base, undefined, [
      {
        id: "h2",
        accion: "estado_cambiado",
        usuarioId: "u1",
        usuario: "Laura",
        fecha: "2026-11-29T13:00:00Z",
        cambios: [{ campo: "estado", anterior: "borrador", nuevo: "disponible" }],
      },
      {
        id: "h1",
        accion: "editado",
        usuarioId: "u1",
        usuario: "Laura",
        fecha: "2026-11-29T12:30:00Z",
        cambios: [{ campo: "estado_fisico", anterior: "bueno", nuevo: "muy_bueno" }],
      },
    ]);
    render(<CelularDetalle id="c1" />);

    const historial = await screen.findByRole("region", { name: "Historial del celular" });
    expect(within(historial).getByText("Estado: Borrador → Disponible")).toBeInTheDocument();
    expect(within(historial).getByText("Datos editados")).toBeInTheDocument();
    expect(within(historial).getByText("Bueno")).toBeInTheDocument();
    expect(within(historial).getByText("Muy bueno")).toBeInTheDocument();
  });

  it("muestra el precio de venta y sin celulares.ver_costos no muestra la sección de costos", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(["celulares.ver", "celulares.gestionar"], base);
    render(<CelularDetalle id="c1" />);

    expect(await screen.findByText(pesos(450000))).toBeInTheDocument();
    await screen.findByRole("button", { name: "Editar datos" }); // el perfil ya cargó
    expect(screen.queryByRole("region", { name: "Costos y ganancia" })).not.toBeInTheDocument();
    expect(screen.queryByText("Costo de compra")).not.toBeInTheDocument();
  });

  it("con celulares.ver_costos muestra costo, gastos y totales, y la ganancia negativa como advertencia", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(VER_COSTOS, { ...base, costos });
    render(<CelularDetalle id="c1" />);

    const seccion = await screen.findByRole("region", { name: "Costos y ganancia" });
    expect(within(seccion).getByText(pesos(400000))).toBeInTheDocument();
    const gastos = within(seccion).getByRole("list", { name: "Gastos de reacondicionamiento" });
    expect(within(gastos).getAllByRole("listitem").map((li) => li.textContent)).toEqual([
      expect.stringContaining(`Batería — ${formatearMonto(25000)}`),
      expect.stringContaining(`Pantalla — ${formatearMonto(60000)}`),
    ]);
    const totales = within(seccion).getByLabelText("Totales");
    expect(within(totales).getByText(pesos(85000))).toBeInTheDocument();
    expect(within(totales).getByText(pesos(485000))).toBeInTheDocument();
    const ganancia = within(seccion).getByText(pesos(-35000));
    expect(ganancia.closest("dd")).toHaveClass("ganancia-negativa");
    expect(within(totales).getByText(porcentaje(-7.2))).toHaveClass("ganancia-negativa");
  });

  it("sin precio de venta la ganancia queda sin calcular y explica qué falta", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(VER_COSTOS, {
      ...base,
      precioVenta: null,
      costos: { ...costos, gananciaEstimada: null, margenSobreCosto: null },
    });
    render(<CelularDetalle id="c1" />);

    const seccion = await screen.findByRole("region", { name: "Costos y ganancia" });
    expect(within(seccion).getByText("Falta el precio de venta.")).toBeInTheDocument();
    expect(screen.getByText("Sin precio")).toBeInTheDocument();
  });

  it("con ver_costos pero sin gestionar ve los costos y no los edita", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(["celulares.ver", "celulares.ver_costos"], { ...base, costos });
    render(<CelularDetalle id="c1" />);

    const seccion = await screen.findByRole("region", { name: "Costos y ganancia" });
    expect(within(seccion).getByText(pesos(400000))).toBeInTheDocument();
    expect(within(seccion).queryByRole("button", { name: "Editar costo" })).not.toBeInTheDocument();
    expect(within(seccion).queryByRole("form", { name: "Agregar gasto" })).not.toBeInTheDocument();
    expect(within(seccion).queryByRole("button", { name: "Quitar el gasto Batería" })).not.toBeInTheDocument();
  });

  it("agregar un gasto manda concepto y monto y vuelve a leer la ficha", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(VER_COSTOS, { ...base, costos }, (url, init) =>
      init?.method === "POST" && url.endsWith("/c1/gastos") ? json(costos) : undefined,
    );
    render(<CelularDetalle id="c1" />);

    const form = await screen.findByRole("form", { name: "Agregar gasto" });
    fireEvent.submit(form);
    expect(await screen.findByRole("alert")).toHaveTextContent("Escribí el concepto del gasto.");

    fireEvent.change(within(form).getByLabelText("Concepto"), { target: { value: "  Cambio de batería " } });
    fireEvent.change(within(form).getByLabelText("Monto"), { target: { value: "25.000,5" } });
    const lecturas = () => fetchMock.mock.calls.filter(([url, i]) => url.endsWith("/api/v1/celulares/c1") && i?.method === "GET").length;
    const antes = lecturas();
    fireEvent.submit(form);

    await waitFor(() => expect(lecturas()).toBeGreaterThan(antes));
    const [, init] = fetchMock.mock.calls.find(([url, i]) => url.endsWith("/c1/gastos") && i?.method === "POST")!;
    expect(JSON.parse(String(init!.body))).toEqual({ concepto: "Cambio de batería", monto: 25000.5 });
  });

  it("quitar un gasto pide confirmación y llama al DELETE", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(VER_COSTOS, { ...base, costos }, (url, init) =>
      init?.method === "DELETE" ? new Response(null, { status: 204 }) : undefined,
    );
    render(<CelularDetalle id="c1" />);

    fireEvent.click(await screen.findByRole("button", { name: "Quitar el gasto Pantalla" }));
    fireEvent.click(screen.getByRole("button", { name: "Sí, quitar" }));

    await waitFor(() =>
      expect(fetchMock.mock.calls.some(([url, init]) => init?.method === "DELETE" && url.endsWith("/c1/gastos/g2"))).toBe(true),
    );
  });

  it("editar el costo de compra lo manda por su propio endpoint", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(VER_COSTOS, { ...base, costos }, (url, init) =>
      init?.method === "PUT" && url.endsWith("/c1/costo") ? json(costos) : undefined,
    );
    render(<CelularDetalle id="c1" />);

    fireEvent.click(await screen.findByRole("button", { name: "Editar costo" }));
    const form = screen.getByRole("form", { name: "Editar costo de compra" });
    expect(within(form).getByLabelText("Costo de compra")).toHaveValue("400.000");
    fireEvent.change(within(form).getByLabelText("Costo de compra"), { target: { value: "380000" } });
    fireEvent.submit(form);

    await waitFor(() => expect(fetchMock.mock.calls.some(([url, i]) => url.endsWith("/c1/costo") && i?.method === "PUT")).toBe(true));
    const [, init] = fetchMock.mock.calls.find(([url, i]) => url.endsWith("/c1/costo") && i?.method === "PUT")!;
    expect(JSON.parse(String(init!.body))).toEqual({ costoCompra: 380000 });
  });

  it("un vendido muestra los costos sin permitir cambiarlos", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(VER_COSTOS, {
      ...base,
      estado: "vendido",
      estadosDisponibles: [],
      editable: false,
      costos: { ...costos, editables: false },
    });
    render(<CelularDetalle id="c1" />);

    const seccion = await screen.findByRole("region", { name: "Costos y ganancia" });
    expect(await within(seccion).findByText('Un celular en estado "Vendido" no admite cambios de costo ni de gastos.')).toBeInTheDocument();
    expect(within(seccion).queryByRole("form", { name: "Agregar gasto" })).not.toBeInTheDocument();
    expect(within(seccion).queryByRole("button", { name: "Editar costo" })).not.toBeInTheDocument();
  });

  it("publicar sin precio de venta explica qué falta", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubMiniaturas();
    stubApi(["celulares.ver", "celulares.gestionar", "precios.definir"], { ...base, precioVenta: null, fotos: fotos(1) }, (url, init) =>
      init?.method === "POST" && url.endsWith("/estado")
        ? json({ title: "Cargá el precio de venta antes de publicarlo.", codigo: "celular_sin_precio" }, 409)
        : undefined,
    );
    render(<CelularDetalle id="c1" />);

    expect(await screen.findByText("Para publicarlo hace falta el precio de venta.")).toBeInTheDocument();
    fireEvent.click(await screen.findByRole("button", { name: "Publicar" }));

    expect(await screen.findByRole("alert")).toHaveTextContent(
      'Falta el precio de venta: tocá "Editar datos", cargá el precio y después publicalo.',
    );
  });

  it("editar manda el precio de venta y valida que sea mayor a cero", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(["celulares.ver", "celulares.gestionar", "precios.definir"], base, (url, init) =>
      init?.method === "PUT" ? json({ ...base, precioVenta: 470000.5 }) : undefined,
    );
    render(<CelularDetalle id="c1" />);

    fireEvent.click(await screen.findByRole("button", { name: "Editar datos" }));
    const form = screen.getByRole("form", { name: "Editar celular" });
    const precio = within(form).getByLabelText("Precio de venta");
    expect(precio).toHaveValue("450.000");
    fireEvent.change(precio, { target: { value: "0" } });
    fireEvent.submit(form);
    expect(await within(form).findByRole("alert")).toHaveTextContent("El precio de venta tiene que ser mayor a cero");
    expect(fetchMock.mock.calls.some(([, i]) => i?.method === "PUT")).toBe(false);

    fireEvent.change(precio, { target: { value: "470.000,5" } });
    fireEvent.submit(form);

    await waitFor(() => expect(fetchMock.mock.calls.some(([, i]) => i?.method === "PUT")).toBe(true));
    const [, init] = fetchMock.mock.calls.find(([, i]) => i?.method === "PUT")!;
    expect(JSON.parse(String(init!.body))).toMatchObject({ precioVenta: 470000.5, actualizarImei: false });
  });

  it("sin permiso de precios, uno sin precio avisa que falta que Gestión lo ponga", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubMiniaturas();
    stubApi(["celulares.ver", "celulares.gestionar"], { ...base, precioVenta: null, fotos: fotos(1) }, (url, init) =>
      init?.method === "POST" && url.endsWith("/estado")
        ? json({ title: "Cargá el precio de venta antes de publicarlo.", codigo: "celular_sin_precio" }, 409)
        : undefined,
    );
    render(<CelularDetalle id="c1" />);

    expect(await screen.findByText("Falta que Gestión ponga el precio.")).toBeInTheDocument();
    expect(screen.getByText("Para publicarlo falta que Gestión ponga el precio.")).toBeInTheDocument();
    fireEvent.click(await screen.findByRole("button", { name: "Publicar" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("Falta que Gestión ponga el precio. Después lo vas a poder publicar.");
  });

  it("sin permiso de precios edita todo menos el precio, que se lee", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(["celulares.ver", "celulares.gestionar"], base, (url, init) =>
      init?.method === "PUT" ? json(base) : undefined,
    );
    render(<CelularDetalle id="c1" />);

    fireEvent.click(await screen.findByRole("button", { name: "Editar datos" }));
    const form = screen.getByRole("form", { name: "Editar celular" });
    expect(within(form).getByRole("group", { name: "Precio de venta" })).toHaveTextContent(`${pesos(450000)}El precio lo cambia Gestión.`);
    expect(within(form).queryByLabelText("Precio de venta", { selector: "input" })).not.toBeInTheDocument();
    fireEvent.change(within(form).getByLabelText("Color (opcional)"), { target: { value: "Verde" } });
    fireEvent.submit(form);

    await waitFor(() => expect(fetchMock.mock.calls.some(([, i]) => i?.method === "PUT")).toBe(true));
    const [, init] = fetchMock.mock.calls.find(([, i]) => i?.method === "PUT")!;
    // Va el que se ve: un servidor anterior borraría uno que no viene.
    expect(JSON.parse(String(init!.body))).toMatchObject({ color: "Verde", precioVenta: 450000 });
  });

  it("si Gestión cambió el precio mientras tanto, guarda lo demás y deja el nuevo", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const respuestas = [
      () => json({ title: "El precio lo cambia Gestión.", codigo: "precio_no_permitido", precio: 480000 }, 403),
      () => json({ ...base, precioVenta: 480000 }),
    ];
    const fetchMock = stubApi(["celulares.ver", "celulares.gestionar"], base, (url, init) =>
      init?.method === "PUT" ? respuestas.shift()!() : undefined,
    );
    render(<CelularDetalle id="c1" />);

    fireEvent.click(await screen.findByRole("button", { name: "Editar datos" }));
    fireEvent.submit(screen.getByRole("form", { name: "Editar celular" }));
    expect(await screen.findByText("Cambios guardados: Apple iPhone 13.")).toBeInTheDocument();
    const puts = fetchMock.mock.calls.filter(([, i]) => i?.method === "PUT").map(([, i]) => JSON.parse(String(i!.body)));
    expect(puts).toHaveLength(2);
    expect(puts[1]).not.toHaveProperty("precioVenta");
  });

  it("el historial muestra el precio y los gastos en pesos", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(VER_COSTOS, { ...base, costos }, undefined, [
      {
        id: "h2",
        accion: "gasto_agregado",
        usuarioId: "u1",
        usuario: "Laura",
        fecha: "2026-11-29T13:00:00Z",
        cambios: [
          { campo: "concepto", anterior: null, nuevo: "Batería" },
          { campo: "monto", anterior: null, nuevo: "25000.00" },
        ],
      },
      {
        id: "h1",
        accion: "editado",
        usuarioId: "u1",
        usuario: "Laura",
        fecha: "2026-11-29T12:30:00Z",
        cambios: [{ campo: "precio_venta", anterior: "450000.00", nuevo: "470000.50" }],
      },
    ]);
    render(<CelularDetalle id="c1" />);

    const historial = await screen.findByRole("region", { name: "Historial del celular" });
    expect(within(historial).getByText("Gasto agregado")).toBeInTheDocument();
    expect(within(historial).getByText(`Batería — ${pesos(25000)}`)).toBeInTheDocument();
    expect(within(historial).getByText("Precio de venta:")).toBeInTheDocument();
    expect(within(historial).getByText(pesos(470000.5))).toBeInTheDocument();
  });

  it("el historial nombra la ganancia recalculada con sus montos", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(VER_COSTOS, { ...base, costos }, undefined, [
      {
        id: "h1",
        accion: "ganancia_recalculada",
        usuarioId: "u1",
        usuario: "Laura",
        fecha: "2026-12-22T13:00:00Z",
        cambios: [
          { campo: "costo_total", anterior: null, nuevo: "920000.50" },
          { campo: "ganancia", anterior: null, nuevo: "-40000.50" },
        ],
      },
    ]);
    render(<CelularDetalle id="c1" />);

    const historial = await screen.findByRole("region", { name: "Historial del celular" });
    expect(within(historial).getByText("Ganancia recalculada")).toBeInTheDocument();
    expect(historial).toHaveTextContent(`Costo total: vacío → ${pesos(920000.5)}`);
    expect(historial).toHaveTextContent(`Ganancia: vacío → ${pesos(-40000.5)}`);
  });

  describe("orden de las fotos", () => {
    const GESTIONAR = ["celulares.ver", "celulares.gestionar"];

    /** Casilleros de la galería en el orden en que se ven. */
    const casilleros = (container: HTMLElement) => Array.from(container.querySelectorAll<HTMLElement>(".foto-casillero"));

    /** Cuerpo del PUT de orden que se mandó (el último). */
    function ordenMandado(fetchMock: ReturnType<typeof stubApi>) {
      const llamada = fetchMock.mock.calls.filter(([url, init]) => init?.method === "PUT" && url.endsWith("/c1/fotos/orden")).at(-1);
      return llamada ? JSON.parse(String(llamada[1]!.body)) : undefined;
    }

    /** Quita la foto que está primera y devuelve el id que se mandó a borrar: así se sabe cuál quedó como principal. */
    async function idDeLaPrimera(container: HTMLElement, fetchMock: ReturnType<typeof stubApi>) {
      fireEvent.click(within(casilleros(container)[0]).getByRole("button", { name: "Quitar la foto 1" }));
      fireEvent.click(within(casilleros(container)[0]).getByRole("button", { name: "Sí, quitar" }));
      await waitFor(() => expect(fetchMock.mock.calls.some(([, init]) => init?.method === "DELETE")).toBe(true));
      const [url] = fetchMock.mock.calls.find(([, init]) => init?.method === "DELETE")!;
      return url.split("/").at(-1);
    }

    it("el rótulo Foto principal va solo en la primera y quien solo ve no puede ordenar", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubMiniaturas();
      stubApi(["celulares.ver"], { ...base, fotos: fotos(3) });
      const { container } = render(<CelularDetalle id="c1" />);

      expect(await screen.findByText("3 de 6 fotos · la primera es la foto principal")).toBeInTheDocument();
      expect(screen.getAllByText("Foto principal")).toHaveLength(1);
      const [primero, ...resto] = casilleros(container);
      expect(within(primero).getByText("Foto principal")).toBeInTheDocument();
      expect(primero).toHaveClass("foto-casillero-principal");
      for (const casillero of resto) {
        expect(within(casillero).queryByText("Foto principal")).not.toBeInTheDocument();
        expect(casillero).not.toHaveClass("foto-casillero-principal");
      }
      expect(screen.queryByRole("button", { name: /Hacer principal/ })).not.toBeInTheDocument();
      expect(primero).not.toHaveAttribute("data-ordenable");
    });

    it("con gestionar pero la ficha no editable muestra el orden sin poder cambiarlo", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubMiniaturas();
      stubApi(GESTIONAR, { ...base, estado: "vendido", estadosDisponibles: [], editable: false, fotos: fotos(3) });
      const { container } = render(<CelularDetalle id="c1" />);

      expect(await screen.findByText("3 de 6 fotos · la primera es la foto principal")).toBeInTheDocument();
      await screen.findByText('Un celular en estado "Vendido" no se puede editar.'); // el perfil ya cargó
      expect(screen.getAllByText("Foto principal")).toHaveLength(1);
      expect(screen.queryByRole("button", { name: /Hacer principal/ })).not.toBeInTheDocument();
      expect(casilleros(container)[0]).not.toHaveAttribute("data-ordenable");
    });

    it("Hacer principal manda el orden nuevo y la foto queda primera con el rótulo", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubMiniaturas();
      const celular = { ...base, fotos: fotos(3) };
      const fetchMock = stubApi(GESTIONAR, celular, (url, init) => {
        if (init?.method === "PUT" && url.endsWith("/c1/fotos/orden")) {
          const { fotoIds } = JSON.parse(String(init.body)) as { fotoIds: string[] };
          celular.fotos = fotoIds.map((id) => ({ id, creadoEn: "2026-11-29T12:00:00Z" }));
          return json(celular.fotos);
        }
        return init?.method === "DELETE" ? new Response(null, { status: 204 }) : undefined;
      });
      const { container } = render(<CelularDetalle id="c1" />);

      expect(await screen.findByText("3 de 6 fotos · arrastrá para ordenarlas; la primera es la foto principal")).toBeInTheDocument();
      expect(screen.queryByRole("button", { name: "Hacer principal la foto 1" })).not.toBeInTheDocument();
      fireEvent.click(await screen.findByRole("button", { name: "Hacer principal la foto 3" }));

      await waitFor(() => expect(ordenMandado(fetchMock)).toEqual({ fotoIds: ["f3", "f1", "f2"] }));
      await waitFor(() => expect(screen.queryByRole("button", { name: "Hacer principal la foto 3" })).not.toHaveAttribute("disabled"));
      expect(screen.getAllByText("Foto principal")).toHaveLength(1);
      expect(within(casilleros(container)[0]).getByText("Foto principal")).toBeInTheDocument();
      expect(await idDeLaPrimera(container, fetchMock)).toBe("f3");
    });

    it("si el backend rechaza el orden vuelve al anterior y muestra el error", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubMiniaturas();
      const fetchMock = stubApi(GESTIONAR, { ...base, fotos: fotos(2) }, (url, init) => {
        if (init?.method === "PUT" && url.endsWith("/c1/fotos/orden")) {
          return json({ title: "El orden tiene que incluir todas las fotos del celular.", codigo: "orden_de_fotos_invalido" }, 400);
        }
        return init?.method === "DELETE" ? new Response(null, { status: 204 }) : undefined;
      });
      const { container } = render(<CelularDetalle id="c1" />);

      fireEvent.click(await screen.findByRole("button", { name: "Hacer principal la foto 2" }));

      expect(await screen.findByRole("alert")).toHaveTextContent("El orden tiene que incluir todas las fotos del celular.");
      expect(ordenMandado(fetchMock)).toEqual({ fotoIds: ["f2", "f1"] });
      expect(await screen.findByRole("button", { name: "Hacer principal la foto 2" })).not.toHaveAttribute("disabled");
      expect(await idDeLaPrimera(container, fetchMock)).toBe("f1");
    });

    it("arrastrar una foto muestra dónde cae y al soltar guarda el orden", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubMiniaturas();
      // jsdom no calcula posiciones: cada casillero mide 90 px y van en fila, uno cada 100 px.
      vi.spyOn(HTMLElement.prototype, "getBoundingClientRect").mockImplementation(function (this: HTMLElement) {
        const indice = this.parentElement ? Array.from(this.parentElement.children).indexOf(this) : 0;
        return { left: indice * 100, top: 0, width: 90, height: 90, right: indice * 100 + 90, bottom: 90, x: indice * 100, y: 0 } as DOMRect;
      });
      const celular = { ...base, fotos: fotos(3) };
      const fetchMock = stubApi(GESTIONAR, celular, (url, init) => {
        if (init?.method === "PUT" && url.endsWith("/c1/fotos/orden")) {
          const { fotoIds } = JSON.parse(String(init.body)) as { fotoIds: string[] };
          celular.fotos = fotoIds.map((id) => ({ id, creadoEn: "2026-11-29T12:00:00Z" }));
          return json(celular.fotos);
        }
        return undefined;
      });
      const { container } = render(<CelularDetalle id="c1" />);
      await screen.findByRole("button", { name: "Hacer principal la foto 2" }); // el perfil ya cargó: puede ordenar
      const primera = casilleros(container)[0];
      expect(primera).toHaveAttribute("data-ordenable", "true");

      fireEvent.pointerDown(primera, { pointerId: 7, pointerType: "touch", clientX: 45, clientY: 45 });
      fireEvent.pointerMove(window, { pointerId: 7, pointerType: "touch", clientX: 48, clientY: 45 });
      expect(container.querySelector(".foto-arrastrada")).toBeNull(); // menos que el umbral: todavía es un toque

      fireEvent.pointerMove(window, { pointerId: 7, pointerType: "touch", clientX: 240, clientY: 50 });
      const durante = casilleros(container);
      expect(durante[2]).toHaveClass("foto-arrastrada");
      expect(container.querySelectorAll(".foto-arrastrada")).toHaveLength(1);
      expect(ordenMandado(fetchMock)).toBeUndefined();

      fireEvent.pointerUp(window, { pointerId: 7, pointerType: "touch", clientX: 240, clientY: 50 });

      await waitFor(() => expect(ordenMandado(fetchMock)).toEqual({ fotoIds: ["f2", "f3", "f1"] }));
      expect(container.querySelector(".foto-arrastrada")).toBeNull();
    });

    it("soltar sin moverse o cancelar el arrastre no guarda nada", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubMiniaturas();
      vi.spyOn(HTMLElement.prototype, "getBoundingClientRect").mockImplementation(function (this: HTMLElement) {
        const indice = this.parentElement ? Array.from(this.parentElement.children).indexOf(this) : 0;
        return { left: indice * 100, top: 0, width: 90, height: 90, right: indice * 100 + 90, bottom: 90, x: indice * 100, y: 0 } as DOMRect;
      });
      const fetchMock = stubApi(GESTIONAR, { ...base, fotos: fotos(2) });
      const { container } = render(<CelularDetalle id="c1" />);
      await screen.findByRole("button", { name: "Hacer principal la foto 2" });

      fireEvent.pointerDown(casilleros(container)[0], { pointerId: 1, pointerType: "mouse", button: 0, clientX: 45, clientY: 45 });
      fireEvent.pointerUp(window, { pointerId: 1, pointerType: "mouse", clientX: 45, clientY: 45 });
      fireEvent.pointerDown(casilleros(container)[0], { pointerId: 2, pointerType: "mouse", button: 0, clientX: 45, clientY: 45 });
      fireEvent.pointerMove(window, { pointerId: 2, pointerType: "mouse", clientX: 145, clientY: 45 });
      expect(casilleros(container)[1]).toHaveClass("foto-arrastrada");
      fireEvent.pointerCancel(window, { pointerId: 2, pointerType: "mouse", clientX: 145, clientY: 45 });

      expect(container.querySelector(".foto-arrastrada")).toBeNull();
      expect(ordenMandado(fetchMock)).toBeUndefined();
    });

    it("el historial nombra el reordenamiento de fotos", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubApi(["celulares.ver"], base, undefined, [
        {
          id: "h1",
          accion: "fotos_reordenadas",
          usuarioId: "u1",
          usuario: "Laura",
          fecha: "2026-11-29T13:00:00Z",
          cambios: [{ campo: "orden", anterior: "f1,f2", nuevo: "f2,f1" }],
        },
      ]);
      render(<CelularDetalle id="c1" />);

      const historial = await screen.findByRole("region", { name: "Historial del celular" });
      expect(within(historial).getByText("Fotos reordenadas")).toBeInTheDocument();
      expect(within(historial).queryByText("f2,f1")).not.toBeInTheDocument();
    });
  });
});
