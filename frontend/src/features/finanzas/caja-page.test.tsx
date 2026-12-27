import { act, cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn().mockResolvedValue("t");
  return { getIdToken, user: { email: "a@b.com", getIdToken } };
});

vi.mock("next/navigation", () => ({ useRouter: () => ({ replace: vi.fn(), push: vi.fn() }) }));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user, signOut: vi.fn() }) }));

import { ConexionContext, type EstadoConexion } from "@/features/pwa/use-conexion";
import { MOTIVO_SIN_CONEXION } from "@/features/pwa/use-puede-guardar";
import { formatearMonto } from "@/features/reparaciones/api";
import { CajaDePrueba, conteo, movimiento, problema, type Respuesta } from "./caja.test-utils";
import { CajaPage } from "./caja-page";

/** Monto como lo deja el normalizador de Testing Library (espacio común en vez del no separable). */
const m = (n: number) => formatearMonto(n).replace(/\u00a0/g, " ");
const json = ({ status, cuerpo }: Respuesta) => new Response(JSON.stringify(cuerpo), { status });

type Interceptar = (metodo: string, ruta: string) => Response | Promise<Response> | undefined;

/** Contesta como el servidor. `interceptar` puede demorar un pedido, cortarlo o contestar otra cosa. */
function stubApi(caja: CajaDePrueba, { permisos = ["caja.operar"], interceptar = () => undefined }: { permisos?: string[]; interceptar?: Interceptar } = {}) {
  const pedidos: string[] = [];
  vi.stubGlobal(
    "fetch",
    vi.fn(async (direccion: string, init?: RequestInit) => {
      const url = new URL(direccion);
      const metodo = init?.method ?? "GET";
      if (url.pathname === "/api/v1/me") {
        const me = { uid: "u", email: "a@b.com", emailVerificado: true, nombre: "Lucía Ferreyra", usuarioId: "us1", rol: "Dueña", permisos };
        return json({ status: 200, cuerpo: me });
      }
      if (!url.pathname.startsWith("/api/v1/finanzas/")) return json({ status: 404, cuerpo: {} });
      const ruta = url.pathname.replace("/api/v1/finanzas/", "");
      pedidos.push(`${metodo} ${ruta}${url.search}`);
      const otra = await interceptar(metodo, ruta);
      return otra ?? json(caja.responder(metodo, url, init?.body as string) ?? { status: 404, cuerpo: {} });
    }),
  );
  return pedidos;
}

const cortar = () => Promise.reject(new TypeError("Failed to fetch"));

const cajon = () => screen.getByRole("region", { name: "En el cajón tiene que haber" });
const texto = (el: HTMLElement) => el.textContent!.replace(/\s+/g, " ").trim();
const campo = () => screen.getByLabelText("¿Cuánta plata hay?");
const nota = () => screen.getByLabelText("Nota (opcional)");
const guardar = () => screen.getByRole("button", { name: "Guardar" });
const escribir = (valor: string) => fireEvent.change(campo(), { target: { value: valor } });
const contar = async () => {
  const boton = await screen.findByRole("button", { name: "Contar la plata" });
  await waitFor(() => expect(boton).toBeEnabled());
  fireEvent.click(boton);
};
const resultado = () => document.querySelector(".caja-resultado")!;

beforeEach(() => {
  vi.useFakeTimers({ toFake: ["Date"], shouldAdvanceTime: true });
  // Martes 22 de diciembre a las 20:20 en Argentina.
  vi.setSystemTime(new Date("2026-12-22T23:20:00Z"));
});

afterEach(() => {
  cleanup();
  vi.useRealTimers();
  vi.unstubAllGlobals();
  vi.clearAllMocks();
});

