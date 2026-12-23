import { act, cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { EquipoPublico } from "@/features/catalogo/api";
import { equipoDeEjemplo } from "@/features/catalogo/ejemplos.test-utils";
import { ConexionContext } from "@/features/pwa/use-conexion";
import { MOTIVO_SIN_CONEXION } from "@/features/pwa/use-puede-guardar";
import { API_BASE_URL } from "@/lib/api/config";
import type { Canje, ModeloDeIphone } from "./api";
import { FormularioCanje } from "./formulario-canje";
import { TAMANO_MAXIMO_IMAGEN } from "./validaciones";

const AVISO_FOTOS =
  'Si el dispositivo de las fotos no es el mismo al momento de la compra o se ocultan los "detalles" del mismo, el precio puede variar considerablemente';
const MENSAJE_IMEI = "El IMEI tiene 15 números. Marcá *#06# o andá a Ajustes > General > Información > IMEI.";
const MENSAJE_CAPTURA = 'Subí la captura del historial de piezas y servicios, o marcá "No me aparece esa sección".';

const modelos: ModeloDeIphone[] = [
  { codigo: "iphone_17_pro_max", nombre: "iPhone 17 Pro Max", capacidades: ["256 GB", "512 GB", "1 TB", "2 TB"] },
  { codigo: "iphone_13", nombre: "iPhone 13", capacidades: ["128 GB", "256 GB", "512 GB"] },
  { codigo: "iphone_x", nombre: "iPhone X", capacidades: ["64 GB", "256 GB"] },
];

const catalogo: EquipoPublico[] = [
  equipoDeEjemplo({ id: "c1", modelo: "iPhone 15 Pro", almacenamiento: "256 GB", color: "Natural" }),
  equipoDeEjemplo({ id: "c2", modelo: "iPhone 14", estado: "reservado" }),
  equipoDeEjemplo({ id: "c3", marca: "Samsung", modelo: "Galaxy S23" }),
  equipoDeEjemplo({ id: "c4", modelo: "iPhone 12", almacenamiento: "64 GB", color: null }),
];

const canjeCreado: Canje = {
  id: "s4",
  numero: "CAN-000004",
  estado: "nueva",
  modelo: "iphone_13",
  modeloNombre: "iPhone 13",
  almacenamiento: "128 GB",
  creadaEn: "2026-12-20T15:00:00Z",
  ofertaVigente: null,
  plazoFinalizado: false,
  porcentajeBateria: 87,
  imei: "356938035643809",
  sinHistorialDePiezas: false,
  comentario: null,
  celularInteresId: null,
  celularInteresNombre: null,
  imagenes: [],
  ofertas: [],
  motivoCierre: null,
  cerradaEn: null,
  canceladaEn: null,
};

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });
const problema = (status: number, codigo: string, extra: Record<string, unknown> = {}) =>
  json({ status, title: "Error del servidor", codigo, ...extra }, status);

type Manejador = (init?: RequestInit) => Response | Promise<Response>;

const RUTA_CATALOGO = "GET /api/v1/publico/celulares";
const RUTA_CREAR = "POST /api/v1/mi-cuenta/canjes";

