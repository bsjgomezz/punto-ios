import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => ({
  getIdToken: vi.fn(),
  sendEmailVerification: vi.fn(),
  user: null as Record<string, unknown> | null,
}));

vi.mock("./auth-provider", () => ({
  useAuth: () => ({ user: mocks.user ?? { getIdToken: mocks.getIdToken } }),
}));

vi.mock("firebase/auth", () => ({ sendEmailVerification: mocks.sendEmailVerification }));

import { ServerIdentity } from "./server-identity";

afterEach(() => {
  cleanup();
  mocks.user = null;
  vi.unstubAllGlobals();
  vi.clearAllMocks();
});

describe("ServerIdentity", () => {
  it("envía el token y confirma que el servidor reconoce la sesión", async () => {
    mocks.getIdToken.mockResolvedValue("token-123");
    const fetchMock = vi.fn().mockResolvedValue(
      new Response(JSON.stringify({ uid: "u1", email: "dueno@puntoios.com", emailVerificado: true, nombre: null, usuarioId: "id-1", rol: "Administrador", permisos: [] }), {
        status: 200,
      }),
    );
    vi.stubGlobal("fetch", fetchMock);

    render(<ServerIdentity />);

    expect(await screen.findByText(/El servidor reconoce tu sesión \(dueno@puntoios.com\) como Administrador/)).toBeInTheDocument();
    const [url, init] = fetchMock.mock.calls[0] as [string, RequestInit];
    expect(url).toMatch(/\/api\/v1\/me$/);
    expect((init.headers as Record<string, string>).Authorization).toBe("Bearer token-123");
  });

  it("avisa si el servidor rechaza la sesión (401)", async () => {
    mocks.getIdToken.mockResolvedValue("token-malo");
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue(new Response("", { status: 401 })));

    render(<ServerIdentity />);

    expect(await screen.findByText(/El servidor no reconoce tu sesión/)).toBeInTheDocument();
  });

  it("avisa si la cuenta no está habilitada (403)", async () => {
    mocks.getIdToken.mockResolvedValue("token");
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue(new Response("", { status: 403 })));

    render(<ServerIdentity />);

    expect(await screen.findByText(/Tu cuenta todavía no está habilitada/)).toBeInTheDocument();
  });

  it("explica qué hacer si no se llega al servidor", async () => {
    mocks.getIdToken.mockResolvedValue("token");
    vi.stubGlobal("fetch", vi.fn().mockRejectedValue(new TypeError("Failed to fetch")));

    render(<ServerIdentity />);

    expect(await screen.findByText(/Verificá que el backend esté corriendo/)).toBeInTheDocument();
  });

  it("si el email no está verificado (403, cuenta con contraseña) ofrece mandar el link de verificación", async () => {
    mocks.getIdToken.mockResolvedValue("token");
    mocks.sendEmailVerification.mockResolvedValue(undefined);
    const user = {
      getIdToken: mocks.getIdToken,
      email: "tecnico@puntoios.com",
      emailVerified: false,
      providerData: [{ providerId: "password" }],
    };
    mocks.user = user;
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue(new Response("", { status: 403 })));

    render(<ServerIdentity />);

    expect(await screen.findByText(/Tu email todavía no está verificado/)).toBeInTheDocument();
    expect(screen.queryByText(/Tu cuenta todavía no está habilitada/)).not.toBeInTheDocument();

    const boton = screen.getByRole("button", { name: "Enviar email de verificación" });
    fireEvent.click(boton);

    expect(await screen.findByText("Te enviamos el email a tecnico@puntoios.com.")).toBeInTheDocument();
    expect(mocks.sendEmailVerification).toHaveBeenCalledWith(user);
    expect(boton).toBeDisabled();
  });

  it("con el email verificado un 403 mantiene el aviso de cuenta no habilitada", async () => {
    mocks.getIdToken.mockResolvedValue("token");
    mocks.user = {
      getIdToken: mocks.getIdToken,
      email: "tecnico@puntoios.com",
      emailVerified: true,
      providerData: [{ providerId: "password" }],
    };
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue(new Response("", { status: 403 })));

    render(<ServerIdentity />);

    expect(await screen.findByText(/Tu cuenta todavía no está habilitada/)).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Enviar email de verificación" })).not.toBeInTheDocument();
  });
});
