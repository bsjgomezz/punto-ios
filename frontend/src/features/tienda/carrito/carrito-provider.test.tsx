import { act, cleanup, render, screen, waitFor } from "@testing-library/react";
import { StrictMode, useEffect } from "react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { API_BASE_URL } from "@/lib/api/config";

const mocks = vi.hoisted(() => ({
  sesion: { estado: "sin-sesion" as string, sesion: null as unknown, recargar: () => undefined },
  user: null as null | { uid: string; getIdToken: () => Promise<string> },
}));

vi.mock("@/features/auth/use-sesion", () => ({ useSesion: () => mocks.sesion }));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user }) }));

import { agregarCelular, CLAVE_CARRITO, CLAVE_CELULARES, reiniciarAlmacenLocal } from "./almacen-local";
import { cancelarMiPedido, crearPedido, listarMisPedidos, obtenerFotoDeMiCelular, obtenerMiPedido } from "./api";
import {
  CarritoProvider,
  MENSAJE_CARRITO_LLENO,
  MENSAJE_ERROR_CARRITO,
  MENSAJE_IPHONE_NO_DISPONIBLE,
  proyectarCarrito,
  useCarrito,
  useUnidadesLocales,
} from "./carrito-provider";
import {
  carritoDe,
  celularDeEjemplo,
  cuerpoDe,
  itemDeEjemplo,
  json,
  llamadasA,
  pedidoDeEjemplo,
  stubServidor,
} from "./ejemplos-carrito.test-utils";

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
      <p data-testid="celulares">
        {detalle.tipo === "listo" ? detalle.carrito.celulares.map((c) => c.celularId).join(",") || "ninguno" : detalle.tipo}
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

describe("CarritoProvider si no se pudo saber de quién es la cuenta (503, 429 o sin internet)", () => {
  it("no dice que el carrito está vacío: da error y Reintentar vuelve a preguntar por la sesión", async () => {
    const recargar = vi.fn();
    mocks.sesion = { estado: "error", sesion: null, recargar };
    mocks.user = { uid: "uid-ana", getIdToken: () => Promise.resolve("token-ana") };
    localStorage.setItem(CLAVE_CARRITO, JSON.stringify([{ varianteId: "v2", cantidad: 2 }]));
    const fetchMock = stubServidor({});
    render(
      <CarritoProvider>
        <Sonda />
      </CarritoProvider>,
    );
    expect(texto("detalle")).toBe("error");
    expect(texto("unidades")).toBe("?");
    await act(() => sonda.actual!.recargar());
    expect(recargar).toHaveBeenCalledTimes(1);
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("lo que se agrega mientras tanto queda en el navegador, para sumarlo a la cuenta después", async () => {
    mocks.sesion = { estado: "error", sesion: null, recargar: () => undefined };
    mocks.user = { uid: "uid-ana", getIdToken: () => Promise.resolve("token-ana") };
    stubServidor({});
    render(
      <CarritoProvider>
        <Sonda />
      </CarritoProvider>,
    );
    await act(async () => expect(await sonda.actual!.agregar("v2", 1, 5)).toEqual({ ok: true }));
    expect(JSON.parse(localStorage.getItem(CLAVE_CARRITO)!)).toEqual([{ varianteId: "v2", cantidad: 1 }]);
  });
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
    expect(cuerpoDe(llamada)).toEqual({ items: [{ varianteId: "v2", cantidad: 2 }], celulares: [] });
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
      celulares: [],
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
      celulares: [],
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
    const lineas = [
      { varianteId: "a", cantidad: 5 },
      { varianteId: "b", cantidad: 1 },
    ];
    const proyectado = proyectarCarrito(carrito, lineas, []);
    expect(proyectado.items.map((i) => [i.varianteId, i.cantidad, i.subtotal])).toEqual([
      ["a", 3, 3000],
      ["b", 1, 500],
    ]);
    expect(proyectado.total).toBe(3000);
    expect(proyectado.hayProblemas).toBe(true);
  });

  it("suma los iPhones que siguen y no los que ya no están disponibles", () => {
    const carrito = carritoDe(
      [itemDeEjemplo({ varianteId: "a", precio: 1000, cantidad: 1 })],
      [
        celularDeEjemplo(),
        celularDeEjemplo({ celularId: "c2", precio: 0, problema: "no_disponible" }),
        celularDeEjemplo({ celularId: "c3", precio: 700000 }),
      ],
    );
    const lineas = [{ varianteId: "a", cantidad: 2 }];
    expect(proyectarCarrito(carrito, lineas, ["c1", "c2"])).toMatchObject({ total: 852000, hayProblemas: true });
    const sinProblemas = proyectarCarrito(carrito, lineas, ["c3"]);
    expect(sinProblemas).toMatchObject({ total: 702000, hayProblemas: false });
    expect(sinProblemas.celulares.map((c) => c.celularId)).toEqual(["c3"]);
  });
});

