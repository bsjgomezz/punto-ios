import { afterEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => ({
  initializeApp: vi.fn((opciones: unknown) => ({ opciones })),
  getAuth: vi.fn(() => ({})),
}));

vi.mock("firebase/app", () => ({ getApps: () => [], getApp: vi.fn(), initializeApp: mocks.initializeApp }));
vi.mock("firebase/auth", () => ({ getAuth: mocks.getAuth }));

import { elegirAuthDomain, getFirebaseAuth } from "./client";

const ENV = "punto-ios.firebaseapp.com";

afterEach(() => {
  vi.unstubAllEnvs();
  vi.clearAllMocks();
});

describe("elegirAuthDomain", () => {
  it("en producción usa el dominio de la app (el reenvío /__/auth de next.config.ts)", () => {
    expect(elegirAuthDomain(ENV, { hostname: "punto-ios.vercel.app", host: "punto-ios.vercel.app" }, undefined)).toBe(
      "punto-ios.vercel.app",
    );
    expect(elegirAuthDomain(ENV, { hostname: "mi.dominio.com", host: "mi.dominio.com:8443" }, "1")).toBe(
      "mi.dominio.com:8443",
    );
  });

  it("en localhost y 127.0.0.1 mantiene el de la configuración", () => {
    expect(elegirAuthDomain(ENV, { hostname: "localhost", host: "localhost:3000" }, undefined)).toBe(ENV);
    expect(elegirAuthDomain(ENV, { hostname: "127.0.0.1", host: "127.0.0.1:3000" }, undefined)).toBe(ENV);
  });

  it("con NEXT_PUBLIC_FIREBASE_AUTH_PROXY=0 mantiene el de la configuración", () => {
    expect(elegirAuthDomain(ENV, { hostname: "punto-ios.vercel.app", host: "punto-ios.vercel.app" }, "0")).toBe(ENV);
  });

  it("en el servidor (sin ubicación) mantiene el de la configuración", () => {
    expect(elegirAuthDomain(ENV, null, undefined)).toBe(ENV);
  });
});

describe("getFirebaseAuth", () => {
  function configurar(proxy?: string) {
    vi.stubEnv("NEXT_PUBLIC_FIREBASE_API_KEY", "clave");
    vi.stubEnv("NEXT_PUBLIC_FIREBASE_AUTH_DOMAIN", ENV);
    vi.stubEnv("NEXT_PUBLIC_FIREBASE_PROJECT_ID", "punto-ios");
    if (proxy !== undefined) vi.stubEnv("NEXT_PUBLIC_FIREBASE_AUTH_PROXY", proxy);
  }

  it("en localhost (jsdom) inicializa Firebase con el authDomain de la configuración", () => {
    configurar();
    getFirebaseAuth();
    expect(mocks.initializeApp).toHaveBeenCalledWith({ apiKey: "clave", authDomain: ENV, projectId: "punto-ios" });
  });

  it("falla con un mensaje claro si falta la configuración", () => {
    vi.stubEnv("NEXT_PUBLIC_FIREBASE_API_KEY", "");
    expect(() => getFirebaseAuth()).toThrow(/Falta la configuración de Firebase/);
  });
});
