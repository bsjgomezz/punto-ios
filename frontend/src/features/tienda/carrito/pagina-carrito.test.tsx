import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => ({
  sesion: { estado: "sin-sesion" as string, sesion: null as unknown, recargar: () => undefined },
  user: null as null | { uid: string; getIdToken: () => Promise<string> },
}));

vi.mock("@/features/auth/use-sesion", () => ({ useSesion: () => mocks.sesion }));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user }) }));

import { CLAVE_CARRITO, reiniciarAlmacenLocal } from "./almacen-local";
import { CarritoProvider } from "./carrito-provider";
import {
  carritoDe,
  cuerpoDe,
  itemDeEjemplo,
  json,
  llamadasA,
  pedidoDeEjemplo,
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

/** Cliente con un carrito en la cuenta; `carritos` se va consumiendo en cada GET (el último se repite). */
function servidorDeCliente(carritos: ReturnType<typeof carritoDe>[], extra: Record<string, Manejador> = {}) {
  const pendientes = [...carritos];
  return stubServidor({
    "GET /api/v1/mi-cuenta/carrito": () => json(pendientes.length > 1 ? pendientes.shift()! : pendientes[0]),
    ...extra,
  });
}

beforeEach(() => {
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

    expect(await screen.findByText(/No se paga ahora: te escribimos para coordinar el pago y la entrega/)).toHaveTextContent(
      "Reservamos el stock 48 horas.",
    );
    expect(screen.getByRole("radio", { name: "Retiro en el local" })).toBeChecked();
    fireEvent.change(screen.getByLabelText("Nota (opcional)"), { target: { value: "  Paso el viernes " } });
    fireEvent.click(screen.getByRole("button", { name: "Confirmar pedido" }));

    const titulo = await screen.findByRole("heading", { level: 1, name: "Recibimos tu pedido PED-000012" });
    await waitFor(() => expect(titulo).toHaveFocus());
    const [llamada] = llamadasA(fetchMock, "POST", "/api/v1/mi-cuenta/pedidos");
    expect(cuerpoDe(llamada)).toEqual({ entrega: "retiro", direccion: null, nota: "Paso el viernes", totalVisto: 50000 });
    expect((llamada[1] as RequestInit).headers).toMatchObject({ Authorization: "Bearer token-ana" });

    expect(plano(screen.getByText(/^Total/).textContent)).toContain("$ 50.000");
    const whatsapp = screen.getByRole("link", { name: "Escribinos por WhatsApp por el pedido PED-000012" });
    expect(new URL(whatsapp.getAttribute("href")!).searchParams.get("text")).toBe("Hola, hice el pedido PED-000012.");
    expect(screen.getByRole("link", { name: "Ver mis compras" })).toHaveAttribute("href", "/mi-cuenta?pestana=compras");
  });

  it("con envío pide la dirección antes de enviar", async () => {
    comoCliente();
    const fetchMock = servidorDeCliente([carritoDe([itemDeEjemplo()])], {
      "POST /api/v1/mi-cuenta/pedidos": () => json(pedidoDeEjemplo({ entrega: "envio" }), 201),
    });
    renderPagina();

    fireEvent.click(await screen.findByRole("radio", { name: /Envío/ }));
    expect(screen.getByText("El costo del envío lo coordinamos por WhatsApp.")).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Confirmar pedido" }));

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
    fireEvent.click(screen.getByRole("button", { name: "Confirmar pedido" }));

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