describe("Caja: lo que tiene que haber", () => {
  it("dice cuánto y de dónde sale", async () => {
    stubApi(new CajaDePrueba());
    render(<CajaPage />);
    await screen.findByText(m(50000));
    expect(texto(cajon())).toContain(
      `Contaste ${m(20000)} ayer a las 20:10. Desde ahí entraron ${m(45000)} y salieron ${m(15000)}.`,
    );
  });

  it.each([
    [[], "Desde ahí no entró ni salió nada."],
    [[movimiento("a", "2026-12-22T14:00:00Z", 1500.5, "Funda")], `Desde ahí entraron ${m(1500.5)}.`],
    [[movimiento("a", "2026-12-22T14:00:00Z", -800, "Café")], `Desde ahí salieron ${m(800)}.`],
  ])("si no entró o no salió, no lo cuenta como cero", async (movimientos, frase) => {
    stubApi(new CajaDePrueba({ movimientos }));
    render(<CajaPage />);
    await waitFor(() => expect(texto(cajon())).toContain(frase));
    expect(cajon()).not.toHaveTextContent(m(0));
  });

  it("con movimientos que no puede ver no muestra una resta que no cierra: lo dice en una sola línea", async () => {
    stubApi(new CajaDePrueba(), {
      interceptar: (metodo, ruta) =>
        metodo === "GET" && ruta === "efectivo"
          ? json({ status: 200, cuerpo: { ...new CajaDePrueba().efectivo(), tieneQueHaber: 35000, hayMovimientosOcultos: true } })
          : undefined,
    });
    render(<CajaPage />);
    await screen.findByText(m(35000));
    expect(texto(cajon())).toContain(`Contaste ${m(20000)} ayer a las 20:10.`);
    expect(cajon()).not.toHaveTextContent(/Desde ahí|entraron|salieron/);
    expect(screen.getAllByText("Hay movimientos que no podés ver.")).toHaveLength(1);
    expect(screen.getByText("Reparación 1041")).toBeInTheDocument();
  });

  it("si solo hubo movimientos que no puede ver, no dice que no hubo nada", async () => {
    stubApi(new CajaDePrueba(), {
      interceptar: (metodo, ruta) =>
        metodo === "GET" && ruta === "efectivo"
          ? json({ status: 200, cuerpo: { ...new CajaDePrueba({ movimientos: [] }).efectivo(), tieneQueHaber: 5000, hayMovimientosOcultos: true } })
          : undefined,
    });
    render(<CajaPage />);
    expect(await screen.findByText("Hay movimientos que no podés ver.")).toBeInTheDocument();
    expect(screen.queryByText(/no entró ni salió/)).not.toBeInTheDocument();
  });

  it("si contó otra persona, dice quién", async () => {
    stubApi(new CajaDePrueba({ conteos: [conteo({ usuarioId: "us2", usuarioNombre: "Tomás" })] }));
    render(<CajaPage />);
    await waitFor(() => expect(texto(cajon())).toContain(`Tomás contó ${m(20000)} ayer`));
  });

  it("si salió más de lo que entró lo dice con palabras, sin un número negativo", async () => {
    stubApi(new CajaDePrueba({ movimientos: [movimiento("a", "2026-12-22T14:00:00Z", -23000, "Alquiler")] }));
    render(<CajaPage />);
    expect(await screen.findByText("La app tiene anotado que salió más de lo que entró.")).toBeInTheDocument();
    expect(document.body).not.toHaveTextContent(/[-−] ?\$ 3\.000/);
    await contar();
    escribir("0");
    expect(resultado()).toHaveTextContent(`Sobran ${m(3000)}`);
  });

  it("no habla de abrir, cerrar, arqueo, esperado, ingresos ni egresos", async () => {
    stubApi(new CajaDePrueba());
    render(<CajaPage />);
    await contar();
    escribir("49500");
    expect(document.querySelector(".plata-cuerpo")!.textContent).not.toMatch(/abrir|cerrar|arqueo|esperado|ingreso|egreso|cierre/i);
  });

  it("si no se puede leer, ofrece reintentar", async () => {
    let falla = true;
    stubApi(new CajaDePrueba(), { interceptar: () => (falla ? json({ status: 500, cuerpo: {} }) : undefined) });
    render(<CajaPage />);
    const reintentar = await screen.findByRole("button", { name: "Reintentar" });
    expect(screen.queryByRole("button", { name: "Contar la plata" })).not.toBeInTheDocument();
    falla = false;
    fireEvent.click(reintentar);
    expect(await screen.findByText(m(50000))).toBeInTheDocument();
  });

  it("sin caja.operar no pide ni muestra nada", async () => {
    const pedidos = stubApi(new CajaDePrueba(), { permisos: ["finanzas.ver"] });
    render(<CajaPage />);
    expect(await screen.findByText("Tu rol no permite ver el efectivo del local.")).toBeInTheDocument();
    expect(pedidos).toEqual([]);
  });
});

