import { act, cleanup, render, screen } from "@testing-library/react";
import { useEffect } from "react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const auth = { currentUser: { uid: "u1" } as { uid: string } | null };
  return {
    auth,
    signOut: vi.fn(async () => {
      auth.currentUser = null;
    }),
    signInWithPopup: vi.fn(),
    sendPasswordResetEmail: vi.fn(),
    signInWithRedirect: vi.fn(),
    getRedirectResult: vi.fn(),
    setPersistence: vi.fn(),
    createUserWithEmailAndPassword: vi.fn(),
    sendEmailVerification: vi.fn(),
  };
});

vi.mock("@/lib/firebase/client", () => ({ getFirebaseAuth: () => mocks.auth }));
vi.mock("firebase/auth", () => ({
  onAuthStateChanged: (_auth: unknown, cb: (user: unknown) => void) => {
    cb(mocks.auth.currentUser);
    return () => {};
  },
  signOut: mocks.signOut,
  browserLocalPersistence: { tipo: "local" },
  browserSessionPersistence: { tipo: "session" },
  createUserWithEmailAndPassword: mocks.createUserWithEmailAndPassword,
  GoogleAuthProvider: vi.fn(),
  sendEmailVerification: mocks.sendEmailVerification,
  sendPasswordResetEmail: mocks.sendPasswordResetEmail,
  setPersistence: mocks.setPersistence,
  signInWithEmailAndPassword: vi.fn(),
  signInWithPopup: mocks.signInWithPopup,
  signInWithRedirect: mocks.signInWithRedirect,
  getRedirectResult: mocks.getRedirectResult,
}));

import { venta } from "@/features/mostrador/ejemplos.test-utils";
import { VENTA_VACIA, cambiarVenta, conservarVentaDe, leerVenta } from "@/features/mostrador/venta-guardada";
import { guardarCopiaIdentidad } from "@/features/pwa/copia-identidad";
import { guardarCopiaStock, leerCopiaStock } from "@/features/pwa/copia-stock";
import { guardarBorradorDelPedido, leerBorradorDelPedido } from "@/features/tienda/carrito/borrador-del-pedido";
import { AuthProvider, useAuth, type IngresoGoogleCompletado } from "./auth-provider";
import { hayIngresoGooglePendiente, marcarIngresoGoogle } from "./ingreso-google";

function BotonSalir() {
  const { signOut } = useAuth();
  return (
    <button type="button" onClick={() => void signOut()}>
      Cerrar sesión
    </button>
  );
}

afterEach(() => {
  cleanup();
  localStorage.clear();
  sessionStorage.clear();
  vi.restoreAllMocks();
  vi.clearAllMocks();
  mocks.auth.currentUser = { uid: "u1" };
});

describe("AuthProvider.signOut (F12, S35d)", () => {
  it("borra el stock y la identidad guardados de ese usuario antes de cerrar la sesión", async () => {
    guardarCopiaStock("u1", "repuestos", []);
    guardarCopiaStock("u1", "accesorios", []);
    guardarCopiaIdentidad("u1", {
      uid: "u1",
      email: "a@b.com",
      emailVerificado: true,
      nombre: null,
      usuarioId: "us1",
      rol: "Técnico",
      permisos: [],
    });
    guardarCopiaStock("u2", "repuestos", []);
    guardarBorradorDelPedido("u1", { entrega: "envio", direccion: "Belgrano 1234", nota: "", pago: "whatsapp" });

    render(
      <AuthProvider>
        <BotonSalir />
      </AuthProvider>,
    );
    await act(async () => {
      screen.getByRole("button", { name: "Cerrar sesión" }).click();
    });

    expect(mocks.signOut).toHaveBeenCalledTimes(1);
    expect(leerCopiaStock("u1", "repuestos")).toBeNull();
    expect(leerCopiaStock("u1", "accesorios")).toBeNull();
    expect(localStorage.getItem("puntoios.me.u1")).toBeNull();
    expect(leerCopiaStock("u2", "repuestos")).not.toBeNull();
    expect(leerBorradorDelPedido("u1")).toBeNull();
  });
});

