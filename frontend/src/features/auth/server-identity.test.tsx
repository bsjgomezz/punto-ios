import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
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

import { leerCopiaIdentidad } from "@/features/pwa/copia-identidad";
import { ServerIdentity } from "./server-identity";

afterEach(() => {
  cleanup();
  mocks.user = null;
  vi.unstubAllGlobals();
  vi.clearAllMocks();
});

describe("ServerIdentity", () => {
  it("si está todo bien no muestra nada: solo pregunta y guarda la identidad para verla sin internet", async () => {
    mocks.getIdToken.mockResolvedValue("token-123");
    mocks.user = { uid: "u1", getIdToken: mocks.getIdToken };
    const fetchMock = vi.fn().mockResolvedValue(
      new Response(JSON.stringify({ uid: "u1", email: "dueno@puntoios.com", emailVerificado: true, nombre: null, usuarioId: "id-1", rol: "Administrador", permisos: [] }), {
        status: 200,
      }),
    );
    vi.stubGlobal("fetch", fetchMock);

    const { container } = render(<ServerIdentity />);
    expect(container).toBeEmptyDOMElement();

    await waitFor(() => expect(leerCopiaIdentidad("u1")?.rol).toBe("Administrador"));
    expect(container).toBeEmptyDOMElement();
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

    expect(await screen.findByText(/No hay conexión con el servidor/)).toBeInTheDocument();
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

describe("ServerIdentity sin conexión (F12, S35d)", () => {
  const me = { uid: "u1", email: "dueno@puntoios.com", emailVerificado: true, nombre: null, usuarioId: "id-1", rol: "Administrador", permisos: ["repuestos.ver"] };

  afterEach(() => localStorage.clear());

  async function confirmarUnaVez() {
    mocks.getIdToken.mockResolvedValue("token");
    mocks.user = { uid: "u1", getIdToken: mocks.getIdToken };
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue(new Response(JSON.stringify(me), { status: 200 })));
    render(<ServerIdentity />);
    await waitFor(() => expect(leerCopiaIdentidad("u1")).not.toBeNull());
    cleanup();
  }

  it("guarda la identidad confirmada y, si después falla por red, usa esa copia", async () => {
    await confirmarUnaVez();
    expect(leerCopiaIdentidad("u1")).toMatchObject({ rol: "Administrador", sinConexion: true });

    vi.stubGlobal("fetch", vi.fn().mockRejectedValue(new TypeError("Failed to fetch")));
    render(<ServerIdentity />);

    const aviso = await screen.findByText(/Sin conexión con el servidor: se usa tu sesión guardada \(dueno@puntoios.com\)/);
    expect(aviso).toHaveAttribute("data-state", "sin-conexion");
  });

  it("un 401 real nunca usa la copia", async () => {
    await confirmarUnaVez();
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue(new Response("", { status: 401 })));
    render(<ServerIdentity />);

    expect(await screen.findByText(/El servidor no reconoce tu sesión/)).toBeInTheDocument();
    expect(screen.queryByText(/sesión guardada/)).not.toBeInTheDocument();
  });

  it("un 403 real nunca usa la copia", async () => {
    await confirmarUnaVez();
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue(new Response("", { status: 403 })));
    render(<ServerIdentity />);

    expect(await screen.findByText(/Tu cuenta todavía no está habilitada/)).toBeInTheDocument();
  });

  it("la copia de otro usuario no sirve", async () => {
    await confirmarUnaVez();
    mocks.user = { uid: "u2", getIdToken: mocks.getIdToken };
    vi.stubGlobal("fetch", vi.fn().mockRejectedValue(new TypeError("Failed to fetch")));
    render(<ServerIdentity />);

    expect(await screen.findByText(/No hay conexión con el servidor/)).toBeInTheDocument();
  });
});