describe("Caja: contar", () => {
  it("abre con el foco en el campo y va diciendo si está justo, sobra o falta", async () => {
    stubApi(new CajaDePrueba());
    render(<CajaPage />);
    await contar();
    expect(campo()).toHaveFocus();
    expect(resultado()).toBeEmptyDOMElement();

    escribir("50.000");
    expect(resultado()).toHaveTextContent(/^Está justo$/);
    escribir("50.200,50");
    expect(resultado()).toHaveTextContent(`Sobran ${m(200.5)}`);
    escribir("49500");
    expect(resultado()).toHaveTextContent(`Faltan ${m(500)}`);
    escribir("0");
    expect(resultado()).toHaveTextContent(`Faltan ${m(50000)}`);
    for (const nada of ["", "  ", "4.", "mil"]) {
      escribir(nada);
      expect(resultado()).toBeEmptyDOMElement();
    }
  });

  it("compara al centavo", async () => {
    const movimientos = [0.1, 0.2].map((x, i) => movimiento(`d${i}`, "2026-12-22T14:00:00Z", x, "Monedas"));
    stubApi(new CajaDePrueba({ conteos: [conteo({ contado: 0 })], movimientos }));
    render(<CajaPage />);
    await contar();
    escribir("0,3");
    expect(resultado()).toHaveTextContent(/^Está justo$/);
    escribir("0,29");
    expect(resultado()).toHaveTextContent(`Faltan ${m(0.01)}`);
  });

  it("solo con diferencia sugiere qué mirar, con enlace a Gastos si los puede cargar", async () => {
    stubApi(new CajaDePrueba(), { permisos: ["caja.operar", "finanzas.ver", "finanzas.gastos"] });
    render(<CajaPage />);
    await contar();
    escribir("50000");
    expect(screen.queryByText(/Fijate si falta cargar/)).not.toBeInTheDocument();
    escribir("49500");
    expect(screen.getByText(/Fijate si falta cargar algún gasto o un cobro/)).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Ir a Gastos" })).toHaveAttribute("href", "/finanzas/gastos");
  });

  it("sin permiso de gastos la sugerencia va sin enlace", async () => {
    stubApi(new CajaDePrueba(), { permisos: ["caja.operar", "finanzas.ver"] });
    render(<CajaPage />);
    await contar();
    escribir("49500");
    expect(screen.getByText(/Fijate si falta cargar/)).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Ir a Gastos" })).not.toBeInTheDocument();
  });

  it("guarda lo contado con lo que la pantalla mostraba, y el foco va al resultado", async () => {
    const caja = new CajaDePrueba();
    stubApi(caja);
    render(<CajaPage />);
    await contar();
    escribir("49.500");
    fireEvent.change(nota(), { target: { value: "  Faltó un vuelto  " } });
    fireEvent.click(guardar());

    const guardado = await screen.findByRole("region", { name: `Guardado. Faltan ${formatearMonto(500)}` });
    expect(guardado).toHaveFocus();
    expect(guardado).toHaveTextContent(`Contaste ${m(49500)} y tenía que haber ${m(50000)}`);
    expect(guardado).toHaveTextContent("Nota: Faltó un vuelto");
    expect(caja.envios).toEqual([{ contado: 49500, esperado: 50000, nota: "Faltó un vuelto" }]);
    expect(screen.queryByLabelText("¿Cuánta plata hay?")).not.toBeInTheDocument();
    // La próxima arranca desde lo contado.
    await waitFor(() => expect(texto(cajon())).toContain(`Contaste ${m(49500)} hoy a las 20:15. Desde ahí no entró ni salió nada.`));
  });

  it("si está justo no pide nada más, y la nota vacía no viaja", async () => {
    const caja = new CajaDePrueba();
    stubApi(caja);
    render(<CajaPage />);
    await contar();
    escribir("50000");
    fireEvent.click(guardar());
    const guardado = await screen.findByRole("region", { name: "Guardado. Está justo" });
    await waitFor(() => expect(guardado).toHaveFocus());
    expect(caja.envios).toEqual([{ contado: 50000, esperado: 50000, nota: null }]);
  });

  it("cero es una cantidad válida", async () => {
    const caja = new CajaDePrueba();
    stubApi(caja);
    render(<CajaPage />);
    await contar();
    escribir("0");
    fireEvent.click(guardar());
    await screen.findByRole("region", { name: `Guardado. Faltan ${formatearMonto(50000)}` });
    expect(caja.envios).toEqual([{ contado: 0, esperado: 50000, nota: null }]);
  });

  it.each(["", "mil", "100.000.000"])("con %j no manda nada y vuelve al campo", async (valor) => {
    const caja = new CajaDePrueba();
    stubApi(caja);
    render(<CajaPage />);
    await contar();
    escribir(valor);
    guardar().focus();
    fireEvent.click(guardar());
    expect(screen.getByRole("alert")).toBeInTheDocument();
    expect(campo()).toHaveFocus();
    expect(caja.envios).toEqual([]);
    escribir("5");
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
  });

  it("un doble toque en Guardar manda una sola cuenta", async () => {
    const caja = new CajaDePrueba();
    let soltar = () => {};
    const espera = new Promise<undefined>((r) => (soltar = () => r(undefined)));
    const pedidos = stubApi(caja, { interceptar: (metodo) => (metodo === "POST" ? (espera as Promise<never>) : undefined) });
    render(<CajaPage />);
    await contar();
    escribir("50000");
    const boton = guardar();
    act(() => {
      boton.click();
      boton.click();
    });
    fireEvent.click(await screen.findByRole("button", { name: "Guardando…" }));
    await act(async () => soltar());
    await screen.findByRole("region", { name: "Guardado. Está justo" });
    expect(pedidos.filter((p) => p.startsWith("POST"))).toHaveLength(1);
    expect(caja.conteos).toHaveLength(2);
  });

  it("Volver no guarda nada y devuelve el foco al botón", async () => {
    const caja = new CajaDePrueba();
    stubApi(caja);
    render(<CajaPage />);
    await contar();
    escribir("1");
    fireEvent.click(screen.getByRole("button", { name: "Volver" }));
    expect(screen.getByRole("button", { name: "Contar la plata" })).toHaveFocus();
    await contar();
    expect(campo()).toHaveValue("");
    expect(caja.envios).toEqual([]);
  });

  it("un rechazo del servidor se muestra y no borra lo escrito", async () => {
    const caja = new CajaDePrueba();
    stubApi(caja, {
      interceptar: (metodo) =>
        metodo === "POST" ? json(problema(409, "cuenta_efectivo_inexistente", "El local no tiene una cuenta de efectivo.")) : undefined,
    });
    render(<CajaPage />);
    await contar();
    escribir("50000");
    fireEvent.click(guardar());
    expect(await screen.findByRole("alert")).toHaveTextContent("El local no tiene una cuenta de efectivo.");
    expect(campo()).toHaveValue("50000");
    expect(guardar()).toHaveFocus();
  });
});

