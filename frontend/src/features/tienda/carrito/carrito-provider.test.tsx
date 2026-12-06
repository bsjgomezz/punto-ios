import { act, cleanup, render, screen, waitFor } from "@testing-library/react";
import { StrictMode, useEffect } from "react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => ({
  sesion: { estado: "sin-sesion" as string, sesion: null as unknown, recargar: () => undefined },
  user: null as null | { uid: string; getIdToken: () => Promise<string> },
}));

vi.mock("@/features/auth/use-sesion", () => ({ useSesion: () => mocks.sesion }));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user }) }));

import { CLAVE_CARRITO, reiniciarAlmacenLocal } from "./almacen-local";
import { CarritoProvider, proyectarCarrito, useCarrito } from "./carrito-provider";
import { carritoDe, cuerpoDe, itemDeEjemplo, json, llamadasA, stubServidor } from "./ejemplos-carrito.test-utils";

/** Muestra lo que expone el proveedor y deja usar sus acciones desde la prueba. */
const sonda: { actual: ReturnType<typeof useCarrito> | null } = { actual: null };
function Sonda() {
  const carrito = useCarrito();
  useEffect(() => {
    sonda.actual = carrito;
  });
  const { detalle } = carrito;
  return (
    <div>
      <p data-testid="modo">{carrito.modo}</p>
      <p data-testid="unidades">{carrito.unidades ?? "?"}</p>
      <p data-testid="detalle">
        {detalle.tipo === "listo"
          ? detalle.carrito.items.map((i) => `${i.varianteId}x${i.cantidad}`).join(",") || "vacío"
          : detalle.tipo}
      </p>
    </div>
  );
}

const texto = (id: string) => screen.getByTestId(id).textContent;

function comoCliente() {
  mocks.sesion = { estado: "cliente", sesion: { tipo: "cliente", email: "ana@gmail.com", nombre: "Ana" }, recargar: () => undefined };
  mocks.user = { uid: "uid-ana", getIdToken: () => Promise.resolve("token-ana") };
}

