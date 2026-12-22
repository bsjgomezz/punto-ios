import { act, cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { Activity, type ReactElement } from "react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => ({
  sesion: { estado: "sin-sesion" as string, sesion: null as unknown, recargar: () => undefined },
  user: null as null | { uid: string; getIdToken: () => Promise<string> },
}));

vi.mock("@/features/auth/use-sesion", () => ({ useSesion: () => mocks.sesion }));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user }) }));

import {
  agregarLinea,
  CLAVE_CELULARES,
  quitarCelular,
  reiniciarAlmacenLocal,
} from "@/features/tienda/carrito/almacen-local";
import type { CarritoDto } from "@/features/tienda/carrito/api";
import {
  CarritoProvider,
  MENSAJE_CARRITO_LLENO,
  MENSAJE_IPHONE_NO_DISPONIBLE,
} from "@/features/tienda/carrito/carrito-provider";
import {
  carritoDe,
  celularDeEjemplo,
  cuerpoDe,
  json,
  llamadasA,
  stubServidor,
  type Manejador,
} from "@/features/tienda/carrito/ejemplos-carrito.test-utils";
import { AvisoDeAgregado, BotonAgregarEquipo, useAgregarEquipo } from "./agregar-equipo";
import type { EquipoPublico } from "./api";
import { equipoDeEjemplo } from "./ejemplos.test-utils";

const AGREGAR = "Agregar al carrito: iPhone 13 128 GB Azul";
const VER = "Ver carrito: iPhone 13 128 GB Azul ya está agregado";
const RUTA_FUSION = "/api/v1/mi-cuenta/carrito/fusionar";

function Compra({ equipo, enFicha }: { equipo: EquipoPublico; enFicha?: boolean }) {
  const estado = useAgregarEquipo(equipo);
  return (
    <>
      <BotonAgregarEquipo equipo={equipo} estado={estado} />
      <AvisoDeAgregado estado={estado} enFicha={enFicha} />
      <input aria-label="Otro campo" />
    </>
  );
}

const conCarrito = (elemento: ReactElement) => <CarritoProvider>{elemento}</CarritoProvider>;
const equipo = equipoDeEjemplo({ id: "c1" });
const enElNavegador = () => JSON.parse(localStorage.getItem(CLAVE_CELULARES) ?? "[]");

/** Cliente con la cuenta vacía; `fusionar` responde al agregar. */
function comoCliente(fusionar: Manejador, carrito: CarritoDto = carritoDe([])) {
  mocks.sesion = { estado: "cliente", sesion: { tipo: "cliente", email: "ana@gmail.com", nombre: "Ana" }, recargar: () => undefined };
  mocks.user = { uid: "uid-ana", getIdToken: () => Promise.resolve("token-ana") };
  return stubServidor({
    "GET /api/v1/mi-cuenta/carrito": () => json(carrito),
    [`POST ${RUTA_FUSION}`]: fusionar,
  });
}

/** Una respuesta que la prueba suelta cuando quiere. */
function respuestaEnEspera() {
  let soltar: (respuesta: Response) => void = () => undefined;
  const promesa = new Promise<Response>((resolver) => (soltar = resolver));
  return { promesa, soltar };
}