describe("Caja: cambió mientras contaba", () => {
  it("dice lo nuevo, recalcula, no borra lo escrito y el segundo Guardar manda el número nuevo", async () => {
    const caja = new CajaDePrueba();
    stubApi(caja);
    render(<CajaPage />);
    await contar();
    caja.mover(2000, "Vidrio templado");
    escribir("50.000");
    fireEvent.change(nota(), { target: { value: "Conté dos veces" } });
    fireEvent.click(guardar());

    const aviso = await screen.findByRole("alert");
    expect(aviso).toHaveTextContent(`cambió lo que tiene que haber: ahora son ${m(52000)}`);
    expect(campo()).toHaveValue("50.000");
    expect(nota()).toHaveValue("Conté dos veces");
    expect(resultado()).toHaveTextContent(`Faltan ${m(2000)}`);
    expect(cajon()).toHaveTextContent(m(52000));
    expect(caja.conteos).toHaveLength(1);
    // El cobro nuevo aparece en la lista, para reconocerlo.
    expect(await screen.findByText("Vidrio templado")).toBeInTheDocument();

    escribir("52.000");
    fireEvent.click(guardar());
    await screen.findByRole("region", { name: "Guardado. Está justo" });
    expect(caja.envios.at(-1)).toEqual({ contado: 52000, esperado: 52000, nota: "Conté dos veces" });
  });

  it("si después no se puede releer, sigue con el número que mandó el rechazo", async () => {
    const caja = new CajaDePrueba();
    let sinLectura = false;
    stubApi(caja, { interceptar: (metodo) => (metodo === "GET" && sinLectura ? cortar() : undefined) });
    render(<CajaPage />);
    await contar();
    caja.mover(2000, "Vidrio templado");
    sinLectura = true;
    escribir("52000");
    fireEvent.click(guardar());
    await screen.findByText(/ahora son/);
    await screen.findByRole("button", { name: "Reintentar" });
    expect(campo()).toHaveValue("52000");
    expect(resultado()).toHaveTextContent(/^Está justo$/);
  });
});