const PUBLICO = "/api/v1/publico/accesorios/carrito";
const CARRITO = "/api/v1/mi-cuenta/carrito";
const FUSIONAR = "/api/v1/mi-cuenta/carrito/fusionar";

/** La respuesta de una API todavía sin actualizar: el mismo objeto sin `celulares`. */
const sinCelulares = (dto: object) => json({ ...dto, celulares: undefined });

function montar() {
  return render(
    <CarritoProvider>
      <Sonda />
    </CarritoProvider>,
  );
}

type CuerpoDeCarrito = { items: { varianteId: string; cantidad: number }[]; celulares?: string[] };

/** Cuenta con su carrito, con las reglas del backend: PUT sin `celulares` no los toca; fusionar une. */
function servidorConCuenta(inicial: { items?: CuerpoDeCarrito["items"]; celulares?: string[] } = {}) {
  let lineas = inicial.items ?? [];
  let celulares = inicial.celulares ?? [];
  const leer = (init?: RequestInit) => JSON.parse(String(init?.body)) as CuerpoDeCarrito;
  const responder = () =>
    json(
      carritoDe(
        lineas.map((l) => itemDeEjemplo(l)),
        celulares.map((celularId) => celularDeEjemplo({ celularId })),
      ),
    );
  const fetchMock = stubServidor({
    [`GET ${CARRITO}`]: responder,
    [`PUT ${CARRITO}`]: (init) => {
      const cuerpo = leer(init);
      lineas = cuerpo.items.filter((l) => l.cantidad > 0);
      celulares = cuerpo.celulares ?? celulares;
      return responder();
    },
    [`POST ${FUSIONAR}`]: (init) => {
      const cuerpo = leer(init);
      for (const l of cuerpo.items) {
        const previa = lineas.find((x) => x.varianteId === l.varianteId);
        lineas = previa
          ? lineas.map((x) => (x === previa ? { ...x, cantidad: Math.min(10, x.cantidad + l.cantidad) } : x))
          : [...lineas, l];
      }
      celulares = [...new Set([...celulares, ...(cuerpo.celulares ?? [])])];
      return responder();
    },
  });
  return { fetchMock, guardado: () => ({ lineas, celulares }) };
}

