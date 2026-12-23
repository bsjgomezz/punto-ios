import { act, cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn(async () => "t");
  return { user: { uid: "u1", email: "a@b.com", getIdToken } };
});
vi.mock("next/navigation", () => import("@/features/panel/navegacion.test-utils"));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user, signOut: vi.fn() }) }));

import { PermisosDeSesionContext } from "@/features/auth/permisos-de-sesion";
import { abrir, push } from "@/features/panel/navegacion.test-utils";
import { ConexionContext, type EstadoConexion } from "@/features/pwa/use-conexion";
import { MOTIVO_SIN_CONEXION } from "@/features/pwa/use-puede-guardar";
import type { VentaDeMostrador } from "./api";
import { cable, celularDeVenta, funda, iphone, iphone12, json, pesos, venta } from "./ejemplos.test-utils";
import { MostradorPage } from "./mostrador-page";
import { conservarVentaDe, leerVenta } from "./venta-guardada";

const VENDEDOR = ["ventas_mostrador.registrar", "celulares.ver", "celulares.vender", "accesorios.ver"];
const SOLO_ACCESORIOS = ["ventas_mostrador.registrar", "accesorios.ver"];

type Pedido = { url: URL; metodo: string; cuerpo: unknown };
type Respuesta = Response | Promise<Response>;
type Servidor = Partial<{
  accesorios: (url: URL) => Respuesta;
  celulares: (url: URL) => Respuesta;
  cobrar: () => Respuesta;
  leerVenta: () => Respuesta;
  anular: () => Respuesta;
  crear: () => Respuesta;
  clientes: () => Respuesta;
}>;

const pagina = (items: unknown[], totalCount = items.length) => ({ items, page: 1, pageSize: 20, totalCount, totalPages: 1 });
const coincide = (q: string, ...textos: string[]) => textos.some((t) => t.toLowerCase().includes(q.toLowerCase()));

let pedidos: Pedido[] = [];
const pedidosA = (ruta: string, metodo = "GET") => pedidos.filter((p) => p.metodo === metodo && p.url.pathname === `/api/v1${ruta}`);
const consultas = (ruta: string) => pedidosA(ruta).map((p) => p.url.searchParams.get("q"));
const cobros = () => pedidosA("/mostrador/ventas", "POST").map((p) => p.cuerpo);
/** El id de operación de cada cobro. */
const operaciones = () => cobros().map((c) => (c as { operacionId?: string }).operacionId);
const operacionId = expect.stringMatching(/^[0-9a-f-]{36}$/);

function servidor({ accesorios, celulares, cobrar, leerVenta: leer, anular, crear, clientes }: Servidor = {}) {
  vi.stubGlobal(
    "fetch",
    vi.fn(async (direccion: string, init?: RequestInit) => {
      const url = new URL(direccion, "http://x");
      const metodo = init?.method ?? "GET";
      pedidos.push({ url, metodo, cuerpo: typeof init?.body === "string" ? JSON.parse(init.body) : undefined });
      const ruta = url.pathname.replace("/api/v1", "");
      const q = url.searchParams.get("q") ?? "";
      if (ruta === "/mostrador/productos") {
        return accesorios?.(url) ?? json(pagina([funda, cable].filter((a) => coincide(q, a.productoNombre, a.sku))));
      }
      if (ruta === "/mostrador/celulares") {
        const id = url.searchParams.get("id");
        return celulares?.(url) ?? json(pagina([iphone, iphone12].filter((c) => (id ? c.celularId === id : coincide(q, c.nombre)))));
      }
      if (ruta === "/mostrador/ventas" && metodo === "POST") return cobrar?.() ?? json(venta(), 201);
      if (ruta.endsWith("/anular")) return anular?.() ?? json(venta({ estado: "anulada" }));
      if (ruta.startsWith("/mostrador/ventas/")) return leer?.() ?? json({}, 404);
      if (ruta === "/clientes" && clientes) return clientes();
      if (metodo === "POST" && crear) return crear();
      return json({}, 404);
    }),
  );
}

function montar({
  permisos = VENDEDOR,
  ruta = "/mostrador",
  conexion = "en-linea",
  ...api
}: Servidor & { permisos?: string[]; ruta?: string; conexion?: EstadoConexion } = {}) {
  servidor(api);
  abrir(ruta);
  const pantalla = (c: EstadoConexion) => (
    <ConexionContext.Provider value={c}>
      <PermisosDeSesionContext.Provider value={permisos}>
        <MostradorPage />
      </PermisosDeSesionContext.Provider>
    </ConexionContext.Provider>
  );
  const { rerender, unmount } = render(pantalla(conexion));
  return { conConexion: (c: EstadoConexion) => rerender(pantalla(c)), unmount };
}

const campo = () => screen.getByLabelText("Buscar producto");
const lista = (nombre: "Celulares" | "Accesorios") => screen.findByRole("list", { name: `${nombre} para vender` });
const tocar = (nombre: string | RegExp) => fireEvent.click(screen.getByRole("button", { name: nombre }));
/** "Cobrar $ 910.000,00": en el nombre del botón el espacio del monto es duro. */
const botonCobrar = (monto: number) => screen.getByRole("button", { name: (n) => n.replace(/\s/g, " ") === `Cobrar ${pesos(monto)}` });
const agregar = async (nombre: string) => fireEvent.click(await screen.findByRole("button", { name: `Agregar ${nombre}` }));
const estaVenta = () => screen.getByRole("region", { name: "Esta venta" });
const renglon = (nombre: string) => screen.getByRole("listitem", { name: nombre });
const comprobante = () => screen.findByRole("region", { name: "Comprobante" });

const IPHONE = "iPhone 13 128 GB";
const FUNDA = "Funda MagSafe · Negra";

/** Escribe y manda Enter, como un escáner. */
function escanear(texto: string) {
  fireEvent.change(campo(), { target: { value: texto } });
  fireEvent.submit(screen.getByRole("search"));
}