describe("Caja: se corta la red al guardar", () => {
  it("si la cuenta había quedado guardada, la muestra", async () => {
    const caja = new CajaDePrueba();
    stubApi(caja, {
      interceptar: (metodo) => {
        if (metodo !== "POST") return undefined;
        // El servidor la guardó, pero la respuesta no llegó.
        caja.guardar({ contado: 49500, esperado: 50000, nota: null });
        return cortar();
      },
    });
    render(<CajaPage />);
    await contar();
    escribir("49500");
    fireEvent.click(guardar());
    const guardado = await screen.findByRole("region", { name: `Guardado. Faltan ${formatearMonto(500)}` });
    // El foco pasa en un efecto, un instante después de que aparece.
    await waitFor(() => expect(guardado).toHaveFocus());
    expect(caja.conteos).toHaveLength(2);
  });

  it.each([
    ["se corta", cortar],
    ["el túnel contesta 502", () => json({ status: 502, cuerpo: {} })],
  ])("si no figura (%s), lo dice sin asegurar nada y se puede volver a guardar", async (_, falla) => {
    const caja = new CajaDePrueba();
    let anda = false;
    stubApi(caja, { interceptar: (metodo) => (metodo === "POST" && !anda ? falla() : undefined) });
    render(<CajaPage />);
    await contar();
    escribir("49500");
    fireEvent.change(nota(), { target: { value: "Vuelto" } });
    fireEvent.click(guardar());
    const aviso = await screen.findByText(/La última cuenta que figura es de ayer a las 20:10/);
    expect(aviso).toHaveTextContent("Si no es la que acabás de hacer, tocá Guardar otra vez.");
    expect(screen.queryByText(/^Guardado/)).not.toBeInTheDocument();
    expect(campo()).toHaveValue("49500");
    expect(nota()).toHaveValue("Vuelto");
    anda = true;
    fireEvent.click(guardar());
    await screen.findByRole("region", { name: `Guardado. Faltan ${formatearMonto(500)}` });
  });

  it("si tampoco se puede releer, no deja guardar a ciegas: primero hay que volver a mirar", async () => {
    const caja = new CajaDePrueba();
    let hayRed = true;
    const pedidos = stubApi(caja, { interceptar: () => (hayRed ? undefined : cortar()) });
    render(<CajaPage />);
    await contar();
    escribir("49500");
    hayRed = false;
    fireEvent.click(guardar());
    const aviso = await screen.findByRole("alert");
    expect(aviso).toHaveTextContent("no sabemos si quedó guardado");
    fireEvent.click(guardar());
    expect(pedidos.filter((p) => p.startsWith("POST"))).toHaveLength(1);

    hayRed = true;
    fireEvent.click(within(aviso).getByRole("button", { name: "Reintentar" }));
    expect(await screen.findByText(/La última cuenta que figura es de ayer/)).toBeInTheDocument();
    expect(campo()).toHaveValue("49500");
  });
});