describe("iPhones sin sesión de cliente", () => {
  it("un carrito solo con un iPhone se consulta y suma a las unidades", async () => {
    localStorage.setItem(CLAVE_CELULARES, '["c1"]');
    const fetchMock = stubServidor({ [`POST ${PUBLICO}`]: () => json(carritoDe([], [celularDeEjemplo()])) });
    montar();
    expect(texto("unidades")).toBe("1");
    await waitFor(() => expect(texto("celulares")).toBe("c1"));
    expect(cuerpoDe(llamadasA(fetchMock, "POST", PUBLICO)[0])).toEqual({ items: [], celulares: ["c1"] });
  });

  it("agregar y quitar un iPhone cambian el navegador al instante, y repetirlo lo deja una vez", async () => {
    localStorage.setItem(CLAVE_CARRITO, '[{"varianteId":"v2","cantidad":2}]');
    stubServidor({
      [`POST ${PUBLICO}`]: (init) => {
        const { celulares = [] } = JSON.parse(String(init?.body)) as CuerpoDeCarrito;
        return json(carritoDe([itemDeEjemplo()], celulares.map((celularId) => celularDeEjemplo({ celularId }))));
      },
    });
    montar();
    await act(async () => {
      expect(await sonda.actual!.agregarCelular("c1")).toEqual({ ok: true });
      expect(await sonda.actual!.agregarCelular("c1")).toEqual({ ok: true });
    });
    expect(texto("unidades")).toBe("3");
    expect(sonda.actual!.tieneCelular("c1")).toBe(true);
    expect(sonda.actual!.tieneCelular("c2")).toBe(false);
    await waitFor(() => expect(texto("celulares")).toBe("c1"));

    await act(async () => {
      await sonda.actual!.quitarCelular("c1");
    });
    expect(sonda.actual!.tieneCelular("c1")).toBe(false);
    expect(texto("unidades")).toBe("2");
    expect(texto("celulares")).toBe("ninguno");
    expect(texto("detalle")).toBe("v2x2");
  });

  it("con 20 líneas avisa que el carrito está lleno", async () => {
    localStorage.setItem(
      CLAVE_CARRITO,
      JSON.stringify(Array.from({ length: 20 }, (_, i) => ({ varianteId: `v${i}`, cantidad: 1 }))),
    );
    stubServidor({ [`POST ${PUBLICO}`]: () => json(carritoDe([])) });
    montar();
    await act(async () => {
      expect(await sonda.actual!.agregarCelular("c1")).toEqual({ ok: false, mensaje: MENSAJE_CARRITO_LLENO });
    });
  });

  it("una respuesta sin celulares no rompe y el iPhone sigue en el navegador", async () => {
    localStorage.setItem(CLAVE_CARRITO, '[{"varianteId":"v2","cantidad":2}]');
    localStorage.setItem(CLAVE_CELULARES, '["c1"]');
    stubServidor({ [`POST ${PUBLICO}`]: () => sinCelulares(carritoDe([itemDeEjemplo()])) });
    montar();
    await waitFor(() => expect(texto("detalle")).toBe("v2x2"));
    expect(texto("celulares")).toBe("ninguno");
    expect(localStorage.getItem(CLAVE_CELULARES)).toBe('["c1"]');
  });

  it("useUnidadesLocales suma los iPhones", () => {
    localStorage.setItem(CLAVE_CARRITO, '[{"varianteId":"v2","cantidad":2}]');
    agregarCelular("c1");
    function Unidades() {
      return <p data-testid="locales">{useUnidadesLocales()}</p>;
    }
    render(<Unidades />);
    expect(texto("locales")).toBe("3");
  });
});

