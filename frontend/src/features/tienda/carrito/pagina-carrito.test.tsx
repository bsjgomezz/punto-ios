import { act, cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { renderConservada } from "@/lib/pantalla-conservada.test-utils";

const mocks = vi.hoisted(() => ({
  sesion: { estado: "sin-sesion" as string, sesion: null as unknown, recargar: () => undefined },
  user: null as null | { uid: string; getIdToken: () => Promise<string> },
}));

vi.mock("@/features/auth/use-sesion", () => ({ useSesion: () => mocks.sesion }));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user }) }));

/** Como el router de Next: `history.replaceState` cambia la dirección y useSearchParams se vuelve a leer. */
const direccion = vi.hoisted(() => {
  const oyentes = new Set<() => void>();
  return {
    avisar: () => oyentes.forEach((oyente) => oyente()),
    suscribir: (oyente: () => void) => {
      oyentes.add(oyente);
      return () => void oyentes.delete(oyente);
    },
  };
});
vi.mock("next/navigation", async () => {
  const { useMemo, useSyncExternalStore } = await import("react");
  return {
    useSearchParams: () => {
      const consulta = useSyncExternalStore(direccion.suscribir, () => window.location.search);
      return useMemo(() => new URLSearchParams(consulta), [consulta]);
    },
  };
});

import { CLAVE_CARRITO, CLAVE_CELULARES, reiniciarAlmacenLocal } from "./almacen-local";
import { CarritoProvider } from "./carrito-provider";
import {
  carritoDe,
  celularDeEjemplo,
  comprobanteDeEjemplo,
  cuerpoDe,
  itemDeEjemplo,
  json,
  llamadasA,
  pedidoDeEjemplo,
  pedidoPorTransferencia,
  problema,
  stubServidor,
  type Manejador,
} from "./ejemplos-carrito.test-utils";
import { PaginaCarrito } from "./pagina-carrito";

const plano = (texto: string | null | undefined) => (texto ?? "").replace(/\s/g, " ");

function renderPagina() {
  return render(
    <CarritoProvider>
      <PaginaCarrito />
    </CarritoProvider>,
  );
}

function enNavegador(lineas: { varianteId: string; cantidad: number }[]) {
  localStorage.setItem(CLAVE_CARRITO, JSON.stringify(lineas));
}

function comoCliente() {
  mocks.sesion = {
    estado: "cliente",
    sesion: { tipo: "cliente", email: "ana@gmail.com", nombre: "Ana" },
    recargar: () => undefined,
  };
  mocks.user = { uid: "uid-ana", getIdToken: () => Promise.resolve("token-ana") };
}

const RUTA_OPCIONES = "GET /api/v1/mi-cuenta/opciones-de-pago";
const opcionesDePago = (transferenciaDisponible: boolean, horasDeReserva = 12) => () =>
  json({ transferenciaDisponible, horasDeReserva });

/** El botón aparece cuando ya se sabe cómo se puede pagar. */
const confirmar = async () => fireEvent.click(await screen.findByRole("button", { name: "Confirmar pedido" }));

/** Cliente con un carrito en la cuenta; `carritos` se va consumiendo en cada GET (el último se repite). */
function servidorDeCliente(carritos: ReturnType<typeof carritoDe>[], extra: Record<string, Manejador> = {}) {
  const pendientes = [...carritos];
  return stubServidor({
    "GET /api/v1/mi-cuenta/carrito": () => json(pendientes.length > 1 ? pendientes.shift()! : pendientes[0]),
    ...extra,
  });
}

const replaceState = window.history.replaceState.bind(window.history);

beforeEach(() => {
  replaceState(null, "", "/tienda/carrito");
  vi.spyOn(window.history, "replaceState").mockImplementation((...args) => {
    replaceState(...args);
    direccion.avisar();
  });
  localStorage.clear();
  reiniciarAlmacenLocal();
  vi.stubEnv("NEXT_PUBLIC_WHATSAPP_NUMERO", "5493498522613");
  mocks.sesion = { estado: "sin-sesion", sesion: null, recargar: () => undefined };
  mocks.user = null;
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.unstubAllEnvs();
  vi.restoreAllMocks();
});