describe("Caja: la primera vez", () => {
  const nunca = () => new CajaDePrueba({ conteos: [] });

  it("invita a contar para empezar, sin decir cuánto tiene que haber", async () => {
    stubApi(nunca());
    render(<CajaPage />);
    expect(await screen.findByText("Contá la plata que hay ahora para empezar.")).toBeInTheDocument();
    expect(screen.getByText("Desde ahí la app lleva la cuenta sola.")).toBeInTheDocument();
    expect(document.body).not.toHaveTextContent("tiene que haber");
    expect(document.body).not.toHaveTextContent(m(30000));
    expect(screen.queryByText("Cuentas anteriores")).not.toBeInTheDocument();
  });

  it("no dice que sobra ni que falta, ni al escribir ni al guardar", async () => {
    const caja = nunca();
    stubApi(caja);
    render(<CajaPage />);
    await contar();
    escribir("18000");
    expect(document.body).not.toHaveTextContent(/sobran|faltan|justo|fijate/i);
    fireEvent.click(guardar());
    const guardado = await screen.findByRole("region", { name: `Guardado. Empezás con ${formatearMonto(18000)}` });
    expect(guardado).toHaveFocus();
    expect(document.body).not.toHaveTextContent(/sobran|faltan|justo|fijate/i);
    expect(caja.envios).toEqual([{ contado: 18000, esperado: 30000, nota: null }]);
  });

  it("si justo entró plata, avisa sin hablar de lo que tenía que haber", async () => {
    const caja = nunca();
    stubApi(caja);
    render(<CajaPage />);
    await contar();
    caja.mover(2000, "Vidrio templado");
    escribir("18000");
    fireEvent.click(guardar());
    const aviso = await screen.findByRole("alert");
    expect(aviso).toHaveTextContent("Mientras contabas entró o salió plata.");
    expect(document.body).not.toHaveTextContent(m(32000));
    fireEvent.click(guardar());
    await screen.findByRole("region", { name: `Guardado. Empezás con ${formatearMonto(18000)}` });
  });
});

describe("Caja: lo que entró y salió", () => {
  const filas = () => within(screen.getByRole("region", { name: "Lo que entró y salió" })).getAllByRole("listitem").map(texto);

  it("cada uno con su hora y, si no es de hoy, el día", async () => {
    stubApi(
      new CajaDePrueba({
        movimientos: [
          movimiento("b", "2026-12-22T14:00:00Z", -15000, "Alcohol isopropílico"),
          movimiento("a", "2026-12-22T02:30:00Z", 45000, "Reparación 1041"),
        ],
      }),
    );
    render(<CajaPage />);
    await screen.findByText("Reparación 1041");
    expect(filas()).toEqual([
      `11:00 Alcohol isopropílico Gasto · Insumos Salió − ${m(15000)}`,
      `Ayer 23:30 Reparación 1041 Reparación Entró + ${m(45000)}`,
    ]);
  });

  it("avisa si hay más de los que se muestran", async () => {
    stubApi(
      new CajaDePrueba({
        movimientos: Array.from({ length: 203 }, (_, i) => movimiento(`n${i}`, "2026-12-22T14:00:00Z", 10, `Cobro ${i}`)),
      }),
    );
    render(<CajaPage />);
    expect(await screen.findByText("Los últimos 200 de 203")).toBeInTheDocument();
  });

  it("sin nada desde la última cuenta lo dice", async () => {
    stubApi(new CajaDePrueba({ movimientos: [] }));
    render(<CajaPage />);
    expect(await screen.findByText("Desde la última cuenta no entró ni salió plata en efectivo.")).toBeInTheDocument();
  });
});