describe("AuthProvider.signUp", () => {
  const cuenta = { uid: "nuevo", getIdToken: () => Promise.resolve("token-nuevo") };

  function BotonCrear({ volver }: { volver?: string }) {
    const { signUp } = useAuth();
    return (
      <button type="button" onClick={() => void signUp("ana@gmail.com", "secreta123", true, volver)}>
        Crear
      </button>
    );
  }

  async function crearCon(volver?: string) {
    mocks.createUserWithEmailAndPassword.mockResolvedValue({ user: cuenta });
    mocks.sendEmailVerification.mockResolvedValue(undefined);
    render(
      <AuthProvider>
        <BotonCrear volver={volver} />
      </AuthProvider>,
    );
    await act(async () => {
      screen.getByRole("button", { name: "Crear" }).click();
    });
    return mocks.sendEmailVerification.mock.calls;
  }

  it("el enlace del correo vuelve a donde iba, p. ej. al carrito", async () => {
    expect(await crearCon("/tienda/carrito")).toEqual([[cuenta, { url: `${window.location.origin}/tienda/carrito` }]]);
  });

  it.each([undefined, "https://otro.com", "//otro.com"])("nunca lleva a otro sitio (%s)", async (volver) => {
    expect(await crearCon(volver)).toEqual([[cuenta]]);
  });
});

describe("AuthProvider y la venta a medio cargar", () => {
  afterEach(() => conservarVentaDe(null));

  it.each([
    ["la misma cuenta la conserva", { uid: "u1" }, true],
    ["otra cuenta la vacía", { uid: "u2" }, false],
    ["sin sesión se vacía", null, false],
  ])("%s", (_caso, cuenta, sigue) => {
    cambiarVenta("u1", (v) => ({ ...v, nota: "Para regalo", comprobante: venta() }));
    mocks.auth.currentUser = cuenta;
    render(
      <AuthProvider>
        <BotonSalir />
      </AuthProvider>,
    );
    // Aunque después vuelva a entrar la misma persona.
    if (sigue) expect(leerVenta("u1")).toMatchObject({ nota: "Para regalo" });
    else expect(leerVenta("u1")).toBe(VENTA_VACIA);
  });
});

const UA_IPHONE =
  "Mozilla/5.0 (iPhone; CPU iPhone OS 18_2 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.2 Mobile/15E148 Safari/604.1";
const UA_ANDROID =
  "Mozilla/5.0 (Linux; Android 15; Pixel 9) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0 Mobile Safari/537.36";
const UA_MAC = "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.2 Safari/605.1.15";
const UA_WINDOWS = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0 Safari/537.36";

function simularDispositivo({
  userAgent,
  platform = "Win32",
  maxTouchPoints = 0,
  standalone = false,
  displayStandalone = false,
}: {
  userAgent: string;
  platform?: string;
  maxTouchPoints?: number;
  standalone?: boolean;
  displayStandalone?: boolean;
}) {
  vi.spyOn(window.navigator, "userAgent", "get").mockReturnValue(userAgent);
  vi.spyOn(window.navigator, "platform", "get").mockReturnValue(platform);
  // jsdom no tiene maxTouchPoints ni standalone: se definen a mano y se borran al terminar.
  Object.defineProperty(window.navigator, "maxTouchPoints", { value: maxTouchPoints, configurable: true });
  Object.defineProperty(window.navigator, "standalone", { value: standalone, configurable: true });
  vi.stubGlobal(
    "matchMedia",
    vi.fn((consulta: string) => ({
      matches: displayStandalone && consulta === "(display-mode: standalone)",
      media: consulta,
      addEventListener: () => {},
      removeEventListener: () => {},
    })),
  );
}

let api: ReturnType<typeof useAuth>;
function Capturar() {
  const valor = useAuth();
  useEffect(() => {
    api = valor;
  });
  return null;
}

function montar() {
  render(
    <AuthProvider>
      <Capturar />
    </AuthProvider>,
  );
}

