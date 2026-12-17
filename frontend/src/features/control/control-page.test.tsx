import { cleanup, render, screen, waitFor } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  return { getIdToken, user: { email: "a@b.com", getIdToken } };
});

vi.mock("next/navigation", () => ({ useRouter: () => ({ replace: vi.fn(), push: vi.fn() }) }));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user, getIdToken: mocks.getIdToken, signOut: vi.fn() }) }));
vi.mock("@/features/auth/use-me", () => ({
  useMe: () => ({ kind: "listo", me: { email: "a@b.com", permisos: ["control.ver"] } }),
}));

import { ControlPage } from "./control-page";

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });

describe("ControlPage", () => {
  afterEach(() => { cleanup(); vi.unstubAllGlobals(); mocks.getIdToken.mockReset(); });

  it("muestra el tablero por técnico", async () => {
    mocks.getIdToken.mockResolvedValue("tok");
    const tablero = {
      tecnicos: [{
        tecnicoUsuarioId: "t1",
        nombre: "Ana",
        porEstado: [{ estado: "recibido", cantidad: 2 }, { estado: "diagnosticando", cantidad: 1 }],
        totalActivas: 3,
        atrasadas: 1,
        promedio: { dias30: 2.5, muestras30: 2, dias90: 3.1, muestras90: 4 },
      }],
      totalActivas: 3,
      totalAtrasadas: 1,
    };
    vi.stubGlobal("fetch", vi.fn().mockImplementation((url: string) => {
      if (url.includes("/api/v1/control/tablero")) return Promise.resolve(json(tablero));
      return Promise.resolve(json({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 }));
    }));

    render(<ControlPage />);
    await waitFor(() => {
      const err = screen.queryByRole("alert");
      if (err) throw new Error("UI:" + err.textContent);
      expect(screen.getByText("Ana")).toBeInTheDocument();
    });
    expect(screen.getByText("Trabajo por técnico")).toBeInTheDocument();
    expect(screen.getByText(/Activas: 3/)).toBeInTheDocument();
    expect(screen.getByText(/Atrasadas: 1/)).toBeInTheDocument();
    expect(screen.getByText(/Recibido: 2/)).toBeInTheDocument();
  });
});