beforeEach(() => {
  localStorage.clear();
  reiniciarAlmacenLocal();
  mocks.sesion = { estado: "sin-sesion", sesion: null, recargar: () => undefined };
  mocks.user = null;
  stubServidor({ "POST /api/v1/publico/accesorios/carrito": () => json(carritoDe([], [celularDeEjemplo()])) });
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

describe("Agregar un iPhone al carrito", () => {
  it("sin sesión lo guarda en el navegador, avisa y ofrece ver el carrito con el foco puesto", async () => {
    render(conCarrito(<Compra equipo={equipo} />));

    const boton = screen.getByRole("button", { name: AGREGAR });
    expect(boton).toHaveTextContent("Agregar al carrito");
    expect(boton).toHaveClass("btn", "tie-agregar");
    // La región existe antes de que haya algo para anunciar.
    expect(screen.getByRole("status")).toBeEmptyDOMElement();
    fireEvent.click(boton);

    const ver = await screen.findByRole("link", { name: VER });
    expect(ver).toHaveTextContent("Ver carrito");
    expect(ver).toHaveAttribute("href", "/tienda/carrito");
    expect(ver).toHaveClass("btn", "btn-quiet", "tie-agregar");
    await waitFor(() => expect(ver).toHaveFocus());
    expect(screen.getByRole("status")).toHaveTextContent("Agregado al carrito.");
    expect(screen.queryByRole("button", { name: AGREGAR })).not.toBeInTheDocument();
    expect(enElNavegador()).toEqual(["c1"]);
  });

  it("con cuenta queda desactivado mientras se agrega y tocarlo dos veces agrega uno", async () => {
    const { promesa, soltar } = respuestaEnEspera();
    const fetchMock = comoCliente(() => promesa);
    render(conCarrito(<Compra equipo={equipo} />));

    const boton = screen.getByRole("button", { name: AGREGAR });
    act(() => {
      boton.click();
      boton.click();
    });
    expect(boton).toBeDisabled();
    expect(boton).toHaveTextContent("Agregando…");

    soltar(json(carritoDe([], [celularDeEjemplo()])));
    await waitFor(() => expect(screen.getByRole("link", { name: VER })).toHaveFocus());
    expect(screen.getByRole("status")).toHaveTextContent("Agregado al carrito.");
    const pedidos = llamadasA(fetchMock, "POST", RUTA_FUSION);
    expect(pedidos).toHaveLength(1);
    expect(cuerpoDe(pedidos[0])).toEqual({ items: [], celulares: ["c1"] });
  });

  it("no le saca el foco a lo que la persona ya está usando", async () => {
    const { promesa, soltar } = respuestaEnEspera();
    comoCliente(() => promesa);
    render(conCarrito(<Compra equipo={equipo} />));

    fireEvent.click(screen.getByRole("button", { name: AGREGAR }));
    const otro = screen.getByRole("textbox", { name: "Otro campo" });
    otro.focus();
    soltar(json(carritoDe([], [celularDeEjemplo()])));

    await screen.findByText("Agregado al carrito.");
    expect(otro).toHaveFocus();
  });

  it("si falla lo explica y se puede volver a intentar", async () => {
    const respuestas = [json({}, 500), json(carritoDe([], [celularDeEjemplo()]))];
    comoCliente(() => respuestas.shift()!);
    render(conCarrito(<Compra equipo={equipo} />));

    fireEvent.click(screen.getByRole("button", { name: AGREGAR }));
    const error = await screen.findByText("No pudimos agregarlo al carrito. Verificá tu conexión e intentá de nuevo.");
    expect(error).toHaveClass("form-error");
    expect(screen.getByRole("status")).toContainElement(error);

    const boton = screen.getByRole("button", { name: AGREGAR });
    expect(boton).toBeEnabled();
    fireEvent.click(boton);
    expect(await screen.findByText("Agregado al carrito.")).toBeInTheDocument();
    expect(error).not.toBeInTheDocument();
  });

  it("si lo compraron recién lo dice, sin anunciar que se agregó", async () => {
    comoCliente(() => json(carritoDe([], [celularDeEjemplo({ problema: "no_disponible", precio: 0 })])));
    render(conCarrito(<Compra equipo={equipo} enFicha />));

    fireEvent.click(screen.getByRole("button", { name: AGREGAR }));
    expect(await screen.findByText(MENSAJE_IPHONE_NO_DISPONIBLE)).toHaveClass("form-error");
    expect(screen.queryByText("Agregado al carrito.")).not.toBeInTheDocument();
  });

  it("con el carrito lleno muestra el motivo", async () => {
    for (let i = 0; i < 20; i++) agregarLinea(`v${i}`, 1);
    render(conCarrito(<Compra equipo={equipo} />));

    fireEvent.click(screen.getByRole("button", { name: AGREGAR }));
    expect(await screen.findByText(MENSAJE_CARRITO_LLENO)).toBeInTheDocument();
    expect(enElNavegador()).toEqual([]);
  });

  it("ya agregado ofrece ver el carrito sin mover el foco; el aviso va solo en la ficha", () => {
    localStorage.setItem(CLAVE_CELULARES, '["c1"]');
    const { unmount } = render(conCarrito(<Compra equipo={equipo} />));
    expect(screen.getByRole("link", { name: VER })).not.toHaveFocus();
    expect(screen.getByRole("status")).toBeEmptyDOMElement();
    unmount();

    render(conCarrito(<Compra equipo={equipo} enFicha />));
    expect(screen.getByRole("status")).toHaveTextContent("Ya está en tu carrito.");
  });

  it("si se quita del carrito vuelve el botón, sin el aviso viejo", async () => {
    render(conCarrito(<Compra equipo={equipo} enFicha />));
    fireEvent.click(screen.getByRole("button", { name: AGREGAR }));
    await screen.findByText("Agregado al carrito.");

    act(() => quitarCelular("c1"));
    expect(screen.getByRole("button", { name: AGREGAR })).toBeEnabled();
    expect(screen.getByRole("status")).toBeEmptyDOMElement();
  });

  it("al volver a la página (Next la conserva oculta) no repite el aviso ni mueve el foco", async () => {
    const pagina = (modo: "visible" | "hidden") => (
      <Activity mode={modo}>{conCarrito(<Compra equipo={equipo} enFicha />)}</Activity>
    );
    const { rerender } = render(pagina("visible"));
    fireEvent.click(screen.getByRole("button", { name: AGREGAR }));
    const ver = await screen.findByRole("link", { name: VER });
    await waitFor(() => expect(ver).toHaveFocus());

    ver.blur();
    rerender(pagina("hidden"));
    rerender(pagina("visible"));
    expect(await screen.findByText("Ya está en tu carrito.")).toBeInTheDocument();
    expect(ver).not.toHaveFocus();
  });

  it("reservado, sin precio o sin proveedor no hay botón ni aviso", () => {
    render(
      conCarrito(
        <>
          <Compra equipo={equipoDeEjemplo({ id: "c1", estado: "reservado" })} enFicha />
          <Compra equipo={equipoDeEjemplo({ id: "c2", precioVenta: null })} enFicha />
        </>,
      ),
    );
    render(<Compra equipo={equipo} enFicha />);

    expect(screen.queryByRole("button")).not.toBeInTheDocument();
    expect(screen.queryByRole("link")).not.toBeInTheDocument();
    expect(screen.queryByRole("status")).not.toBeInTheDocument();
  });
});
