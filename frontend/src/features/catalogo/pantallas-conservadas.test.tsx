import { act, cleanup, fireEvent, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { renderConservada } from "@/lib/pantalla-conservada.test-utils";

/*
 * Next conserva las pantallas escondidas (cacheComponents): una pantalla de la tienda a la que se vuelve no puede mostrar lo
 * de la visita anterior, y mientras está escondida ve la dirección de otra.
 */

/** Como el router de Next: `history.replaceState` y los enlaces cambian la dirección, y todas las pantallas la vuelven a leer. */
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
const mocks = vi.hoisted(() => ({
  user: { uid: "u", email: "ana@mail.com", displayName: "Ana", getIdToken: () => Promise.resolve("t") },
  sesion: { estado: "cliente", sesion: { tipo: "cliente", email: "ana@mail.com", nombre: "Ana" }, recargar: () => undefined },
}));
vi.mock("next/navigation", async () => {
  const { useMemo, useSyncExternalStore } = await import("react");
  return {
    useRouter: () => ({ replace: vi.fn(), push: vi.fn() }),
    usePathname: () => useSyncExternalStore(direccion.suscribir, () => window.location.pathname),
    useSearchParams: () => {
      const consulta = useSyncExternalStore(direccion.suscribir, () => window.location.search);
      return useMemo(() => new URLSearchParams(consulta), [consulta]);
    },
  };
});
vi.mock("@/features/auth/use-sesion", () => ({ useSesion: () => mocks.sesion }));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user, signOut: vi.fn() }) }));

import { PlanCanje } from "@/features/canjes/plan-canje";
import { MiCuenta } from "@/features/cuenta/mi-cuenta";
import { equipoDeEjemplo } from "./ejemplos.test-utils";
import { SolicitarReparacionForm } from "./solicitar-reparacion-form";

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });
const VACIA = { items: [], page: 1, pageSize: 10, totalCount: 0, totalPages: 1 };
const PERFIL = {
  email: "ana@mail.com", nombre: "Ana", apellido: "Pérez", telefono: "3498111111", localidad: null, provincia: null, provinciaNombre: null,
  tieneFoto: false, fotoVersion: null, vinculada: false, clienteNombre: null,
};
const CANJE = {
  id: "j1", numero: "CAN-000004", estado: "nueva", modelo: "iphone_13", modeloNombre: "iPhone 13", almacenamiento: "128 GB", creadaEn: "2026-12-19T15:00:00Z",
  ofertaVigente: null, plazoFinalizado: false, porcentajeBateria: 88, imei: "356938035643809", sinHistorialDePiezas: true, comentario: null,
  celularInteresId: null, celularInteresNombre: null, imagenes: [], ofertas: [], motivoCierre: null, cerradaEn: null, canceladaEn: null,
};

const replaceState = window.history.replaceState.bind(window.history);
const ir = (ruta: string) =>
  act(() => {
    replaceState(null, "", ruta);
    direccion.avisar();
  });

let sinRed: boolean;
const blobs = new Set<string>();
const urlOriginal = { crear: URL.createObjectURL, revocar: URL.revokeObjectURL };

beforeEach(() => {
  sinRed = false;
  vi.spyOn(window.history, "replaceState").mockImplementation((...args) => {
    replaceState(...args);
    direccion.avisar();
  });
  let n = 0;
  URL.createObjectURL = () => {
    const url = `blob:imagen-${++n}`;
    blobs.add(url);
    return url;
  };
  URL.revokeObjectURL = (url) => void blobs.delete(url);
  vi.stubGlobal(
    "fetch",
    vi.fn(async (url: string, init?: RequestInit) => {
      if (sinRed) throw new TypeError("Failed to fetch");
      const ruta = new URL(url, "http://x").pathname;
      if (ruta.endsWith("/publico/solicitudes-reparacion")) return json({ numeroOrden: 77 }, 202);
      if (ruta.endsWith("/perfil")) return json(PERFIL);
      if (ruta.endsWith("/provincias")) return json([]);
      if (ruta.endsWith("/canjes/modelos")) return json([{ codigo: "iphone_13", nombre: "iPhone 13", capacidades: ["128 GB"] }]);
      if (ruta.endsWith("/publico/celulares")) {
        return json([equipoDeEjemplo({ id: "aaa", modelo: "iPhone 14" }), equipoDeEjemplo({ id: "bbb", modelo: "iPhone 15 Pro" })]);
      }
      if (ruta.endsWith("/mi-cuenta/canjes")) return init?.method === "POST" ? json(CANJE, 201) : json(VACIA);
      return json(ruta.endsWith("/mi-cuenta/pedidos") ? VACIA : []);
    }),
  );
});

