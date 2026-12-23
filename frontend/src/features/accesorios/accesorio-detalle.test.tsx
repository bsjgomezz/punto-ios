import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  // Referencia estable, como el `user` real del AuthProvider (los efectos dependen de [user]).
  return { getIdToken, user: { email: "a@b.com", getIdToken } };
});

vi.mock("next/navigation", () => ({ useRouter: () => ({ replace: vi.fn(), push: vi.fn() }) }));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user, signOut: vi.fn() }) }));

import { formatearMonto } from "@/features/reparaciones/api";
import type { Producto, Variante } from "./api";
import { AccesorioDetalle } from "./accesorio-detalle";

const negro: Variante = {
  id: "v1",
  nombre: "iPhone 15 · Negro",
  sku: "ACC-000001",
  precio: 15000,
  costo: null,
  stockActual: 5,
  stockMinimo: 2,
  activa: true,
  stockBajo: false,
};

const lila: Variante = { ...negro, id: "v2", nombre: "iPhone 15 · Lila", sku: "ACC-000002", stockActual: 1, stockBajo: true };

const base: Producto = {
  id: "p1",
  tipo: "funda",
  tipoNombre: "Funda",
  nombre: "Funda de silicona MagSafe",
  marca: "Apple",
  descripcion: "Silicona suave al tacto.",
  modelosCompatibles: [],
  estado: "borrador",
  fotos: [],
  variantes: [negro, lila],
  creadoEn: "2026-12-01T12:00:00Z",
};

const VER = ["accesorios.ver"];
/** Como Recepción/Ventas: edita y mueve stock, sin precios, costos ni stock mínimo. */
const SIN_PRECIOS = ["accesorios.ver", "accesorios.gestionar", "accesorios.stock"];
const GESTION = [...SIN_PRECIOS, "precios.definir"];
// Como Administrador o Gestión: además, costos y stock mínimo.
const COSTOS = [...GESTION, "accesorios.ver_costos", "accesorios.stock_minimo"];

const pesos = (monto: number) => formatearMonto(monto).replace(/\s/g, " ");

function me(permisos: string[]) {
  return { uid: "u", email: "a@b.com", emailVerificado: true, nombre: null, usuarioId: "id", rol: "Gestión", permisos };
}

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });
const pagina = (items: unknown[], page = 1, totalPages = 1) => ({ items, page, pageSize: 20, totalCount: items.length, totalPages });

type Extra = (url: string, init?: RequestInit) => Response | undefined;

