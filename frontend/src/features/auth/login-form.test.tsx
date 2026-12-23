import { act, cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  return {
    replace: vi.fn(),
    getIdToken,
    user: { getIdToken },
    signIn: vi.fn(),
    signUp: vi.fn(),
    signInWithGoogle: vi.fn(),
    recuperarContrasena: vi.fn(),
    completarIngresoConGoogle: vi.fn(),
    auth: { status: "signedOut" as string, configError: null as string | null },
    sesion: { tipo: "personal", nombre: "Gustavo", rol: "Administrador", permisos: [] } as Record<string, unknown>,
  };
});

vi.mock("./navegacion", () => ({ irConCargaCompleta: mocks.replace }));
vi.mock("./auth-provider", () => ({
  useAuth: () => ({
    ...mocks.auth,
    user: mocks.user,
    signIn: mocks.signIn,
    signUp: mocks.signUp,
    signInWithGoogle: mocks.signInWithGoogle,
    recuperarContrasena: mocks.recuperarContrasena,
    completarIngresoConGoogle: mocks.completarIngresoConGoogle,
  }),
}));

import { marcarIngresoGoogle } from "./ingreso-google";
import { ESPERA_MAXIMA_GOOGLE_MS, LoginForm } from "./login-form";

function completar(email: string, password: string) {
  fireEvent.change(screen.getByLabelText("Email"), { target: { value: email } });
  fireEvent.change(screen.getByLabelText("Contraseña"), { target: { value: password } });
}

beforeEach(() => {
  localStorage.clear();
  sessionStorage.clear();
  mocks.completarIngresoConGoogle.mockResolvedValue(null);
  mocks.auth.status = "signedOut";
  mocks.auth.configError = null;
  mocks.sesion = { tipo: "personal", nombre: "Gustavo", rol: "Administrador", permisos: [] };
  mocks.getIdToken.mockResolvedValue("token-viejo");
  mocks.signIn.mockResolvedValue("token-nuevo");
  mocks.signUp.mockResolvedValue("token-nuevo");
  mocks.signInWithGoogle.mockResolvedValue("token-nuevo");
  vi.stubGlobal("fetch", vi.fn(() => Promise.resolve(new Response(JSON.stringify(mocks.sesion), { status: 200 }))));
});

afterEach(() => {
  cleanup();
  vi.useRealTimers();
  vi.unstubAllGlobals();
  vi.clearAllMocks();
});

describe("LoginForm: olvidé mi contraseña", () => {
  function abrir(email = "ana@gmail.com") {
    render(<LoginForm />);
    fireEvent.change(screen.getByLabelText("Email"), { target: { value: email } });
    fireEvent.click(screen.getByRole("button", { name: "¿Olvidaste tu contraseña?" }));
  }

  it("conserva el email, manda el correo y avisa sin decir si la cuenta existe", async () => {
    mocks.recuperarContrasena.mockResolvedValue(undefined);
    abrir(" ana@gmail.com ");

    expect(screen.getByLabelText("Email")).toHaveFocus();
    expect(screen.queryByLabelText("Contraseña")).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Continuar con Google" })).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Mandar correo" }));

    await waitFor(() => expect(screen.getByRole("status")).toHaveTextContent("Si hay una cuenta con ana@gmail.com, te llega un correo"));
    expect(mocks.recuperarContrasena).toHaveBeenCalledWith("ana@gmail.com");
    expect(mocks.signIn).not.toHaveBeenCalled();
    expect(screen.getByRole("button", { name: "Mandar otra vez" })).toBeEnabled();
  });

  it("sin email lo pide y no llama a Firebase", () => {
    abrir("");
    fireEvent.click(screen.getByRole("button", { name: "Mandar correo" }));

    expect(screen.getByRole("alert")).toHaveTextContent("Ingresá tu email.");
    expect(mocks.recuperarContrasena).not.toHaveBeenCalled();
  });

  it.each([
    ["auth/invalid-email", "El email no es válido."],
    ["auth/too-many-requests", "Demasiados intentos."],
    ["auth/otro", "No se pudo mandar el correo. Probá de nuevo."],
  ])("con %s muestra el error y deja reintentar", async (code, mensaje) => {
    mocks.recuperarContrasena.mockRejectedValue({ code });
    abrir();
    fireEvent.click(screen.getByRole("button", { name: "Mandar correo" }));

    expect(await screen.findByRole("alert")).toHaveTextContent(mensaje);
    expect(screen.getByRole("button", { name: "Mandar correo" })).toBeEnabled();
  });

  it("se vuelve a ingresar, y al crear una cuenta no se ofrece", () => {
    abrir();
    fireEvent.click(screen.getByRole("button", { name: "Volver a ingresar" }));
    expect(screen.getByLabelText("Contraseña")).toBeInTheDocument();
    expect(screen.getByLabelText("Email")).toHaveValue("ana@gmail.com");

    fireEvent.click(screen.getByRole("button", { name: "Creá una" }));
    expect(screen.queryByRole("button", { name: "¿Olvidaste tu contraseña?" })).not.toBeInTheDocument();
  });
});