beforeEach(() => {
  localStorage.clear();
  reiniciarAlmacenLocal();
  sonda.actual = null;
  mocks.sesion = { estado: "sin-sesion", sesion: null, recargar: () => undefined };
  mocks.user = null;
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

describe("CarritoProvider sin sesión de cliente", () => {
  it("usa el carrito del navegador y pide precios y problemas a la tienda pública", async () => {
    localStorage.setItem(CLAVE_CARRITO, JSON.stringify([{ varianteId: "v2", cantidad: 2 }]));
    const fetchMock = stubServidor({
      "POST /api/v1/publico/accesorios/carrito": () => json(carritoDe([itemDeEjemplo()])),
    });
    render(
      <CarritoProvider>
        <Sonda />
      </CarritoProvider>,
    );

    expect(texto("modo")).toBe("local");
    expect(texto("unidades")).toBe("2");
    await waitFor(() => expect(texto("detalle")).toBe("v2x2"));
    const [llamada] = llamadasA(fetchMock, "POST", "/api/v1/publico/accesorios/carrito");
    expect(cuerpoDe(llamada)).toEqual({ items: [{ varianteId: "v2", cantidad: 2 }] });
    expect((llamada[1] as RequestInit).headers).not.toHaveProperty("Authorization");
  });

  it("vacío no consulta nada", () => {
    const fetchMock = stubServidor({});
    render(
      <CarritoProvider>
        <Sonda />
      </CarritoProvider>,
    );
    expect(texto("detalle")).toBe("vacío");
    expect(texto("unidades")).toBe("0");
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("agregar y quitar cambian el navegador al instante", async () => {
    stubServidor({ "POST /api/v1/publico/accesorios/carrito": () => json(carritoDe([itemDeEjemplo()])) });
    render(
      <CarritoProvider>
        <Sonda />
      </CarritoProvider>,
    );

    await act(async () => {
      await sonda.actual!.agregar("v2", 2, 5);
    });
    expect(texto("unidades")).toBe("2");
    await waitFor(() => expect(texto("detalle")).toBe("v2x2"));

    await act(async () => {
      await sonda.actual!.cambiarCantidad("v2", 0);
    });
    expect(texto("unidades")).toBe("0");
    expect(texto("detalle")).toBe("vacío");
    expect(localStorage.getItem(CLAVE_CARRITO)).toBeNull();
  });

  it("el personal también usa el carrito del navegador", () => {
    mocks.sesion = { estado: "personal", sesion: null, recargar: () => undefined };
    mocks.user = { uid: "uid-gus", getIdToken: () => Promise.resolve("token") };
    stubServidor({});
    render(
      <CarritoProvider>
        <Sonda />
      </CarritoProvider>,
    );
    expect(texto("modo")).toBe("local");
  });

  it("mientras se averigua la sesión no decide qué carrito mostrar", () => {
    mocks.sesion = { estado: "cargando", sesion: null, recargar: () => undefined };
    stubServidor({});
    render(
      <CarritoProvider>
        <Sonda />
      </CarritoProvider>,
    );
    expect(texto("modo")).toBe("cargando");
    expect(texto("detalle")).toBe("cargando");
  });
});

describe("CarritoProvider con cuenta de cliente", () => {
  it("fusiona el carrito del navegador una sola vez (StrictMode) y lo vacía", async () => {
    localStorage.setItem(
      CLAVE_CARRITO,
      JSON.stringify([
        { varianteId: "v2", cantidad: 2 },
        { varianteId: "v5", cantidad: 1 },
      ]),
    );
    comoCliente();
    let resolver: (r: Response) => void = () => undefined;
    const fetchMock = stubServidor({
      "POST /api/v1/mi-cuenta/carrito/fusionar": () => new Promise<Response>((r) => (resolver = r)),
    });
    const { unmount } = render(
      <StrictMode>
        <CarritoProvider>
          <Sonda />
        </CarritoProvider>
      </StrictMode>,
    );
    expect(texto("modo")).toBe("servidor");
    expect(texto("unidades")).toBe("?");

    await waitFor(() => expect(llamadasA(fetchMock, "POST", "/api/v1/mi-cuenta/carrito/fusionar")).toHaveLength(1));
    // Un remontaje mientras la fusión sigue en camino tampoco la repite.
    unmount();
    render(
      <StrictMode>
        <CarritoProvider>
          <Sonda />
        </CarritoProvider>
      </StrictMode>,
    );

    await act(async () => {
      resolver(json(carritoDe([itemDeEjemplo({ cantidad: 5 }), itemDeEjemplo({ varianteId: "v5", cantidad: 1 })])));
    });
    await waitFor(() => expect(texto("detalle")).toBe("v2x5,v5x1"));
    expect(texto("unidades")).toBe("6");

    const fusiones = llamadasA(fetchMock, "POST", "/api/v1/mi-cuenta/carrito/fusionar");
    expect(fusiones).toHaveLength(1);
    expect(cuerpoDe(fusiones[0])).toEqual({
      items: [
        { varianteId: "v2", cantidad: 2 },
        { varianteId: "v5", cantidad: 1 },
      ],
    });
    expect((fusiones[0][1] as RequestInit).headers).toMatchObject({ Authorization: "Bearer token-ana" });
    expect(localStorage.getItem(CLAVE_CARRITO)).toBeNull();
    expect(llamadasA(fetchMock, "GET", "/api/v1/mi-cuenta/carrito")).toHaveLength(0);
  });

  it("sin carrito en el navegador trae el de la cuenta (GET), sin fusionar", async () => {
    comoCliente();
    const fetchMock = stubServidor({
      "GET /api/v1/mi-cuenta/carrito": () => json(carritoDe([itemDeEjemplo({ cantidad: 1 })])),
    });
    render(
      <StrictMode>
        <CarritoProvider>
          <Sonda />
        </CarritoProvider>
      </StrictMode>,
    );

    await waitFor(() => expect(texto("detalle")).toBe("v2x1"));
    expect(llamadasA(fetchMock, "POST", "/api/v1/mi-cuenta/carrito/fusionar")).toHaveLength(0);
  });

  it("si la fusión falla, el carrito del navegador queda para reintentar", async () => {
    localStorage.setItem(CLAVE_CARRITO, JSON.stringify([{ varianteId: "v2", cantidad: 2 }]));
    comoCliente();
    stubServidor({ "POST /api/v1/mi-cuenta/carrito/fusionar": () => json({}, 500) });
    render(
      <CarritoProvider>
        <Sonda />
      </CarritoProvider>,
    );

    await waitFor(() => expect(texto("detalle")).toBe("error"));
    expect(JSON.parse(localStorage.getItem(CLAVE_CARRITO)!)).toEqual([{ varianteId: "v2", cantidad: 2 }]);
  });

  it("agregar usa fusionar con el ítem; cambiar la cantidad reemplaza el carrito (PUT) y 0 quita", async () => {
    comoCliente();
    const fetchMock = stubServidor({
      "GET /api/v1/mi-cuenta/carrito": () => json(carritoDe([itemDeEjemplo({ cantidad: 1 })])),
      "POST /api/v1/mi-cuenta/carrito/fusionar": () =>
        json(carritoDe([itemDeEjemplo({ cantidad: 1 }), itemDeEjemplo({ varianteId: "v7", cantidad: 3 })])),
      "PUT /api/v1/mi-cuenta/carrito": (init) => {
        const { items } = JSON.parse(String(init?.body)) as { items: { varianteId: string; cantidad: number }[] };
        return json(
          carritoDe(
            items.filter((l) => l.cantidad > 0).map((l) => itemDeEjemplo({ varianteId: l.varianteId, cantidad: l.cantidad })),
          ),
        );
      },
    });
    render(
      <CarritoProvider>
        <Sonda />
      </CarritoProvider>,
    );
    await waitFor(() => expect(texto("detalle")).toBe("v2x1"));

    await act(async () => {
      expect(await sonda.actual!.agregar("v7", 3, 4)).toEqual({ ok: true });
    });
    expect(cuerpoDe(llamadasA(fetchMock, "POST", "/api/v1/mi-cuenta/carrito/fusionar")[0])).toEqual({
      items: [{ varianteId: "v7", cantidad: 3 }],
    });
    expect(texto("unidades")).toBe("4");

    await act(async () => {
      await sonda.actual!.cambiarCantidad("v2", 0);
    });
    expect(cuerpoDe(llamadasA(fetchMock, "PUT", "/api/v1/mi-cuenta/carrito")[0])).toEqual({
      items: [
        { varianteId: "v7", cantidad: 3 },
        { varianteId: "v2", cantidad: 0 },
      ],
    });
    expect(texto("detalle")).toBe("v7x3");
    // Nada fue al navegador.
    expect(localStorage.getItem(CLAVE_CARRITO)).toBeNull();
  });
});

describe("proyectarCarrito", () => {
  it("aplica las cantidades elegidas con los precios conocidos y no suma los ítems bloqueados", () => {
    const carrito = carritoDe([
      itemDeEjemplo({ varianteId: "a", precio: 1000, cantidad: 1, cantidadMaxima: 3 }),
      itemDeEjemplo({ varianteId: "b", precio: 500, cantidad: 1, problema: "sin_stock", cantidadMaxima: 0 }),
      itemDeEjemplo({ varianteId: "c", precio: 200, cantidad: 1 }),
    ]);
    const proyectado = proyectarCarrito(carrito, [
      { varianteId: "a", cantidad: 5 },
      { varianteId: "b", cantidad: 1 },
    ]);
    expect(proyectado.items.map((i) => [i.varianteId, i.cantidad, i.subtotal])).toEqual([
      ["a", 3, 3000],
      ["b", 1, 500],
    ]);
    expect(proyectado.total).toBe(3000);
    expect(proyectado.hayProblemas).toBe(true);
  });
});