describe("AuthProvider.signInWithGoogle: ventana o redirección", () => {
  beforeEach(() => {
    mocks.signInWithRedirect.mockResolvedValue(undefined);
    mocks.signInWithPopup.mockResolvedValue({ user: { getIdToken: () => Promise.resolve("token-popup") } });
  });

  afterEach(() => {
    vi.unstubAllGlobals();
    const nav = window.navigator as unknown as Record<string, unknown>;
    delete nav.standalone;
    delete nav.maxTouchPoints;
  });

  it("en iPhone va por redirección (nunca ventana) y guarda Recordarme y volver", async () => {
    simularDispositivo({ userAgent: UA_IPHONE, platform: "iPhone", maxTouchPoints: 5 });
    montar();

    const resultado = await api.signInWithGoogle(false, "/tienda/carrito");

    expect(resultado).toBeNull();
    expect(mocks.signInWithRedirect).toHaveBeenCalledTimes(1);
    expect(mocks.signInWithPopup).not.toHaveBeenCalled();
    expect(JSON.parse(sessionStorage.getItem("puntoios.ingreso-google") ?? "null")).toEqual({
      remember: false,
      volver: "/tienda/carrito",
    });
  });

  it("en iPad que se presenta como Mac con pantalla táctil va por redirección", async () => {
    simularDispositivo({ userAgent: UA_MAC, platform: "MacIntel", maxTouchPoints: 5 });
    montar();

    await api.signInWithGoogle(true);

    expect(mocks.signInWithRedirect).toHaveBeenCalledTimes(1);
    expect(mocks.signInWithPopup).not.toHaveBeenCalled();
  });

  it("en Android va por redirección", async () => {
    simularDispositivo({ userAgent: UA_ANDROID, platform: "Linux armv8l", maxTouchPoints: 5 });
    montar();

    await api.signInWithGoogle(true);

    expect(mocks.signInWithRedirect).toHaveBeenCalledTimes(1);
    expect(mocks.signInWithPopup).not.toHaveBeenCalled();
  });

  it("con la app instalada (display-mode standalone o navigator.standalone) va por redirección", async () => {
    simularDispositivo({ userAgent: UA_WINDOWS, displayStandalone: true });
    montar();
    await api.signInWithGoogle(true);
    expect(mocks.signInWithRedirect).toHaveBeenCalledTimes(1);
    cleanup();
    vi.clearAllMocks();

    simularDispositivo({ userAgent: UA_MAC, platform: "MacIntel", standalone: true });
    montar();
    await api.signInWithGoogle(true);
    expect(mocks.signInWithRedirect).toHaveBeenCalledTimes(1);
    expect(mocks.signInWithPopup).not.toHaveBeenCalled();
  });

  it("en la compu usa la ventana y devuelve el token, sin marca de redirección", async () => {
    simularDispositivo({ userAgent: UA_WINDOWS });
    montar();

    const token = await api.signInWithGoogle(true);

    expect(token).toBe("token-popup");
    expect(mocks.signInWithPopup).toHaveBeenCalledTimes(1);
    expect(mocks.signInWithRedirect).not.toHaveBeenCalled();
    expect(mocks.setPersistence).toHaveBeenCalledWith(mocks.auth, { tipo: "local" });
    expect(hayIngresoGooglePendiente()).toBe(false);
  });

  it("si la ventana se bloquea o no se puede usar, cae a la redirección", async () => {
    for (const code of ["auth/popup-blocked", "auth/operation-not-supported-in-this-environment"]) {
      simularDispositivo({ userAgent: UA_WINDOWS });
      mocks.signInWithPopup.mockRejectedValueOnce({ code });
      montar();

      const resultado = await api.signInWithGoogle(true, "/panel");

      expect(resultado).toBeNull();
      expect(mocks.signInWithRedirect).toHaveBeenCalledTimes(1);
      expect(hayIngresoGooglePendiente()).toBe(true);
      cleanup();
      sessionStorage.clear();
      mocks.signInWithRedirect.mockClear();
    }
  });

  it("si se cierra la ventana, el error sigue (no redirige)", async () => {
    simularDispositivo({ userAgent: UA_WINDOWS });
    mocks.signInWithPopup.mockRejectedValueOnce({ code: "auth/popup-closed-by-user" });
    montar();

    await expect(api.signInWithGoogle(true)).rejects.toEqual({ code: "auth/popup-closed-by-user" });
    expect(mocks.signInWithRedirect).not.toHaveBeenCalled();
  });

  it("si la redirección falla al salir, borra la marca y avisa el error", async () => {
    simularDispositivo({ userAgent: UA_IPHONE, platform: "iPhone", maxTouchPoints: 5 });
    mocks.signInWithRedirect.mockRejectedValueOnce({ code: "auth/network-request-failed" });
    montar();

    await expect(api.signInWithGoogle(true)).rejects.toEqual({ code: "auth/network-request-failed" });
    expect(hayIngresoGooglePendiente()).toBe(false);
  });
});