/** fetch falso por método y ruta; lo no previsto responde 500. */
function stubServidor(rutas: Record<string, Manejador> = {}) {
  const todas: Record<string, Manejador> = {
    [RUTA_CATALOGO]: () => json(catalogo),
    [RUTA_CREAR]: () => json(canjeCreado, 201),
    ...rutas,
  };
  const fetchMock = vi.fn(async (url: string, init?: RequestInit) => {
    const clave = `${init?.method ?? "GET"} ${url.replace(API_BASE_URL, "")}`;
    const manejador = todas[clave];
    return manejador ? manejador(init) : json({ title: "sin stub" }, 500);
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

function llamadasA(fetchMock: ReturnType<typeof stubServidor>, clave: string) {
  const [metodo, ruta] = clave.split(" ");
  return fetchMock.mock.calls.filter(
    ([url, init]) => (init?.method ?? "GET") === metodo && url === `${API_BASE_URL}${ruta}`,
  );
}

const imagen = (nombre: string, tipo = "image/jpeg") => new File([new Uint8Array([0xff, 0xd8, 0xff])], nombre, { type: tipo });

function imagenPesada(nombre: string) {
  const archivo = imagen(nombre);
  Object.defineProperty(archivo, "size", { value: TAMANO_MAXIMO_IMAGEN + 1 });
  return archivo;
}

function elegir(etiqueta: string, opcion: string) {
  const select = screen.getByLabelText(etiqueta) as HTMLSelectElement;
  const encontrada = Array.from(select.options).find((o) => o.text === opcion);
  if (!encontrada) throw new Error(`No existe la opción "${opcion}" en "${etiqueta}"`);
  fireEvent.change(select, { target: { value: encontrada.value } });
}

const opciones = (etiqueta: string) =>
  Array.from((screen.getByLabelText(etiqueta) as HTMLSelectElement).options)
    .filter((o) => o.value)
    .map((o) => o.text);

const escribir = (etiqueta: string, valor: string) => fireEvent.change(screen.getByLabelText(etiqueta), { target: { value: valor } });

const subir = (etiqueta: string | RegExp, archivos: File[]) =>
  fireEvent.change(screen.getByLabelText(etiqueta), { target: { files: archivos } });

const enviar = () => fireEvent.click(screen.getByRole("button", { name: "Pedir cotización" }));

function completar({ imei = "35 693803-5643809" }: { imei?: string } = {}) {
  elegir("Modelo de tu iPhone", "iPhone 13");
  elegir("Almacenamiento", "128 GB");
  escribir("Condición de la batería (%)", "87");
  escribir("IMEI", imei);
  subir("Captura del historial de piezas y servicios", [imagen("historial.png", "image/png")]);
}

function renderFormulario({ equipoInicial = null }: { equipoInicial?: string | null } = {}) {
  const onCreada = vi.fn();
  const obtenerToken = vi.fn(() => Promise.resolve("token-ana"));
  const vista = render(
    <FormularioCanje modelos={modelos} equipoInicial={equipoInicial} obtenerToken={obtenerToken} onCreada={onCreada} />,
  );
  return { ...vista, onCreada };
}

/** El formulario pide el catálogo al montarse: se espera a que llegue. */
async function renderCargado(opciones: { equipoInicial?: string | null } = {}) {
  const resultado = renderFormulario(opciones);
  await screen.findByRole("option", { name: "iPhone 15 Pro 256 GB Natural" });
  return resultado;
}

const campoDe = (control: HTMLElement) => control.closest(".cat-campo") as HTMLElement;

const urlOriginal = { crear: URL.createObjectURL, revocar: URL.revokeObjectURL };

beforeEach(() => {
  let n = 0;
  URL.createObjectURL = vi.fn(() => `blob:miniatura-${++n}`);
  URL.revokeObjectURL = vi.fn();
});

afterEach(() => {
  cleanup();
  URL.createObjectURL = urlOriginal.crear;
  URL.revokeObjectURL = urlOriginal.revocar;
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

describe("FormularioCanje", () => {
  it("el aviso de las fotos está siempre visible, junto a las fotos", async () => {
    stubServidor();
    await renderCargado();

    const aviso = screen.getByText(AVISO_FOTOS);
    expect(aviso).toBeVisible();
    expect(aviso).toHaveAttribute("role", "note");
    expect(campoDe(screen.getByLabelText("Fotos del equipo (opcional)"))).toContainElement(aviso);
  });

  it("el almacenamiento ofrece solo las capacidades del modelo", async () => {
    stubServidor();
    await renderCargado();

    expect(screen.getByLabelText("Almacenamiento")).toBeDisabled();
    expect(opciones("Modelo de tu iPhone")).toEqual(["iPhone 17 Pro Max", "iPhone 13", "iPhone X"]);

    elegir("Modelo de tu iPhone", "iPhone 17 Pro Max");
    expect(screen.getByLabelText("Almacenamiento")).toBeEnabled();
    expect(opciones("Almacenamiento")).toEqual(["256 GB", "512 GB", "1 TB", "2 TB"]);

    elegir("Almacenamiento", "2 TB");
    elegir("Modelo de tu iPhone", "iPhone X");
    expect(screen.getByLabelText("Almacenamiento")).toHaveValue("");

    elegir("Almacenamiento", "256 GB");
    elegir("Modelo de tu iPhone", "iPhone 13");
    expect(screen.getByLabelText("Almacenamiento")).toHaveValue("256 GB");
  });

  it("cada instrucción va debajo de su campo como un camino numerado", async () => {
    stubServidor();
    await renderCargado();

    const bateria = within(campoDe(screen.getByLabelText("Condición de la batería (%)")));
    expect(bateria.getAllByRole("listitem").map((li) => li.textContent)).toEqual([
      "Ajustes",
      "Batería",
      "Estado y carga",
      "Capacidad máxima",
    ]);

    const imei = campoDe(screen.getByLabelText("IMEI"));
    expect(imei).toHaveTextContent("*#06#");
    expect(within(imei).getAllByRole("listitem").map((li) => li.textContent)).toEqual([
      "Ajustes",
      "General",
      "Información",
      "IMEI",
    ]);

    const captura = campoDe(screen.getByLabelText("Captura del historial de piezas y servicios"));
    expect(within(captura).getAllByRole("listitem").map((li) => li.textContent)).toEqual([
      "Ajustes",
      "General",
      "Información",
      "Historial de piezas y servicios",
    ]);
    expect(captura).toHaveTextContent("Sacale una captura de pantalla y subila acá.");
  });

  it("un IMEI con el dígito verificador mal no se envía", async () => {
    const fetchMock = stubServidor();
    await renderCargado();
    completar({ imei: "356938035643808" });

    enviar();

    const campo = screen.getByLabelText("IMEI");
    expect(await within(campoDe(campo)).findByText(MENSAJE_IMEI)).toBeInTheDocument();
    expect(campo).toHaveAttribute("aria-invalid", "true");
    expect(campo).toHaveFocus();
    expect(llamadasA(fetchMock, RUTA_CREAR)).toHaveLength(0);
  });

  it("valida todos los campos a la vez y enfoca el primero con error", async () => {
    const fetchMock = stubServidor();
    await renderCargado();

    enviar();

    expect(await screen.findByText("Elegí el modelo de tu iPhone.")).toBeInTheDocument();
    expect(screen.getByText("Elegí el almacenamiento de tu iPhone.")).toBeInTheDocument();
    expect(screen.getByText("Escribí el porcentaje de batería, de 0 a 100.")).toBeInTheDocument();
    expect(screen.getByText(MENSAJE_IMEI)).toBeInTheDocument();
    expect(screen.getByText(MENSAJE_CAPTURA)).toBeInTheDocument();
    expect(screen.getByLabelText("Modelo de tu iPhone")).toHaveFocus();
    expect(llamadasA(fetchMock, RUTA_CREAR)).toHaveLength(0);

    escribir("Condición de la batería (%)", "101");
    enviar();
    expect(screen.getByText("Escribí el porcentaje de batería, de 0 a 100.")).toBeInTheDocument();
  });

  it('la captura es obligatoria salvo con "No me aparece esa sección"', async () => {
    const fetchMock = stubServidor();
    const { onCreada } = await renderCargado();
    elegir("Modelo de tu iPhone", "iPhone 13");
    elegir("Almacenamiento", "128 GB");
    escribir("Condición de la batería (%)", "87");
    escribir("IMEI", "356938035643809");

    enviar();
    const captura = screen.getByLabelText("Captura del historial de piezas y servicios");
    expect(await within(campoDe(captura)).findByText(MENSAJE_CAPTURA)).toBeInTheDocument();
    expect(captura).toHaveFocus();
    expect(llamadasA(fetchMock, RUTA_CREAR)).toHaveLength(0);

    fireEvent.click(screen.getByRole("checkbox", { name: "No me aparece esa sección" }));
    expect(screen.getByLabelText("Captura del historial de piezas y servicios (opcional)")).toBeInTheDocument();
    expect(screen.queryByText(MENSAJE_CAPTURA)).not.toBeInTheDocument();

    enviar();
    await waitFor(() => expect(onCreada).toHaveBeenCalled());
    const cuerpo = llamadasA(fetchMock, RUTA_CREAR)[0][1]!.body as FormData;
    expect(cuerpo.get("sinHistorialDePiezas")).toBe("true");
    expect(cuerpo.has("captura")).toBe(false);
  });

  it("no deja elegir una HEIC, una imagen de más de 10 MB ni más de 6 fotos", async () => {
    stubServidor();
    await renderCargado();

    subir("Captura del historial de piezas y servicios", [imagen("historial.heic", "image/heic")]);
    const captura = campoDe(screen.getByLabelText("Captura del historial de piezas y servicios"));
    expect(within(captura).getByText("Las imágenes tienen que ser JPG, PNG o WebP.")).toBeInTheDocument();
    expect(within(captura).queryByRole("img")).not.toBeInTheDocument();

    subir("Captura del historial de piezas y servicios", [imagenPesada("historial.jpg")]);
    expect(within(captura).getByText("Cada imagen puede pesar hasta 10 MB.")).toBeInTheDocument();

    subir("Fotos del equipo (opcional)", [imagen("frente.heic", "image/heic")]);
    const fotos = campoDe(screen.getByLabelText("Fotos del equipo (opcional)"));
    expect(within(fotos).getByText("Las imágenes tienen que ser JPG, PNG o WebP.")).toBeInTheDocument();
    expect(within(fotos).queryByRole("button", { name: "Quitar foto 1" })).not.toBeInTheDocument();

    subir(
      "Fotos del equipo (opcional)",
      Array.from({ length: 7 }, (_, i) => imagen(`foto-${i + 1}.jpg`)),
    );
    expect(within(fotos).getByText("Podés subir hasta 6 fotos.")).toBeInTheDocument();
    expect(within(fotos).getAllByRole("button", { name: /^Quitar foto \d$/ })).toHaveLength(6);
  });

  it("muestra cada foto elegida con su botón para quitarla", async () => {
    stubServidor();
    await renderCargado();

    subir("Fotos del equipo (opcional)", [imagen("frente.jpg"), imagen("dorso.jpg"), imagen("costado.jpg")]);
    const fotos = within(campoDe(screen.getByLabelText("Fotos del equipo (opcional)")));
    expect(fotos.getAllByRole("img")).toHaveLength(3);

    fireEvent.click(fotos.getByRole("button", { name: "Quitar foto 2" }));
    expect(fotos.getAllByRole("img")).toHaveLength(2);
    expect(fotos.queryByRole("button", { name: "Quitar foto 3" })).not.toBeInTheDocument();
  });

  it("envía la solicitud y avisa con la solicitud creada", async () => {
    const fetchMock = stubServidor();
    const { onCreada } = await renderCargado();
    completar();
    subir("Fotos del equipo (opcional)", [imagen("frente.jpg"), imagen("dorso.jpg")]);
    escribir("Comentario (opcional)", "Tiene la pantalla cambiada");
    expect(screen.getByText("26/500")).toBeInTheDocument();

    enviar();

    await waitFor(() => expect(onCreada).toHaveBeenCalledWith(canjeCreado));
    const [, init] = llamadasA(fetchMock, RUTA_CREAR)[0];
    expect(init!.headers).toEqual({ Authorization: "Bearer token-ana" });
    const cuerpo = init!.body as FormData;
    expect(cuerpo.get("modelo")).toBe("iphone_13");
    expect(cuerpo.get("almacenamiento")).toBe("128 GB");
    expect(cuerpo.get("porcentajeBateria")).toBe("87");
    expect(cuerpo.get("imei")).toBe("356938035643809");
    expect(cuerpo.get("sinHistorialDePiezas")).toBe("false");
    expect((cuerpo.get("captura") as File).name).toBe("historial.png");
    expect(cuerpo.getAll("fotos")).toHaveLength(2);
    expect(cuerpo.get("comentario")).toBe("Tiene la pantalla cambiada");
    expect(cuerpo.has("celularInteresId")).toBe(false);
  });

  it("un 400 imagen_muy_grande con campo fotos marca las fotos y conserva el IMEI escrito", async () => {
    stubServidor({ [RUTA_CREAR]: () => problema(400, "imagen_muy_grande", { campo: "fotos" }) });
    const { onCreada } = await renderCargado();
    completar();
    subir("Fotos del equipo (opcional)", [imagen("frente.jpg")]);

    enviar();

    const fotos = campoDe(screen.getByLabelText("Fotos del equipo (opcional)"));
    expect(await within(fotos).findByText("Cada imagen puede pesar hasta 10 MB.")).toBeInTheDocument();
    expect(screen.getByLabelText("Fotos del equipo (opcional)")).toHaveAttribute("aria-invalid", "true");
    expect(screen.getByLabelText("IMEI")).toHaveValue("35 693803-5643809");
    expect(screen.getByLabelText("Condición de la batería (%)")).toHaveValue(87);
    expect(onCreada).not.toHaveBeenCalled();
  });

  it("los errores del backend con código van a su campo", async () => {
    stubServidor({ [RUTA_CREAR]: () => problema(400, "imei_invalido") });
    await renderCargado();
    completar();

    enviar();

    expect(await within(campoDe(screen.getByLabelText("IMEI"))).findByText(MENSAJE_IMEI)).toBeInTheDocument();
  });

  it('celular_no_disponible deja "Todavía no elegí", lo explica y recarga la lista', async () => {
    const fetchMock = stubServidor({ [RUTA_CREAR]: () => problema(400, "celular_no_disponible") });
    await renderCargado({ equipoInicial: "c1" });
    completar();

    enviar();

    const interes = screen.getByLabelText("iPhone que te interesa (opcional)");
    expect(
      await within(campoDe(interes)).findByText('Ese iPhone ya no está a la venta. Elegí otro o dejalo en "Todavía no elegí".'),
    ).toBeInTheDocument();
    expect(interes).toHaveValue("");
    expect(within(interes).getByRole("option", { selected: true })).toHaveTextContent("Todavía no elegí");
    await waitFor(() => expect(llamadasA(fetchMock, RUTA_CATALOGO)).toHaveLength(2));
    expect(screen.getByLabelText("IMEI")).toHaveValue("35 693803-5643809");
  });

  it("perfil incompleto o 3 abiertas muestran el aviso sin borrar lo escrito", async () => {
    stubServidor({ [RUTA_CREAR]: () => problema(409, "perfil_incompleto", { campos: ["telefono"] }) });
    await renderCargado();
    completar();

    enviar();

    expect(await screen.findByText("Para pedir la cotización necesitamos tu nombre y tu teléfono.")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Completar mis datos" })).toHaveAttribute("href", "/mi-cuenta?pestana=datos");
    expect(screen.getByLabelText("IMEI")).toHaveValue("35 693803-5643809");

    stubServidor({ [RUTA_CREAR]: () => problema(409, "demasiadas_solicitudes") });
    enviar();

    expect(
      await screen.findByText("Ya tenés 3 solicitudes de canje abiertas. Esperá nuestra oferta o cancelá alguna."),
    ).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Ver mis canjes" })).toHaveAttribute("href", "/mi-cuenta?pestana=canjes");
  });

  it("el tope por día muestra lo que dice el servidor, no cuántos minutos esperar", async () => {
    const title = "Ya mandaste 6 solicitudes hoy. Escribinos por WhatsApp.";
    stubServidor({ [RUTA_CREAR]: () => problema(429, "demasiadas_solicitudes_hoy", { title, reintentarEnSegundos: 80000 }) });
    await renderCargado();
    completar();

    enviar();
    expect(await screen.findByText(title)).toBeInTheDocument();
    expect(screen.queryByText(/Probá de nuevo en/)).not.toBeInTheDocument();
  });

  it("si es demasiado grande lo dice, en vez de culpar a la conexión", async () => {
    stubServidor({ [RUTA_CREAR]: () => problema(413, "cuerpo_muy_grande", { title: "Lo que mandaste es demasiado grande." }) });
    await renderCargado();
    completar();

    enviar();
    expect(await screen.findByText("Lo que mandaste es demasiado grande.")).toBeInTheDocument();
  });

  it("un 429 explica el límite y otro error pide reintentar", async () => {
    stubServidor({ [RUTA_CREAR]: () => problema(429, "demasiadas_consultas", { reintentarEnSegundos: 90 }) });
    await renderCargado();
    completar();

    enviar();
    expect(await screen.findByText("Hiciste demasiadas consultas. Probá de nuevo en 2 minutos.")).toBeInTheDocument();

    stubServidor({ [RUTA_CREAR]: () => Promise.reject(new TypeError("Failed to fetch")) });
    enviar();
    expect(
      await screen.findByText("No pudimos enviar la solicitud. Verificá tu conexión e intentá de nuevo."),
    ).toBeInTheDocument();
    expect(screen.getByLabelText("IMEI")).toHaveValue("35 693803-5643809");
  });

  it("el botón queda desactivado mientras envía (un solo pedido con doble clic)", async () => {
    let responder: (respuesta: Response) => void = () => undefined;
    const fetchMock = stubServidor({ [RUTA_CREAR]: () => new Promise<Response>((r) => (responder = r)) });
    const { onCreada } = await renderCargado();
    completar();

    enviar();
    const boton = await screen.findByRole("button", { name: "Enviando…" });
    expect(boton).toBeDisabled();
    fireEvent.click(boton);
    fireEvent.submit(boton.closest("form")!);
    await waitFor(() => expect(llamadasA(fetchMock, RUTA_CREAR)).toHaveLength(1));

    await act(async () => responder(json(canjeCreado, 201)));
    await waitFor(() => expect(onCreada).toHaveBeenCalledTimes(1));
    expect(llamadasA(fetchMock, RUTA_CREAR)).toHaveLength(1);
  });

  it("sin conexión el botón queda desactivado con el motivo", async () => {
    stubServidor();
    render(
      <ConexionContext.Provider value="sin-internet">
        <FormularioCanje modelos={modelos} equipoInicial={null} obtenerToken={() => Promise.resolve("t")} onCreada={vi.fn()} />
      </ConexionContext.Provider>,
    );

    const boton = screen.getByRole("button", { name: "Pedir cotización" });
    expect(boton).toBeDisabled();
    expect(boton).toHaveAttribute("title", MOTIVO_SIN_CONEXION);
    await screen.findByRole("option", { name: "iPhone 15 Pro 256 GB Natural" });
  });

  it("arranca con el iPhone de la ficha elegido y lista solo iPhones disponibles", async () => {
    const fetchMock = stubServidor();
    await renderCargado({ equipoInicial: "c1" });

    const interes = screen.getByLabelText("iPhone que te interesa (opcional)");
    expect(interes).toHaveValue("c1");
    expect(within(interes).getAllByRole("option").map((o) => o.textContent)).toEqual([
      "Todavía no elegí",
      "iPhone 15 Pro 256 GB Natural",
      "iPhone 12 64 GB",
    ]);

    completar();
    enviar();
    await waitFor(() => expect(llamadasA(fetchMock, RUTA_CREAR)).toHaveLength(1));
    expect((llamadasA(fetchMock, RUTA_CREAR)[0][1]!.body as FormData).get("celularInteresId")).toBe("c1");
  });

  it("un equipo de la ficha que ya no está disponible arranca en \"Todavía no elegí\"", async () => {
    stubServidor();
    await renderCargado({ equipoInicial: "c2" });

    expect(screen.getByLabelText("iPhone que te interesa (opcional)")).toHaveValue("");
  });

  it('si el catálogo falla queda solo "Todavía no elegí"', async () => {
    const fetchMock = stubServidor({ [RUTA_CATALOGO]: () => json({}, 500) });
    renderFormulario({ equipoInicial: "c1" });

    await waitFor(() => expect(llamadasA(fetchMock, RUTA_CATALOGO).length).toBeGreaterThan(0));
    const interes = screen.getByLabelText("iPhone que te interesa (opcional)");
    expect(within(interes).getAllByRole("option").map((o) => o.textContent)).toEqual(["Todavía no elegí"]);
    expect(interes).toHaveValue("");
  });
});
