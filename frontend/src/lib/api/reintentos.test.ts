import { afterEach, describe, expect, it, vi } from "vitest";
import { ApiError, apiGetConReintentos } from "./client";

const ok = (cuerpo: unknown) => new Response(JSON.stringify(cuerpo), { status: 200 });

describe("apiGetConReintentos", () => {
  afterEach(() => vi.unstubAllGlobals());

  it("reintenta un corte de red y devuelve la respuesta", async () => {
    const fetchMock = vi.fn().mockRejectedValueOnce(new TypeError("Failed to fetch")).mockResolvedValueOnce(ok({ a: 1 }));
    vi.stubGlobal("fetch", fetchMock);
    await expect(apiGetConReintentos("/x", "t", undefined, [1, 1])).resolves.toEqual({ a: 1 });
    expect(fetchMock).toHaveBeenCalledTimes(2);
  });

  it("reintenta un 5xx hasta agotar los intentos", async () => {
    const fetchMock = vi.fn().mockImplementation(async () => new Response("{}", { status: 503 }));
    vi.stubGlobal("fetch", fetchMock);
    await expect(apiGetConReintentos("/x", "t", undefined, [1, 1])).rejects.toBeInstanceOf(ApiError);
    expect(fetchMock).toHaveBeenCalledTimes(3);
  });

  it("no reintenta un 401", async () => {
    const fetchMock = vi.fn().mockImplementation(async () => new Response("{}", { status: 401 }));
    vi.stubGlobal("fetch", fetchMock);
    await expect(apiGetConReintentos("/x", "t", undefined, [1, 1])).rejects.toMatchObject({ status: 401 });
    expect(fetchMock).toHaveBeenCalledTimes(1);
  });
});