describe("iPhones con cuenta de cliente", () => {
  it("al ingresar fusiona accesorios e iPhones una sola vez y vacía las dos claves", async () => {
    localStorage.setItem(CLAVE_CARRITO, '[{"varianteId":"v2","cantidad":2}]');
    localStorage.setItem(CLAVE_CELULARES, '["c1","c2"]');
    comoCliente();
    const { fetchMock, guardado } = servidorConCuenta({
      items: [
        { varianteId: "v2", cantidad: 1 },
        { varianteId: "v9", cantidad: 1 },
      ],
      celulares: ["c2", "c3"],
    });
    render(
      <StrictMode>
        <CarritoProvider>
          <Sonda />
        </CarritoProvider>
      </StrictMode>,
    );
    await waitFor(() => expect(texto("detalle")).toBe("v2x3,v9x1"));
    expect(texto("celulares")).toBe("c2,c3,c1");
    expect(texto("unidades")).toBe("7");
    const fusiones = llamadasA(fetchMock, "POST", FUSIONAR);
    expect(fusiones).toHaveLength(1);
    expect(cuerpoDe(fusiones[0])).toEqual({ items: [{ varianteId: "v2", cantidad: 2 }], celulares: ["c1", "c2"] });
    expect(localStorage.getItem(CLAVE_CARRITO)).toBeNull();
    expect(localStorage.getItem(CLAVE_CELULARES)).toBeNull();
    expect(guardado().celulares).toEqual(["c2", "c3", "c1"]);
  });

  it("solo con un iPhone en el navegador también fusiona", async () => {
    localStorage.setItem(CLAVE_CELULARES, '["c1"]');
    comoCliente();
    const { fetchMock } = servidorConCuenta();
    montar();
    await waitFor(() => expect(texto("celulares")).toBe("c1"));
    expect(cuerpoDe(llamadasA(fetchMock, "POST", FUSIONAR)[0])).toEqual({ items: [], celulares: ["c1"] });
    expect(localStorage.getItem(CLAVE_CELULARES)).toBeNull();
  });

  it("si la fusión falla, el iPhone sigue en el navegador", async () => {
    localStorage.setItem(CLAVE_CELULARES, '["c1"]');
    comoCliente();
    stubServidor({ [`POST ${FUSIONAR}`]: () => json({}, 500) });
    montar();
    await waitFor(() => expect(texto("detalle")).toBe("error"));
    expect(localStorage.getItem(CLAVE_CELULARES)).toBe('["c1"]');
  });

  it("si la API todavía no conoce los iPhones, fusiona los accesorios y no pierde el iPhone", async () => {
    localStorage.setItem(CLAVE_CARRITO, '[{"varianteId":"v2","cantidad":2}]');
    localStorage.setItem(CLAVE_CELULARES, '["c1"]');
    comoCliente();
    stubServidor({ [`POST ${FUSIONAR}`]: () => sinCelulares(carritoDe([itemDeEjemplo()])) });
    montar();
    await waitFor(() => expect(texto("detalle")).toBe("v2x2"));
    expect(texto("celulares")).toBe("ninguno");
    expect(localStorage.getItem(CLAVE_CARRITO)).toBeNull();
    expect(localStorage.getItem(CLAVE_CELULARES)).toBe('["c1"]');
  });

  it("lo que no entra porque la cuenta llegó a 20 líneas queda en el navegador", async () => {
    localStorage.setItem(
      CLAVE_CARRITO,
      JSON.stringify([
        { varianteId: "v0", cantidad: 1 },
        { varianteId: "extra", cantidad: 2 },
      ]),
    );
    localStorage.setItem(CLAVE_CELULARES, '["c1"]');
    comoCliente();
    const llena = Array.from({ length: 20 }, (_, i) => itemDeEjemplo({ varianteId: `v${i}`, cantidad: 1 }));
    stubServidor({ [`POST ${FUSIONAR}`]: () => json(carritoDe(llena)) });
    montar();
    await waitFor(() => expect(texto("unidades")).toBe("20"));
    expect(localStorage.getItem(CLAVE_CARRITO)).toBe('[{"varianteId":"extra","cantidad":2}]');
    expect(localStorage.getItem(CLAVE_CELULARES)).toBe('["c1"]');
  });

  it("cambiar una cantidad manda también los iPhones en el PUT", async () => {
    comoCliente();
    const { fetchMock } = servidorConCuenta({ items: [{ varianteId: "v2", cantidad: 1 }], celulares: ["c1"] });
    montar();
    await waitFor(() => expect(texto("celulares")).toBe("c1"));
    await act(async () => {
      await sonda.actual!.cambiarCantidad("v2", 3);
    });
    expect(cuerpoDe(llamadasA(fetchMock, "PUT", CARRITO)[0])).toEqual({
      items: [{ varianteId: "v2", cantidad: 3 }],
      celulares: ["c1"],
    });
    expect(texto("celulares")).toBe("c1");
    expect(texto("unidades")).toBe("4");
  });

  it("si no ve iPhones, cambiar una cantidad no borra uno agregado desde otro dispositivo", async () => {
    comoCliente();
    const { guardado, fetchMock } = servidorConCuenta({ items: [{ varianteId: "v2", cantidad: 1 }] });
    montar();
    await waitFor(() => expect(texto("detalle")).toBe("v2x1"));
    await fetch(`${API_BASE_URL}${FUSIONAR}`, { method: "POST", body: JSON.stringify({ items: [], celulares: ["c1"] }) });
    await act(async () => {
      await sonda.actual!.cambiarCantidad("v2", 2);
    });
    expect(cuerpoDe(llamadasA(fetchMock, "PUT", CARRITO)[0])).toEqual({ items: [{ varianteId: "v2", cantidad: 2 }] });
    expect(guardado().celulares).toEqual(["c1"]);
    expect(texto("celulares")).toBe("c1");
  });

  it("quitar un iPhone lo saca enseguida y manda la lista sin él", async () => {
    comoCliente();
    let resolver: (r: Response) => void = () => undefined;
    const fetchMock = stubServidor({
      [`GET ${CARRITO}`]: () => json(carritoDe([itemDeEjemplo()], [celularDeEjemplo()])),
      [`PUT ${CARRITO}`]: () => new Promise<Response>((r) => (resolver = r)),
    });
    montar();
    await waitFor(() => expect(texto("celulares")).toBe("c1"));
    let quitado: Promise<void> = Promise.resolve();
    await act(async () => {
      quitado = sonda.actual!.quitarCelular("c1");
    });
    expect(texto("celulares")).toBe("ninguno");
    expect(texto("unidades")).toBe("2");
    expect(sonda.actual!.tieneCelular("c1")).toBe(false);
    await waitFor(() => expect(llamadasA(fetchMock, "PUT", CARRITO)).toHaveLength(1));
    expect(cuerpoDe(llamadasA(fetchMock, "PUT", CARRITO)[0])).toEqual({
      items: [{ varianteId: "v2", cantidad: 2 }],
      celulares: [],
    });
    await act(async () => {
      resolver(json(carritoDe([itemDeEjemplo()])));
      await quitado;
    });
    expect(texto("detalle")).toBe("v2x2");
  });

  it("si no se puede quitar, avisa y el iPhone vuelve", async () => {
    comoCliente();
    stubServidor({
      [`GET ${CARRITO}`]: () => json(carritoDe([], [celularDeEjemplo()])),
      [`PUT ${CARRITO}`]: () => json({}, 500),
    });
    montar();
    await waitFor(() => expect(texto("celulares")).toBe("c1"));
    await act(async () => {
      await expect(sonda.actual!.quitarCelular("c1")).rejects.toThrow(MENSAJE_ERROR_CARRITO);
    });
    expect(texto("celulares")).toBe("c1");
  });

  it("quitar un iPhone que no está no manda nada (nunca vacía los accesorios)", async () => {
    comoCliente();
    const { fetchMock } = servidorConCuenta({ items: [{ varianteId: "v2", cantidad: 1 }] });
    montar();
    await act(async () => {
      await sonda.actual!.quitarCelular("c1");
    });
    await waitFor(() => expect(texto("detalle")).toBe("v2x1"));
    expect(llamadasA(fetchMock, "PUT", CARRITO)).toHaveLength(0);
  });

  it("agregar y quitar un iPhone antes de que cargue la cuenta no vacía los accesorios", async () => {
    comoCliente();
    let cargar: () => void = () => undefined;
    const fetchMock = stubServidor({
      [`GET ${CARRITO}`]: () => new Promise<Response>((r) => (cargar = () => r(json(carritoDe([itemDeEjemplo()]))))),
      [`POST ${FUSIONAR}`]: () => json({}, 500),
      [`PUT ${CARRITO}`]: () => json(carritoDe([])),
    });
    montar();
    await act(async () => {
      const agregado = sonda.actual!.agregarCelular("c1");
      await Promise.all([agregado, sonda.actual!.quitarCelular("c1")]);
    });
    expect(llamadasA(fetchMock, "PUT", CARRITO)).toHaveLength(0);
    await act(async () => cargar());
    await waitFor(() => expect(texto("detalle")).toBe("v2x2"));
  });

  it("agregar un iPhone lo suma a la cuenta, y dos veces lo deja una", async () => {
    comoCliente();
    const { fetchMock, guardado } = servidorConCuenta({ items: [{ varianteId: "v2", cantidad: 1 }] });
    montar();
    await waitFor(() => expect(texto("detalle")).toBe("v2x1"));
    await act(async () => {
      const resultados = await Promise.all([sonda.actual!.agregarCelular("c1"), sonda.actual!.agregarCelular("c1")]);
      expect(resultados).toEqual([{ ok: true }, { ok: true }]);
    });
    expect(cuerpoDe(llamadasA(fetchMock, "POST", FUSIONAR)[0])).toEqual({ items: [], celulares: ["c1"] });
    expect(guardado().celulares).toEqual(["c1"]);
    expect(texto("celulares")).toBe("c1");
    expect(texto("unidades")).toBe("2");
    expect(sonda.actual!.tieneCelular("c1")).toBe(true);
    expect(localStorage.getItem(CLAVE_CELULARES)).toBeNull();
  });

  it("agregar un iPhone y cambiar cantidades a la vez no lo pierde", async () => {
    comoCliente();
    const { guardado } = servidorConCuenta({ items: [{ varianteId: "v2", cantidad: 1 }], celulares: ["c9"] });
    montar();
    await waitFor(() => expect(texto("celulares")).toBe("c9"));
    await act(async () => {
      await Promise.all([
        sonda.actual!.cambiarCantidad("v2", 2),
        sonda.actual!.agregarCelular("c1"),
        sonda.actual!.cambiarCantidad("v2", 3),
      ]);
    });
    expect(guardado()).toEqual({ lineas: [{ varianteId: "v2", cantidad: 3 }], celulares: ["c9", "c1"] });
    expect(texto("celulares")).toBe("c9,c1");
  });

  it.each([
    ["con problema", [celularDeEjemplo({ precio: 0, problema: "no_disponible" })]],
    ["sin nombrarlo", []],
  ])("agregar un iPhone que se acaba de vender avisa (%s)", async (_, celulares) => {
    comoCliente();
    stubServidor({
      [`GET ${CARRITO}`]: () => json(carritoDe([itemDeEjemplo()])),
      [`POST ${FUSIONAR}`]: () => json(carritoDe([itemDeEjemplo()], celulares)),
    });
    montar();
    await waitFor(() => expect(texto("detalle")).toBe("v2x2"));
    await act(async () => {
      expect(await sonda.actual!.agregarCelular("c1")).toEqual({ ok: false, mensaje: MENSAJE_IPHONE_NO_DISPONIBLE });
    });
  });

  it("si no entró porque la cuenta tiene 20 líneas, dice que está lleno", async () => {
    comoCliente();
    const llena = Array.from({ length: 20 }, (_, i) => itemDeEjemplo({ varianteId: `v${i}`, cantidad: 1 }));
    stubServidor({ [`GET ${CARRITO}`]: () => json(carritoDe(llena)), [`POST ${FUSIONAR}`]: () => json(carritoDe(llena)) });
    montar();
    await waitFor(() => expect(texto("unidades")).toBe("20"));
    await act(async () => {
      expect(await sonda.actual!.agregarCelular("c1")).toEqual({ ok: false, mensaje: MENSAJE_CARRITO_LLENO });
    });
  });

  it("si falla la conexión al agregar avisa y no queda pendiente", async () => {
    comoCliente();
    const fetchMock = stubServidor({
      [`GET ${CARRITO}`]: () => json(carritoDe([itemDeEjemplo()], [celularDeEjemplo({ celularId: "c9" })])),
      [`POST ${FUSIONAR}`]: () => json({}, 500),
      [`PUT ${CARRITO}`]: () => json(carritoDe([itemDeEjemplo({ cantidad: 3 })], [celularDeEjemplo({ celularId: "c9" })])),
    });
    montar();
    await waitFor(() => expect(texto("celulares")).toBe("c9"));
    await act(async () => {
      expect((await sonda.actual!.agregarCelular("c1")).ok).toBe(false);
    });
    await act(async () => {
      await sonda.actual!.cambiarCantidad("v2", 3);
    });
    expect(cuerpoDe(llamadasA(fetchMock, "PUT", CARRITO)[0]).celulares).toEqual(["c9"]);
  });

  it("una API sin actualizar no rompe el carrito de la cuenta", async () => {
    comoCliente();
    stubServidor({
      [`GET ${CARRITO}`]: () => sinCelulares(carritoDe([itemDeEjemplo()])),
      [`PUT ${CARRITO}`]: () => sinCelulares(carritoDe([itemDeEjemplo({ cantidad: 3 })])),
    });
    montar();
    await waitFor(() => expect(texto("detalle")).toBe("v2x2"));
    expect(texto("unidades")).toBe("2");
    expect(sonda.actual!.tieneCelular("c1")).toBe(false);
    await act(async () => {
      await sonda.actual!.cambiarCantidad("v2", 3);
    });
    expect(texto("detalle")).toBe("v2x3");
    expect(texto("celulares")).toBe("ninguno");
  });
});