/** Responde /me, la ficha, los movimientos y las fotos; `extra` atiende primero (POST, PUT…). */
function stubApi(permisos: string[], producto: Producto, extra?: Extra) {
  const fetchMock = vi.fn((url: string, init?: RequestInit) => {
    const propia = extra?.(url, init);
    if (propia) return Promise.resolve(propia);
    if (url.includes("/api/v1/me")) return Promise.resolve(json(me(permisos)));
    if (url.includes("/movimientos")) return Promise.resolve(json(pagina([])));
    if (url.includes("/fotos/")) return Promise.resolve(new Response("jpeg", { status: 200 }));
    return Promise.resolve(json(producto));
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

const llamadas = (fetchMock: ReturnType<typeof stubApi>, metodo: string) =>
  fetchMock.mock.calls.filter(([, init]) => (init?.method ?? "GET") === metodo);

const cuerpo = (llamada: [string, RequestInit?]) => JSON.parse(String(llamada[1]!.body)) as Record<string, unknown>;

/** GETs de la ficha (sin /me, fotos ni movimientos). */
const getsDeFicha = (fetchMock: ReturnType<typeof stubApi>) =>
  llamadas(fetchMock, "GET").filter(([url]) => /\/api\/v1\/accesorios\/p1$/.test(url));

async function filaDe(nombre: string) {
  // El encabezado de la fila lleva el nombre y, debajo, el SKU.
  const fila = (await screen.findByRole("rowheader", { name: (n) => n.startsWith(nombre) })).closest("tr");
  return fila as HTMLTableRowElement;
}

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
  vi.clearAllMocks();
});

describe("AccesorioDetalle", () => {
  it("muestra las unidades reservadas en pedidos junto al stock", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const sinStock: Variante = { ...negro, id: "v3", nombre: "iPhone 15 · Rojo", sku: "ACC-000003", stockActual: 0, stockBajo: true };
    stubApi(VER, {
      ...base,
      variantes: [
        { ...negro, stockReservado: 3, disponible: 2 },
        { ...lila, stockReservado: 1, disponible: 0 },
        sinStock,
      ],
    });

    render(<AccesorioDetalle id="p1" />);

    const filaNegro = await filaDe("iPhone 15 · Negro");
    expect(filaNegro).toHaveTextContent("5 (3 reservadas)");
    const filaLila = await filaDe("iPhone 15 · Lila");
    expect(filaLila).toHaveTextContent("(1 reservada)");
    expect(within(filaLila).getByText("Bajo")).toBeInTheDocument();
    // Una respuesta sin stockReservado (backend viejo) se ve como antes.
    const filaRojo = await filaDe("iPhone 15 · Rojo");
    expect(filaRojo).not.toHaveTextContent("reservad");
    expect(within(filaRojo).getByText("Sin stock")).toBeInTheDocument();
  });

  it("muestra la ficha y las variantes sin acciones de gestión para quien solo ve", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(VER, base);

    render(<AccesorioDetalle id="p1" />);

    expect(await screen.findByRole("heading", { name: "Funda de silicona MagSafe" })).toBeInTheDocument();
    expect(screen.getByText("Borrador")).toBeInTheDocument();
    expect(screen.getByText("Universal (cualquier iPhone)")).toBeInTheDocument();
    expect(screen.getByText("Silicona suave al tacto.")).toBeInTheDocument();

    const fila = await filaDe("iPhone 15 · Lila");
    expect(fila).toHaveTextContent("ACC-000002");
    expect(fila).toHaveTextContent(pesos(15000));
    expect(within(fila).getByText("Bajo")).toBeInTheDocument();
    expect(within(await filaDe("iPhone 15 · Negro")).queryByText("Bajo")).not.toBeInTheDocument();
    // Solo ve si hay stock bajo: el número del mínimo es de quien lo configura.
    expect(screen.queryByRole("columnheader", { name: "Mínimo" })).not.toBeInTheDocument();
    expect(screen.queryByRole("columnheader", { name: "Costo" })).not.toBeInTheDocument();

    await new Promise((r) => setTimeout(r, 0));
    expect(screen.getByRole("button", { name: "Ver movimientos de iPhone 15 · Lila" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Editar iPhone 15 · Lila" })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Mover stock de iPhone 15 · Lila" })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Agregar variante" })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Editar datos" })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Publicar" })).not.toBeInTheDocument();
    expect(screen.queryByText("Agregar fotos")).not.toBeInTheDocument();
  });

  it("con accesorios.ver_costos muestra la columna de costo y el campo de costo al agregar", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(COSTOS, { ...base, variantes: [{ ...negro, costo: 9000 }, lila] });

    render(<AccesorioDetalle id="p1" />);

    expect(await screen.findByRole("columnheader", { name: "Costo" })).toBeInTheDocument();
    expect(await filaDe("iPhone 15 · Negro")).toHaveTextContent(pesos(9000));
    expect(await filaDe("iPhone 15 · Lila")).toHaveTextContent("—");
    fireEvent.click(screen.getByRole("button", { name: "Agregar variante" }));
    expect(screen.getByLabelText("Costo (opcional)")).toBeInTheDocument();
  });

  it("editar otra cosa no manda el costo, para no pisar el que dejó una compra; si se toca, sí", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const ficha = { ...base, variantes: [{ ...negro, costo: 9000.55 }, lila] };
    const fetchMock = stubApi(COSTOS, ficha, (url, init) =>
      init?.method === "PUT" && url.endsWith("/variantes/v1") ? json(ficha) : undefined,
    );
    render(<AccesorioDetalle id="p1" />);
    const editar = async (campo: string, valor: string) => {
      fireEvent.click(await screen.findByRole("button", { name: "Editar iPhone 15 · Negro" }));
      const form = screen.getByRole("form", { name: "Editar variante iPhone 15 · Negro" });
      fireEvent.change(within(form).getByLabelText(campo), { target: { value: valor } });
      fireEvent.click(within(form).getByRole("button", { name: "Guardar cambios" }));
      await screen.findByText(/^Cambios guardados/);
      return cuerpo(llamadas(fetchMock, "PUT").at(-1)!);
    };

    const precio = await editar("Precio", "16.000");
    expect(precio).toMatchObject({ precio: 16000, actualizarCosto: false });
    expect(precio).not.toHaveProperty("costo");
    const costo = await editar("Costo (opcional)", "9.500");
    expect(costo).toMatchObject({ costo: 9500 });
    expect(costo).not.toHaveProperty("actualizarCosto");
    expect(await editar("Costo (opcional)", "")).toMatchObject({ costo: null });
  });

  it("sin permiso de precios edita lo demás con el precio a la vista, y no agrega variantes", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const respuestas = [
      () => json({ title: "El precio lo cambia Gestión.", codigo: "precio_no_permitido", varianteId: "v1", precio: 17000 }, 403),
      () => json({ ...base, variantes: [{ ...negro, nombre: "Negro", precio: 17000 }, lila] }),
    ];
    const fetchMock = stubApi(SIN_PRECIOS, base, (url, init) => (init?.method === "PUT" ? respuestas.shift()!() : undefined));
    render(<AccesorioDetalle id="p1" />);

    fireEvent.click(await screen.findByRole("button", { name: "Editar iPhone 15 · Negro" }));
    expect(screen.queryByRole("button", { name: "Agregar variante" })).not.toBeInTheDocument();
    expect(screen.getByText("Las variantes nuevas las agrega Gestión, porque llevan precio.")).toBeInTheDocument();
    const form = screen.getByRole("form", { name: "Editar variante iPhone 15 · Negro" });
    expect(within(form).getByRole("group", { name: "Precio" })).toHaveTextContent(`${pesos(15000)}El precio lo cambia Gestión.`);
    fireEvent.change(within(form).getByLabelText("Nombre"), { target: { value: "Negro" } });
    fireEvent.click(within(form).getByRole("button", { name: "Guardar cambios" }));

    expect(await screen.findByText("Cambios guardados: Negro.")).toBeInTheDocument();
    // Primero va el que se ve; si cambió mientras tanto, se guarda lo demás y queda el nuevo.
    const [primero, segundo] = llamadas(fetchMock, "PUT").map(cuerpo);
    expect(primero).toMatchObject({ nombre: "Negro", precio: 15000 });
    expect(segundo).not.toHaveProperty("precio");
    expect(await filaDe("Negro")).toHaveTextContent(pesos(17000));
  });

  it("sin accesorios.ver_costos ni accesorios.stock_minimo no hay campos de costo ni de mínimo y no los manda al editar", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(GESTION, base, (url, init) =>
      init?.method === "PUT" && url.endsWith("/variantes/v1")
        ? json({ ...base, variantes: [{ ...negro, nombre: "Negro", activa: false }, lila] })
        : undefined,
    );

    render(<AccesorioDetalle id="p1" />);
    fireEvent.click(await screen.findByRole("button", { name: "Editar iPhone 15 · Negro" }));
    const form = screen.getByRole("form", { name: "Editar variante iPhone 15 · Negro" });
    expect(within(form).queryByLabelText("Costo (opcional)")).not.toBeInTheDocument();
    expect(within(form).queryByLabelText("Stock mínimo")).not.toBeInTheDocument();
    expect(within(form).queryByLabelText("Stock inicial")).not.toBeInTheDocument();
    // Tampoco la columna del mínimo: solo el aviso de stock bajo.
    expect(screen.queryByRole("columnheader", { name: "Mínimo" })).not.toBeInTheDocument();
    fireEvent.change(within(form).getByLabelText("Nombre"), { target: { value: "Negro" } });
    fireEvent.click(within(form).getByRole("checkbox", { name: "Activa" }));
    fireEvent.click(within(form).getByRole("button", { name: "Guardar cambios" }));

    expect(await screen.findByText("Cambios guardados: Negro.")).toBeInTheDocument();
    const put = llamadas(fetchMock, "PUT")[0];
    expect(put[0]).toMatch(/\/api\/v1\/accesorios\/p1\/variantes\/v1$/);
    expect(cuerpo(put)).toEqual({ nombre: "Negro", sku: "ACC-000001", precio: 15000, activa: false });
    expect(within(await filaDe("Negro")).getByText("Inactiva")).toBeInTheDocument();
  });

  it("edita los datos del accesorio", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(GESTION, base, (url, init) =>
      init?.method === "PUT" && url.endsWith("/accesorios/p1")
        ? json({ ...base, nombre: "Funda MagSafe", modelosCompatibles: ["iPhone 15"] })
        : undefined,
    );

    render(<AccesorioDetalle id="p1" />);
    fireEvent.click(await screen.findByRole("button", { name: "Editar datos" }));
    const form = screen.getByRole("form", { name: "Editar accesorio" });
    fireEvent.change(within(form).getByLabelText("Nombre"), { target: { value: "Funda MagSafe" } });
    fireEvent.change(within(form).getByRole("combobox", { name: "Modelos compatibles" }), { target: { value: "iPhone 15" } });
    fireEvent.keyDown(within(form).getByRole("combobox", { name: "Modelos compatibles" }), { key: "Enter" });
    expect(within(form).getByRole("listitem")).toHaveTextContent("iPhone 15");
    fireEvent.click(within(form).getByRole("button", { name: "Guardar cambios" }));

    expect(await screen.findByRole("heading", { name: "Funda MagSafe" })).toBeInTheDocument();
    expect(screen.getByText("Cambios guardados: Funda MagSafe.")).toBeInTheDocument();
    expect(cuerpo(llamadas(fetchMock, "PUT")[0])).toEqual({
      tipo: "funda",
      nombre: "Funda MagSafe",
      marca: "Apple",
      descripcion: "Silicona suave al tacto.",
      modelosCompatibles: ["iPhone 15"],
    });
  });

  it("publicar sin fotos muestra el aviso de faltan_fotos", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(GESTION, base, (url, init) =>
      init?.method === "POST" && url.endsWith("/estado") ? json({ title: "Faltan fotos.", codigo: "faltan_fotos" }, 409) : undefined,
    );

    render(<AccesorioDetalle id="p1" />);
    expect(await screen.findByText("Falta al menos una foto")).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Publicar" }));

    expect(await screen.findByRole("alert")).toHaveTextContent('Falta al menos una foto: agregala en "Fotos" y después publicalo.');
  });

  it("un repuesto sin fotos no dice que hace falta una foto para publicarlo", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(GESTION, { ...base, tipo: "repuesto", tipoNombre: "Repuesto", nombre: "Módulo de pantalla" });

    render(<AccesorioDetalle id="p1" />);
    expect(await screen.findByText("Tiene una variante activa con precio")).toBeInTheDocument();
    expect(screen.queryByText("Falta al menos una foto")).not.toBeInTheDocument();
    expect(screen.queryByText(/hace falta al menos una para publicarlo/)).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Publicar" })).toBeInTheDocument();
  });

  it("publicar sin variantes activas muestra el aviso de faltan_variantes", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const sinVariantes = { ...base, fotos: [{ id: "f1", orden: 1 }], variantes: [{ ...negro, activa: false }] };
    vi.spyOn(URL, "createObjectURL").mockReturnValue("blob:foto");
    vi.spyOn(URL, "revokeObjectURL").mockImplementation(() => {});
    const fetchMock = stubApi(GESTION, sinVariantes, (url, init) =>
      init?.method === "POST" && url.endsWith("/estado") ? json({ codigo: "faltan_variantes" }, 409) : undefined,
    );

    render(<AccesorioDetalle id="p1" />);
    expect(await screen.findByText("Falta una variante activa con precio")).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Publicar" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("Falta al menos una variante activa con precio");
    expect(cuerpo(llamadas(fetchMock, "POST")[0])).toEqual({ estado: "publicado" });
  });

  it("con transicion_invalida avisa y vuelve a pedir la ficha", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(GESTION, { ...base, estado: "publicado" }, (url, init) =>
      init?.method === "POST" && url.endsWith("/estado") ? json({ codigo: "transicion_invalida" }, 409) : undefined,
    );

    render(<AccesorioDetalle id="p1" />);
    fireEvent.click(await screen.findByRole("button", { name: "Ocultar" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("Ese cambio de estado ya no es posible");
    await waitFor(() => expect(getsDeFicha(fetchMock)).toHaveLength(2));
  });

  it("ocultar y volver a publicar usan el estado pedido", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    let estado = "publicado";
    const fetchMock = stubApi(GESTION, base, (url, init) => {
      if (init?.method === "POST" && url.endsWith("/estado")) {
        estado = String(JSON.parse(String(init.body)).estado);
        return json({ ...base, estado });
      }
      if (init?.method === "GET" && url.endsWith("/accesorios/p1")) return json({ ...base, estado });
      return undefined;
    });

    render(<AccesorioDetalle id="p1" />);
    fireEvent.click(await screen.findByRole("button", { name: "Ocultar" }));
    expect(await screen.findByText("Estado actualizado: Oculto.")).toBeInTheDocument();
    fireEvent.click(await screen.findByRole("button", { name: "Volver a publicar" }));
    expect(await screen.findByText("Estado actualizado: Publicado.")).toBeInTheDocument();
    expect(llamadas(fetchMock, "POST").map((c) => cuerpo(c))).toEqual([{ estado: "oculto" }, { estado: "publicado" }]);
  });

  it("archivar pide confirmación: Volver no hace nada y confirmar lo archiva", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    let archivado = false;
    const fetchMock = stubApi(GESTION, base, (url, init) => {
      if (init?.method === "POST" && url.endsWith("/estado")) {
        archivado = true;
        return json({ ...base, estado: "archivado" });
      }
      if (init?.method === "GET" && url.endsWith("/accesorios/p1")) return json({ ...base, estado: archivado ? "archivado" : "borrador" });
      return undefined;
    });

    render(<AccesorioDetalle id="p1" />);
    fireEvent.click(await screen.findByRole("button", { name: "Archivar" }));
    const dialogo = screen.getByRole("dialog", { name: "¿Archivar Funda de silicona MagSafe?" });
    fireEvent.click(within(dialogo).getByRole("button", { name: "Volver" }));
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    expect(llamadas(fetchMock, "POST")).toHaveLength(0);

    fireEvent.click(screen.getByRole("button", { name: "Archivar" }));
    fireEvent.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Sí, archivar" }));

    expect(await screen.findByText("Estado actualizado: Archivado.")).toBeInTheDocument();
    expect(cuerpo(llamadas(fetchMock, "POST")[0])).toEqual({ estado: "archivado" });
    expect(await screen.findByText("Archivado: es definitivo, ya no se puede publicar ni editar.")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Editar datos" })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Agregar variante" })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /^Mover stock/ })).not.toBeInTheDocument();
  });

  it("agrega una variante con stock inicial y la muestra", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const nueva: Variante = { ...negro, id: "v3", nombre: "20 W", sku: "ACC-000003", precio: 25000, costo: 12000, stockActual: 4 };
    const fetchMock = stubApi(COSTOS, base, (url, init) =>
      init?.method === "POST" && url.endsWith("/variantes") ? json({ ...base, variantes: [negro, lila, nueva] }) : undefined,
    );

    render(<AccesorioDetalle id="p1" />);
    fireEvent.click(await screen.findByRole("button", { name: "Agregar variante" }));
    const form = screen.getByRole("form", { name: "Agregar variante" });
    fireEvent.change(within(form).getByLabelText("Nombre"), { target: { value: "20 W" } });
    fireEvent.change(within(form).getByLabelText("Precio"), { target: { value: "25000" } });
    fireEvent.change(within(form).getByLabelText("Costo (opcional)"), { target: { value: "12000" } });
    fireEvent.change(within(form).getByLabelText("Stock mínimo"), { target: { value: "1" } });
    fireEvent.change(within(form).getByLabelText("Stock inicial"), { target: { value: "4" } });
    fireEvent.click(within(form).getByRole("button", { name: "Guardar variante" }));

    expect(await screen.findByText("Variante agregada: 20 W.")).toBeInTheDocument();
    expect(await filaDe("20 W")).toHaveTextContent("ACC-000003");
    const post = llamadas(fetchMock, "POST")[0];
    expect(post[0]).toMatch(/\/api\/v1\/accesorios\/p1\/variantes$/);
    expect(cuerpo(post)).toEqual({ nombre: "20 W", precio: 25000, costo: 12000, stockMinimo: 1, stockInicial: 4 });
  });

  it("con accesorios.stock_minimo ve la columna Mínimo con el número", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(COSTOS, base);

    render(<AccesorioDetalle id="p1" />);

    expect(await screen.findByRole("columnheader", { name: "Mínimo" })).toBeInTheDocument();
    const fila = await filaDe("iPhone 15 · Negro");
    expect(within(fila).getAllByRole("cell").some((c) => c.textContent === "2")).toBe(true);
  });

  it("lee los montos como se escriben en Argentina: el punto separa miles", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(COSTOS, base, (url, init) =>
      init?.method === "POST" && url.endsWith("/variantes") ? json({ ...base, variantes: [negro, lila] }) : undefined,
    );

    render(<AccesorioDetalle id="p1" />);
    fireEvent.click(await screen.findByRole("button", { name: "Agregar variante" }));
    const form = screen.getByRole("form", { name: "Agregar variante" });
    fireEvent.change(within(form).getByLabelText("Nombre"), { target: { value: "Original" } });
    fireEvent.change(within(form).getByLabelText("Precio"), { target: { value: "40.000" } });
    fireEvent.change(within(form).getByLabelText("Costo (opcional)"), { target: { value: "20.220,50" } });
    expect(form).toHaveTextContent("Se guarda como $ 40.000,00");
    expect(form).toHaveTextContent("Se guarda como $ 20.220,50");
    fireEvent.click(within(form).getByRole("button", { name: "Guardar variante" }));

    await screen.findByText("Variante agregada: Original.");
    expect(cuerpo(llamadas(fetchMock, "POST")[0])).toEqual({ nombre: "Original", precio: 40000, costo: 20220.5, stockMinimo: 0 });
  });

  it("no manda un monto mal escrito", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(COSTOS, base);

    render(<AccesorioDetalle id="p1" />);
    fireEvent.click(await screen.findByRole("button", { name: "Agregar variante" }));
    const form = screen.getByRole("form", { name: "Agregar variante" });
    fireEvent.change(within(form).getByLabelText("Nombre"), { target: { value: "Original" } });
    fireEvent.change(within(form).getByLabelText("Precio"), { target: { value: "40.00.0" } });
    expect(form).toHaveTextContent('Escribilo como "40.000" o "1.500,50".');
    fireEvent.submit(form);

    expect(await within(form).findByRole("alert")).toHaveTextContent("El precio tiene que ser mayor a cero");
    expect(llamadas(fetchMock, "POST")).toHaveLength(0);
  });

  it("no manda una variante con precio inválido", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(GESTION, base);

    render(<AccesorioDetalle id="p1" />);
    fireEvent.click(await screen.findByRole("button", { name: "Agregar variante" }));
    const form = screen.getByRole("form", { name: "Agregar variante" });
    fireEvent.change(within(form).getByLabelText("Nombre"), { target: { value: "Rojo" } });
    fireEvent.change(within(form).getByLabelText("Precio"), { target: { value: "0" } });
    fireEvent.submit(form);

    expect(await screen.findByRole("alert")).toHaveTextContent("El precio tiene que ser mayor a cero");
    expect(llamadas(fetchMock, "POST")).toHaveLength(0);
  });

  it("mover stock muestra cómo va a quedar y registra el ingreso", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(COSTOS, base, (url, init) =>
      init?.method === "POST" && url.endsWith("/variantes/v1/movimientos")
        ? json({ ...base, variantes: [{ ...negro, stockActual: 8 }, lila] }, 201)
        : undefined,
    );

    render(<AccesorioDetalle id="p1" />);
    fireEvent.click(await screen.findByRole("button", { name: "Mover stock de iPhone 15 · Negro" }));
    const dialogo = screen.getByRole("dialog", { name: "Mover stock de iPhone 15 · Negro" });
    expect(dialogo).toHaveTextContent("Stock actual: 5 unidades");
    fireEvent.change(within(dialogo).getByLabelText("Cantidad"), { target: { value: "3" } });
    expect(dialogo).toHaveTextContent("Stock actual: 5 unidades · queda en 8 unidades");
    fireEvent.change(within(dialogo).getByLabelText("Costo unitario (opcional)"), { target: { value: "8000" } });
    fireEvent.click(within(dialogo).getByRole("button", { name: "Registrar movimiento" }));

    expect(await screen.findByText("Movimiento registrado: iPhone 15 · Negro quedó en 8 unidades.")).toBeInTheDocument();
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    expect(cuerpo(llamadas(fetchMock, "POST")[0])).toEqual({ tipo: "ingreso", cantidad: 3, costoUnitario: 8000 });
    expect(await filaDe("iPhone 15 · Negro")).toHaveTextContent("8");
  });

  it("un ajuste exige motivo, el negativo resta en la vista previa y no deja quedar en negativo", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(GESTION, base, (url, init) =>
      init?.method === "POST" && url.endsWith("/movimientos") ? json({ ...base, variantes: [{ ...negro, stockActual: 3 }, lila] }, 201) : undefined,
    );

    render(<AccesorioDetalle id="p1" />);
    fireEvent.click(await screen.findByRole("button", { name: "Mover stock de iPhone 15 · Negro" }));
    const dialogo = screen.getByRole("dialog");
    // Sin ver_costos no hay costo unitario.
    expect(within(dialogo).queryByLabelText("Costo unitario (opcional)")).not.toBeInTheDocument();
    fireEvent.change(within(dialogo).getByLabelText("Tipo de movimiento"), { target: { value: "ajuste_negativo" } });
    fireEvent.change(within(dialogo).getByLabelText("Cantidad"), { target: { value: "7" } });
    expect(dialogo).toHaveTextContent("No alcanza el stock: hay 5 unidades. Bajá la cantidad");
    expect(dialogo).not.toHaveTextContent("queda en -2");
    fireEvent.click(within(dialogo).getByRole("button", { name: "Registrar movimiento" }));
    expect(await within(dialogo).findByRole("alert")).toHaveTextContent("No alcanza el stock: hay 5 unidades.");

    fireEvent.change(within(dialogo).getByLabelText("Cantidad"), { target: { value: "2" } });
    expect(dialogo).toHaveTextContent("queda en 3 unidades");
    fireEvent.click(within(dialogo).getByRole("button", { name: "Registrar movimiento" }));
    expect(await within(dialogo).findByRole("alert")).toHaveTextContent("En un ajuste el motivo es obligatorio");
    expect(llamadas(fetchMock, "POST")).toHaveLength(0);

    fireEvent.change(within(dialogo).getByLabelText("Motivo"), { target: { value: "Unidad dañada" } });
    fireEvent.click(within(dialogo).getByRole("button", { name: "Registrar movimiento" }));

    expect(await screen.findByText("Movimiento registrado: iPhone 15 · Negro quedó en 3 unidades.")).toBeInTheDocument();
    expect(cuerpo(llamadas(fetchMock, "POST")[0])).toEqual({ tipo: "ajuste_negativo", cantidad: 2, motivo: "Unidad dañada" });
  });

  it("con 409 stock_insuficiente avisa, deja el diálogo abierto y actualiza el stock", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    let posts = 0;
    const fetchMock = stubApi(GESTION, base, (url, init) => {
      if (init?.method === "POST" && url.endsWith("/movimientos")) {
        posts += 1;
        return json({ title: "Stock insuficiente.", codigo: "stock_insuficiente" }, 409);
      }
      // Otro usuario vendió mientras tanto: la ficha nueva trae menos stock.
      if (init?.method === "GET" && url.endsWith("/accesorios/p1") && posts > 0) return json({ ...base, variantes: [{ ...negro, stockActual: 1 }, lila] });
      return undefined;
    });

    render(<AccesorioDetalle id="p1" />);
    fireEvent.click(await screen.findByRole("button", { name: "Mover stock de iPhone 15 · Negro" }));
    const dialogo = screen.getByRole("dialog");
    fireEvent.change(within(dialogo).getByLabelText("Tipo de movimiento"), { target: { value: "ajuste_negativo" } });
    fireEvent.change(within(dialogo).getByLabelText("Cantidad"), { target: { value: "4" } });
    fireEvent.change(within(dialogo).getByLabelText("Motivo"), { target: { value: "Conteo" } });
    fireEvent.click(within(dialogo).getByRole("button", { name: "Registrar movimiento" }));

    expect(await within(dialogo).findByRole("alert")).toHaveTextContent("No hay stock suficiente para ese movimiento");
    await waitFor(() => expect(getsDeFicha(fetchMock)).toHaveLength(2));
    await waitFor(() => expect(screen.getByRole("dialog")).toHaveTextContent("Stock actual: 1 unidad"));
  });

  it("ver movimientos lista la página y pasa a la siguiente", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(VER, base, (url) => {
      if (!url.includes("/variantes/v2/movimientos")) return undefined;
      return url.includes("page=2")
        ? json(
            pagina(
              [{ id: "m2", tipo: "ingreso", cantidad: 3, stockResultante: 3, motivo: "Stock inicial", costoUnitario: null, usuario: "Ana", fecha: "2026-12-01T10:00:00Z" }],
              2,
              2,
            ),
          )
        : json(
            pagina(
              [{ id: "m1", tipo: "ajuste_negativo", cantidad: 2, stockResultante: 1, motivo: "Unidad dañada", costoUnitario: null, usuario: "Beto", fecha: "2026-12-02T10:00:00Z" }],
              1,
              2,
            ),
          );
    });

    render(<AccesorioDetalle id="p1" />);
    fireEvent.click(await screen.findByRole("button", { name: "Ver movimientos de iPhone 15 · Lila" }));
    const seccion = screen.getByRole("region", { name: "Movimientos de iPhone 15 · Lila" });

    expect(await within(seccion).findByText("Ajuste negativo −2")).toBeInTheDocument();
    expect(seccion).toHaveTextContent("quedó en 1 · por Beto");
    expect(seccion).toHaveTextContent("Unidad dañada");
    expect(within(seccion).getByText("Página 1 de 2")).toBeInTheDocument();
    fireEvent.click(within(seccion).getByRole("button", { name: "Siguiente" }));

    expect(await within(seccion).findByText("Ingreso +3")).toBeInTheDocument();
    expect(seccion).toHaveTextContent("Stock inicial");
    expect(fetchMock.mock.calls.some(([url]) => url.includes("/variantes/v2/movimientos?page=2"))).toBe(true);

    fireEvent.click(within(seccion).getByRole("button", { name: "Cerrar" }));
    expect(screen.queryByRole("region", { name: "Movimientos de iPhone 15 · Lila" })).not.toBeInTheDocument();
  });

  it("un movimiento de ingreso con costo unitario lo muestra con ver_costos", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(COSTOS, base, (url) =>
      url.includes("/movimientos")
        ? json(pagina([{ id: "m1", tipo: "ingreso", cantidad: 5, stockResultante: 5, motivo: null, costoUnitario: 8000, usuario: null, fecha: "2026-12-01T10:00:00Z" }]))
        : undefined,
    );

    render(<AccesorioDetalle id="p1" />);
    fireEvent.click(await screen.findByRole("button", { name: "Ver movimientos de iPhone 15 · Negro" }));

    expect(await screen.findByText(`Costo unitario: ${pesos(8000)}`)).toBeInTheDocument();
  });

  it("avisa si el accesorio no existe", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(VER, base, (url) => (url.endsWith("/accesorios/p1") ? json({ title: "No encontrado" }, 404) : undefined));

    render(<AccesorioDetalle id="p1" />);

    expect(await screen.findByText("No se encontró el accesorio.")).toBeInTheDocument();
  });
});