beforeEach(() => {
  pedidos = [];
  conservarVentaDe(null);
});
afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.clearAllMocks();
  vi.useRealTimers();
  document.documentElement.removeAttribute("data-animaciones");
  Reflect.deleteProperty(Element.prototype, "scrollIntoView");
});

describe("vender un iPhone y una funda juntos", () => {
  it("se tocan los dos, aparece la garantía, se cobra una vez y sale un comprobante", async () => {
    const vendida = venta({ celulares: [celularDeVenta], items: [{ ...venta().items[0], cantidad: 1, subtotal: 10000 }], unidades: 2, total: 910000 });
    montar({ cobrar: () => json(vendida, 201) });
    expect(estaVenta()).toHaveTextContent("Tocá Agregar en lo que se lleva el cliente.");
    expect(within(estaVenta()).queryByRole("button")).not.toBeInTheDocument();

    const celulares = await lista("Celulares");
    expect(celulares).toHaveTextContent(`iPhone 13 128 GB · AzulBatería 91 % · Excelente${pesos(900000)}Agregar`);
    expect(await lista("Accesorios")).toHaveTextContent(`Funda MagSafe · NegraQuedan 2${pesos(10000)}Agregar`);
    // Los celulares van primero.
    expect(celulares.compareDocumentPosition(await lista("Accesorios")) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();

    await agregar(FUNDA);
    expect(screen.queryByLabelText(/^Garantía/)).not.toBeInTheDocument();
    await agregar(`${IPHONE} · Azul`);
    expect(screen.getByLabelText("Garantía del celular")).toHaveValue("");
    tocar("Débito");
    fireEvent.click(botonCobrar(910000));

    expect(screen.getByRole("alert")).toHaveTextContent("Elegí la garantía del celular.");
    await waitFor(() => expect(screen.getByLabelText("Garantía del celular")).toHaveFocus());
    expect(cobros()).toEqual([]);
    fireEvent.change(screen.getByLabelText("Garantía del celular"), { target: { value: "30_dias" } });
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
    tocar(/^Cobrar/);

    const papel = await comprobante();
    expect(cobros()).toEqual([
      {
        items: [{ varianteId: "v1", cantidad: 1 }],
        celulares: [{ celularId: iphone.celularId, precio: 900000, garantia: "30_dias" }],
        metodoPago: "tarjeta_debito",
        operacionId,
      },
    ]);
    expect(papel).toHaveTextContent("1 × iPhone 13 128 GBGarantía: 30 días, hasta el 21/1/2027");
    expect(papel).toHaveTextContent(`Total ${pesos(910000)}`);
    expect(within(papel).getByRole("link", { name: "Compartir por WhatsApp" })).toHaveAttribute(
      "href",
      expect.stringContaining(encodeURIComponent("Garantía: 30 días, hasta el 21/1/2027")),
    );
    // Cobrar está al final de la pantalla: el foco pasa al comprobante, que está arriba.
    await waitFor(() => expect(within(papel).getByRole("heading")).toHaveFocus());
    expect(estaVenta()).toHaveTextContent("Tocá Agregar");
  });

  it("después de cobrar vuelve a preguntar qué hay, y 'Nueva venta' cierra el comprobante", async () => {
    montar();
    await agregar(FUNDA);
    tocar("Efectivo");
    const antes = pedidosA("/mostrador/celulares").length;
    tocar(/^Cobrar/);
    await comprobante();
    await waitFor(() => expect(pedidosA("/mostrador/celulares").length).toBe(antes + 1));
    expect(pedidosA("/mostrador/productos").length).toBe(antes + 1);

    tocar("Nueva venta");
    expect(screen.queryByRole("region", { name: "Comprobante" })).not.toBeInTheDocument();
    expect(campo()).toHaveFocus();
  });

  it("dos toques en Cobrar cobran una sola vez", async () => {
    let responder!: (r: Response) => void;
    montar({ cobrar: () => new Promise<Response>((r) => (responder = r)) });
    await agregar(FUNDA);
    tocar("Efectivo");
    const cobrar = screen.getByRole("button", { name: /^Cobrar/ });
    // Los dos en el mismo instante, antes de que la pantalla se vuelva a dibujar.
    act(() => {
      cobrar.click();
      cobrar.click();
    });
    await waitFor(() => expect(cobros()).toHaveLength(1));
    expect(screen.getByRole("button", { name: "Cobrando…" })).toBeDisabled();
    await act(async () => responder(json(venta(), 201)));
    await comprobante();
    expect(cobros()).toHaveLength(1);
  });

  it("con un celular se puede elegir el cliente, que va en la venta", async () => {
    const ana = { id: "cl1", nombre: "Ana", apellido: "Pérez", telefono: "3498 1" };
    montar({ clientes: () => json(pagina([ana])) });
    await agregar(FUNDA);
    expect(screen.queryByRole("button", { name: "Agregar cliente" })).not.toBeInTheDocument();
    await agregar(`${IPHONE} · Azul`);
    tocar("Agregar cliente");
    const buscar = screen.getByLabelText("Buscar cliente");
    expect(buscar).toHaveFocus();
    fireEvent.change(buscar, { target: { value: "ana" } });
    tocar("Buscar");
    fireEvent.click(await screen.findByRole("button", { name: "Pérez, Ana" }));
    fireEvent.change(screen.getByLabelText("Garantía del celular"), { target: { value: "sin_garantia" } });
    tocar("Agregar nota");
    expect(screen.getByLabelText("Nota (opcional)")).toHaveFocus();
    fireEvent.change(screen.getByLabelText("Nota (opcional)"), { target: { value: "Para regalo" } });
    tocar("Efectivo");
    tocar(/^Cobrar/);
    await comprobante();
    expect(cobros()[0]).toMatchObject({ clienteId: "cl1", nota: "Para regalo" });
    // La próxima venta empieza con todo cerrado.
    await agregar(FUNDA);
    expect(screen.queryByLabelText("Nota (opcional)")).not.toBeInTheDocument();
  });
});

describe("la lista", () => {
  it("marca lo que ya está: +1 mientras queda, Agregado cuando no hay más, y sin stock no se agrega", async () => {
    montar();
    await agregar(FUNDA);
    tocar(`+1 ${FUNDA}`);
    const agregado = screen.getByRole("button", { name: `Agregado ${FUNDA}` });
    expect(agregado).toHaveAttribute("aria-disabled", "true");
    fireEvent.click(agregado);
    expect(within(renglon(FUNDA)).getByText("2")).toBeInTheDocument();
    expect(within(renglon(FUNDA)).getByRole("button", { name: `Una más de ${FUNDA}` })).toBeDisabled();

    await agregar(`${IPHONE} · Azul`);
    expect(screen.getByRole("button", { name: `Agregado ${IPHONE} · Azul` })).toHaveAttribute("aria-disabled", "true");
    expect(screen.getByRole("button", { name: "Agregar Cable USB-C · 1 m" })).toBeDisabled();
    expect(await lista("Accesorios")).toHaveTextContent("Sin stock");

    tocar(`Quitar ${FUNDA}`);
    expect(screen.getByRole("button", { name: `Agregar ${FUNDA}` })).toBeEnabled();
  });

  it("el nombre abre la ficha solo a quien la puede ver", async () => {
    montar();
    expect(within(await lista("Celulares")).getByRole("link", { name: `${IPHONE} · Azul` })).toHaveAttribute("href", `/celulares/${iphone.celularId}`);
    expect(within(await lista("Accesorios")).getByRole("link", { name: FUNDA })).toHaveAttribute("href", "/accesorios/p1");
    cleanup();
    montar({ permisos: ["ventas_mostrador.registrar", "celulares.vender"] });
    expect(within(await lista("Celulares")).queryByRole("link")).not.toBeInTheDocument();
    expect(within(await lista("Accesorios")).queryByRole("link")).not.toBeInTheDocument();
  });

  it("los filtros muestran un solo grupo, y 'Ver más' pide más de ese", async () => {
    montar({ celulares: () => json(pagina([iphone], 30)) });
    await lista("Accesorios");
    expect(screen.getByRole("radio", { name: "Todo" })).toBeChecked();
    tocar("Ver más celulares");
    await waitFor(() => expect(pedidosA("/mostrador/celulares").at(-1)!.url.searchParams.get("pageSize")).toBe("20"));

    fireEvent.click(screen.getByRole("radio", { name: "Accesorios" }));
    expect(screen.queryByRole("list", { name: "Celulares para vender" })).not.toBeInTheDocument();
    await lista("Accesorios");
    fireEvent.click(screen.getByRole("radio", { name: "Celulares" }));
    await lista("Celulares");
    expect(screen.queryByRole("list", { name: "Accesorios para vender" })).not.toBeInTheDocument();
  });

  it("sin permiso de celulares no hay filtros ni celulares, y no se piden", async () => {
    montar({ permisos: SOLO_ACCESORIOS });
    await lista("Accesorios");
    expect(screen.queryByRole("radio")).not.toBeInTheDocument();
    expect(screen.queryByRole("list", { name: "Celulares para vender" })).not.toBeInTheDocument();
    expect(pedidosA("/mostrador/celulares")).toHaveLength(0);
  });

  it("si un grupo falla, el otro se puede vender y se puede reintentar", async () => {
    let falla = true;
    montar({ celulares: () => (falla ? json({}, 500) : json(pagina([iphone]))) });
    await agregar(FUNDA);
    const error = within(await screen.findByRole("region", { name: "Celulares" }));
    expect(error.getByRole("alert")).toBeInTheDocument();
    falla = false;
    fireEvent.click(error.getByRole("button", { name: "Reintentar" }));
    expect(await lista("Celulares")).toHaveTextContent(IPHONE);
  });
});

describe("buscar", () => {
  it("filtra al escribir, con una sola consulta cuando se deja de escribir", async () => {
    montar();
    await lista("Accesorios");
    vi.useFakeTimers();
    for (const texto of ["f", "fu", "funda"]) {
      fireEvent.change(campo(), { target: { value: texto } });
      act(() => void vi.advanceTimersByTime(100));
    }
    act(() => void vi.advanceTimersByTime(300));
    vi.useRealTimers();
    await waitFor(() => expect(screen.queryByText("Cable USB-C")).not.toBeInTheDocument());
    expect(consultas("/mostrador/productos")).toEqual(["", "funda"]);
    expect(consultas("/mostrador/celulares")).toEqual(["", "funda"]);
    expect(screen.queryByRole("list", { name: "Celulares para vender" })).not.toBeInTheDocument();
  });

  it("una respuesta vieja que llega tarde no pisa a la nueva", async () => {
    let tarde!: (r: Response) => void;
    montar({
      permisos: SOLO_ACCESORIOS,
      accesorios: (url) => (url.searchParams.get("q") === "fun" ? new Promise<Response>((r) => (tarde = r)) : json(pagina([cable]))),
    });
    await lista("Accesorios");
    fireEvent.change(campo(), { target: { value: "fun" } });
    await waitFor(() => expect(consultas("/mostrador/productos")).toContain("fun"));
    fireEvent.change(campo(), { target: { value: "cable" } });
    await waitFor(() => expect(consultas("/mostrador/productos")).toContain("cable"));
    await act(async () => tarde(json(pagina([funda]))));
    expect(await lista("Accesorios")).toHaveTextContent("Cable USB-C");
    expect(screen.queryByText("Funda MagSafe")).not.toBeInTheDocument();
  });

  it("si nada coincide lo dice", async () => {
    montar();
    await lista("Accesorios");
    fireEvent.change(campo(), { target: { value: "zzz" } });
    expect(await screen.findByText('Nada coincide con "zzz".')).toBeInTheDocument();
  });

  it("un SKU exacto con Enter se agrega solo y el buscador queda listo (escáner)", async () => {
    montar();
    await lista("Accesorios");
    escanear("acc-000001");
    expect(await screen.findByRole("listitem", { name: FUNDA })).toBeInTheDocument();
    expect(campo()).toHaveValue("");
    // Dos códigos seguidos, antes de que responda el primero.
    escanear("ACC-000001");
    escanear("ACC-000002");
    await waitFor(() => expect(within(renglon(FUNDA)).getByText("2")).toBeInTheDocument());
    // El segundo no tiene stock: se muestra, no se agrega.
    await waitFor(() => expect(screen.queryByRole("button", { name: `Agregado ${FUNDA}` })).not.toBeInTheDocument());
    expect(await lista("Accesorios")).toHaveTextContent("Cable USB-C");
    expect(screen.queryByRole("listitem", { name: "Cable USB-C · 1 m" })).not.toBeInTheDocument();
  });

  it("escanear más de lo que queda avisa en vez de callarse", async () => {
    montar();
    await lista("Accesorios");
    for (let i = 0; i < 3; i++) {
      escanear("ACC-000001");
      await waitFor(() => expect(campo()).toHaveValue(""));
    }
    expect(screen.getByRole("alert")).toHaveTextContent(`No quedan más de ${FUNDA}.`);
    expect(within(renglon(FUNDA)).getByText("2")).toBeInTheDocument();
  });
});

describe("esta venta", () => {
  it("sin permiso de precios el del celular se lee; si Gestión lo cambió mientras tanto, queda el nuevo para cobrar", async () => {
    const respuestas = [
      () => json({ title: "El precio lo cambia Gestión.", codigo: "precio_no_permitido", celularId: iphone.celularId, precio: 950000 }, 403),
      () => json(venta(), 201),
    ];
    montar({ cobrar: () => respuestas.shift()!() });
    await agregar(`${IPHONE} · Azul`);
    expect(within(renglon(IPHONE)).getByText("El precio lo cambia Gestión.")).toBeInTheDocument();
    expect(within(renglon(IPHONE)).queryByRole("button", { name: /^Cambiar precio/ })).not.toBeInTheDocument();
    fireEvent.change(screen.getByLabelText("Garantía del celular"), { target: { value: "30_dias" } });
    tocar("Efectivo");
    fireEvent.click(botonCobrar(900000));

    expect(await screen.findByRole("alert")).toHaveTextContent(`Gestión cambió el precio de ${IPHONE}. Revisá el total y cobrá de nuevo.`);
    fireEvent.click(botonCobrar(950000));
    await comprobante();
    expect(cobros().map((c) => (c as { celulares: { precio: number }[] }).celulares[0].precio)).toEqual([900000, 950000]);
  });

  it("el precio de un accesorio y el de un celular se cambian cada uno con su permiso", async () => {
    montar({ permisos: [...VENDEDOR, "precios.definir"] });
    await agregar(FUNDA);
    await agregar(`${IPHONE} · Azul`);
    expect(within(renglon(FUNDA)).queryByRole("button", { name: /^Cambiar precio/ })).not.toBeInTheDocument();
    fireEvent.click(within(renglon(IPHONE)).getByRole("button", { name: `Cambiar precio de ${IPHONE}` }));
    fireEvent.change(within(renglon(IPHONE)).getByLabelText("Precio"), { target: { value: "850.000" } });
    expect(botonCobrar(860000)).toBeInTheDocument();
  });

  it("con permiso de descuento manda el precio menor y avisa si supera el de lista", async () => {
    montar({ permisos: [...SOLO_ACCESORIOS, "ventas_mostrador.descuento"] });
    await agregar(FUNDA);
    tocar(`Cambiar precio de ${FUNDA}`);
    const precio = screen.getByLabelText("Precio por unidad");
    expect(precio).toHaveFocus();
    fireEvent.change(precio, { target: { value: "12.000" } });
    tocar("Efectivo");
    tocar(/^Cobrar/);
    expect(screen.getByRole("alert")).toHaveTextContent("no superar");
    await waitFor(() => expect(precio).toHaveFocus());
    fireEvent.change(precio, { target: { value: "9.000" } });
    fireEvent.click(botonCobrar(9000));
    await comprobante();
    expect(cobros()).toEqual([{ items: [{ varianteId: "v1", cantidad: 1, precioUnitario: 9000 }], metodoPago: "efectivo", operacionId }]);
  });

  it("ofrece los cinco métodos de pago y pide elegir uno", async () => {
    montar();
    await agregar(FUNDA);
    const metodos = screen.getByRole("group", { name: "Método de pago" });
    expect(within(metodos).getAllByRole("button").map((b) => b.textContent)).toEqual(["Efectivo", "Transferencia", "Débito", "Crédito", "Mercado Pago"]);
    tocar(/^Cobrar/);
    expect(screen.getByRole("alert")).toHaveTextContent("Elegí el método de pago.");
    tocar("Mercado Pago");
    expect(screen.getByRole("button", { name: "Mercado Pago" })).toHaveAttribute("aria-pressed", "true");
  });

  it("un celular que ya no está se marca y se puede quitar; el resto queda", async () => {
    let intentos = 0;
    montar({
      cobrar: () =>
        intentos++ === 0
          ? json({ title: "x", codigo: "celulares_no_disponibles", celulares: [{ celularId: iphone.celularId, nombre: "iPhone 13" }] }, 409)
          : json(venta(), 201),
    });
    await agregar(FUNDA);
    await agregar(`${IPHONE} · Azul`);
    fireEvent.change(screen.getByLabelText("Garantía del celular"), { target: { value: "sin_garantia" } });
    tocar("Efectivo");
    tocar(/^Cobrar/);

    expect(await screen.findByRole("alert")).toHaveTextContent(`El ${IPHONE} ya no está disponible. Quitalo para seguir.`);
    expect(renglon(IPHONE)).toHaveTextContent("Ya no está disponible.");
    expect(renglon(FUNDA)).not.toHaveTextContent("Ya no está disponible.");
    const quitar = within(renglon(IPHONE)).getByRole("button", { name: `Quitar ${IPHONE}` });
    await waitFor(() => expect(quitar).toHaveFocus());
    // Insistir sin quitarlo no vuelve a pedir.
    tocar(/^Cobrar/);
    expect(cobros()).toHaveLength(1);

    fireEvent.click(quitar);
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
    fireEvent.click(botonCobrar(10000));
    await comprobante();
    expect(cobros()[1]).toEqual({ items: [{ varianteId: "v1", cantidad: 1 }], metodoPago: "efectivo", operacionId });
    expect(operaciones()[1]).not.toBe(operaciones()[0]);
  });

  it("si no alcanza el stock dice cuánto queda en el renglón", async () => {
    montar({
      cobrar: () =>
        json(
          { title: "x", codigo: "sin_stock_suficiente", items: [{ varianteId: "v1", productoNombre: "Funda MagSafe", varianteNombre: "Negra", cantidad: 2, disponible: 1 }] },
          409,
        ),
    });
    await agregar(FUNDA);
    tocar(`+1 ${FUNDA}`);
    tocar("Efectivo");
    tocar(/^Cobrar/);
    expect(await screen.findByRole("alert")).toHaveTextContent(`Queda 1 de ${FUNDA}. Bajá la cantidad para seguir.`);
    expect(renglon(FUNDA)).toHaveTextContent("Queda 1.");
    tocar(`Una menos de ${FUNDA}`);
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
    expect(renglon(FUNDA)).not.toHaveTextContent("Queda 1.");
  });

  it("dice el motivo que da el servidor", async () => {
    montar({ cobrar: () => json({ title: "No tenés permiso para vender celulares.", codigo: "sin_permiso_celulares" }, 403) });
    await agregar(FUNDA);
    tocar("Efectivo");
    tocar(/^Cobrar/);
    expect(await screen.findByRole("alert")).toHaveTextContent("No tenés permiso para vender celulares.");
    expect(renglon(FUNDA)).toBeInTheDocument();
  });

  it("si se corta la conexión al cobrar no se pierde nada y manda a mirar las ventas de hoy", async () => {
    montar({ cobrar: () => Promise.reject(new TypeError("Failed to fetch")) });
    await agregar(FUNDA);
    tocar("Efectivo");
    tocar(/^Cobrar/);
    const aviso = await screen.findByRole("alert");
    expect(aviso).toHaveTextContent("no sabemos si la venta quedó registrada");
    expect(within(aviso).getByRole("link", { name: "Ver las ventas de hoy" })).toHaveAttribute("href", "/mostrador/ventas");
    expect(renglon(FUNDA)).toBeInTheDocument();
    expect(screen.getByRole("button", { name: /^Cobrar/ })).toBeEnabled();
  });

  it("después de un corte, cobrar de nuevo manda la misma operación y la venta siguiente es otra", async () => {
    let cortes = 1;
    montar({ cobrar: () => (cortes-- > 0 ? Promise.reject(new TypeError("Failed to fetch")) : json(venta(), 201)) });
    await agregar(FUNDA);
    tocar("Efectivo");
    tocar(/^Cobrar/);
    expect(await screen.findByRole("alert")).toHaveTextContent("si ya estaba, no se registra dos veces");
    tocar(/^Cobrar/);
    await comprobante();
    await agregar(FUNDA);
    tocar("Efectivo");
    tocar(/^Cobrar/);
    await waitFor(() => expect(operaciones()).toHaveLength(3));
    expect(operaciones()[1]).toBe(operaciones()[0]);
    expect(operaciones()[2]).not.toBe(operaciones()[0]);
  });

  it("si la venta en duda sí se había registrado y se cobra otra cosa, lo avisa", async () => {
    let respuesta: () => Response | Promise<Response> = () => json({}, 500);
    montar({ cobrar: () => respuesta() });
    await agregar(FUNDA);
    tocar("Efectivo");
    tocar(/^Cobrar/);
    await screen.findByRole("alert");
    tocar("Débito");
    respuesta = () => json({ title: "x", codigo: "operacion_repetida" }, 409);
    tocar(/^Cobrar/);
    const aviso = await screen.findByRole("alert");
    expect(aviso).toHaveTextContent("Una venta anterior que había quedado en duda sí se registró.");
    expect(within(aviso).getByRole("link", { name: "Ver las ventas de hoy" })).toBeInTheDocument();
    respuesta = () => json(venta(), 201);
    tocar(/^Cobrar/);
    await comprobante();
    expect(operaciones()[1]).toBe(operaciones()[0]);
    expect(operaciones()[2]).not.toBe(operaciones()[0]);
  });

  it.each(["sin-internet", "sin-servidor"] as const)("%s: Cobrar queda desactivado con el motivo y vuelve solo", async (conexion) => {
    const { conConexion } = montar({ conexion });
    await agregar(FUNDA);
    tocar("Efectivo");
    const cobrar = screen.getByRole("button", { name: /^Cobrar/ });
    expect(cobrar).toBeDisabled();
    expect(cobrar).toHaveAttribute("title", MOTIVO_SIN_CONEXION);
    fireEvent.click(cobrar);
    expect(cobros()).toHaveLength(0);
    conConexion("en-linea");
    expect(cobrar).toBeEnabled();
    expect(cobrar).not.toHaveAttribute("title");
  });
});

describe("la venta en curso no se pierde", () => {
  it("salir y volver la conserva aunque Next haya descartado la pantalla; otra cuenta no la ve", async () => {
    const { unmount } = montar();
    await agregar(`${IPHONE} · Azul`);
    fireEvent.change(screen.getByLabelText("Garantía del celular"), { target: { value: "30_dias" } });
    tocar("Agregar nota");
    fireEvent.change(screen.getByLabelText("Nota (opcional)"), { target: { value: "Para regalo" } });
    tocar("Efectivo");
    unmount();

    const segunda = montar();
    expect(renglon(IPHONE)).toBeInTheDocument();
    expect(screen.getByLabelText("Garantía del celular")).toHaveValue("30_dias");
    expect(screen.getByLabelText("Nota (opcional)")).toHaveValue("Para regalo");
    expect(screen.getByRole("button", { name: "Efectivo" })).toHaveAttribute("aria-pressed", "true");
    segunda.unmount();

    act(() => conservarVentaDe("u2"));
    montar();
    expect(estaVenta()).toHaveTextContent("Tocá Agregar");
  });

  it("si se cierra la sesión con el cobro en camino, el comprobante no le queda a nadie", async () => {
    let responder!: (r: Response) => void;
    montar({ cobrar: () => new Promise<Response>((r) => (responder = r)) });
    await agregar(FUNDA);
    tocar("Efectivo");
    tocar(/^Cobrar/);
    await waitFor(() => expect(cobros()).toHaveLength(1));
    act(() => conservarVentaDe(null));
    await act(async () => responder(json(venta(), 201)));
    expect(leerVenta("u1").comprobante).toBeNull();
  });
});

describe("la barra del teléfono", () => {
  let avisar!: (aLaVista: boolean) => void;
  beforeEach(() => {
    vi.stubGlobal(
      "IntersectionObserver",
      class {
        constructor(alCambiar: (entradas: { isIntersecting: boolean }[]) => void) {
          avisar = (isIntersecting) => act(() => alCambiar([{ isIntersecting }]));
        }
        observe() {}
        disconnect() {}
      },
    );
  });
  const barra = () => screen.queryByRole("button", { name: /Ver venta$/ });

  it("aparece con algo en la venta y fuera de la vista, dice cómo va y lleva hasta ella", async () => {
    const acercar = vi.fn();
    Element.prototype.scrollIntoView = acercar;
    document.documentElement.setAttribute("data-animaciones", "off");
    montar();
    await lista("Accesorios");
    avisar(false);
    expect(barra()).not.toBeInTheDocument();
    await agregar(FUNDA);
    tocar(`+1 ${FUNDA}`);
    await agregar(`${IPHONE} · Azul`);
    expect(barra()).toHaveTextContent(`3 productos · ${pesos(920000)} · Ver venta`);

    fireEvent.click(barra()!);
    expect(within(estaVenta()).getByRole("heading")).toHaveFocus();
    expect(acercar).toHaveBeenCalledWith({ block: "start", behavior: "auto" });
    avisar(true);
    expect(barra()).not.toBeInTheDocument();
  });
});

describe("+ Nuevo", () => {
  const CARGA = [...VENDEDOR, "celulares.gestionar", "accesorios.gestionar"];

  it("pregunta qué cargar, abre el formulario de siempre y al guardar va a la ficha", async () => {
    montar({ permisos: CARGA, crear: () => json({ id: "nuevo1" }, 201) });
    const nuevo = screen.getByRole("button", { name: "+ Nuevo" });
    expect(nuevo).toHaveAttribute("aria-expanded", "false");
    fireEvent.click(nuevo);
    expect(nuevo).toHaveAttribute("aria-expanded", "true");
    fireEvent.keyDown(screen.getByRole("button", { name: "Celular" }), { key: "Escape" });
    expect(nuevo).toHaveAttribute("aria-expanded", "false");
    expect(nuevo).toHaveFocus();

    fireEvent.click(nuevo);
    tocar("Accesorio");
    const formulario = screen.getByRole("form", { name: "Nuevo accesorio" });
    fireEvent.change(within(formulario).getByLabelText("Tipo"), { target: { value: "funda" } });
    fireEvent.change(within(formulario).getByLabelText("Nombre"), { target: { value: "Funda nueva" } });
    fireEvent.submit(formulario);
    await waitFor(() => expect(push).toHaveBeenCalledWith("/accesorios/nuevo1"));
    // Al volver de la ficha está la lista, no el formulario ya guardado.
    expect(screen.queryByRole("form", { name: "Nuevo accesorio" })).not.toBeInTheDocument();
    expect(campo()).toBeInTheDocument();
  });

  it("con un solo permiso abre ese formulario directamente, y sin ninguno no aparece", async () => {
    montar({ permisos: [...VENDEDOR, "accesorios.gestionar"] });
    tocar("Nuevo accesorio");
    expect(screen.getByRole("form", { name: "Nuevo accesorio" })).toBeInTheDocument();
    tocar("Cancelar");
    expect(campo()).toBeInTheDocument();
    cleanup();
    montar();
    expect(screen.queryByRole("button", { name: /Nuevo/ })).not.toBeInTheDocument();
  });
});

describe("ver también", () => {
  const enlaces = () =>
    within(screen.getByRole("navigation", { name: "Ver también" }))
      .getAllByRole("link")
      .map((a) => a.getAttribute("href"));

  it("lleva a los listados que el rol puede ver, ya filtrados", () => {
    montar();
    expect(enlaces()).toEqual([
      "/celulares?estado=reservado",
      "/celulares?estado=vendido",
      "/celulares?estado=oculto",
      "/celulares?pendiente=publicar",
      "/celulares?ver=todos",
      "/accesorios?ver=todos",
    ]);
    cleanup();
    montar({ permisos: SOLO_ACCESORIOS });
    expect(enlaces()).toEqual(["/accesorios?ver=todos"]);
    cleanup();
    montar({ permisos: ["ventas_mostrador.registrar"] });
    expect(screen.queryByRole("navigation", { name: "Ver también" })).not.toBeInTheDocument();
  });
});

describe("llegar desde la ficha de un celular", () => {
  const ruta = `/mostrador?celular=${iphone.celularId}`;

  it("llega agregado, lo dice y limpia la dirección para no repetirlo", async () => {
    montar({ ruta });
    expect(await screen.findByText(`Agregamos el ${IPHONE} a esta venta.`)).toBeInTheDocument();
    expect(renglon(IPHONE)).toBeInTheDocument();
    expect(window.location.search).toBe("");
    expect(pedidosA("/mostrador/celulares").filter((p) => p.url.searchParams.has("id"))).toHaveLength(1);
  });

  it("con otra venta a medio cargar se suma, y si ya estaba no se repite", async () => {
    montar();
    await agregar(FUNDA);
    act(() => abrir(ruta));
    await screen.findByText(`Agregamos el ${IPHONE} a esta venta.`);
    expect(renglon(FUNDA)).toBeInTheDocument();
    act(() => abrir(ruta));
    expect(await screen.findByText(`El ${IPHONE} ya está en esta venta.`)).toBeInTheDocument();
    expect(screen.getAllByRole("listitem", { name: IPHONE })).toHaveLength(1);
  });

  it("si ya no está disponible lo dice y no agrega nada", async () => {
    montar({ ruta, celulares: () => json(pagina([])) });
    expect(await screen.findByText("Ese celular ya no está disponible para vender.")).toBeInTheDocument();
    expect(estaVenta()).toHaveTextContent("Tocá Agregar");
    expect(window.location.search).toBe("");
  });

  it("un id mal escrito no se pide", async () => {
    montar({ ruta: "/mostrador?celular=../productos" });
    expect(await screen.findByText("Ese celular ya no está disponible para vender.")).toBeInTheDocument();
    expect(pedidosA("/mostrador/celulares").filter((p) => p.url.searchParams.has("id"))).toHaveLength(0);
  });

  it("si se corta la conexión se puede reintentar", async () => {
    let falla = true;
    montar({
      ruta,
      celulares: (url) => (url.searchParams.has("id") && falla ? Promise.reject(new TypeError("x")) : json(pagina([iphone]))),
    });
    const aviso = (await screen.findByText(/No se pudo agregar el celular/)).closest("p")!;
    falla = false;
    fireEvent.click(within(aviso).getByRole("button", { name: "Reintentar" }));
    expect(await screen.findByText(`Agregamos el ${IPHONE} a esta venta.`)).toBeInTheDocument();
  });
});

describe("con un servidor anterior", () => {
  const repuesto = { ...funda, varianteId: "r1", productoNombre: "Pantalla 13", tipoProducto: "repuesto" };
  const anterior: Servidor = {
    celulares: () => new Response(null, { status: 404 }),
    accesorios: (url) =>
      url.searchParams.get("q") ? json([funda, repuesto]) : json({ title: "Escribí entre 1 y 60", codigo: "texto_invalido" }, 400),
    // La venta tampoco trae `celulares`.
    cobrar: () => json(venta(), 201),
  };

  it("vende accesorios buscando, sin filtros, celulares, repuestos ni errores", async () => {
    montar(anterior);
    expect(await screen.findByText("Escribí el nombre, el modelo o el SKU de lo que se lleva el cliente.")).toBeInTheDocument();
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
    expect(screen.queryByRole("radio")).not.toBeInTheDocument();

    fireEvent.change(campo(), { target: { value: "13" } });
    expect(await lista("Accesorios")).toHaveTextContent("Funda MagSafe");
    expect(screen.queryByText("Pantalla 13")).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /^Ver más/ })).not.toBeInTheDocument();
    await agregar(FUNDA);
    tocar("Efectivo");
    tocar(/^Cobrar/);
    expect(await comprobante()).toHaveTextContent("V-000045");
  });

  it("al llegar desde una ficha manda a venderlo ahí, como antes", async () => {
    montar({ ...anterior, ruta: `/mostrador?celular=${iphone.celularId}` });
    expect(await screen.findByText(/Todavía no se pueden vender celulares desde acá/)).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Venderlo desde su ficha" })).toHaveAttribute("href", `/celulares/${iphone.celularId}?vender=1`);
  });
});

