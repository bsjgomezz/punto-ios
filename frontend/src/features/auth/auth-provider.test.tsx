import { act, cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const auth = { currentUser: { uid: "u1" } as { uid: string } | null };
  return {
    auth,
    signOut: vi.fn(async () => {
      auth.currentUser = null;
    }),
  };
});

vi.mock("@/lib/firebase/client", () => ({ getFirebaseAuth: () => mocks.auth }));
vi.mock("firebase/auth", () => ({
  onAuthStateChanged: (_auth: unknown, cb: (user: unknown) => void) => {
    cb(mocks.auth.currentUser);
    return () => {};
  },
  signOut: mocks.signOut,
  browserLocalPersistence: {},
  browserSessionPersistence: {},
  createUserWithEmailAndPassword: vi.fn(),
  GoogleAuthProvider: vi.fn(),
  sendEmailVerification: vi.fn(),
  setPersistence: vi.fn(),
  signInWithEmailAndPassword: vi.fn(),
  signInWithPopup: vi.fn(),
}));

import { guardarCopiaIdentidad } from "@/features/pwa/copia-identidad";
import { guardarCopiaStock, leerCopiaStock } from "@/features/pwa/copia-stock";
import { AuthProvider, useAuth } from "./auth-provider";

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
  });
});
