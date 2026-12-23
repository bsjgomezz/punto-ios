import { act, cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

type Usuario = {
  uid: string;
  email: string;
  emailVerified: boolean;
  getIdToken: ReturnType<typeof vi.fn>;
  reload: ReturnType<typeof vi.fn>;
};

const mocks = vi.hoisted(() => ({
  sesion: { estado: "cliente" as string, sesion: null as unknown, recargar: () => undefined },
  user: null as unknown,
  sendEmailVerification: vi.fn(),
}));

vi.mock("firebase/auth", () => ({ sendEmailVerification: mocks.sendEmailVerification }));
vi.mock("@/features/auth/use-sesion", () => ({ useSesion: () => mocks.sesion }));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user }) }));
vi.mock("next/navigation", () => ({ useSearchParams: () => new URLSearchParams("") }));

import { reiniciarAlmacenLocal } from "./almacen-local";
import { guardarBorradorDelPedido, leerBorradorDelPedido } from "./borrador-del-pedido";
import { CarritoProvider } from "./carrito-provider";
import {
  carritoDe,
  celularDeEjemplo,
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

const PEDIDOS = "/api/v1/mi-cuenta/pedidos";
const TITULO = "Confirmá tu email para reservar el iPhone";

/** Una cuenta con contraseña. `confirma`: lo que contesta Firebase al volver a preguntar. */
function usuario({ confirmado = false, confirma = () => false }: { confirmado?: boolean; confirma?: () => boolean } = {}): Usuario {
  const user: Usuario = {
    uid: "uid-ana",
    email: "ana@gmail.com",
    emailVerified: confirmado,
    getIdToken: vi.fn((renovar?: boolean) => Promise.resolve(renovar ? "token-nuevo" : "token-ana")),
    reload: vi.fn(async () => {
      user.emailVerified = confirma();
    }),
  };
  mocks.user = user;
  return user;
}

const conIphone = () => carritoDe([itemDeEjemplo()], [celularDeEjemplo()]);

function servidor(carrito = conIphone(), pedidos: Manejador[] = [() => json(pedidoDeEjemplo(), 201)]) {
  return stubServidor({
    "GET /api/v1/mi-cuenta/carrito": () => json(carrito),
    "GET /api/v1/mi-cuenta/opciones-de-pago": () => json({ transferenciaDisponible: false, horasDeReserva: 12 }),
    [`POST ${PEDIDOS}`]: () => (pedidos.length > 1 ? pedidos.shift()! : pedidos[0])(),
  });
}

const renderPagina = () =>
  render(
    <CarritoProvider>
      <PaginaCarrito />
    </CarritoProvider>,
  );

const sinConfirmar = () =>
  problema(403, "email_sin_confirmar", { title: "Confirmá tu email para reservar el iPhone: abrí el enlace que te mandamos por correo." });

beforeEach(() => {
  localStorage.clear();
  reiniciarAlmacenLocal();
  mocks.sendEmailVerification.mockResolvedValue(undefined);
  mocks.sesion = { estado: "cliente", sesion: { tipo: "cliente", email: "ana@gmail.com", nombre: "Ana" }, recargar: () => undefined };
});

afterEach(() => {
  cleanup();
  vi.useRealTimers();
  vi.unstubAllGlobals();
  vi.clearAllMocks();
});

describe("Carrito: confirmar el email para reservar un iPhone", () => {
  it("con un iPhone y el email sin confirmar pide confirmarlo antes de los datos, sin tocar el carrito", async () => {
    usuario();
    const fetchMock = servidor();
    renderPagina();

    expect(await screen.findByRole("heading", { name: TITULO })).toBeInTheDocument();
    expect(screen.getByText("ana@gmail.com")).toBeInTheDocument();
    expect(screen.getByText(/no deseados/)).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Confirmar pedido" })).not.toBeInTheDocument();
    expect(screen.getByRole("link", { name: "iPhone 13" })).toBeInTheDocument();
    expect(llamadasA(fetchMock, "PUT", "/api/v1/mi-cuenta/carrito")).toHaveLength(0);
  });

  it("solo con accesorios, o con el email confirmado, no pide nada", async () => {
    usuario();
    servidor(carritoDe([itemDeEjemplo()]));
    const { unmount } = renderPagina();
    expect(await screen.findByRole("button", { name: "Confirmar pedido" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: TITULO })).not.toBeInTheDocument();
    unmount();

    usuario({ confirmado: true });
    servidor();
    renderPagina();
    expect(await screen.findByRole("button", { name: "Confirmar pedido" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: TITULO })).not.toBeInTheDocument();
  });

  it('"Ya lo confirmé" pregunta a Firebase, renueva el token y sigue con el pedido', async () => {
    let confirmo = false;
    const user = usuario({ confirma: () => confirmo });
    servidor();
    renderPagina();

    const boton = await screen.findByRole("button", { name: "Ya lo confirmé" });
    fireEvent.click(boton);
    expect(await screen.findByRole("alert")).toHaveTextContent("Todavía no figura confirmado.");
    expect(user.getIdToken).not.toHaveBeenCalledWith(true);

    confirmo = true;
    fireEvent.click(screen.getByRole("button", { name: "Ya lo confirmé" }));
    await waitFor(() => expect(screen.getByText(/tu email está confirmado/)).toHaveFocus());
    expect(user.getIdToken).toHaveBeenCalledWith(true);
    expect(await screen.findByRole("button", { name: "Confirmar pedido" })).toBeEnabled();
  });

  it("al volver del correo se fija solo", async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    let confirmo = false;
    usuario({ confirma: () => confirmo });
    servidor();
    renderPagina();
    await screen.findByRole("heading", { name: TITULO });

    confirmo = true;
    await act(() => vi.advanceTimersByTimeAsync(6_000));
    fireEvent.focus(window);
    expect(await screen.findByRole("button", { name: "Confirmar pedido" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: TITULO })).not.toBeInTheDocument();
  });

  it("manda el correo de nuevo con el enlace de vuelta al carrito, y hay que esperar para pedir otro", async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    const user = usuario();
    servidor();
    renderPagina();

    fireEvent.click(await screen.findByRole("button", { name: "Mandar el correo de nuevo" }));
    expect(await screen.findByText(/te mandamos otro/)).toBeInTheDocument();
    expect(mocks.sendEmailVerification).toHaveBeenCalledWith(user, { url: `${window.location.origin}/tienda/carrito` });
    const espera = screen.getByRole("button", { name: /^Mandar de nuevo en \d+ s$/ });
    expect(espera).toBeDisabled();

    await act(() => vi.advanceTimersByTimeAsync(61_000));
    expect(screen.getByRole("button", { name: "Mandar el correo de nuevo" })).toBeEnabled();
  });

  it("si el dominio no está autorizado en Firebase el correo sale igual, y los demás errores se explican en castellano", async () => {
    const user = usuario();
    servidor();
    mocks.sendEmailVerification.mockRejectedValueOnce({ code: "auth/unauthorized-continue-uri" });
    const { unmount } = renderPagina();
    fireEvent.click(await screen.findByRole("button", { name: "Mandar el correo de nuevo" }));
    expect(await screen.findByText(/te mandamos otro/)).toBeInTheDocument();
    expect(mocks.sendEmailVerification).toHaveBeenLastCalledWith(user);
    unmount();

    mocks.sendEmailVerification.mockRejectedValueOnce({ code: "auth/too-many-requests", message: "TOO_MANY_ATTEMPTS" });
    renderPagina();
    fireEvent.click(await screen.findByRole("button", { name: "Mandar el correo de nuevo" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("Probaste varias veces seguidas. Esperá unos minutos y probá de nuevo.");
    expect(screen.getByRole("button", { name: "Mandar el correo de nuevo" })).toBeEnabled();
  });

  it("si el servidor lo pide al reservar, guarda lo escrito y vuelve a mostrarlo después de confirmar", async () => {
    // Figuraba confirmado (se cambió el email desde otro lado): el servidor dice que no, y Firebase también.
    let confirmo = false;
    usuario({ confirmado: true, confirma: () => confirmo });
    const fetchMock = servidor(conIphone(), [sinConfirmar, () => json(pedidoDeEjemplo(), 201)]);
    renderPagina();

    fireEvent.click(await screen.findByRole("radio", { name: /^Envío/ }));
    fireEvent.change(screen.getByLabelText("Dirección de envío"), { target: { value: "Belgrano 1234" } });
    fireEvent.change(screen.getByLabelText("Nota (opcional)"), { target: { value: "Timbre roto" } });
    fireEvent.click(await screen.findByRole("button", { name: "Confirmar pedido" }));

    await waitFor(() => expect(screen.getByRole("heading", { name: TITULO })).toHaveFocus());
    expect(leerBorradorDelPedido("uid-ana")).toEqual({ entrega: "envio", direccion: "Belgrano 1234", nota: "Timbre roto", pago: "transferencia" });

    confirmo = true;
    fireEvent.click(screen.getByRole("button", { name: "Ya lo confirmé" }));
    expect(await screen.findByLabelText("Dirección de envío")).toHaveValue("Belgrano 1234");
    expect(screen.getByLabelText("Nota (opcional)")).toHaveValue("Timbre roto");
    fireEvent.click(await screen.findByRole("button", { name: "Confirmar pedido" }));
    await screen.findByRole("heading", { level: 1, name: "Recibimos tu pedido PED-000012" });
    expect(cuerpoDe(llamadasA(fetchMock, "POST", PEDIDOS)[1])).toMatchObject({ direccion: "Belgrano 1234", nota: "Timbre roto" });
    expect(leerBorradorDelPedido("uid-ana")).toBeNull();
  });

  it("con un token de antes de confirmar lo renueva y reserva sin molestar", async () => {
    const user = usuario({ confirmado: true, confirma: () => true });
    const fetchMock = servidor(conIphone(), [sinConfirmar, () => json(pedidoDeEjemplo(), 201)]);
    renderPagina();

    fireEvent.click(await screen.findByRole("button", { name: "Confirmar pedido" }));
    await screen.findByRole("heading", { level: 1, name: "Recibimos tu pedido PED-000012" });
    expect(user.getIdToken).toHaveBeenCalledWith(true);
    expect(llamadasA(fetchMock, "POST", PEDIDOS)).toHaveLength(2);
  });

  it("si figura confirmado y el servidor insiste, muestra lo que dice en vez de pedirlo otra vez", async () => {
    usuario({ confirmado: true, confirma: () => true });
    servidor(conIphone(), [sinConfirmar]);
    renderPagina();

    fireEvent.click(await screen.findByRole("button", { name: "Confirmar pedido" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("abrí el enlace que te mandamos por correo");
    await waitFor(() => expect(screen.getByRole("button", { name: "Confirmar pedido" })).toBeEnabled());
  });

  it("en la pestaña que abre el enlace está lo que se había escrito; el de otra cuenta o el vencido, no", async () => {
    usuario({ confirmado: true });
    servidor();
    guardarBorradorDelPedido("uid-ana", { entrega: "envio", direccion: "Belgrano 1234", nota: "", pago: "whatsapp" });
    renderPagina();
    expect(await screen.findByLabelText("Dirección de envío")).toHaveValue("Belgrano 1234");

    expect(leerBorradorDelPedido("uid-beto")).toBeNull();
    expect(leerBorradorDelPedido("uid-ana", Date.now() + 25 * 60 * 60 * 1000)).toBeNull();
    localStorage.setItem("puntoios.pedido.borrador.v1", "{roto");
    expect(leerBorradorDelPedido("uid-ana")).toBeNull();
  });
});