describe("LoginForm", () => {
  it("pide completar ambos campos y no llama a Firebase", () => {
    render(<LoginForm />);

    fireEvent.click(screen.getByRole("button", { name: "Ingresar" }));

    expect(screen.getByRole("alert")).toHaveTextContent("Ingresá tu email y tu contraseña.");
    expect(mocks.signIn).not.toHaveBeenCalled();
  });

  it("ingresa y lleva al panel con credenciales válidas", async () => {
    render(<LoginForm />);

    completar("  dueno@puntoios.com ", "secreta123");
    fireEvent.click(screen.getByRole("button", { name: "Ingresar" }));

    await waitFor(() => expect(mocks.replace).toHaveBeenCalledWith("/panel"));
    expect(mocks.signIn).toHaveBeenCalledWith("dueno@puntoios.com", "secreta123", true);
  });

  it("una cuenta de cliente va a mi cuenta, nunca al panel", async () => {
    mocks.sesion = { tipo: "cliente", email: "ana@gmail.com", nombre: "Ana" };
    render(<LoginForm />);

    completar("ana@gmail.com", "secreta123");
    fireEvent.click(screen.getByRole("button", { name: "Ingresar" }));

    await waitFor(() => expect(mocks.replace).toHaveBeenCalledWith("/mi-cuenta"));
    expect(mocks.replace).not.toHaveBeenCalledWith("/panel");
  });

  it("el personal vuelve a la ruta interna indicada en volver", async () => {
    render(<LoginForm volver="/clientes/abc?buscar=ana" />);

    completar("dueno@puntoios.com", "secreta123");
    fireEvent.click(screen.getByRole("button", { name: "Ingresar" }));

    await waitFor(() => expect(mocks.replace).toHaveBeenCalledWith("/clientes/abc?buscar=ana"));
  });

  it("ignora un volver malicioso o que no es del panel", async () => {
    for (const volver of ["//sitio.com", "https://sitio.com", "/ingresar", "/\\sitio.com", "/panelitos"]) {
      mocks.replace.mockClear();
      render(<LoginForm volver={volver} />);

      completar("dueno@puntoios.com", "secreta123");
      fireEvent.click(screen.getByRole("button", { name: "Ingresar" }));

      await waitFor(() => expect(mocks.replace).toHaveBeenCalledWith("/panel"));
      cleanup();
    }
  });

  it("un cliente vuelve a la página pública indicada en volver (el carrito)", async () => {
    mocks.sesion = { tipo: "cliente", email: "ana@gmail.com", nombre: "Ana" };
    render(<LoginForm volver="/tienda/carrito" />);

    completar("ana@gmail.com", "secreta123");
    fireEvent.click(screen.getByRole("button", { name: "Ingresar" }));

    await waitFor(() => expect(mocks.replace).toHaveBeenCalledWith("/tienda/carrito"));
  });

  it("un cliente ignora un volver externo, del panel o a /ingresar y va a su cuenta", async () => {
    mocks.sesion = { tipo: "cliente", email: "ana@gmail.com", nombre: "Ana" };
    for (const volver of ["//sitio.com", "https://sitio.com", "/\\sitio.com", "/ingresar?volver=/x", "/panel", "/clientes/abc"]) {
      mocks.replace.mockClear();
      render(<LoginForm volver={volver} />);

      completar("ana@gmail.com", "secreta123");
      fireEvent.click(screen.getByRole("button", { name: "Ingresar" }));

      await waitFor(() => expect(mocks.replace).toHaveBeenCalledWith("/mi-cuenta"));
      cleanup();
    }
  });

  it("si /sesion falla después del ingreso, avisa y no redirige (evita el ida y vuelta con el panel)", async () => {
    vi.stubGlobal("fetch", vi.fn(() => Promise.resolve(new Response("{}", { status: 500 }))));
    render(<LoginForm volver="/panel" />);

    completar("dueno@puntoios.com", "secreta123");
    fireEvent.click(screen.getByRole("button", { name: "Ingresar" }));

    // Antes de rendirse reintenta los 5xx (0,6 s + 1,5 s): por eso la espera es más larga.
    expect(
      await screen.findByText(/No pudimos verificar tu cuenta con el servidor/, undefined, { timeout: 5000 }),
    ).toBeInTheDocument();
    expect(mocks.replace).not.toHaveBeenCalled();
  });

  it("recuerda el email (nunca la contraseña) cuando el tick está marcado", async () => {
    render(<LoginForm />);

    completar("dueno@puntoios.com", "secreta123");
    fireEvent.click(screen.getByRole("button", { name: "Ingresar" }));

    await waitFor(() => expect(mocks.replace).toHaveBeenCalledWith("/panel"));
    expect(localStorage.getItem("puntoios.email")).toBe("dueno@puntoios.com");
    expect(JSON.stringify({ ...localStorage })).not.toContain("secreta123");
  });

  it("si se desmarca el tick, no mantiene la sesión y borra el email recordado", async () => {
    localStorage.setItem("puntoios.email", "viejo@puntoios.com");
    render(<LoginForm />);

    completar("dueno@puntoios.com", "secreta123");
    fireEvent.click(screen.getByLabelText("Recordarme en este dispositivo"));
    fireEvent.click(screen.getByRole("button", { name: "Ingresar" }));

    await waitFor(() => expect(mocks.replace).toHaveBeenCalledWith("/panel"));
    expect(mocks.signIn).toHaveBeenCalledWith("dueno@puntoios.com", "secreta123", false);
    expect(localStorage.getItem("puntoios.email")).toBeNull();
  });

  it("completa el email recordado al abrir el formulario", async () => {
    localStorage.setItem("puntoios.email", "dueno@puntoios.com");
    render(<LoginForm />);

    await waitFor(() => expect(screen.getByLabelText("Email")).toHaveValue("dueno@puntoios.com"));
  });

  it("muestra un mensaje claro si las credenciales son incorrectas", async () => {
    mocks.signIn.mockRejectedValue({ code: "auth/invalid-credential" });
    render(<LoginForm />);

    completar("dueno@puntoios.com", "mala");
    fireEvent.click(screen.getByRole("button", { name: "Ingresar" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("Email o contraseña incorrectos.");
    expect(mocks.replace).not.toHaveBeenCalled();
    expect(screen.getByRole("button", { name: "Ingresar" })).toBeEnabled();
  });

  it("ingresa con Google y lleva al panel", async () => {
    render(<LoginForm />);

    fireEvent.click(screen.getByRole("button", { name: "Continuar con Google" }));

    await waitFor(() => expect(mocks.replace).toHaveBeenCalledWith("/panel"));
    expect(mocks.signInWithGoogle).toHaveBeenCalledWith(true, null);
    expect(mocks.signIn).not.toHaveBeenCalled();
  });

  it("si se cierra la ventana de Google, explica qué pasó y permite reintentar", async () => {
    mocks.signInWithGoogle.mockRejectedValue({ code: "auth/popup-closed-by-user" });
    render(<LoginForm />);

    fireEvent.click(screen.getByRole("button", { name: "Continuar con Google" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("Se cerró la ventana de Google");
    expect(mocks.replace).not.toHaveBeenCalled();
    expect(screen.getByRole("button", { name: "Continuar con Google" })).toBeEnabled();
  });

  it("muestra el problema de configuración de Firebase", () => {
    mocks.auth.configError = "Falta la configuración de Firebase.";
    render(<LoginForm />);

    expect(screen.getByRole("alert")).toHaveTextContent("Falta la configuración de Firebase.");
  });

  it("aunque ya haya sesión, no ingresa solo: espera a que se toque el botón", () => {
    mocks.auth.status = "signedIn";
    render(<LoginForm />);

    expect(fetch).not.toHaveBeenCalled();
    expect(mocks.replace).not.toHaveBeenCalled();
    expect(screen.getByRole("button", { name: "Ingresar" })).toBeEnabled();
  });

  describe("Google en iPhone y app instalada (redirección)", () => {
    it("mientras Google está pendiente, el botón de email nunca dice Ingresando…", async () => {
      mocks.signInWithGoogle.mockReturnValue(new Promise(() => {}));
      render(<LoginForm />);

      fireEvent.click(screen.getByRole("button", { name: "Continuar con Google" }));

      expect(await screen.findByRole("button", { name: "Ingresando con Google…" })).toBeDisabled();
      expect(screen.queryByText("Ingresando…")).not.toBeInTheDocument();
      expect(screen.getByRole("button", { name: "Ingresar" })).toBeInTheDocument();
    });

    it("si Google redirige (devuelve null), queda esperando y no navega", async () => {
      mocks.signInWithGoogle.mockResolvedValue(null);
      render(<LoginForm volver="/tienda/carrito" />);

      fireEvent.click(screen.getByRole("button", { name: "Continuar con Google" }));

      expect(await screen.findByRole("button", { name: "Ingresando con Google…" })).toBeInTheDocument();
      expect(mocks.signInWithGoogle).toHaveBeenCalledWith(true, "/tienda/carrito");
      expect(fetch).not.toHaveBeenCalled();
      expect(mocks.replace).not.toHaveBeenCalled();
    });

    it("si Google no termina en 60 s, libera el formulario y avisa", async () => {
      vi.useFakeTimers();
      mocks.signInWithGoogle.mockReturnValue(new Promise(() => {}));
      render(<LoginForm />);

      fireEvent.click(screen.getByRole("button", { name: "Continuar con Google" }));
      await act(async () => {
        await vi.advanceTimersByTimeAsync(ESPERA_MAXIMA_GOOGLE_MS - 1);
      });
      expect(screen.getByRole("button", { name: "Ingresando con Google…" })).toBeDisabled();

      await act(async () => {
        await vi.advanceTimersByTimeAsync(1);
      });
      expect(screen.getByRole("alert")).toHaveTextContent("No se pudo abrir el ingreso con Google. Probá de nuevo.");
      expect(screen.getByRole("button", { name: "Continuar con Google" })).toBeEnabled();
      expect(screen.getByRole("button", { name: "Ingresar" })).toBeEnabled();
    });

    it("al volver con Atrás (bfcache) el formulario no queda trabado", async () => {
      mocks.signInWithGoogle.mockReturnValue(new Promise(() => {}));
      render(<LoginForm />);

      fireEvent.click(screen.getByRole("button", { name: "Continuar con Google" }));
      expect(await screen.findByRole("button", { name: "Ingresando con Google…" })).toBeDisabled();

      act(() => {
        const evento = new Event("pageshow") as PageTransitionEvent;
        Object.defineProperty(evento, "persisted", { value: true });
        window.dispatchEvent(evento);
      });

      expect(screen.getByRole("button", { name: "Continuar con Google" })).toBeEnabled();
      expect(screen.getByRole("button", { name: "Ingresar" })).toBeEnabled();
    });

    it("al volver de Google con una cuenta, entra y va al volver guardado", async () => {
      mocks.sesion = { tipo: "cliente", email: "ana@gmail.com", nombre: "Ana" };
      marcarIngresoGoogle({ remember: true, volver: "/tienda/carrito" });
      mocks.completarIngresoConGoogle.mockResolvedValue({ token: "token-google", volver: "/tienda/carrito", remember: true });
      render(<LoginForm />);

      await waitFor(() => expect(mocks.replace).toHaveBeenCalledWith("/tienda/carrito"));
      expect(fetch).toHaveBeenCalled();
      expect(mocks.signInWithGoogle).not.toHaveBeenCalled();
    });

    it("sin Recordarme, al volver de Google borra el email recordado", async () => {
      localStorage.setItem("puntoios.email", "viejo@puntoios.com");
      marcarIngresoGoogle({ remember: false, volver: null });
      mocks.completarIngresoConGoogle.mockResolvedValue({ token: "token-google", volver: null, remember: false });
      render(<LoginForm />);

      await waitFor(() => expect(mocks.replace).toHaveBeenCalledWith("/panel"));
      expect(localStorage.getItem("puntoios.email")).toBeNull();
    });

    it("mientras se termina una redirección nuestra, muestra Ingresando con Google…", async () => {
      marcarIngresoGoogle({ remember: true, volver: null });
      mocks.completarIngresoConGoogle.mockReturnValue(new Promise(() => {}));
      render(<LoginForm />);

      expect(await screen.findByRole("button", { name: "Ingresando con Google…" })).toBeDisabled();
      expect(screen.getByRole("button", { name: "Ingresar" })).toBeDisabled();
      expect(screen.queryByText("Ingresando…")).not.toBeInTheDocument();
    });

    it("sin marca de redirección no hay espera, aunque la consulta a Firebase siga pendiente", () => {
      mocks.completarIngresoConGoogle.mockReturnValue(new Promise(() => {}));
      render(<LoginForm />);

      expect(mocks.completarIngresoConGoogle).toHaveBeenCalledTimes(1);
      expect(screen.getByRole("button", { name: "Ingresar" })).toBeEnabled();
      expect(screen.getByRole("button", { name: "Continuar con Google" })).toBeEnabled();
    });

    it("si la vuelta de Google falla, lo explica y libera el formulario", async () => {
      marcarIngresoGoogle({ remember: true, volver: null });
      mocks.completarIngresoConGoogle.mockRejectedValue({ code: "auth/account-exists-with-different-credential" });
      render(<LoginForm />);

      expect(await screen.findByRole("alert")).toHaveTextContent("Ya existe una cuenta con ese email.");
      await waitFor(() => expect(screen.getByRole("button", { name: "Continuar con Google" })).toBeEnabled());
      expect(mocks.replace).not.toHaveBeenCalled();
    });
  });

  describe("crear cuenta", () => {
    function abrirRegistro() {
      fireEvent.click(screen.getByRole("button", { name: "Creá una" }));
    }

    function completarRegistro(email: string, password: string, confirmacion: string) {
      completar(email, password);
      fireEvent.change(screen.getByLabelText("Repetí la contraseña"), { target: { value: confirmacion } });
    }

    it("cambia el formulario a crear cuenta y vuelve a ingresar", () => {
      render(<LoginForm />);

      abrirRegistro();
      expect(screen.getByRole("form", { name: "Crear cuenta" })).toBeInTheDocument();
      expect(screen.getByLabelText("Repetí la contraseña")).toBeInTheDocument();
      expect(screen.getByText(/el administrador del local tiene que habilitar tu cuenta/)).toBeInTheDocument();

      fireEvent.click(screen.getByRole("button", { name: "Ingresá" }));
      expect(screen.getByRole("form", { name: "Ingresar" })).toBeInTheDocument();
      expect(screen.queryByLabelText("Repetí la contraseña")).not.toBeInTheDocument();
    });

    it("crea la cuenta y lleva al panel", async () => {
      render(<LoginForm />);

      abrirRegistro();
      completarRegistro(" nuevo@puntoios.com ", "secreta123", "secreta123");
      fireEvent.click(screen.getByRole("button", { name: "Crear cuenta" }));

      await waitFor(() => expect(mocks.replace).toHaveBeenCalledWith("/panel"));
      expect(mocks.signUp).toHaveBeenCalledWith("nuevo@puntoios.com", "secreta123", true, undefined);
      expect(mocks.signIn).not.toHaveBeenCalled();
    });

    it("no crea la cuenta si las contraseñas no coinciden", () => {
      render(<LoginForm />);

      abrirRegistro();
      completarRegistro("nuevo@puntoios.com", "secreta123", "otra1234");
      fireEvent.click(screen.getByRole("button", { name: "Crear cuenta" }));

      expect(screen.getByRole("alert")).toHaveTextContent("Las contraseñas no coinciden.");
      expect(mocks.signUp).not.toHaveBeenCalled();
    });

    it("pide al menos 6 caracteres", () => {
      render(<LoginForm />);

      abrirRegistro();
      completarRegistro("nuevo@puntoios.com", "abc", "abc");
      fireEvent.click(screen.getByRole("button", { name: "Crear cuenta" }));

      expect(screen.getByRole("alert")).toHaveTextContent("al menos 6 caracteres");
      expect(mocks.signUp).not.toHaveBeenCalled();
    });

    it("si el email ya tiene cuenta, lo explica y no sale del formulario", async () => {
      mocks.signUp.mockRejectedValue({ code: "auth/email-already-in-use" });
      render(<LoginForm />);

      abrirRegistro();
      completarRegistro("dueno@puntoios.com", "secreta123", "secreta123");
      fireEvent.click(screen.getByRole("button", { name: "Crear cuenta" }));

      expect(await screen.findByRole("alert")).toHaveTextContent("Ya existe una cuenta con ese email.");
      expect(mocks.replace).not.toHaveBeenCalled();
      expect(screen.getByRole("button", { name: "Crear cuenta" })).toBeEnabled();
    });
  });
});