describe("AuthProvider.completarIngresoConGoogle (vuelta de la redirección)", () => {
  const credencial = { user: { getIdToken: () => Promise.resolve("token-google") } };

  it("con marca y cuenta: devuelve token, volver y Recordarme, y borra la marca", async () => {
    marcarIngresoGoogle({ remember: true, volver: "/tienda/carrito" });
    mocks.getRedirectResult.mockResolvedValue(credencial);
    montar();

    const resultado = await api.completarIngresoConGoogle();

    expect(resultado).toEqual<IngresoGoogleCompletado>({ token: "token-google", volver: "/tienda/carrito", remember: true });
    expect(hayIngresoGooglePendiente()).toBe(false);
    expect(mocks.setPersistence).not.toHaveBeenCalled();
  });

  it("sin Recordarme, pasa la sesión a la del navegador", async () => {
    marcarIngresoGoogle({ remember: false, volver: null });
    mocks.getRedirectResult.mockResolvedValue(credencial);
    montar();

    await api.completarIngresoConGoogle();

    expect(mocks.setPersistence).toHaveBeenCalledWith(mocks.auth, { tipo: "session" });
  });

  it("consulta a Firebase una sola vez aunque se llame dos veces a la vez", async () => {
    let resolver: (valor: unknown) => void = () => {};
    mocks.getRedirectResult.mockReturnValue(new Promise((r) => (resolver = r)));
    montar();

    const a = api.completarIngresoConGoogle();
    const b = api.completarIngresoConGoogle();
    resolver(null);

    expect(await a).toBeNull();
    expect(await b).toBeNull();
    expect(mocks.getRedirectResult).toHaveBeenCalledTimes(1);
  });

  it("sin marca, un error de Firebase no se muestra (devuelve null)", async () => {
    mocks.getRedirectResult.mockRejectedValue({ code: "auth/network-request-failed" });
    montar();

    await expect(api.completarIngresoConGoogle()).resolves.toBeNull();
  });

  it("con marca, el error llega y la marca se borra", async () => {
    marcarIngresoGoogle({ remember: true, volver: null });
    mocks.getRedirectResult.mockRejectedValue({ code: "auth/account-exists-with-different-credential" });
    montar();

    await expect(api.completarIngresoConGoogle()).rejects.toEqual({ code: "auth/account-exists-with-different-credential" });
    expect(hayIngresoGooglePendiente()).toBe(false);
  });

  it("no borra una marca nueva puesta mientras se consultaba", async () => {
    let resolver: (valor: unknown) => void = () => {};
    mocks.getRedirectResult.mockReturnValue(new Promise((r) => (resolver = r)));
    montar();

    const consulta = api.completarIngresoConGoogle();
    marcarIngresoGoogle({ remember: true, volver: null });
    resolver(null);
    await consulta;

    expect(hayIngresoGooglePendiente()).toBe(true);
  });
});

describe("AuthProvider.recuperarContrasena", () => {
  function obtener() {
    let recuperar!: (email: string) => Promise<void>;
    function Captura() {
      const auth = useAuth();
      useEffect(() => {
        recuperar = auth.recuperarContrasena;
      });
      return null;
    }
    render(
      <AuthProvider>
        <Captura />
      </AuthProvider>,
    );
    return recuperar;
  }

  it("manda el correo con la vuelta a ingresar", async () => {
    mocks.sendPasswordResetEmail.mockResolvedValue(undefined);
    await obtener()("ana@gmail.com");

    expect(mocks.sendPasswordResetEmail).toHaveBeenCalledWith(mocks.auth, "ana@gmail.com", {
      url: `${window.location.origin}/ingresar`,
    });
  });

  it("una cuenta que no existe termina bien; otros errores se lanzan", async () => {
    const recuperar = obtener();
    mocks.sendPasswordResetEmail.mockRejectedValueOnce({ code: "auth/user-not-found" });
    await expect(recuperar("nadie@gmail.com")).resolves.toBeUndefined();
    mocks.sendPasswordResetEmail.mockRejectedValueOnce({ code: "auth/too-many-requests" });
    await expect(recuperar("ana@gmail.com")).rejects.toEqual({ code: "auth/too-many-requests" });
  });

  it("en un dominio sin autorizar lo manda sin el enlace de vuelta", async () => {
    mocks.sendPasswordResetEmail
      .mockRejectedValueOnce({ code: "auth/unauthorized-continue-uri" })
      .mockResolvedValueOnce(undefined);
    await obtener()("ana@gmail.com");
    expect(mocks.sendPasswordResetEmail).toHaveBeenLastCalledWith(mocks.auth, "ana@gmail.com");
  });
});
