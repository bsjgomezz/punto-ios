import { afterEach, describe, expect, it, vi } from "vitest";
import { ApiError } from "@/lib/api/client";
import { EnvioUnico, nuevoIdDeOperacion, type ConOperacion } from "./envio-unico";

const UUID = /^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/;

/** Manda `datos` con esa respuesta y devuelve el id con el que salió. */
async function mandar(envio: EnvioUnico, monto: number, respuesta: "bien" | Error): Promise<string> {
  let id: string | undefined;
  await envio
    .enviar({ monto }, async (datos: { monto: number } & ConOperacion) => {
      id = datos.operacionId;
      if (respuesta !== "bien") throw respuesta;
    })
    .catch(() => undefined);
  return id!;
}

const corte = new TypeError("Failed to fetch");
const rechazo = (codigo: string, status = 409) => new ApiError(status, { codigo });

afterEach(() => vi.unstubAllGlobals());

describe("EnvioUnico", () => {
  it("conserva el id al reintentar después de un corte, aunque se cambien los datos", async () => {
    const envio = new EnvioUnico();
    const primero = await mandar(envio, 100, corte);
    expect(primero).toMatch(UUID);
    expect(envio.enDuda).toBe(true);
    expect(await mandar(envio, 100, new ApiError(503))).toBe(primero);
    expect(await mandar(envio, 200, rechazo("monto_invalido", 400))).toBe(primero);
    expect(await mandar(envio, 300, corte)).toBe(primero);
  });

  it("después de guardar bien, el siguiente es otra operación", async () => {
    const envio = new EnvioUnico();
    const primero = await mandar(envio, 100, "bien");
    expect(await mandar(envio, 100, "bien")).not.toBe(primero);
    expect(envio.enDuda).toBe(false);
  });

  it("después de un rechazo claro, cambia solo si se cambian los datos", async () => {
    const envio = new EnvioUnico();
    const primero = await mandar(envio, 100, rechazo("cuenta_inactiva"));
    expect(await mandar(envio, 100, rechazo("cuenta_inactiva"))).toBe(primero);
    expect(await mandar(envio, 200, "bien")).not.toBe(primero);
  });

  it("si lo anterior ya se había guardado con otros datos, insistir es otra operación", async () => {
    const envio = new EnvioUnico();
    const primero = await mandar(envio, 100, corte);
    expect(await mandar(envio, 200, rechazo("operacion_repetida"))).toBe(primero);
    expect(await mandar(envio, 200, "bien")).not.toBe(primero);
  });

  it("arma el id aunque el navegador no tenga randomUUID (http con la IP)", () => {
    const { getRandomValues } = crypto;
    vi.stubGlobal("crypto", { getRandomValues: getRandomValues.bind(crypto) });
    expect(nuevoIdDeOperacion()).toMatch(UUID);
    expect(nuevoIdDeOperacion()).not.toBe(nuevoIdDeOperacion());
  });
});