describe("con una venta en la dirección", () => {
  const ID = "0b6f6a52-6f0e-4c57-9d6c-2f1a3f0b7c11";
  const PERMISOS = [...VENDEDOR, "ventas_mostrador.anular"];
  const deAntes = (cambios: Partial<VentaDeMostrador> = {}) =>
    venta({ id: ID, numero: "V-000007", registradaEn: "2026-12-03T15:30:00Z", ...cambios });
  const montarVenta = (api: Servidor & { permisos?: string[] } = {}) =>
    montar({
      permisos: PERMISOS,
      ruta: `/mostrador?venta=${ID}`,
      leerVenta: () => json(deAntes()),
      anular: () => json(deAntes({ estado: "anulada" })),
      ...api,
    });
  const leidas = () => pedidos.filter((p) => p.metodo === "GET" && /\/mostrador\/ventas\/[^/]+$/.test(p.url.pathname));

  async function anularEn(vista: HTMLElement) {
    fireEvent.click(within(vista).getByRole("button", { name: "Anular V-000007" }));
    fireEvent.change(within(vista).getByLabelText("Motivo de la anulación de V-000007"), { target: { value: "Error de carga" } });
    fireEvent.click(within(vista).getByRole("button", { name: "Anular y devolver stock" }));
    await waitFor(() => expect(within(vista).queryByLabelText(/^Motivo de la anulación/)).not.toBeInTheDocument());
  }

  it("la muestra arriba de todo aunque no sea de hoy, sin quitarle el foco", async () => {
    montarVenta();
    const vista = await comprobante();
    expect(vista).toHaveTextContent("Comprobante V-000007");
    expect(vista).toHaveTextContent("3/12/26");
    expect(vista).toHaveTextContent("2 × Funda MagSafe (Negra)");
    expect(vista).toHaveTextContent("Pago: Efectivo");
    expect(vista.compareDocumentPosition(estaVenta()) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(campo()).not.toHaveFocus();
    expect(leidas()).toHaveLength(1);
  });

  it.each([
    ["on", "smooth"],
    ["off", "auto"],
  ])("al anular pide el motivo y el título queda a la vista y con el foco (animaciones %s)", async (animaciones, behavior) => {
    document.documentElement.setAttribute("data-animaciones", animaciones);
    const acercados: [Element, unknown][] = [];
    Element.prototype.scrollIntoView = function (this: Element, opciones?: boolean | ScrollIntoViewOptions) {
      acercados.push([this, opciones]);
    };
    montarVenta();
    const vista = await comprobante();
    expect(acercados).toEqual([]);

    fireEvent.click(within(vista).getByRole("button", { name: "Anular V-000007" }));
    fireEvent.click(within(vista).getByRole("button", { name: "Anular y devolver stock" }));
    expect(within(vista).getByRole("alert")).toHaveTextContent("Escribí el motivo");
    fireEvent.click(within(vista).getByRole("button", { name: "No anular" }));
    await anularEn(vista);

    expect(pedidosA(`/mostrador/ventas/${ID}/anular`, "POST").map((p) => p.cuerpo)).toEqual([{ motivo: "Error de carga" }]);
    const titulo = within(vista).getByRole("heading");
    await waitFor(() => expect(titulo).toHaveFocus());
    expect(titulo).toHaveAccessibleName("Comprobante V-000007 · Anulada");
    expect(within(titulo).getByText("V-000007")).toHaveClass("fin-nowrap");
    expect(acercados).toEqual([[titulo, { block: "nearest", behavior }]]);
    expect(within(vista).queryByRole("button", { name: /^Anular/ })).not.toBeInTheDocument();
  });

  it("con un celular avisa antes a dónde va a quedar", async () => {
    montarVenta({ leerVenta: () => json(deAntes({ celulares: [celularDeVenta], items: [] })) });
    const vista = await comprobante();
    fireEvent.click(within(vista).getByRole("button", { name: "Anular V-000007" }));
    expect(vista).toHaveTextContent("El iPhone 13 128 GB va a quedar en “Volver a publicar”.");
    expect(within(vista).getByRole("button", { name: "Anular la venta" })).toBeInTheDocument();
  });

  it("sin permiso de anular, o si ya está anulada, no lo ofrece", async () => {
    montarVenta({ permisos: VENDEDOR });
    expect(within(await comprobante()).queryByRole("button", { name: /^Anular/ })).not.toBeInTheDocument();
    cleanup();
    montarVenta({ leerVenta: () => json(deAntes({ estado: "anulada" })) });
    expect(within(await comprobante()).queryByRole("button", { name: /^Anular/ })).not.toBeInTheDocument();
  });

  it("lo que ya se cargó no se pierde al llegar ni al cerrarla", async () => {
    montarVenta();
    const vista = await comprobante();
    await agregar(FUNDA);
    // Agregar productos no cierra la venta que se está mirando.
    expect(vista).toBeInTheDocument();
    fireEvent.click(within(vista).getByRole("button", { name: "Nueva venta" }));
    expect(screen.queryByRole("region", { name: "Comprobante" })).not.toBeInTheDocument();
    expect(window.location.search).toBe("");
    expect(campo()).toHaveFocus();
    expect(renglon(FUNDA)).toBeInTheDocument();
  });

  it("al cobrar otra venta, el comprobante nuevo ocupa su lugar", async () => {
    montarVenta();
    await comprobante();
    await agregar(FUNDA);
    tocar("Efectivo");
    tocar(/^Cobrar/);
    await waitFor(async () => expect(await comprobante()).toHaveTextContent("V-000045"));
    expect(window.location.search).toBe("");
    await waitFor(() => expect(screen.getByRole("heading", { name: "Comprobante V-000045" })).toHaveFocus());
  });

  it("si no existe lo dice y la pantalla sigue usable", async () => {
    montarVenta({ leerVenta: () => json({ title: "No existe." }, 404) });
    expect(await screen.findByText("No encontramos esa venta.")).toBeInTheDocument();
    await agregar(FUNDA);
    expect(renglon(FUNDA)).toBeInTheDocument();
  });

  it.each(["no-es-un-id", ".", "..%2Fproductos", ""])("con un id mal escrito (%j) no pide nada", async (id) => {
    montar({ permisos: PERMISOS, ruta: `/mostrador?venta=${id}` });
    expect(await screen.findByText("No encontramos esa venta.")).toBeInTheDocument();
    await lista("Accesorios");
    expect(leidas()).toHaveLength(0);
  });

  it("si falla la conexión ofrece reintentar", async () => {
    let falla = true;
    montarVenta({ leerVenta: () => (falla ? Promise.reject(new TypeError("Failed to fetch")) : json(deAntes())) });
    expect(await screen.findByText("No se pudo cargar la venta.", { exact: false })).toBeInTheDocument();
    falla = false;
    tocar("Reintentar");
    expect(await comprobante()).toHaveTextContent("V-000007");
  });

  it("sin el parámetro no pide ninguna y el buscador arranca con el foco", async () => {
    montar();
    await lista("Accesorios");
    expect(campo()).toHaveFocus();
    expect(leidas()).toHaveLength(0);
  });

  it("en el teléfono el foco no va al buscador: el teclado taparía la lista", async () => {
    vi.stubGlobal("matchMedia", (consulta: string) => ({ matches: consulta === "(pointer: coarse)" }));
    montar();
    await lista("Accesorios");
    expect(campo()).not.toHaveFocus();
  });

  it("la dirección de otra pantalla no la toca", async () => {
    montar();
    await lista("Accesorios");
    act(() => abrir(`/ventas?venta=${ID}`));
    expect(screen.queryByText("Cargando la venta…")).not.toBeInTheDocument();
    expect(leidas()).toHaveLength(0);
  });
});
