import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => ({
  replace: vi.fn(),
  pathname: "/clientes/abc",
  estado: "cargando",
  sesion: null as Record<string, unknown> | null,
  recargar: vi.fn(),
}));

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: mocks.replace }),
  usePathname: () => mocks.pathname,
}));
vi.mock("./auth-provider", () => ({ useAuth: () => ({ signOut: vi.fn() }) }));
vi.mock("./use-sesion", () => ({
  useSesion: () => ({ estado: mocks.estado, sesion: mocks.sesion, recargar: mocks.recargar }),
}));

import { ConexionContext, type EstadoConexion } from "@/features/pwa/use-conexion";
import { usePermisosDeSesion } from "./permisos-de-sesion";
import { RequirePersonal } from "./require-personal";

afterEach(() => {
  cleanup();
  vi.clearAllMocks();
  mocks.pathname = "/clientes/abc";
  mocks.sesion = null;
});

describe("RequirePersonal", () => {
  it("mientras carga no muestra el panel ni redirige", () => {
    mocks.estado = "cargando";
    render(
      <RequirePersonal>
        <h1>Panel interno</h1>
        <nav>Menú interno</nav>
      </RequirePersonal>,
    );

    expect(screen.queryByText("Panel interno")).not.toBeInTheDocument();
    expect(screen.queryByRole("navigation")).not.toBeInTheDocument();
    expect(screen.getByRole("status")).toHaveTextContent("Verificando tu sesión");
    expect(mocks.replace).not.toHaveBeenCalled();
  });

  it("sin sesión redirige al ingreso con la ruta donde estaba, sin mostrar el panel", async () => {
    mocks.estado = "sin-sesion";
    render(
      <RequirePersonal>
        <h1>Panel interno</h1>
      </RequirePersonal>,
    );

    await waitFor(() =>
      expect(mocks.replace).toHaveBeenCalledWith("/ingresar?volver=%2Fclientes%2Fabc"),
    );
    expect(screen.queryByText("Panel interno")).not.toBeInTheDocument();
  });

  it("una cuenta de cliente va a mi cuenta sin ver el panel", async () => {
    mocks.estado = "cliente";
    render(
      <RequirePersonal>
        <h1>Panel interno</h1>
        <nav>Menú interno</nav>
      </RequirePersonal>,
    );

    await waitFor(() => expect(mocks.replace).toHaveBeenCalledWith("/mi-cuenta"));
    expect(screen.queryByText("Panel interno")).not.toBeInTheDocument();
    expect(screen.queryByRole("navigation")).not.toBeInTheDocument();
  });

  it("el personal ve el panel", () => {
    mocks.estado = "personal";
    render(
      <RequirePersonal>
        <h1>Panel interno</h1>
      </RequirePersonal>,
    );

    expect(screen.getByRole("heading", { name: "Panel interno" })).toBeInTheDocument();
    expect(mocks.replace).not.toHaveBeenCalled();
  });
  it("si el servidor no confirma la sesión, ofrece reintentar sin redirigir ni mostrar el panel", () => {
    mocks.estado = "error";
    render(
      <RequirePersonal>
        <h1>Panel interno</h1>
      </RequirePersonal>,
    );

    expect(screen.getByRole("alert")).toHaveTextContent("No pudimos verificar tu cuenta");
    expect(screen.queryByText("Panel interno")).not.toBeInTheDocument();
    expect(mocks.replace).not.toHaveBeenCalled();
    fireEvent.click(screen.getByRole("button", { name: "Reintentar" }));
    expect(mocks.recargar).toHaveBeenCalled();
  });
});

describe("RequirePersonal y los permisos", () => {
  const vistos: (readonly string[] | null)[] = [];
  function Pantalla() {
    vistos.push(usePermisosDeSesion());
    return <h1>Pantalla interna</h1>;
  }

  it("la pantalla conoce los permisos de la sesión desde el primer dibujo", () => {
    vistos.length = 0;
    mocks.estado = "cargando";
    const { rerender } = render(<RequirePersonal><Pantalla /></RequirePersonal>);
    expect(vistos).toEqual([]);

    mocks.estado = "personal";
    mocks.sesion = { tipo: "personal", nombre: "Ana", rol: "Ventas", permisos: ["pedidos.ver"] };
    rerender(<RequirePersonal><Pantalla /></RequirePersonal>);
    expect(vistos.length).toBeGreaterThan(0);
    expect(vistos.every((permisos) => permisos?.join() === "pedidos.ver")).toBe(true);
  });

  it("fuera de una pantalla del personal no hay permisos", () => {
    vistos.length = 0;
    render(<Pantalla />);
    expect(vistos).toEqual([null]);
  });
});

describe("RequirePersonal y la conexión (F12)", () => {
  const sesionGuardada = { tipo: "personal", nombre: "Tomás", rol: "Técnico", permisos: [], sinConexion: true };

  function montar(conexion: EstadoConexion) {
    return render(
      <ConexionContext.Provider value={conexion}>
        <RequirePersonal>
          <h1>Pantalla interna</h1>
        </RequirePersonal>
      </ConexionContext.Provider>,
    );
  }

  it("muestra la franja de conexión arriba de las pantallas del personal", () => {
    mocks.estado = "personal";
    mocks.sesion = { tipo: "personal", nombre: "Ana", rol: "Recepción", permisos: [] };
    montar("sin-servidor");

    expect(screen.getByText("Pantalla interna")).toBeInTheDocument();
    const franja = screen.getByRole("status");
    expect(franja).toHaveAttribute("aria-live", "polite");
    expect(franja).toHaveTextContent("No se puede conectar con el servidor del local");
  });

  it("con la sesión guardada sin conexión, las pantallas que no son de stock muestran sin conexión", () => {
    mocks.estado = "personal";
    mocks.sesion = sesionGuardada;
    mocks.pathname = "/panel";
    montar("sin-internet");

    expect(screen.queryByText("Pantalla interna")).not.toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Sin conexión" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Repuestos" })).toHaveAttribute("href", "/repuestos");
  });

  it.each(["/repuestos", "/accesorios"])("con la sesión guardada, %s se puede ver", (ruta) => {
    mocks.estado = "personal";
    mocks.sesion = sesionGuardada;
    mocks.pathname = ruta;
    montar("sin-internet");

    expect(screen.getByText("Pantalla interna")).toBeInTheDocument();
  });

  it("con la sesión guardada, la ficha de un repuesto no se ve (solo las listas)", () => {
    mocks.estado = "personal";
    mocks.sesion = sesionGuardada;
    mocks.pathname = "/repuestos/abc";
    montar("sin-internet");

    expect(screen.queryByText("Pantalla interna")).not.toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Sin conexión" })).toBeInTheDocument();
  });

  it("al volver la conexión, con la sesión guardada se vuelve a confirmar con el servidor una vez", () => {
    mocks.estado = "personal";
    mocks.sesion = sesionGuardada;
    mocks.pathname = "/repuestos";
    const { rerender } = montar("sin-internet");
    expect(mocks.recargar).not.toHaveBeenCalled();

    rerender(
      <ConexionContext.Provider value="en-linea">
        <RequirePersonal>
          <h1>Pantalla interna</h1>
        </RequirePersonal>
      </ConexionContext.Provider>,
    );
    expect(mocks.recargar).toHaveBeenCalledTimes(1);
  });
});
