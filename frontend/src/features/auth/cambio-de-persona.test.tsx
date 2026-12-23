import { act, cleanup, render, screen, waitFor } from "@testing-library/react";
import { useEffect, useState } from "react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { renderConservada } from "@/lib/pantalla-conservada.test-utils";
import { crearMemoriaDeSesion, MemoriaDeSesionContext, type MemoriaDeSesion } from "./memoria-de-sesion";

/*
 * Firebase comparte la sesión entre pestañas: si en otra ingresa un empleado, acá la cuenta cambia de la dueña a él sin pasar
 * por "sin sesión". Nada de lo de ella puede quedar a la vista, ni un instante.
 */
const mocks = vi.hoisted(() => ({ auth: { status: "signedIn", user: null as unknown } }));
vi.mock("next/navigation", () => ({ useRouter: () => ({ replace: vi.fn() }), usePathname: () => "/finanzas" }));
vi.mock("./auth-provider", () => ({ useAuth: () => ({ ...mocks.auth, signOut: vi.fn() }) }));

import { usePermisosDeSesion } from "./permisos-de-sesion";
import { RequirePersonal } from "./require-personal";

const persona = (uid: string) => ({ uid, email: `${uid}@x`, getIdToken: () => Promise.resolve(uid) });
const DUENA = persona("duena");
const EMPLEADO = persona("empleado");
const SESIONES: Record<string, unknown> = {
  duena: { tipo: "personal", nombre: "Dueña", rol: "Dueña", permisos: ["finanzas.ver"] },
  empleado: { tipo: "personal", nombre: "Empleado", rol: "Técnico", permisos: ["reparaciones.ver"] },
};

let soltarEmpleado: (() => void) | undefined;

beforeEach(() => {
  soltarEmpleado = undefined;
  mocks.auth = { status: "signedIn", user: DUENA };
  vi.stubGlobal(
    "fetch",
    vi.fn((_url: string, init?: RequestInit) => {
      const quien = String((init?.headers as Record<string, string>).Authorization).replace("Bearer ", "");
      const respuesta = new Response(JSON.stringify(SESIONES[quien]));
      return quien === "duena" ? Promise.resolve(respuesta) : new Promise<Response>((ok) => (soltarEmpleado = () => ok(respuesta)));
    }),
  );
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

/** Una pantalla que guarda lo que cargó, como todas las del panel. */
function Finanzas() {
  const permisos = usePermisosDeSesion();
  const [monto, setMonto] = useState("");
  const [visto] = useState(() => permisos?.join(","));
  useEffect(() => {
    if (permisos?.includes("finanzas.ver")) queueMicrotask(() => setMonto("Ganancia $ 1.250.000"));
  }, [permisos]);
  return (
    <p>
      {visto} {monto}
    </p>
  );
}

const pantalla = (memoria: MemoriaDeSesion | null = null) => (
  <MemoriaDeSesionContext.Provider value={memoria}>
    <RequirePersonal>
      <Finanzas />
    </RequirePersonal>
  </MemoriaDeSesionContext.Provider>
);

describe("cambia la persona sin cerrar la sesión", () => {
  it("lo de la anterior se va enseguida, antes de que conteste el servidor", async () => {
    const { rerender } = render(pantalla());
    expect(await screen.findByText(/Ganancia/)).toBeInTheDocument();
    mocks.auth = { status: "signedIn", user: EMPLEADO };
    rerender(pantalla());
    expect(screen.queryByText(/Ganancia/)).not.toBeInTheDocument();
    expect(screen.getByRole("status")).toHaveTextContent("Verificando tu sesión");
    await waitFor(() => expect(soltarEmpleado).toBeDefined());
    await act(async () => soltarEmpleado!());
    expect(await screen.findByText("reparaciones.ver")).toBeInTheDocument();
    expect(screen.queryByText(/Ganancia/)).not.toBeInTheDocument();
  });

  it("también si la sesión de la nueva ya estaba en memoria: la pantalla empieza de cero", async () => {
    const memoria = crearMemoriaDeSesion();
    const { rerender } = render(pantalla(memoria));
    await screen.findByText(/Ganancia/);
    memoria.guardar("empleado", SESIONES.empleado as Parameters<MemoriaDeSesion["guardar"]>[1]);
    mocks.auth = { status: "signedIn", user: EMPLEADO };
    rerender(pantalla(memoria));
    expect(screen.queryByText(/Ganancia/)).not.toBeInTheDocument();
    expect(await screen.findByText("reparaciones.ver")).toBeInTheDocument();
  });

  it("y si la pantalla estaba conservada, escondida, al volver no aparece", async () => {
    const { irse, volver } = renderConservada(() => pantalla());
    await screen.findByText(/Ganancia/);
    irse();
    mocks.auth = { status: "signedIn", user: EMPLEADO };
    volver();
    expect(screen.queryByText(/Ganancia/)).not.toBeInTheDocument();
  });
});
