import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { renderConservada } from "@/lib/pantalla-conservada.test-utils";
import { ConexionContext, type EstadoConexion } from "@/features/pwa/use-conexion";
import type { DatosParaTransferir } from "./api";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  return { getIdToken, user: { email: "dueno@puntoios.com", getIdToken } };
});

vi.mock("next/navigation", () => ({ useRouter: () => ({ replace: vi.fn(), push: vi.fn() }) }));
vi.mock("@/features/auth/auth-provider", () => ({
  useAuth: () => ({ user: mocks.user, signOut: vi.fn() }),
}));

import { DatosParaTransferirPage } from "./datos-para-transferir-page";

// Datos inventados: el CBU y el CUIT solo cumplen los dígitos verificadores.
const CARGADOS: DatosParaTransferir = {
  alias: "punto.ios",
  cbu: "2850590940090418135201",
  titular: "Punto iOS SRL",
  banco: "Macro",
  cuit: null,
};
const VACIOS: DatosParaTransferir = { alias: null, cbu: null, titular: null, banco: null, cuit: null };
const ERROR_CBU = "El CBU no es válido. Revisá que estén bien los 22 números.";

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });

/** `get` y `put` responden la configuración; el PUT por defecto devuelve lo que recibió. */
function stubApi(get: () => Response, put?: (cuerpo: DatosParaTransferir) => Response | Promise<Response>) {
  const fetchMock = vi.fn(async (url: string, init?: RequestInit) => {
    if (url.endsWith("/api/v1/tienda/datos-para-transferir")) {
      if (init?.method !== "PUT") return get();
      const cuerpo = JSON.parse(String(init.body)) as DatosParaTransferir;
      return put ? put(cuerpo) : json(cuerpo);
    }
    if (url.includes("/notificaciones")) return json({ cantidad: 0 });
    return new Response("", { status: 404 });
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

const envios = (fetchMock: ReturnType<typeof stubApi>) =>
  fetchMock.mock.calls.filter(([, init]) => init?.method === "PUT").map(([, init]) => JSON.parse(String(init?.body)) as unknown);

function pantalla(conexion: EstadoConexion = "en-linea") {
  return (
    <ConexionContext.Provider value={conexion}>
      <DatosParaTransferirPage />
    </ConexionContext.Provider>
  );
}

const escribir = (etiqueta: string, valor: string) => fireEvent.change(screen.getByLabelText(etiqueta), { target: { value: valor } });
const guardar = () => fireEvent.click(screen.getByRole("button", { name: "Guardar" }));

beforeEach(() => {
  mocks.getIdToken.mockResolvedValue("t");
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.clearAllMocks();
});

describe("DatosParaTransferirPage", () => {
  it("mientras carga avisa y después muestra los datos guardados", async () => {
    stubApi(() => json({ ...CARGADOS, cuit: "20123456786" }));
    render(pantalla());

    expect(screen.getByRole("heading", { level: 1, name: "Configuración de la tienda" })).toBeInTheDocument();
    expect(screen.getByText("Cargando…")).toBeInTheDocument();
    expect(await screen.findByLabelText("Alias")).toHaveValue("punto.ios");
    expect(screen.getByLabelText("CBU")).toHaveValue("2850590940090418135201");
    expect(screen.getByLabelText("CBU")).toHaveAccessibleDescription("22 números");
    expect(screen.getByLabelText("Titular de la cuenta")).toHaveValue("Punto iOS SRL");
    expect(screen.getByLabelText("Banco")).toHaveValue("Macro");
    expect(screen.getByLabelText("CUIT (opcional)")).toHaveValue("20123456786");
    expect(screen.getByRole("button", { name: "Quitar datos" })).toBeInTheDocument();
    expect(screen.queryByText("Cargando…")).not.toBeInTheDocument();
  });

  it("sin datos cargados muestra el formulario vacío y no ofrece quitarlos", async () => {
    stubApi(() => json(VACIOS));
    render(pantalla());

    expect(await screen.findByLabelText("Alias")).toHaveValue("");
    expect(screen.getByText(/Sin estos datos, la opción no aparece en la tienda\./)).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Quitar datos" })).not.toBeInTheDocument();
  });

  it("un CBU con un dígito mal no se envía y lo marca", async () => {
    const fetchMock = stubApi(() => json(CARGADOS));
    render(pantalla());
    await screen.findByLabelText("CBU");

    escribir("CBU", "2850590940090418135202");
    guardar();

    const cbu = screen.getByLabelText("CBU");
    expect(cbu).toHaveAttribute("aria-invalid", "true");
    expect(cbu).toHaveAccessibleDescription(`22 números ${ERROR_CBU}`);
    expect(cbu).toHaveFocus();
    expect(screen.getByLabelText("Alias")).not.toHaveAttribute("aria-invalid");
    expect(envios(fetchMock)).toHaveLength(0);

    escribir("CBU", "2850590940090418135201");
    expect(screen.queryByText(ERROR_CBU)).not.toBeInTheDocument();
  });

  it("guardar con todo vacío marca los obligatorios y no envía nada", async () => {
    const fetchMock = stubApi(() => json(VACIOS));
    render(pantalla());
    await screen.findByLabelText("Alias");

    guardar();

    for (const campo of ["Alias", "CBU", "Titular de la cuenta", "Banco"]) {
      expect(screen.getByLabelText(campo)).toHaveAttribute("aria-invalid", "true");
    }
    expect(screen.getByLabelText("CUIT (opcional)")).not.toHaveAttribute("aria-invalid");
    expect(screen.getByLabelText("Alias")).toHaveFocus();
    expect(envios(fetchMock)).toHaveLength(0);
  });

  it("guarda y manda el CBU solo con dígitos", async () => {
    let responder: (respuesta: Response) => void = () => {};
    const fetchMock = stubApi(
      () => json(VACIOS),
      () => new Promise<Response>((resolve) => (responder = resolve)),
    );
    render(pantalla());
    await screen.findByLabelText("Alias");

    escribir("Alias", " punto.ios ");
    escribir("CBU", "285 0590 9400 9041 8135 201");
    escribir("Titular de la cuenta", "Punto  iOS SRL ");
    escribir("Banco", "Macro");
    guardar();

    expect(await screen.findByRole("button", { name: "Guardando…" })).toBeDisabled();
    await waitFor(() => expect(envios(fetchMock)).toEqual([CARGADOS]));
    responder(json(CARGADOS));

    expect(await screen.findByText("Datos guardados.")).toHaveAttribute("role", "status");
    expect(screen.getByLabelText("CBU")).toHaveValue("2850590940090418135201");
    expect(screen.getByRole("button", { name: "Quitar datos" })).toBeInTheDocument();
  });

  it("un 400 marca los campos que devuelve el servidor", async () => {
    stubApi(
      () => json(CARGADOS),
      () => json({ title: "Revisá los datos.", codigo: "datos_para_transferir_invalidos", campos: ["cbu", "banco"] }, 400),
    );
    render(pantalla());
    await screen.findByLabelText("CBU");

    guardar();

    expect(await screen.findByText(ERROR_CBU)).toBeInTheDocument();
    expect(screen.getByText("Escribí el banco.")).toBeInTheDocument();
    expect(screen.getByLabelText("Banco")).toHaveAttribute("aria-invalid", "true");
    await waitFor(() => expect(screen.getByLabelText("CBU")).toHaveFocus());
    expect(screen.queryByText("Datos guardados.")).not.toBeInTheDocument();
  });

  it("si no se puede guardar avisa y no pierde lo escrito", async () => {
    stubApi(() => json(CARGADOS), () => new Response("", { status: 500 }));
    render(pantalla());
    await screen.findByLabelText("Banco");

    escribir("Banco", "Nación");
    guardar();

    expect(await screen.findByRole("alert")).toHaveTextContent("No se pudieron guardar los datos. Intentá de nuevo.");
    expect(screen.getByLabelText("Banco")).toHaveValue("Nación");
  });

  it("quitar pide confirmación y manda todo null", async () => {
    const fetchMock = stubApi(() => json(CARGADOS));
    render(pantalla());
    fireEvent.click(await screen.findByRole("button", { name: "Quitar datos" }));

    let dialogo = screen.getByRole("dialog", { name: "¿Quitar los datos bancarios?" });
    expect(dialogo).toHaveTextContent("Los clientes ya no van a poder elegir pagar por transferencia.");
    fireEvent.click(within(dialogo).getByRole("button", { name: "Volver" }));
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    expect(envios(fetchMock)).toHaveLength(0);

    fireEvent.click(screen.getByRole("button", { name: "Quitar datos" }));
    dialogo = screen.getByRole("dialog");
    fireEvent.click(within(dialogo).getByRole("button", { name: "Sí, quitar" }));

    expect(await screen.findByText("Datos quitados: la tienda ya no ofrece pagar por transferencia.")).toBeInTheDocument();
    expect(envios(fetchMock)).toEqual([VACIOS]);
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Quitar datos" })).not.toBeInTheDocument();
    expect(screen.getByLabelText("Alias")).toHaveValue("");
  });

  it('un 403 muestra "Tu rol no permite configurar la tienda."', async () => {
    stubApi(() => new Response("", { status: 403 }));
    render(pantalla());

    expect(await screen.findByRole("alert")).toHaveTextContent("Tu rol no permite configurar la tienda.");
    expect(screen.queryByLabelText("Alias")).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Reintentar" })).not.toBeInTheDocument();
  });

  it("si no carga avisa y Reintentar vuelve a pedir los datos", async () => {
    let falla = true;
    stubApi(() => (falla ? new Response("", { status: 500 }) : json(CARGADOS)));
    render(pantalla());

    expect(await screen.findByRole("alert")).toHaveTextContent("No se pudo cargar la configuración. Intentá de nuevo.");
    falla = false;
    fireEvent.click(screen.getByRole("button", { name: "Reintentar" }));

    expect(await screen.findByLabelText("Alias")).toHaveValue("punto.ios");
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
  });

  it('sin conexión "Guardar" está desactivado', async () => {
    stubApi(() => json(CARGADOS));
    render(pantalla("sin-internet"));

    const boton = await screen.findByRole("button", { name: "Guardar" });
    expect(boton).toBeDisabled();
    expect(boton).toHaveAttribute("title", "Sin conexión: esperá a que vuelva para guardar.");
    expect(screen.getByRole("button", { name: "Quitar datos" })).toBeDisabled();
  });
});

describe("al ir a otra pantalla y volver", () => {
  it("lo escrito sin guardar queda y lo que cambió en el servidor se actualiza", async () => {
    let datos = CARGADOS;
    const fetchMock = stubApi(() => json(datos));
    const { irse, volver } = renderConservada(pantalla);
    expect(await screen.findByLabelText("Alias")).toHaveValue("punto.ios");
    escribir("Alias", "punto.ios.mp");
    irse();
    datos = { ...CARGADOS, banco: "Nación" };
    volver();
    await waitFor(() => expect(screen.getByLabelText("Banco")).toHaveValue("Nación"));
    expect(screen.getByLabelText("Alias")).toHaveValue("punto.ios.mp");
    expect(envios(fetchMock)).toEqual([]);
  });

  it("si no hay internet, el formulario y lo escrito siguen", async () => {
    let caido = false;
    stubApi(() => (caido ? json({ title: "x" }, 503) : json(CARGADOS)));
    const { irse, volver } = renderConservada(pantalla);
    await screen.findByLabelText("Alias");
    escribir("Alias", "punto.ios.mp");
    irse();
    caido = true;
    volver();
    await new Promise((r) => setTimeout(r, 20));
    expect(screen.getByLabelText("Alias")).toHaveValue("punto.ios.mp");
  });

  it("después de guardar, «Datos guardados.» no queda para la próxima visita", async () => {
    stubApi(() => json(CARGADOS));
    const { irse, volver } = renderConservada(pantalla);
    await screen.findByLabelText("Alias");
    guardar();
    expect(await screen.findByText("Datos guardados.")).toBeInTheDocument();
    irse();
    volver();
    expect(screen.queryByText("Datos guardados.")).not.toBeInTheDocument();
  });
});