afterEach(() => {
  cleanup();
  URL.createObjectURL = urlOriginal.crear;
  URL.revokeObjectURL = urlOriginal.revocar;
  blobs.clear();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

const escribir = (etiqueta: string | RegExp, valor: string) => fireEvent.change(screen.getByLabelText(etiqueta), { target: { value: valor } });

describe("Plan canje", () => {
  const interes = () => screen.getByLabelText("iPhone que te interesa (opcional)") as HTMLSelectElement;
  const elegido = () => interes().selectedOptions[0].textContent;

  async function abrir(ruta: string) {
    ir(ruta);
    const pantalla = renderConservada(() => <PlanCanje />);
    await screen.findByRole("option", { name: /iPhone 15 Pro/ });
    return {
      /** Va a otra pantalla (la conservada ve esa dirección) y vuelve por `ruta`. */
      pasear: (vuelta: string) => {
        pantalla.irse();
        ir("/tienda");
        ir(vuelta);
        pantalla.volver();
      },
    };
  }

  it("al entrar desde otro iPhone queda elegido ese, sin perder lo escrito", async () => {
    const { pasear } = await abrir("/plan-canje?equipo=aaa");
    expect(elegido()).toMatch(/iPhone 14/);
    escribir("IMEI", "356938035643809");
    pasear("/plan-canje?equipo=bbb");
    expect(elegido()).toMatch(/iPhone 15 Pro/);
    expect(screen.getByLabelText("IMEI")).toHaveValue("356938035643809");
  });

  it("lo elegido a mano queda al volver, y entrar otra vez desde el primero lo elige de nuevo", async () => {
    const { pasear } = await abrir("/plan-canje?equipo=aaa");
    fireEvent.change(interes(), { target: { value: "bbb" } });
    expect(window.location.search).toBe("?equipo=bbb");
    pasear("/plan-canje?equipo=bbb");
    expect(elegido()).toMatch(/iPhone 15 Pro/);
    pasear("/plan-canje?equipo=aaa");
    expect(elegido()).toMatch(/iPhone 14/);
  });

  it("las miniaturas siguen a la vista al volver", async () => {
    const { pasear } = await abrir("/plan-canje");
    fireEvent.change(screen.getByLabelText("Captura del historial de piezas y servicios"), {
      target: { files: [new File(["x"], "a.png", { type: "image/png" })] },
    });
    const miniatura = () => screen.getByAltText("Captura del historial de piezas y servicios elegida").getAttribute("src")!;
    expect(blobs.has(miniatura())).toBe(true);
    pasear("/plan-canje");
    expect(blobs.has(miniatura())).toBe(true);
  });

  it("después de mandarlo, al volver se puede pedir otro", async () => {
    const { pasear } = await abrir("/plan-canje");
    escribir("Modelo de tu iPhone", "iphone_13");
    escribir("Almacenamiento", "128 GB");
    escribir(/batería/i, "88");
    escribir("IMEI", "356938035643809");
    fireEvent.click(screen.getByLabelText("No me aparece esa sección"));
    fireEvent.click(screen.getByRole("button", { name: "Pedir cotización" }));
    expect(await screen.findByRole("heading", { name: /Recibimos tu solicitud/ })).toBeInTheDocument();
    pasear("/plan-canje");
    expect(await screen.findByLabelText("IMEI")).toHaveValue("");
    expect(screen.queryByRole("heading", { name: /Recibimos tu solicitud/ })).not.toBeInTheDocument();
  });

  it("si al volver no hay internet, el formulario y lo escrito siguen", async () => {
    const { pasear } = await abrir("/plan-canje");
    escribir("IMEI", "356938035643809");
    sinRed = true;
    pasear("/plan-canje");
    await act(() => new Promise((r) => setTimeout(r, 20)));
    expect(screen.getByLabelText("IMEI")).toHaveValue("356938035643809");
  });
});

describe("Pedido de reparación", () => {
  it("después de mandarlo, al volver el formulario está de cero", async () => {
    const { irse, volver } = renderConservada(() => <SolicitarReparacionForm />);
    escribir("Nombre", "Ana");
    escribir("Apellido", "Pérez");
    escribir("Teléfono (WhatsApp)", "3498 111111");
    escribir("Modelo del equipo", "iPhone 13");
    escribir("¿Qué le pasa?", "No enciende desde ayer.");
    fireEvent.click(screen.getByRole("button", { name: "Enviar pedido" }));
    expect(await screen.findByText(/Recibimos tu pedido N° 77/)).toBeInTheDocument();
    irse();
    volver();
    expect(screen.queryByText(/Recibimos tu pedido N° 77/)).not.toBeInTheDocument();
    expect(screen.getByLabelText("Nombre")).toHaveValue("");
  });

  it("ir y volver no reinicia el tiempo que lleva abierto (el servidor descarta los pedidos instantáneos)", async () => {
    vi.useFakeTimers({ toFake: ["Date"], now: 1_000_000 });
    try {
      const { irse, volver } = renderConservada(() => <SolicitarReparacionForm />);
      escribir("Nombre", "Ana");
      escribir("Apellido", "Pérez");
      escribir("Teléfono (WhatsApp)", "3498 111111");
      escribir("Modelo del equipo", "iPhone 13");
      escribir("¿Qué le pasa?", "No enciende desde ayer.");
      irse();
      vi.setSystemTime(1_060_000);
      volver();
      fireEvent.click(screen.getByRole("button", { name: "Enviar pedido" }));
      await screen.findByText(/Recibimos tu pedido N° 77/);
      const [, init] = vi.mocked(fetch).mock.calls[0];
      expect(JSON.parse(String(init?.body))).toMatchObject({ abiertoHaceMs: 60_000 });
    } finally {
      vi.useRealTimers();
    }
  });
});

describe("Mi cuenta", () => {
  const abierta = () => screen.getByRole("tab", { selected: true }).textContent;

  it("sigue la pestaña del enlace aunque la pantalla estuviera conservada", async () => {
    ir("/mi-cuenta");
    const { irse, volver } = renderConservada(() => <MiCuenta />);
    await screen.findByRole("tablist");
    expect(abierta()).toBe("Reparaciones");
    irse();
    ir("/tienda/carrito");
    ir("/mi-cuenta?pestana=compras");
    volver();
    expect(abierta()).toBe("Compras");
    expect(await screen.findByText("Todavía no hiciste compras.")).toBeInTheDocument();
  });

  it("la pestaña elegida queda en la dirección: el mismo enlace vuelve a abrir la suya", async () => {
    ir("/mi-cuenta?pestana=compras");
    const { irse, volver } = renderConservada(() => <MiCuenta />);
    await screen.findByRole("tablist");
    fireEvent.click(screen.getByRole("tab", { name: "Mis datos" }));
    expect(window.location.search).toBe("?pestana=datos");
    escribir(/^Nombre/, "Anita");
    irse();
    ir("/tienda");
    ir("/mi-cuenta?pestana=datos");
    volver();
    expect(abierta()).toBe("Mis datos");
    expect(screen.getByLabelText(/^Nombre/)).toHaveValue("Anita");
    irse();
    ir("/mi-cuenta?pestana=compras");
    volver();
    expect(abierta()).toBe("Compras");
  });

  it("si al volver no hay internet, lo escrito en Mis datos sigue", async () => {
    ir("/mi-cuenta?pestana=datos");
    const { irse, volver } = renderConservada(() => <MiCuenta />);
    escribir(await screen.findByLabelText(/^Nombre/).then(() => /^Nombre/), "Anita");
    irse();
    sinRed = true;
    volver();
    await act(() => new Promise((r) => setTimeout(r, 20)));
    await waitFor(() => expect(screen.getByLabelText(/^Nombre/)).toHaveValue("Anita"));
  });
});
