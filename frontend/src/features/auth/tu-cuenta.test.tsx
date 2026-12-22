import { cleanup, render, screen, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  return { getIdToken, user: { email: "sesion@puntoios.com", getIdToken } };
});

vi.mock("@/features/auth/auth-provider", () => ({
  useAuth: () => ({ user: mocks.user }),
}));

import { TuCuenta } from "./tu-cuenta";

const responder = (cuerpo: unknown, status = 200) =>
  vi.stubGlobal("fetch", vi.fn().mockResolvedValue(new Response(JSON.stringify(cuerpo), { status })));

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.clearAllMocks();
});

describe("TuCuenta", () => {
  it("muestra nombre, email, rol y los permisos con nombres legibles", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    responder({
      uid: "u",
      email: "juan@puntoios.com",
      emailVerificado: true,
      nombre: "Juan Técnico",
      usuarioId: "id",
      rol: "Técnico",
      permisos: ["presupuestos.gestionar", "reparaciones.ver", "permiso.nuevo"],
    });

    render(<TuCuenta />);

    const tarjeta = within(screen.getByRole("complementary", { name: "Tu cuenta" }));
    expect(tarjeta.getByRole("status")).toHaveTextContent("Cargando tu cuenta…");
    expect(await tarjeta.findByText("Juan Técnico")).toBeInTheDocument();
    expect(tarjeta.getByText("juan@puntoios.com")).toBeInTheDocument();
    expect(tarjeta.getByText("Técnico")).toBeInTheDocument();
    expect(
      within(tarjeta.getByRole("list", { name: "Permisos" }))
        .getAllByRole("listitem")
        .map((li) => li.textContent),
    ).toEqual([
      "Armar, enviar y eliminar presupuestos y registrar su aprobación o rechazo",
      "Ver las órdenes de reparación",
      // Un permiso que la UI todavía no conoce se muestra con su código.
      "permiso.nuevo",
    ]);
    // Plegados: están para consultar, sin ocupar el panel.
    expect(tarjeta.getByText("Ver 3 permisos").closest("details")).not.toHaveAttribute("open");
    expect(tarjeta.queryByText("Cuenta no habilitada")).not.toBeInTheDocument();
  });

  it("si la cuenta no está habilitada (403) muestra solo el email de la sesión y lo avisa", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    responder({ title: "Forbidden", status: 403 }, 403);

    render(<TuCuenta />);

    const tarjeta = within(screen.getByRole("complementary", { name: "Tu cuenta" }));
    expect(await tarjeta.findByText("Cuenta no habilitada")).toBeInTheDocument();
    expect(tarjeta.getByText("sesion@puntoios.com")).toBeInTheDocument();
    expect(tarjeta.queryByText("Rol")).not.toBeInTheDocument();
    expect(tarjeta.queryByRole("list", { name: "Permisos" })).not.toBeInTheDocument();
  });

  it("si no se puede consultar el servidor lo dice, sin decir que la cuenta no está habilitada", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    responder({ title: "Error" }, 500);

    render(<TuCuenta />);

    const tarjeta = within(screen.getByRole("complementary", { name: "Tu cuenta" }));
    // Reintenta los 5xx antes de rendirse (0,6 s + 1,5 s).
    expect(await tarjeta.findByText("No se pudo consultar tu cuenta.", undefined, { timeout: 5000 })).toBeInTheDocument();
    expect(tarjeta.queryByText("Cuenta no habilitada")).not.toBeInTheDocument();
  });
});