describe("Caja: cuentas anteriores", () => {
  const abrirCuentas = async () => {
    const detalle = (await screen.findByText("Cuentas anteriores")).closest("details")!;
    detalle.open = true;
    fireEvent(detalle, new Event("toggle"));
    return detalle;
  };

  it("se piden recién al abrirlas: fecha, quién, cuánto había y cómo dio", async () => {
    const pedidos = stubApi(
      new CajaDePrueba({
        conteos: [
          conteo({ id: "c4", contado: 49500, diferencia: -500, nota: "Faltó un vuelto" }),
          conteo({ id: "c3", fecha: "2026-12-19T23:00:00Z", contado: 30200, diferencia: 200, usuarioNombre: null }),
          conteo({ id: "c2", fecha: "2026-12-12T23:00:00Z", contado: 0 }),
          conteo({ id: "c1", fecha: "2026-12-01T23:00:00Z", contado: 18000, diferencia: -12000, esInicial: true }),
        ],
      }),
    );
    render(<CajaPage />);
    await screen.findByText("Cuentas anteriores");
    expect(pedidos).toEqual(["GET efectivo"]);
    const detalle = await abrirCuentas();
    await within(detalle).findByText("Nota: Faltó un vuelto");
    expect(within(detalle).getAllByRole("listitem").map(texto)).toEqual([
      `Ayer a las 20:10 Había ${m(49500)} Lucía Ferreyra Faltaron ${m(500)} Nota: Faltó un vuelto`,
      `El sábado a las 20:00 Había ${m(30200)} Sobraron ${m(200)}`,
      `El 12 de dic a las 20:00 Había ${m(0)} Lucía Ferreyra Estuvo justo`,
      `El 1 de dic a las 20:00 Había ${m(18000)} Lucía Ferreyra Para empezar`,
    ]);
    expect(within(detalle).queryByRole("navigation")).not.toBeInTheDocument();
  });

  it("pasa de página y, al guardar otra cuenta, vuelve a la primera con la nueva", async () => {
    const conteos = Array.from({ length: 23 }, (_, i) => conteo({ id: `v${i}`, contado: 20000 + i }));
    const pedidos = stubApi(new CajaDePrueba({ conteos }));
    render(<CajaPage />);
    const detalle = await abrirCuentas();
    fireEvent.click(await within(detalle).findByRole("button", { name: "Siguiente" }));
    await within(detalle).findByText(m(20022));
    expect(within(detalle).getAllByRole("listitem")).toHaveLength(3);
    expect(within(detalle).getByText("Página 2 de 2")).toBeInTheDocument();

    await contar();
    escribir("51000");
    fireEvent.click(guardar());
    expect(await within(detalle).findByText(`Sobraron ${m(1000)}`)).toBeInTheDocument();
    expect(within(detalle).getByText("Página 1 de 2")).toBeInTheDocument();
    expect(pedidos.filter((p) => p.includes("page=1&"))).toHaveLength(2);
  });

  it("si fallan ofrece reintentar, sin tocar el resto", async () => {
    let falla = true;
    stubApi(new CajaDePrueba(), {
      interceptar: (_, ruta) => (falla && ruta.endsWith("conteos") ? json({ status: 500, cuerpo: {} }) : undefined),
    });
    render(<CajaPage />);
    const detalle = await abrirCuentas();
    const reintentar = await within(detalle).findByRole("button", { name: "Reintentar" });
    expect(cajon()).toHaveTextContent(m(50000));
    falla = false;
    fireEvent.click(reintentar);
    expect(await within(detalle).findByRole("listitem")).toHaveTextContent("Estuvo justo");
  });
});

describe("Caja sin conexión (F12)", () => {
  const con = (estado: EstadoConexion) => (
    <ConexionContext.Provider value={estado}>
      <CajaPage />
    </ConexionContext.Provider>
  );

  it("deja escribir pero no guardar, y se reactiva al volver", async () => {
    const caja = new CajaDePrueba();
    stubApi(caja);
    const { rerender } = render(con("en-linea"));
    await contar();
    escribir("50000");
    rerender(con("sin-internet"));
    expect(guardar()).toBeDisabled();
    expect(guardar()).toHaveAttribute("title", MOTIVO_SIN_CONEXION);
    fireEvent.submit(guardar().closest("form")!);
    expect(caja.envios).toEqual([]);
    expect(screen.getByText(MOTIVO_SIN_CONEXION)).toBeInTheDocument();

    rerender(con("en-linea"));
    expect(campo()).toHaveValue("50000");
    fireEvent.click(guardar());
    await screen.findByRole("region", { name: "Guardado. Está justo" });
  });
});