describe("PaginaCarrito: contenido", () => {
  it("vacío invita a ver los accesorios", () => {
    stubServidor({});
    renderPagina();

    expect(screen.getByRole("heading", { name: "Tu carrito está vacío" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Ver accesorios" })).toHaveAttribute("href", "/tienda");
  });

  it("muestra cada fila con foto, nombres, precio, cantidad, subtotal y los problemas en la fila", async () => {
    enNavegador([
      { varianteId: "v2", cantidad: 2 },
      { varianteId: "v3", cantidad: 1 },
      { varianteId: "v4", cantidad: 9 },
      { varianteId: "v9", cantidad: 1 },
    ]);
    stubServidor({
      "POST /api/v1/publico/accesorios/carrito": () =>
        json(
          carritoDe([
            itemDeEjemplo(),
            itemDeEjemplo({ varianteId: "v3", varianteNombre: "iPhone 15 · Verde", problema: "sin_stock", cantidadMaxima: 0, cantidad: 1 }),
            itemDeEjemplo({
              varianteId: "v4",
              productoNombre: "Cargador 20 W",
              varianteNombre: "",
              precio: 18000,
              cantidad: 3,
              cantidadMaxima: 3,
              problema: "cantidad_reducida",
            }),
            itemDeEjemplo({
              varianteId: "v9",
              productoNombre: "",
              varianteNombre: "",
              precio: 0,
              cantidad: 1,
              cantidadMaxima: 0,
              fotoId: null,
              problema: "no_disponible",
            }),
          ]),
        ),
    });
    renderPagina();

    const lista = await screen.findByRole("list");
    const filas = within(lista).getAllByRole("listitem");
    expect(filas).toHaveLength(4);

    expect(within(filas[0]).getByRole("link", { name: "Funda de silicona MagSafe" })).toHaveAttribute("href", "/tienda/a1");
    expect(filas[0]).toHaveTextContent("iPhone 15 · Lila");
    expect(plano(filas[0].textContent)).toContain("$ 25.000 c/u");
    expect(plano(filas[0].textContent)).toContain("$ 50.000");
    const cantidad = within(filas[0]).getByRole("combobox", {
      name: "Cantidad de Funda de silicona MagSafe (iPhone 15 · Lila)",
    });
    expect(cantidad).toHaveValue("2");
    expect(within(cantidad).getAllByRole("option")).toHaveLength(10);

    expect(filas[1]).toHaveTextContent("Sin stock");
    expect(within(filas[1]).queryByRole("combobox")).not.toBeInTheDocument();
    expect(filas[2]).toHaveTextContent("Te dejamos 3, es lo que hay");
    expect(within(within(filas[2]).getByRole("combobox")).getAllByRole("option")).toHaveLength(3);
    expect(filas[3]).toHaveTextContent("Producto no disponible");
    expect(filas[3]).toHaveTextContent("Ya no está disponible");

    expect(within(filas[1]).getByRole("button", { name: "Quitar Funda de silicona MagSafe (iPhone 15 · Verde)" })).toBeInTheDocument();
    expect(within(filas[2]).getByRole("button", { name: "Quitar Cargador 20 W" })).toBeInTheDocument();

    // Total: la funda (50.000) + 3 cargadores (54.000); sin los que no se pueden comprar.
    expect(plano(screen.getByText("Total").nextElementSibling?.textContent)).toBe("$ 104.000");
  });

  it("cambiar la cantidad y quitar actualizan el carrito del navegador", async () => {
    enNavegador([
      { varianteId: "v2", cantidad: 2 },
      { varianteId: "v3", cantidad: 1 },
    ]);
    const fetchMock = stubServidor({
      "POST /api/v1/publico/accesorios/carrito": (init) => {
        const { items } = JSON.parse(String(init?.body)) as { items: { varianteId: string; cantidad: number }[] };
        return json(carritoDe(items.map((l) => itemDeEjemplo({ varianteId: l.varianteId, cantidad: l.cantidad }))));
      },
    });
    renderPagina();

    const [primera] = await screen.findAllByRole("combobox");
    fireEvent.change(primera, { target: { value: "4" } });
    expect(JSON.parse(localStorage.getItem(CLAVE_CARRITO)!)).toEqual([
      { varianteId: "v2", cantidad: 4 },
      { varianteId: "v3", cantidad: 1 },
    ]);
    await waitFor(() => expect(plano(screen.getByText("Total").nextElementSibling?.textContent)).toBe("$ 125.000"));

    fireEvent.click(screen.getAllByRole("button", { name: /^Quitar / })[1]);
    expect(JSON.parse(localStorage.getItem(CLAVE_CARRITO)!)).toEqual([{ varianteId: "v2", cantidad: 4 }]);
    await waitFor(() => expect(screen.getAllByRole("listitem")).toHaveLength(1));
    expect(llamadasA(fetchMock, "POST", "/api/v1/publico/accesorios/carrito").length).toBeGreaterThanOrEqual(3);
  });

  it("si no se puede cambiar un producto, el error sale en su fila", async () => {
    comoCliente();
    const otro = itemDeEjemplo({ varianteId: "v3", productoNombre: "Cable USB-C", varianteNombre: "1 m" });
    servidorDeCliente([carritoDe([itemDeEjemplo(), otro])], { "PUT /api/v1/mi-cuenta/carrito": () => json({}, 500) });
    renderPagina();

    fireEvent.change(await screen.findByRole("combobox", { name: /Cable USB-C/ }), { target: { value: "4" } });

    const alerta = await screen.findByRole("alert");
    expect(alerta).toHaveTextContent("No pudimos actualizar el carrito.");
    expect(alerta.closest("li")).toHaveTextContent("Cable USB-C");
    // Después de los botones: no los corre ni los tapa.
    expect(screen.getByRole("button", { name: /^Quitar Cable USB-C/ }).nextElementSibling).toBe(alerta);
  });

  it.each([
    ["un accesorio", carritoDe([itemDeEjemplo()]), /^Quitar Funda/],
    ["un iPhone", carritoDe([], [celularDeEjemplo()]), /^Quitar iPhone 13/],
  ])("si no se puede quitar lo único que hay (%s), vuelve con el error en su fila", async (_, carrito, quitar) => {
    comoCliente();
    servidorDeCliente([carrito], { "PUT /api/v1/mi-cuenta/carrito": () => json({}, 500) });
    renderPagina();

    fireEvent.click(await screen.findByRole("button", { name: quitar }));

    const alerta = await screen.findByRole("alert");
    expect(alerta).toHaveTextContent("No pudimos actualizar el carrito.");
    expect(alerta.closest("li")).toContainElement(screen.getByRole("button", { name: quitar }));
  });

  it("si lo quitado no vuelve a la lista porque tampoco se pudo releer, el error se muestra igual", async () => {
    comoCliente();
    const lecturas = [json(carritoDe([itemDeEjemplo()]))];
    stubServidor({ "GET /api/v1/mi-cuenta/carrito": () => lecturas.shift() ?? json({}, 500) });
    renderPagina();

    fireEvent.click(await screen.findByRole("button", { name: /^Quitar Funda/ }));

    expect(await screen.findByRole("alert")).toHaveTextContent("No pudimos actualizar el carrito.");
  });

  it("si no puede cargar el carrito avisa y permite reintentar", async () => {
    enNavegador([{ varianteId: "v2", cantidad: 2 }]);
    const respuestas = [json({}, 500), json(carritoDe([itemDeEjemplo()]))];
    stubServidor({ "POST /api/v1/publico/accesorios/carrito": () => respuestas.shift()! });
    renderPagina();

    expect(await screen.findByRole("alert")).toHaveTextContent("No pudimos cargar tu carrito.");
    fireEvent.click(screen.getByRole("button", { name: "Reintentar" }));
    expect(await screen.findByRole("link", { name: "Funda de silicona MagSafe" })).toBeInTheDocument();
  });
});

describe("PaginaCarrito: hacer el pedido", () => {
  it("sin sesión lleva a ingresar y volver al carrito", async () => {
    enNavegador([{ varianteId: "v2", cantidad: 2 }]);
    stubServidor({ "POST /api/v1/publico/accesorios/carrito": () => json(carritoDe([itemDeEjemplo()])) });
    renderPagina();

    expect(await screen.findByText("Para hacer el pedido ingresá o creá tu cuenta.")).toBeInTheDocument();
    const enlace = screen.getByRole("link", { name: "Ingresar o crear cuenta" });
    expect(new URL(enlace.getAttribute("href")!, "http://x").searchParams.get("volver")).toBe("/tienda/carrito");
    expect(enlace.getAttribute("href")!.startsWith("/ingresar?")).toBe(true);
    expect(screen.queryByRole("button", { name: "Confirmar pedido" })).not.toBeInTheDocument();
  });

  it("una sesión del personal ve el carrito del navegador y el aviso", async () => {
    mocks.sesion = { estado: "personal", sesion: null, recargar: () => undefined };
    mocks.user = { uid: "uid-gus", getIdToken: () => Promise.resolve("token") };
    enNavegador([{ varianteId: "v2", cantidad: 2 }]);
    stubServidor({ "POST /api/v1/publico/accesorios/carrito": () => json(carritoDe([itemDeEjemplo()])) });
    renderPagina();

    expect(await screen.findByText("Las cuentas del personal no hacen pedidos.")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Funda de silicona MagSafe" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Confirmar pedido" })).not.toBeInTheDocument();
  });

  it("un cliente confirma con retiro y ve la confirmación con WhatsApp y Mis compras", async () => {
    comoCliente();
    const fetchMock = servidorDeCliente([carritoDe([itemDeEjemplo()])], {
      "POST /api/v1/mi-cuenta/pedidos": () => json(pedidoDeEjemplo(), 201),
    });
    renderPagina();

    expect(
      await screen.findByText(
        "No se paga ahora: te escribimos para coordinar el pago y la entrega. Reservamos el stock 12 horas.",
      ),
    ).toBeInTheDocument();
    expect(screen.getByRole("radio", { name: "Retiro en el local" })).toBeChecked();
    fireEvent.change(screen.getByLabelText("Nota (opcional)"), { target: { value: "  Paso el viernes " } });
    fireEvent.click(screen.getByRole("button", { name: "Confirmar pedido" }));

    const titulo = await screen.findByRole("heading", { level: 1, name: "Recibimos tu pedido PED-000012" });
    await waitFor(() => expect(titulo).toHaveFocus());
    const [llamada] = llamadasA(fetchMock, "POST", "/api/v1/mi-cuenta/pedidos");
    expect(cuerpoDe(llamada)).toEqual({
      entrega: "retiro",
      direccion: null,
      nota: "Paso el viernes",
      totalVisto: 50000,
      formaDePago: "whatsapp",
      celularesVistos: [],
    });
    expect((llamada[1] as RequestInit).headers).toMatchObject({ Authorization: "Bearer token-ana" });

    expect(plano(screen.getByText(/^Total/).textContent)).toContain("$ 50.000");
    expect(screen.getByText(/^Te escribimos por WhatsApp/)).toHaveTextContent("Reservamos el stock 12 horas.");
    expect(window.location.search).toBe("");
    const whatsapp = screen.getByRole("link", { name: "Escribinos por WhatsApp por el pedido PED-000012" });
    expect(new URL(whatsapp.getAttribute("href")!).searchParams.get("text")).toBe("Hola, hice el pedido PED-000012.");
    expect(screen.getByRole("link", { name: "Ver mis compras" })).toHaveAttribute("href", "/mi-cuenta?pestana=compras");
  });

  it("al volver al carrito más tarde se ve el carrito, no la confirmación del pedido anterior", async () => {
    comoCliente();
    servidorDeCliente([carritoDe([itemDeEjemplo()])], { "POST /api/v1/mi-cuenta/pedidos": () => json(pedidoDeEjemplo(), 201) });
    const { irse, volver } = renderConservada(() => (
      <CarritoProvider>
        <PaginaCarrito />
      </CarritoProvider>
    ));
    await confirmar();
    await screen.findByRole("heading", { level: 1, name: "Recibimos tu pedido PED-000012" });
    irse();
    volver();
    expect(await screen.findByRole("heading", { level: 1, name: "Tu carrito" })).toBeInTheDocument();
    expect(screen.queryByText(/Recibimos tu pedido/)).not.toBeInTheDocument();
  });

  it("con envío pide la dirección antes de enviar", async () => {
    comoCliente();
    const fetchMock = servidorDeCliente([carritoDe([itemDeEjemplo()])], {
      "POST /api/v1/mi-cuenta/pedidos": () => json(pedidoDeEjemplo({ entrega: "envio" }), 201),
    });
    renderPagina();

    fireEvent.click(await screen.findByRole("radio", { name: /Envío/ }));
    expect(screen.getByText("El costo del envío lo coordinamos por WhatsApp.")).toBeInTheDocument();
    await confirmar();

    expect(await screen.findByText(/Escribí la dirección de envío/)).toBeInTheDocument();
    expect(screen.getByLabelText("Dirección de envío")).toHaveAttribute("aria-invalid", "true");
    expect(llamadasA(fetchMock, "POST", "/api/v1/mi-cuenta/pedidos")).toHaveLength(0);

    fireEvent.change(screen.getByLabelText("Dirección de envío"), { target: { value: "Belgrano 2450, San Justo" } });
    fireEvent.click(screen.getByRole("button", { name: "Confirmar pedido" }));
    await screen.findByRole("heading", { level: 1, name: "Recibimos tu pedido PED-000012" });
    expect(cuerpoDe(llamadasA(fetchMock, "POST", "/api/v1/mi-cuenta/pedidos")[0])).toMatchObject({
      entrega: "envio",
      direccion: "Belgrano 2450, San Justo",
      nota: null,
    });
  });

  it("perfil_incompleto lleva a Mis datos", async () => {
    comoCliente();
    servidorDeCliente([carritoDe([itemDeEjemplo()])], {
      "POST /api/v1/mi-cuenta/pedidos": () => problema(409, "perfil_incompleto", { campos: ["telefono"] }),
    });
    renderPagina();

    fireEvent.click(await screen.findByRole("button", { name: "Confirmar pedido" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("Para hacer el pedido necesitamos tu teléfono.");
    expect(screen.getByRole("link", { name: "Completar mis datos" })).toHaveAttribute("href", "/mi-cuenta?pestana=datos");
  });

  it("precios_cambiaron recarga el carrito y lo explica", async () => {
    comoCliente();
    const fetchMock = servidorDeCliente(
      [carritoDe([itemDeEjemplo()]), carritoDe([itemDeEjemplo({ precio: 27000 })])],
      { "POST /api/v1/mi-cuenta/pedidos": () => problema(409, "precios_cambiaron") },
    );
    renderPagina();

    fireEvent.click(await screen.findByRole("button", { name: "Confirmar pedido" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("Cambiaron algunos precios. Revisá el total y confirmá de nuevo.");
    await waitFor(() => expect(plano(screen.getByText("Total").nextElementSibling?.textContent)).toBe("$ 54.000"));
    expect(llamadasA(fetchMock, "GET", "/api/v1/mi-cuenta/carrito")).toHaveLength(2);
    expect(screen.getByRole("button", { name: "Confirmar pedido" })).toBeEnabled();
  });

  it("sin_stock_suficiente recarga el carrito y muestra el problema en la fila", async () => {
    comoCliente();
    servidorDeCliente(
      [
        carritoDe([itemDeEjemplo()]),
        carritoDe([itemDeEjemplo({ problema: "sin_stock", cantidadMaxima: 0 })]),
      ],
      { "POST /api/v1/mi-cuenta/pedidos": () => problema(409, "sin_stock_suficiente", { items: [{ varianteId: "v2", disponible: 0 }] }) },
    );
    renderPagina();

    fireEvent.click(await screen.findByRole("button", { name: "Confirmar pedido" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("Algunos productos ya no tienen stock suficiente.");
    expect(await screen.findByText("Sin stock")).toBeInTheDocument();
    expect(screen.getByText("Quitá los productos que no están disponibles para seguir.")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Confirmar pedido" })).toBeDisabled();
  });

  it("demasiados_pedidos lo explica y lleva a Mis compras", async () => {
    comoCliente();
    servidorDeCliente([carritoDe([itemDeEjemplo()])], {
      "POST /api/v1/mi-cuenta/pedidos": () => problema(409, "demasiados_pedidos"),
    });
    renderPagina();

    fireEvent.click(await screen.findByRole("button", { name: "Confirmar pedido" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("Ya tenés 3 pedidos en curso.");
    expect(screen.getByRole("link", { name: "Ver mis compras" })).toHaveAttribute("href", "/mi-cuenta?pestana=compras");
  });

  it("carrito_vacio recarga y muestra el carrito vacío", async () => {
    comoCliente();
    servidorDeCliente([carritoDe([itemDeEjemplo()]), carritoDe([])], {
      "POST /api/v1/mi-cuenta/pedidos": () => problema(409, "carrito_vacio"),
    });
    renderPagina();

    fireEvent.click(await screen.findByRole("button", { name: "Confirmar pedido" }));

    expect(await screen.findByRole("heading", { name: "Tu carrito está vacío" })).toBeInTheDocument();
  });

  it("con una cantidad reducida guarda lo que se ve antes de crear el pedido", async () => {
    comoCliente();
    const reducido = carritoDe([itemDeEjemplo({ cantidad: 3, cantidadMaxima: 3, problema: "cantidad_reducida" })]);
    const fetchMock = servidorDeCliente([reducido], {
      "PUT /api/v1/mi-cuenta/carrito": () => json(carritoDe([itemDeEjemplo({ cantidad: 3, cantidadMaxima: 3 })])),
      "POST /api/v1/mi-cuenta/pedidos": () => json(pedidoDeEjemplo({ total: 75000 }), 201),
    });
    renderPagina();

    expect(await screen.findByText("Te dejamos 3, es lo que hay")).toBeInTheDocument();
    await confirmar();

    await screen.findByRole("heading", { level: 1, name: "Recibimos tu pedido PED-000012" });
    expect(cuerpoDe(llamadasA(fetchMock, "PUT", "/api/v1/mi-cuenta/carrito")[0])).toEqual({
      items: [{ varianteId: "v2", cantidad: 3 }],
    });
    expect(cuerpoDe(llamadasA(fetchMock, "POST", "/api/v1/mi-cuenta/pedidos")[0])).toMatchObject({ totalVisto: 75000 });
    const orden = fetchMock.mock.calls.map(([, init]) => init?.method ?? "GET");
    expect(orden.indexOf("PUT")).toBeLessThan(orden.indexOf("POST"));
  });

  it("un 429 usa el mensaje de límite", async () => {
    comoCliente();
    servidorDeCliente([carritoDe([itemDeEjemplo()])], {
      "POST /api/v1/mi-cuenta/pedidos": () => problema(429, "demasiadas_consultas", { reintentarEnSegundos: 60 }),
    });
    renderPagina();

    fireEvent.click(await screen.findByRole("button", { name: "Confirmar pedido" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("Probá de nuevo en 1 minuto.");
  });
});

describe("PaginaCarrito: iPhones", () => {
  const PEDIDOS = "/api/v1/mi-cuenta/pedidos";
  const CARRITO = "/api/v1/mi-cuenta/carrito";
  const conProblema = (cambios: Parameters<typeof celularDeEjemplo>[0] = {}) =>
    celularDeEjemplo({ problema: "no_disponible", precio: 0, ...cambios });
  const noDisponible = () =>
    problema(409, "celulares_no_disponibles", {
      title: "El iPhone 13 128 GB Azul ya no está disponible. Sacalo del carrito para seguir.",
      celulares: [{ celularId: "c1", nombre: "iPhone 13 128 GB Azul" }],
    });

  it("van primero, en la misma lista, con foto, enlace a la ficha y precio, y sin selector de cantidad", async () => {
    localStorage.setItem(CLAVE_CELULARES, '["c1"]');
    enNavegador([{ varianteId: "v2", cantidad: 2 }]);
    stubServidor({
      "POST /api/v1/publico/accesorios/carrito": () => json(carritoDe([itemDeEjemplo()], [celularDeEjemplo()])),
    });
    renderPagina();

    const [iphone, funda] = await screen.findAllByRole("listitem");
    expect(funda).toHaveTextContent("Funda de silicona MagSafe");
    expect(within(iphone).getByRole("link", { name: "iPhone 13" })).toHaveAttribute("href", "/equipos/c1");
    expect(iphone).toHaveTextContent("128 GB · Azul");
    expect(plano(iphone.querySelector(".car-item-subtotal")?.textContent)).toBe("$ 850.000");
    expect(iphone.querySelector("img")?.getAttribute("src")).toMatch(/\/api\/v1\/publico\/celulares\/c1\/fotos\/fc1$/);
    expect(within(iphone).queryByRole("combobox")).not.toBeInTheDocument();
    expect(plano(screen.getByText("Total").nextElementSibling?.textContent)).toBe("$ 900.000");

    fireEvent.click(within(iphone).getByRole("button", { name: "Quitar iPhone 13 128 GB Azul" }));
    expect(localStorage.getItem(CLAVE_CELULARES)).toBeNull();
    await waitFor(() => expect(screen.getAllByRole("listitem")).toHaveLength(1));
  });

  it("un carrito solo con un iPhone no está vacío", async () => {
    localStorage.setItem(CLAVE_CELULARES, '["c1"]');
    stubServidor({
      "POST /api/v1/publico/accesorios/carrito": () => json(carritoDe([], [celularDeEjemplo()])),
    });
    renderPagina();

    expect(await screen.findByRole("link", { name: "iPhone 13" })).toBeInTheDocument();
    expect(screen.queryByText("Tu carrito está vacío")).not.toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Ingresar o crear cuenta" })).toBeInTheDocument();

    fireEvent.click(screen.getByRole("button", { name: "Quitar iPhone 13 128 GB Azul" }));
    expect(await screen.findByRole("heading", { name: "Tu carrito está vacío" })).toBeInTheDocument();
  });

  it("manda celularesVistos con los iPhones que se ven", async () => {
    comoCliente();
    const celulares = [celularDeEjemplo(), celularDeEjemplo({ celularId: "c2", modelo: "iPhone 14", precio: 1200000 })];
    const fetchMock = servidorDeCliente([carritoDe([itemDeEjemplo()], celulares)], {
      [`POST ${PEDIDOS}`]: () => json(pedidoDeEjemplo({ total: 2100000 }), 201),
    });
    renderPagina();
    await confirmar();

    await screen.findByRole("heading", { level: 1, name: "Recibimos tu pedido PED-000012" });
    expect(cuerpoDe(llamadasA(fetchMock, "POST", PEDIDOS)[0])).toEqual({
      entrega: "retiro",
      direccion: null,
      nota: null,
      totalVisto: 2100000,
      formaDePago: "whatsapp",
      celularesVistos: ["c1", "c2"],
    });
  });

  it("uno no disponible lo dice, sin enlace ni precio, y bloquea la confirmación", async () => {
    comoCliente();
    const sinNombre = conProblema({ celularId: "c9", marca: "", modelo: "", almacenamiento: "", color: null, fotoId: null });
    const fetchMock = servidorDeCliente([carritoDe([itemDeEjemplo()], [conProblema(), sinNombre])], {
      [`PUT ${CARRITO}`]: () => json(carritoDe([itemDeEjemplo()], [conProblema()])),
    });
    renderPagina();

    const [vendido, borrado] = await screen.findAllByRole("listitem");
    expect(vendido).toHaveAttribute("data-problema", "no_disponible");
    expect(vendido).toHaveTextContent("iPhone 13");
    expect(vendido).toHaveTextContent("Ya no está disponible: se vendió o se reservó");
    expect(within(vendido).queryByRole("link")).not.toBeInTheDocument();
    expect(vendido.textContent).not.toContain("$");
    expect(borrado).toHaveTextContent("iPhone no disponible");

    expect(await screen.findByRole("button", { name: "Confirmar pedido" })).toBeDisabled();
    expect(screen.getByText("Quitá los productos que no están disponibles para seguir.")).toBeInTheDocument();
    fireEvent.submit(document.querySelector("form.car-form")!);
    expect(llamadasA(fetchMock, "POST", PEDIDOS)).toHaveLength(0);

    fireEvent.click(within(borrado).getByRole("button", { name: "Quitar iPhone no disponible" }));
    await waitFor(() => expect(screen.getAllByRole("listitem")).toHaveLength(2));
    expect(screen.getByRole("button", { name: "Confirmar pedido" })).toBeDisabled();
  });

  it("si otro lo compró dice cuál es y ofrece sacarlo del carrito", async () => {
    comoCliente();
    const pedidos = [noDisponible, () => json(pedidoDeEjemplo(), 201)];
    const fetchMock = servidorDeCliente(
      [carritoDe([itemDeEjemplo()], [celularDeEjemplo()]), carritoDe([itemDeEjemplo()], [conProblema()])],
      {
        [`POST ${PEDIDOS}`]: () => pedidos.shift()!(),
        [`PUT ${CARRITO}`]: () => json(carritoDe([itemDeEjemplo()])),
      },
    );
    renderPagina();
    await confirmar();

    expect(await screen.findByRole("alert")).toHaveTextContent("El iPhone 13 128 GB Azul ya no está disponible.");
    // Relee el carrito: la fila queda marcada y no se puede confirmar.
    expect(await screen.findByText("Ya no está disponible: se vendió o se reservó")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Confirmar pedido" })).toBeDisabled();

    const sacar = screen.getByRole("button", { name: "Sacar del carrito" });
    expect(sacar).toHaveClass("btn", "btn-quiet", "cj-boton");
    expect(sacar).toHaveAttribute("type", "button");
    fireEvent.click(sacar);
    await waitFor(() => expect(llamadasA(fetchMock, "PUT", CARRITO)).toHaveLength(1));
    expect(cuerpoDe(llamadasA(fetchMock, "PUT", CARRITO)[0])).toEqual({
      items: [{ varianteId: "v2", cantidad: 2 }],
      celulares: [],
    });
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();

    // Se puede seguir con lo que queda.
    await waitFor(() => expect(screen.getByRole("button", { name: "Confirmar pedido" })).toBeEnabled());
    await confirmar();
    await screen.findByRole("heading", { level: 1, name: "Recibimos tu pedido PED-000012" });
    expect(cuerpoDe(llamadasA(fetchMock, "POST", PEDIDOS)[1])).toMatchObject({ totalVisto: 50000, celularesVistos: [] });
  });

  it("con varios los saca todos", async () => {
    comoCliente();
    const dos = [celularDeEjemplo(), celularDeEjemplo({ celularId: "c2", modelo: "iPhone 14" })];
    const quedan = [carritoDe([itemDeEjemplo()], [conProblema({ celularId: "c2" })]), carritoDe([itemDeEjemplo()])];
    const fetchMock = servidorDeCliente(
      [carritoDe([itemDeEjemplo()], dos), carritoDe([itemDeEjemplo()], dos.map(({ celularId, modelo }) => conProblema({ celularId, modelo })))],
      {
        [`POST ${PEDIDOS}`]: () =>
          problema(409, "celulares_no_disponibles", {
            title: "Ya no están disponibles: iPhone 13 128 GB Azul y iPhone 14 128 GB Azul. Sacalos del carrito para seguir.",
            celulares: dos.map((c) => ({ celularId: c.celularId, nombre: c.modelo })),
          }),
        [`PUT ${CARRITO}`]: () => json(quedan.shift()!),
      },
    );
    renderPagina();
    await confirmar();
    expect(await screen.findAllByText("Ya no está disponible: se vendió o se reservó")).toHaveLength(2);

    fireEvent.click(screen.getByRole("button", { name: "Sacar del carrito" }));
    await waitFor(() => expect(screen.getAllByRole("listitem")).toHaveLength(1));
    await waitFor(() => expect(llamadasA(fetchMock, "PUT", CARRITO)).toHaveLength(2));
    expect(cuerpoDe(llamadasA(fetchMock, "PUT", CARRITO)[1]).celulares).toEqual([]);
    await waitFor(() => expect(screen.getByRole("button", { name: "Confirmar pedido" })).toBeEnabled());
  });

  it("si no lo puede sacar lo dice y deja intentarlo de nuevo", async () => {
    comoCliente();
    const respuestas = [json({}, 500), json(carritoDe([itemDeEjemplo()]))];
    const fetchMock = servidorDeCliente(
      [carritoDe([itemDeEjemplo()], [celularDeEjemplo()]), carritoDe([itemDeEjemplo()], [conProblema()])],
      { [`POST ${PEDIDOS}`]: noDisponible, [`PUT ${CARRITO}`]: () => respuestas.shift()! },
    );
    renderPagina();
    await confirmar();
    await screen.findByText("Ya no está disponible: se vendió o se reservó");

    fireEvent.click(screen.getByRole("button", { name: "Sacar del carrito" }));
    expect(await screen.findByText("No pudimos actualizar el carrito. Verificá tu conexión e intentá de nuevo.")).toBeInTheDocument();
    expect(await screen.findByText("Ya no está disponible: se vendió o se reservó")).toBeInTheDocument();

    fireEvent.click(await screen.findByRole("button", { name: "Sacar del carrito" }));
    await waitFor(() => expect(screen.getByRole("button", { name: "Confirmar pedido" })).toBeEnabled());
    expect(llamadasA(fetchMock, "PUT", CARRITO)).toHaveLength(2);
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
  });

  it("si se cortó la conexión al sacarlo lo dice aunque tampoco pueda releer el carrito", async () => {
    comoCliente();
    const lecturas = [
      () => json(carritoDe([itemDeEjemplo()], [celularDeEjemplo()])),
      () => json(carritoDe([itemDeEjemplo()], [conProblema()])),
    ];
    stubServidor({
      [`GET ${CARRITO}`]: () => (lecturas.shift() ?? (() => json({}, 500)))(),
      [`PUT ${CARRITO}`]: () => json({}, 500),
      [`POST ${PEDIDOS}`]: noDisponible,
    });
    renderPagina();
    await confirmar();
    await screen.findByText("Ya no está disponible: se vendió o se reservó");

    fireEvent.click(screen.getByRole("button", { name: "Sacar del carrito" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("No pudimos actualizar el carrito.");
  });

  it("si el error no dice cuáles son, muestra el motivo y relee el carrito", async () => {
    comoCliente();
    const title = "Ya no están disponibles algunos equipos.";
    servidorDeCliente(
      [carritoDe([itemDeEjemplo()], [celularDeEjemplo()]), carritoDe([itemDeEjemplo()], [conProblema()])],
      { [`POST ${PEDIDOS}`]: () => problema(409, "celulares_no_disponibles", { title }) },
    );
    renderPagina();
    await confirmar();

    expect(await screen.findByRole("alert")).toHaveTextContent(title);
    expect(await screen.findByText("Ya no está disponible: se vendió o se reservó")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Sacar del carrito" })).not.toBeInTheDocument();
  });

  it('si lo quita desde su fila, el aviso de "Sacar del carrito" se va', async () => {
    comoCliente();
    servidorDeCliente(
      [carritoDe([itemDeEjemplo()], [celularDeEjemplo()]), carritoDe([itemDeEjemplo()], [conProblema()])],
      { [`POST ${PEDIDOS}`]: noDisponible, [`PUT ${CARRITO}`]: () => json(carritoDe([itemDeEjemplo()])) },
    );
    renderPagina();
    await confirmar();
    await screen.findByText("Ya no está disponible: se vendió o se reservó");

    fireEvent.click(screen.getByRole("button", { name: "Quitar iPhone 13 128 GB Azul" }));
    await waitFor(() => expect(screen.getByRole("button", { name: "Confirmar pedido" })).toBeEnabled());
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
  });

  it("el tope de pedidos con iPhone por día muestra lo que dice el servidor, no cuántos minutos esperar", async () => {
    const title = "Hiciste muchos pedidos con iPhone hoy. Escribinos por WhatsApp y te ayudamos.";
    comoCliente();
    servidorDeCliente([carritoDe([itemDeEjemplo()])], {
      [`POST ${PEDIDOS}`]: () => problema(429, "demasiados_pedidos_de_celulares", { title, reintentarEnSegundos: 80000 }),
    });
    renderPagina();

    fireEvent.click(await screen.findByRole("button", { name: "Confirmar pedido" }));
    const aviso = await screen.findByRole("alert");
    expect(aviso).toHaveTextContent(title);
    expect(aviso).not.toHaveTextContent("Probá de nuevo en");
  });

  it("demasiados_celulares muestra el motivo y enlaza a Mis compras", async () => {
    comoCliente();
    const title =
      "Podés tener hasta 2 iPhones reservados sin pagar. Sacá uno del carrito, o esperá a que confirmemos el pago del que ya pediste.";
    servidorDeCliente([carritoDe([], [celularDeEjemplo()])], {
      [`POST ${PEDIDOS}`]: () => problema(409, "demasiados_celulares", { title, maximo: 2 }),
    });
    renderPagina();
    await confirmar();

    expect(await screen.findByRole("alert")).toHaveTextContent(title);
    expect(screen.getByRole("link", { name: "Ver mis compras" })).toHaveAttribute("href", "/mi-cuenta?pestana=compras");
    expect(screen.queryByRole("button", { name: "Sacar del carrito" })).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Confirmar pedido" })).toBeEnabled();
  });

  it("carrito_desactualizado lo relee y la próxima confirmación manda lo nuevo", async () => {
    comoCliente();
    const dos = [celularDeEjemplo(), celularDeEjemplo({ celularId: "c2", modelo: "iPhone 14" })];
    const pedidos = [() => problema(409, "carrito_desactualizado"), () => json(pedidoDeEjemplo(), 201)];
    const fetchMock = servidorDeCliente([carritoDe([], [dos[0]]), carritoDe([], dos)], {
      [`POST ${PEDIDOS}`]: () => pedidos.shift()!(),
    });
    renderPagina();
    await confirmar();

    expect(await screen.findByRole("alert")).toHaveTextContent(
      "Tu carrito cambió en otro dispositivo. Revisalo y confirmá de nuevo.",
    );
    expect(await screen.findByRole("link", { name: "iPhone 14" })).toBeInTheDocument();
    await waitFor(() => expect(screen.getByRole("button", { name: "Confirmar pedido" })).toBeEnabled());
    await confirmar();
    await screen.findByRole("heading", { level: 1, name: "Recibimos tu pedido PED-000012" });
    const vistos = llamadasA(fetchMock, "POST", PEDIDOS).map((l) => cuerpoDe(l).celularesVistos);
    expect(vistos).toEqual([["c1"], ["c1", "c2"]]);
  });
});

describe("PaginaCarrito: cómo pagar", () => {
  it("con transferencia disponible elige transferencia y muestra los datos y el plazo al confirmar", async () => {
    comoCliente();
    const fetchMock = servidorDeCliente([carritoDe([itemDeEjemplo()])], {
      [RUTA_OPCIONES]: opcionesDePago(true, 9),
      "POST /api/v1/mi-cuenta/pedidos": () => json(pedidoPorTransferencia({ total: 50000.5 }), 201),
    });
    renderPagina();

    const pago = await screen.findByRole("group", { name: "Pago" });
    expect(within(pago).getByRole("radio", { name: /^Pagar por transferencia/ })).toBeChecked();
    expect(pago).toHaveTextContent("Te mostramos los datos para transferir y subís el comprobante.");
    expect(within(pago).getByRole("radio", { name: /^Coordinar por WhatsApp/ })).not.toBeChecked();
    expect(pago).toHaveTextContent("Te escribimos para coordinar el pago y la entrega.");
    expect(
      screen.getByText("Reservamos el stock 9 horas: si no subís el comprobante antes, el pedido se cancela."),
    ).toBeInTheDocument();
    await confirmar();

    expect(await screen.findByText("2850590940090418135201")).toBeInTheDocument();
    expect(cuerpoDe(llamadasA(fetchMock, "POST", "/api/v1/mi-cuenta/pedidos")[0]).formaDePago).toBe("transferencia");
    expect(screen.getByText(/^Subí el comprobante antes del /)).toBeInTheDocument();
    expect(screen.getByRole("heading", { level: 1, name: "Recibimos tu pedido PED-000012" })).toHaveFocus();
    // El total de arriba es el mismo monto exacto, con centavos.
    expect(plano(screen.getByText(/^Total/).textContent)).toContain("$ 50.000,50");
    expect(screen.queryByText("Qué sigue")).not.toBeInTheDocument();
  });

  it("eligiendo WhatsApp manda whatsapp y cambia la nota de la reserva", async () => {
    comoCliente();
    const fetchMock = servidorDeCliente([carritoDe([itemDeEjemplo()])], {
      [RUTA_OPCIONES]: opcionesDePago(true),
      "POST /api/v1/mi-cuenta/pedidos": () => json(pedidoDeEjemplo(), 201),
    });
    renderPagina();

    fireEvent.click(await screen.findByRole("radio", { name: /^Coordinar por WhatsApp/ }));
    expect(
      screen.getByText("No se paga ahora: te escribimos para coordinar el pago y la entrega. Reservamos el stock 12 horas."),
    ).toBeInTheDocument();
    await confirmar();

    expect(await screen.findByText("Qué sigue")).toBeInTheDocument();
    expect(cuerpoDe(llamadasA(fetchMock, "POST", "/api/v1/mi-cuenta/pedidos")[0]).formaDePago).toBe("whatsapp");
  });

  it("sin transferencia disponible no muestra la elección y manda whatsapp", async () => {
    comoCliente();
    const fetchMock = servidorDeCliente([carritoDe([itemDeEjemplo()])], {
      [RUTA_OPCIONES]: opcionesDePago(false, 24),
      "POST /api/v1/mi-cuenta/pedidos": () => json(pedidoDeEjemplo(), 201),
    });
    renderPagina();

    expect(await screen.findByText(/^No se paga ahora/)).toHaveTextContent("Reservamos el stock 24 horas.");
    expect(screen.queryByRole("group", { name: "Pago" })).not.toBeInTheDocument();
    await confirmar();

    await screen.findByRole("heading", { level: 1, name: "Recibimos tu pedido PED-000012" });
    expect(cuerpoDe(llamadasA(fetchMock, "POST", "/api/v1/mi-cuenta/pedidos")[0]).formaDePago).toBe("whatsapp");
  });

  it("mientras no se sabe cómo se puede pagar no deja confirmar", async () => {
    comoCliente();
    servidorDeCliente([carritoDe([itemDeEjemplo()])], { [RUTA_OPCIONES]: () => new Promise<Response>(() => undefined) });
    renderPagina();

    expect(await screen.findByText("Cargando las formas de pago…")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Cargando…" })).toBeDisabled();
    expect(screen.queryByText(/Reservamos el stock/)).not.toBeInTheDocument();
  });

  it("transferencia_no_disponible vuelve a WhatsApp con el mensaje", async () => {
    comoCliente();
    const title = "Por ahora no tomamos transferencias desde la web. Elegí coordinar por WhatsApp.";
    const opciones = [opcionesDePago(true), opcionesDePago(false)];
    const pedidos = [() => problema(409, "transferencia_no_disponible", { title }), () => json(pedidoDeEjemplo(), 201)];
    const fetchMock = servidorDeCliente([carritoDe([itemDeEjemplo()])], {
      [RUTA_OPCIONES]: () => opciones.shift()!(),
      "POST /api/v1/mi-cuenta/pedidos": () => pedidos.shift()!(),
    });
    renderPagina();

    await confirmar();
    expect(await screen.findByRole("alert")).toHaveTextContent(title);
    await waitFor(() => expect(llamadasA(fetchMock, "GET", "/api/v1/mi-cuenta/opciones-de-pago")).toHaveLength(2));
    expect(screen.queryByRole("group", { name: "Pago" })).not.toBeInTheDocument();
    expect(screen.getByText(/^No se paga ahora/)).toBeInTheDocument();

    await confirmar();
    await screen.findByRole("heading", { level: 1, name: "Recibimos tu pedido PED-000012" });
    const formas = llamadasA(fetchMock, "POST", "/api/v1/mi-cuenta/pedidos").map((l) => cuerpoDe(l).formaDePago);
    expect(formas).toEqual(["transferencia", "whatsapp"]);
  });
});

describe("PaginaCarrito: volver al pedido por pagar", () => {
  const RUTA_PEDIDO = "GET /api/v1/mi-cuenta/pedidos/p12";

  it("deja el pedido en la dirección: al recargar siguen los datos para transferir", async () => {
    comoCliente();
    const fetchMock = servidorDeCliente([carritoDe([itemDeEjemplo()]), carritoDe([])], {
      [RUTA_OPCIONES]: opcionesDePago(true),
      "POST /api/v1/mi-cuenta/pedidos": () => json(pedidoPorTransferencia(), 201),
      [RUTA_PEDIDO]: () => json(pedidoPorTransferencia()),
    });
    const { unmount } = renderPagina();
    await confirmar();
    await screen.findByText("2850590940090418135201");
    expect(window.location.search).toBe("?pedido=p12");
    // El pedido que respondió el servidor alcanza: no se vuelve a pedir.
    expect(llamadasA(fetchMock, "GET", "/api/v1/mi-cuenta/pedidos/p12")).toHaveLength(0);

    unmount();
    renderPagina();
    expect(await screen.findByText("2850590940090418135201")).toBeInTheDocument();
    expect(screen.getByRole("heading", { level: 1, name: "Recibimos tu pedido PED-000012" })).toBeInTheDocument();
    expect(llamadasA(fetchMock, "GET", "/api/v1/mi-cuenta/pedidos/p12")).toHaveLength(1);
  });

  it("tocar el carrito del encabezado sale del pedido y muestra el carrito", async () => {
    comoCliente();
    servidorDeCliente([carritoDe([itemDeEjemplo()])], {
      [RUTA_OPCIONES]: opcionesDePago(true),
      "POST /api/v1/mi-cuenta/pedidos": () => json(pedidoPorTransferencia(), 201),
    });
    renderPagina();
    await confirmar();
    await screen.findByText("2850590940090418135201");

    act(() => window.history.replaceState(null, "", "/tienda/carrito"));
    expect(await screen.findByRole("heading", { name: "Tu carrito está vacío" })).toBeInTheDocument();
  });

  it("si no puede leer el pedido permite reintentar", async () => {
    comoCliente();
    replaceState(null, "", "/tienda/carrito?pedido=p12");
    const respuestas = [json({}, 500), json(pedidoPorTransferencia())];
    servidorDeCliente([carritoDe([])], { [RUTA_PEDIDO]: () => respuestas.shift()! });
    renderPagina();

    expect(await screen.findByRole("alert")).toHaveTextContent(
      "No pudimos cargar tu pedido. Verificá tu conexión e intentá de nuevo.",
    );
    fireEvent.click(screen.getByRole("button", { name: "Reintentar" }));
    expect(await screen.findByText("2850590940090418135201")).toBeInTheDocument();
  });

  it("un pedido que no existe o es de otra cuenta lleva a Mis compras", async () => {
    comoCliente();
    replaceState(null, "", "/tienda/carrito?pedido=p12");
    servidorDeCliente([carritoDe([])], { [RUTA_PEDIDO]: () => problema(404, "pedido_inexistente") });
    renderPagina();

    expect(await screen.findByText("No encontramos ese pedido.")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Ver mis compras" })).toHaveAttribute("href", "/mi-cuenta?pestana=compras");
  });

  it("sin sesión pide ingresar y vuelve al mismo pedido", async () => {
    replaceState(null, "", "/tienda/carrito?pedido=p12");
    stubServidor({});
    renderPagina();

    expect(await screen.findByText("Para ver tu pedido ingresá a tu cuenta.")).toBeInTheDocument();
    const enlace = screen.getByRole("link", { name: "Ingresar" });
    expect(new URL(enlace.getAttribute("href")!, "http://x").searchParams.get("volver")).toBe(
      "/tienda/carrito?pedido=p12",
    );
  });

  it("vencido no repite el botón de WhatsApp ni muestra la cuenta", async () => {
    comoCliente();
    replaceState(null, "", "/tienda/carrito?pedido=p12");
    servidorDeCliente([carritoDe([])], {
      [RUTA_PEDIDO]: () =>
        json(
          pedidoPorTransferencia({
            estado: "cancelado",
            canceladoPor: "vencimiento",
            datosParaTransferir: null,
            comprobantes: [comprobanteDeEjemplo({ estado: "rechazado", motivoRechazo: "No se ve el monto" })],
            estadoDePago: "rechazado",
          }),
        ),
    });
    renderPagina();

    expect(await screen.findByRole("heading", { level: 1, name: "Pedido PED-000012" })).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "La reserva venció" })).toBeInTheDocument();
    expect(screen.getByText("Rechazamos el comprobante anterior: No se ve el monto.")).toBeInTheDocument();
    expect(screen.getAllByRole("link", { name: /^Escribinos por WhatsApp/ })).toHaveLength(1);
    expect(screen.queryByText("2850590940090418135201")).not.toBeInTheDocument();
  });

  it("al volver a un pedido ya pagado ofrece coordinar la entrega", async () => {
    comoCliente();
    replaceState(null, "", "/tienda/carrito?pedido=p12");
    servidorDeCliente([carritoDe([])], {
      [RUTA_PEDIDO]: () => json(pedidoPorTransferencia({ estadoDePago: "pagado", datosParaTransferir: null })),
    });
    renderPagina();

    const boton = await screen.findByRole("link", { name: "Coordinar la entrega por WhatsApp del pedido PED-000012" });
    expect(boton).toHaveAttribute("href", expect.stringContaining("https://wa.me/5493498522613?text="));
    // Arriba, debajo del título, y es el único WhatsApp de la pantalla.
    const titulo = screen.getByRole("heading", { level: 1, name: "Recibimos tu pedido PED-000012" });
    expect(titulo.nextElementSibling).toContainElement(boton);
    expect(screen.getAllByRole("link", { name: /WhatsApp/ })).toHaveLength(1);
    expect(screen.getByRole("link", { name: "Ver mis compras" })).toBeInTheDocument();
  });

  it("un pedido coordinado por WhatsApp y ya pagado no dice que falta coordinar el pago", async () => {
    comoCliente();
    replaceState(null, "", "/tienda/carrito?pedido=p12");
    servidorDeCliente([carritoDe([])], { [RUTA_PEDIDO]: () => json(pedidoDeEjemplo({ estadoDePago: "pagado" })) });
    renderPagina();

    await screen.findByRole("link", { name: "Coordinar la entrega por WhatsApp del pedido PED-000012" });
    expect(screen.queryByText(/coordinar el pago/)).not.toBeInTheDocument();
    expect(screen.getAllByRole("link", { name: /WhatsApp/ })).toHaveLength(1);
  });

  it("con el comprobante en revisión todavía no ofrece coordinar la entrega", async () => {
    comoCliente();
    replaceState(null, "", "/tienda/carrito?pedido=p12");
    servidorDeCliente([carritoDe([])], {
      [RUTA_PEDIDO]: () => json(pedidoPorTransferencia({ estadoDePago: "informado", datosParaTransferir: null })),
    });
    renderPagina();

    expect(await screen.findByRole("link", { name: /^Escribinos por WhatsApp/ })).toBeInTheDocument();
    expect(screen.queryByText("Tu pago está confirmado")).not.toBeInTheDocument();
  });
});
