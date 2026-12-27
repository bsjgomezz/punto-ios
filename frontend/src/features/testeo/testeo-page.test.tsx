import { act, cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { TesteoPage } from "./testeo-page";

type Envio = { ruta: string; cuerpo: { codigo: string; resultados?: { codigo: string; resultado: string }[]; notas?: string | null } };

const json = (cuerpo: unknown, status = 200) =>
  new Response(JSON.stringify(cuerpo), { status, headers: { "Content-Type": status < 400 ? "application/json" : "application/problem+json" } });
const rechazo = (codigo: string, status: number) => () => json({ title: codigo, status, codigo }, status);
const equipo = () => json({ equipo: "Apple iPhone 13 128 GB", venceEn: "2030-01-01T00:00:00Z" });

function stubApi({ consulta = equipo, resultado = equipo }: { consulta?: () => Response; resultado?: () => Response } = {}) {
  const envios: Envio[] = [];
  vi.stubGlobal(
    "fetch",
    vi.fn(async (url: string, init?: RequestInit) => {
      const ruta = String(url).split("/").pop()!;
      if (ruta === "version") return json({ version: "x" });
      envios.push({ ruta, cuerpo: JSON.parse(String(init?.body)) });
      return ruta === "consulta" ? consulta() : resultado();
    }),
  );
  return envios;
}

const boton = (name: string) => screen.getByRole("button", { name });
const tocar = (name: string) => fireEvent.click(boton(name));
const titulo = (name: string) => screen.findByRole("heading", { name });

function abrirCon(codigo: string) {
  window.history.replaceState(null, "", codigo ? `/testeo#${codigo}` : "/testeo");
  return render(<TesteoPage />);
}

beforeEach(() => {
  sessionStorage.clear();
  vi.stubGlobal("scrollTo", vi.fn());
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

describe("Testeo en el iPhone", () => {
  it("se contesta prueba por prueba y guarda todas, con lo salteado como sin probar", async () => {
    const envios = stubApi();
    abrirCon("ABCDEFGHJK");
    await titulo("Táctil");
    expect(screen.getByText(/iPhone 13 128 GB · 1 de 14/)).toBeInTheDocument();
    tocar("Anda");
    await titulo("Pantalla");
    tocar("Falla");
    await titulo("Cámara trasera");
    tocar("Saltar");
    await titulo("Cámara frontal");
    tocar("Ir al resumen");
    await titulo("Resumen");
    expect(screen.getByText(/1 falla · 1 anda · 12 sin probar/)).toBeInTheDocument();
    fireEvent.change(screen.getByLabelText("Notas (opcional)"), { target: { value: " Marca abajo " } });
    tocar("Guardar");
    await titulo("Testeo guardado");

    const { cuerpo } = envios.at(-1)!;
    expect(cuerpo).toMatchObject({ codigo: "ABCDEFGHJK", notas: "Marca abajo" });
    expect(cuerpo.resultados).toHaveLength(14);
    expect(cuerpo.resultados!.slice(0, 3)).toEqual([
      { codigo: "tactil", resultado: "anda" },
      { codigo: "pantalla", resultado: "falla" },
      { codigo: "camara_trasera", resultado: "sin_probar" },
    ]);
    expect(sessionStorage).toHaveLength(0);
  });

  it("desde el resumen se corrige una prueba y vuelve al resumen", async () => {
    stubApi();
    abrirCon("ABCDEFGHJK");
    await titulo("Táctil");
    tocar("Ir al resumen");
    await titulo("Resumen");
    expect(boton("Guardar")).toBeDisabled();
    fireEvent.click(screen.getByRole("button", { name: /^Vibración/ }));
    await titulo("Vibración");
    tocar("Falla");
    await titulo("Resumen");
    expect(boton("Guardar")).toBeEnabled();
    expect(screen.getByRole("button", { name: /^Vibración/ })).toHaveTextContent("Falla");
  });

  it("si la página se recarga, sigue donde estaba", async () => {
    stubApi();
    const { unmount } = abrirCon("ABCDEFGHJK");
    await titulo("Táctil");
    tocar("Anda");
    await titulo("Pantalla");
    unmount();
    abrirCon("ABCDEFGHJK");
    await titulo("Pantalla");
    tocar("Volver");
    await titulo("Táctil");
    expect(boton("Anda")).toHaveAttribute("aria-pressed", "true");
  });

  it("sin internet al guardar no se pierde nada; si ya había llegado, lo toma como guardado", async () => {
    const respuestas = [() => { throw new TypeError("sin red"); }, rechazo("testeo_ya_guardado", 409)];
    stubApi({ resultado: () => respuestas.shift()!() });
    abrirCon("ABCDEFGHJK");
    await titulo("Táctil");
    tocar("Anda");
    await titulo("Pantalla");
    tocar("Ir al resumen");
    await titulo("Resumen");
    tocar("Guardar");
    expect(await screen.findByRole("alert")).toHaveTextContent("No se pudo guardar");
    tocar("Guardar");
    await titulo("Testeo guardado");
  });

  it("sin código deja escribirlo, con guion y minúsculas", async () => {
    const envios = stubApi();
    abrirCon("");
    const campo = await screen.findByLabelText("Código que aparece debajo del QR");
    fireEvent.change(campo, { target: { value: "abc" } });
    tocar("Empezar");
    expect(screen.getByRole("alert")).toHaveTextContent("10 letras y números");
    fireEvent.change(campo, { target: { value: "abcde-fghjk" } });
    tocar("Empezar");
    await titulo("Táctil");
    expect(envios[0].cuerpo.codigo).toBe("ABCDEFGHJK");
  });

  it.each([
    ["vencido", rechazo("testeo_no_disponible", 404), "El código no existe o ya venció"],
    ["con el servidor caído", () => json({}, 503), "Revisá que el iPhone tenga internet"],
  ])("%s: lo explica", async (_, consulta, mensaje) => {
    stubApi({ consulta });
    abrirCon("ABCDEFGHJK");
    expect(await screen.findByRole("alert")).toHaveTextContent(mensaje);
  });
});

describe("Cámara y micrófono", () => {
  const pista = () => ({ stop: vi.fn() });
  const stream = (t: ReturnType<typeof pista>) => ({ getTracks: () => [t] });

  async function irACamaraTrasera() {
    stubApi();
    abrirCon("ABCDEFGHJK");
    await titulo("Táctil");
    tocar("Anda");
    tocar("Anda");
    await titulo("Cámara trasera");
  }

  it("deja elegir cada lente trasera y apaga la cámara al seguir", async () => {
    vi.spyOn(HTMLMediaElement.prototype, "play").mockResolvedValue();
    const pistas = [pista(), pista(), pista()];
    let n = 0;
    const getUserMedia = vi.fn(async () => stream(pistas[n++]));
    vi.stubGlobal("navigator", Object.assign(Object.create(navigator), {
      mediaDevices: {
        getUserMedia,
        enumerateDevices: async () => [
          { kind: "videoinput", deviceId: "f", label: "Cámara delantera" },
          { kind: "videoinput", deviceId: "a", label: "Cámara trasera" },
          { kind: "videoinput", deviceId: "b", label: "Cámara trasera ultra gran angular" },
          { kind: "audioinput", deviceId: "m", label: "Micrófono" },
        ],
      },
    }));
    await irACamaraTrasera();
    const ultra = await screen.findByRole("button", { name: "Cámara trasera ultra gran angular" });
    expect(screen.queryByRole("button", { name: "Cámara delantera" })).toBeNull();
    fireEvent.click(ultra);
    await waitFor(() => expect(getUserMedia).toHaveBeenLastCalledWith({ video: expect.objectContaining({ deviceId: { exact: "b" } }) }));
    expect(pistas[0].stop).toHaveBeenCalled();
    await act(async () => {});
    tocar("Anda");
    await titulo("Cámara frontal");
    expect(pistas[1].stop).toHaveBeenCalled();
  });

  it("si falta el permiso, aclara que no es una falla", async () => {
    vi.stubGlobal("navigator", Object.assign(Object.create(navigator), {
      mediaDevices: { getUserMedia: async () => { throw new DOMException("no", "NotAllowedError"); } },
    }));
    await irACamaraTrasera();
    expect(await screen.findByRole("alert")).toHaveTextContent("No es una falla");
  });
});