describe("pedidos e iPhones (API)", () => {
  const PEDIDOS = "/api/v1/mi-cuenta/pedidos";
  const datos = { entrega: "retiro", direccion: null, nota: null, totalVisto: 850000, formaDePago: "whatsapp" } as const;

  it("un pedido sin celulares (API sin actualizar) llega con la lista vacía", async () => {
    const viejo = () => sinCelulares(pedidoDeEjemplo());
    stubServidor({
      [`GET ${PEDIDOS}?page=1`]: () =>
        json({ items: [{ ...pedidoDeEjemplo(), celulares: undefined }], page: 1, pageSize: 20, totalCount: 1, totalPages: 1 }),
      [`GET ${PEDIDOS}/p12`]: viejo,
      [`POST ${PEDIDOS}`]: viejo,
      [`POST ${PEDIDOS}/p12/cancelar`]: viejo,
    });
    expect((await listarMisPedidos("t", 1)).items[0].celulares).toEqual([]);
    expect((await obtenerMiPedido("t", "p12")).celulares).toEqual([]);
    expect((await crearPedido("t", { ...datos, celularesVistos: [] })).celulares).toEqual([]);
    expect((await cancelarMiPedido("t", "p12", null)).celulares).toEqual([]);
  });

  it("crear manda celularesVistos y la foto sale del pedido", async () => {
    const celular = {
      celularId: "c1",
      marca: "Apple",
      modelo: "iPhone 13",
      almacenamiento: "128 GB",
      color: null,
      tieneFoto: true,
      precio: 850000,
    };
    const fetchMock = stubServidor({
      [`POST ${PEDIDOS}`]: () => json(pedidoDeEjemplo({ celulares: [celular] })),
      [`GET ${PEDIDOS}/p12/celulares/c1/foto`]: () => new Response("foto"),
    });
    expect((await crearPedido("t", { ...datos, celularesVistos: ["c1"] })).celulares).toEqual([celular]);
    expect(cuerpoDe(llamadasA(fetchMock, "POST", PEDIDOS)[0]).celularesVistos).toEqual(["c1"]);
    expect((await obtenerFotoDeMiCelular("t", "p12", "c1")).size).toBe(4);
  });
});
