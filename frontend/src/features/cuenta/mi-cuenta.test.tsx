import { act, cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { API_BASE_URL } from "@/lib/api/config";
import { MENSAJE_CODIGO_INVALIDO, type PortalData, type ReparacionPortal } from "@/features/portal/api";
import { MENSAJE_FOTO_INVALIDA, MENSAJE_FOTO_MUY_GRANDE, type PerfilDto } from "./api";

const mocks = vi.hoisted(() => ({
  replace: vi.fn(),
  signOut: vi.fn(),
  query: "",
  sesion: { estado: "cargando" as string, sesion: null as unknown, recargar: (() => undefined) as () => void },
  // Mismo objeto en cada render, como el `user` de Firebase.
  user: {
    email: "ana@gmail.com",
    displayName: "Ana",
    getIdToken: () => Promise.resolve("token-ana"),
  },
}));

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: mocks.replace }),
  useSearchParams: () => new URLSearchParams(mocks.query),
  usePathname: () => "/mi-cuenta",
}));
vi.mock("@/features/auth/use-sesion", () => ({
  useSesion: () => mocks.sesion,
}));
vi.mock("@/features/auth/auth-provider", () => ({
  useAuth: () => ({ user: mocks.user, signOut: mocks.signOut }),
}));

import { MiCuenta } from "./mi-cuenta";

const perfilBase: PerfilDto = {
  email: "ana@gmail.com",
  nombre: "Ana",
  apellido: "Gómez",
  telefono: "3498 456789",
  localidad: "San Justo",
  provincia: "santa_fe",
  provinciaNombre: "Santa Fe",
  tieneFoto: false,
  fotoVersion: null,
  vinculada: false,
  clienteNombre: null,
};

const provincias = [
  { codigo: "buenos_aires", nombre: "Buenos Aires" },
  { codigo: "cordoba", nombre: "Córdoba" },
  { codigo: "santa_fe", nombre: "Santa Fe" },
];

const reparacion: ReparacionPortal = {
  numero: 101,
  estado: "esperando_aprobacion",
  activa: true,
  equipo: { marca: "Apple", modelo: "iPhone 13", almacenamiento: null, color: null, imeiUltimosDigitos: null },
  problemaInformado: "No carga",
  tiposReparacion: ["bateria"],
  otroTipoDescripcion: null,
  fechaEstimadaEntrega: null,
  ingresoEn: "2026-11-10T15:00:00Z",
  entregadoEn: null,
  presupuesto: {
    numero: 2,
    items: [{ descripcion: "Batería", tipo: "repuesto", monto: 50000 }],
    total: 50000,
    estado: "pendiente",
    respondidoEn: null,
  },
};

const portal: PortalData = { nombre: "Ana", apellido: "Gómez", equipos: [reparacion.equipo], reparaciones: [reparacion] };

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });
// Sin Blob de jsdom en el cuerpo: el Response de Node no lo sabe leer.
const imagen = () => new Response("png", { headers: { "Content-Type": "image/png" } });
const problema = (status: number, codigo: string, extra: Record<string, unknown> = {}) =>
  json({ status, codigo, ...extra }, status);

type Manejador = (init?: RequestInit) => Response | Promise<Response>;

/** fetch falso por método y ruta ("GET /api/v1/mi-cuenta/perfil"); lo no previsto responde 500. */
function stubServidor(rutas: Record<string, Manejador>) {
  const fetchMock = vi.fn(async (url: string, init?: RequestInit) => {
    const clave = `${init?.method ?? "GET"} ${url.replace(API_BASE_URL, "")}`;
    const manejador = rutas[clave];
    return manejador ? manejador(init) : json({ title: "sin stub" }, 500);
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

function llamadasA(fetchMock: ReturnType<typeof stubServidor>, metodo: string, ruta: string) {
  return fetchMock.mock.calls.filter(
    ([url, init]) => (init?.method ?? "GET") === metodo && url === `${API_BASE_URL}${ruta}`,
  );
}

function rutasCliente(perfil: PerfilDto, extra: Record<string, Manejador> = {}): Record<string, Manejador> {
  return {
    "GET /api/v1/mi-cuenta/perfil": () => json(perfil),
    "GET /api/v1/mi-cuenta/provincias": () => json(provincias),
    ...extra,
  };
}

function comoCliente() {
  mocks.sesion = {
    estado: "cliente",
    sesion: { tipo: "cliente", email: "ana@gmail.com", nombre: "Ana" },
    recargar: vi.fn(),
  };
}

async function renderCargado() {
  const vista = render(<MiCuenta />);
  await screen.findByRole("tablist", { name: "Tu cuenta" });
  return vista;
}

function pestana(nombre: string) {
  return screen.getByRole("tab", { name: nombre });
}

const crearObjectURL = vi.fn(() => "blob:foto-1");
const revocarObjectURL = vi.fn();
const urlOriginal = { crear: URL.createObjectURL, revocar: URL.revokeObjectURL };

beforeEach(() => {
  mocks.sesion = { estado: "cargando", sesion: null, recargar: vi.fn() };
  mocks.query = "";
  mocks.signOut.mockResolvedValue(undefined);
  URL.createObjectURL = crearObjectURL;
  URL.revokeObjectURL = revocarObjectURL;
});

afterEach(() => {
  cleanup();
  vi.clearAllMocks();
  vi.unstubAllGlobals();
  URL.createObjectURL = urlOriginal.crear;
  URL.revokeObjectURL = urlOriginal.revocar;
});

describe("MiCuenta: sesión", () => {
  it("mientras carga no muestra datos ni pestañas", () => {
    const fetchMock = stubServidor({});
    render(<MiCuenta />);

    expect(screen.getByRole("status")).toHaveTextContent("Cargando tu cuenta");
    expect(screen.queryByRole("tablist")).not.toBeInTheDocument();
    expect(mocks.replace).not.toHaveBeenCalled();
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("sin sesión redirige al ingreso", async () => {
    stubServidor({});
    mocks.sesion = { estado: "sin-sesion", sesion: null, recargar: vi.fn() };
    render(<MiCuenta />);

    await waitFor(() => expect(mocks.replace).toHaveBeenCalledWith("/ingresar?volver=%2Fmi-cuenta"));
    expect(screen.queryByRole("tablist")).not.toBeInTheDocument();
  });

  it("si el servidor no confirma la sesión, muestra el aviso sin redirigir", () => {
    stubServidor({});
    mocks.sesion = { estado: "error", sesion: null, recargar: vi.fn() };
    render(<MiCuenta />);

    expect(screen.getByRole("alert")).toHaveTextContent("No pudimos verificar tu cuenta");
    expect(mocks.replace).not.toHaveBeenCalled();
  });

  it("el personal sin cuenta de cliente ve el saludo y el acceso al panel", async () => {
    stubServidor({ "GET /api/v1/mi-cuenta/perfil": () => problema(404, "cuenta_inexistente") });
    mocks.sesion = {
      estado: "personal",
      sesion: { tipo: "personal", nombre: "Gustavo", rol: "Administrador", permisos: [] },
      recargar: vi.fn(),
    };
    render(<MiCuenta />);

    expect(await screen.findByRole("heading", { level: 1, name: "Hola, Gustavo" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Ir al panel" })).toHaveAttribute("href", "/panel");
    expect(screen.getByText("ana@gmail.com")).toBeInTheDocument();
    expect(screen.queryByRole("tablist")).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /Cambiar foto/ })).not.toBeInTheDocument();
  });

  it("el cliente no ve el acceso al panel; cerrar sesión vuelve al catálogo", async () => {
    stubServidor(rutasCliente(perfilBase));
    comoCliente();
    await renderCargado();

    expect(screen.queryByRole("link", { name: "Ir al panel" })).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Cerrar sesión" }));

    await waitFor(() => expect(mocks.signOut).toHaveBeenCalled());
    await waitFor(() => expect(mocks.replace).toHaveBeenCalledWith("/"));
  });

  it("si el perfil no carga, avisa y deja reintentar", async () => {
    let intentos = 0;
    stubServidor({
      "GET /api/v1/mi-cuenta/perfil": () => (++intentos === 1 ? json({}, 503) : json(perfilBase)),
      "GET /api/v1/mi-cuenta/provincias": () => json(provincias),
    });
    comoCliente();
    render(<MiCuenta />);

    expect(await screen.findByRole("alert")).toHaveTextContent("No pudimos cargar tu cuenta");
    fireEvent.click(screen.getByRole("button", { name: "Reintentar" }));
    expect(await screen.findByRole("tablist", { name: "Tu cuenta" })).toBeInTheDocument();
  });
});

describe("MiCuenta: cabecera de identidad", () => {
  it("sin foto muestra las iniciales, el saludo y la ubicación, sin pedir la foto", async () => {
    const fetchMock = stubServidor(rutasCliente(perfilBase));
    comoCliente();
    const { container } = await renderCargado();

    expect(screen.getByRole("heading", { level: 1, name: "Hola, Ana" })).toBeInTheDocument();
    expect(screen.getByText("Cuenta de cliente · San Justo, Santa Fe")).toBeInTheDocument();
    expect(container.querySelector(".cuenta-avatar-iniciales")).toHaveTextContent("AG");
    expect(screen.queryByRole("img")).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Quitar foto" })).not.toBeInTheDocument();
    expect(llamadasA(fetchMock, "GET", "/api/v1/mi-cuenta/foto")).toHaveLength(0);
  });

  it("sin localidad ni provincia la línea dice solo «Cuenta de cliente»", async () => {
    stubServidor(rutasCliente({ ...perfilBase, localidad: null, provincia: null, provinciaNombre: null }));
    comoCliente();
    await renderCargado();

    expect(screen.getByText("Cuenta de cliente")).toBeInTheDocument();
  });

  it("con foto la pide con el token, la muestra como blob y la revoca al desmontar", async () => {
    const fetchMock = stubServidor(
      rutasCliente(
        { ...perfilBase, tieneFoto: true, fotoVersion: 638000 },
        { "GET /api/v1/mi-cuenta/foto": () => imagen() },
      ),
    );
    comoCliente();
    const { unmount } = await renderCargado();

    const foto = await screen.findByRole("img", { name: "Tu foto de perfil" });
    expect(foto).toHaveAttribute("src", "blob:foto-1");
    const [, init] = llamadasA(fetchMock, "GET", "/api/v1/mi-cuenta/foto")[0];
    expect((init?.headers as Record<string, string>).Authorization).toBe("Bearer token-ana");
    expect(screen.getByRole("button", { name: "Quitar foto" })).toBeInTheDocument();

    unmount();
    expect(revocarObjectURL).toHaveBeenCalledWith("blob:foto-1");
  });

  it("rechaza en el navegador una foto muy pesada o de otro formato, sin subirla", async () => {
    const fetchMock = stubServidor(rutasCliente(perfilBase));
    comoCliente();
    const { container } = await renderCargado();
    const entrada = container.querySelector<HTMLInputElement>('input[type="file"]')!;
    expect(entrada).toHaveAttribute("accept", "image/jpeg,image/png,image/webp");

    const pesada = new File(["x"], "foto.jpg", { type: "image/jpeg" });
    Object.defineProperty(pesada, "size", { value: 5 * 1024 * 1024 + 1 });
    fireEvent.change(entrada, { target: { files: [pesada] } });
    expect(await screen.findByRole("alert")).toHaveTextContent(MENSAJE_FOTO_MUY_GRANDE);

    fireEvent.change(entrada, { target: { files: [new File(["x"], "foto.gif", { type: "image/gif" })] } });
    expect(await screen.findByRole("alert")).toHaveTextContent(MENSAJE_FOTO_INVALIDA);

    expect(llamadasA(fetchMock, "PUT", "/api/v1/mi-cuenta/foto")).toHaveLength(0);
  });

  it("sube la foto en multipart, muestra «Subiendo…» y después la nueva foto", async () => {
    let terminar: (r: Response) => void = () => undefined;
    const fetchMock = stubServidor(
      rutasCliente(perfilBase, {
        "PUT /api/v1/mi-cuenta/foto": () => new Promise<Response>((resolve) => (terminar = resolve)),
        "GET /api/v1/mi-cuenta/foto": () => imagen(),
      }),
    );
    comoCliente();
    const { container } = await renderCargado();
    const archivo = new File(["x"], "yo.png", { type: "image/png" });

    fireEvent.change(container.querySelector('input[type="file"]')!, { target: { files: [archivo] } });

    expect(await screen.findByText("Subiendo…")).toBeInTheDocument();
    expect(container.querySelector(".cuenta-avatar")).toHaveAttribute("data-subiendo", "true");
    expect(screen.getByRole("button", { name: /Cambiar foto/ })).toBeDisabled();
    const [, init] = llamadasA(fetchMock, "PUT", "/api/v1/mi-cuenta/foto")[0];
    expect((init?.body as FormData).get("archivo")).toBe(archivo);

    await act(async () => terminar(json({ ...perfilBase, tieneFoto: true, fotoVersion: 1 })));

    expect(await screen.findByRole("img", { name: "Tu foto de perfil" })).toHaveAttribute("src", "blob:foto-1");
    expect(screen.queryByText("Subiendo…")).not.toBeInTheDocument();
  });

  it("muestra el error del servidor al subir", async () => {
    stubServidor(
      rutasCliente(perfilBase, {
        "PUT /api/v1/mi-cuenta/foto": () => problema(400, "foto_invalida", { title: "El archivo no es una imagen." }),
      }),
    );
    comoCliente();
    const { container } = await renderCargado();

    fireEvent.change(container.querySelector('input[type="file"]')!, {
      target: { files: [new File(["x"], "yo.png", { type: "image/png" })] },
    });

    expect(await screen.findByRole("alert")).toHaveTextContent("El archivo no es una imagen.");
  });

  it("quitar la foto vuelve a las iniciales", async () => {
    const fetchMock = stubServidor(
      rutasCliente(
        { ...perfilBase, tieneFoto: true, fotoVersion: 5 },
        {
          "GET /api/v1/mi-cuenta/foto": () => imagen(),
          "DELETE /api/v1/mi-cuenta/foto": () => json(perfilBase),
        },
      ),
    );
    comoCliente();
    await renderCargado();
    await screen.findByRole("img", { name: "Tu foto de perfil" });

    fireEvent.click(screen.getByRole("button", { name: "Quitar foto" }));

    // Con la suite entera corriendo en paralelo, quitar la foto y liberar el blob puede tardar más de 1 s:
    // se esperan las dos cosas juntas y con margen (antes fallaba de vez en cuando).
    await waitFor(
      () => {
        expect(screen.queryByRole("img")).not.toBeInTheDocument();
        expect(revocarObjectURL).toHaveBeenCalledWith("blob:foto-1");
      },
      { timeout: 4000 },
    );
    expect(llamadasA(fetchMock, "DELETE", "/api/v1/mi-cuenta/foto")).toHaveLength(1);
  });
});

describe("MiCuenta: pestañas", () => {
  it("arranca en Reparaciones y cambia con clic y con las flechas", async () => {
    stubServidor(rutasCliente(perfilBase));
    comoCliente();
    await renderCargado();

    expect(pestana("Reparaciones")).toHaveAttribute("aria-selected", "true");
    expect(pestana("Reparaciones")).toHaveAttribute("tabindex", "0");
    expect(pestana("Compras")).toHaveAttribute("tabindex", "-1");
    expect(screen.getByRole("tabpanel")).toHaveAccessibleName("Reparaciones");

    fireEvent.click(pestana("Compras"));
    expect(pestana("Compras")).toHaveAttribute("aria-selected", "true");
    expect(screen.getByRole("tabpanel")).toHaveAccessibleName("Compras");

    fireEvent.keyDown(pestana("Compras"), { key: "ArrowRight" });
    expect(pestana("Canjes")).toHaveAttribute("aria-selected", "true");
    expect(pestana("Canjes")).toHaveFocus();

    fireEvent.keyDown(pestana("Canjes"), { key: "ArrowRight" });
    expect(pestana("Mis datos")).toHaveAttribute("aria-selected", "true");
    expect(pestana("Mis datos")).toHaveFocus();

    fireEvent.keyDown(pestana("Mis datos"), { key: "ArrowRight" });
    expect(pestana("Reparaciones")).toHaveAttribute("aria-selected", "true");
    expect(pestana("Reparaciones")).toHaveFocus();

    fireEvent.keyDown(pestana("Reparaciones"), { key: "ArrowLeft" });
    expect(pestana("Mis datos")).toHaveAttribute("aria-selected", "true");

    fireEvent.keyDown(pestana("Mis datos"), { key: "Home" });
    expect(pestana("Reparaciones")).toHaveAttribute("aria-selected", "true");
    fireEvent.keyDown(pestana("Reparaciones"), { key: "End" });
    expect(pestana("Mis datos")).toHaveAttribute("aria-selected", "true");
  });

  it("abre Mis datos con ?pestana=datos", async () => {
    mocks.query = "pestana=datos";
    stubServidor(rutasCliente(perfilBase));
    comoCliente();
    await renderCargado();

    expect(pestana("Mis datos")).toHaveAttribute("aria-selected", "true");
    expect(screen.getByLabelText(/Apellido/)).toHaveValue("Gómez");
  });

  it("Compras muestra el estado vacío con el acceso a la tienda", async () => {
    mocks.query = "pestana=compras";
    stubServidor(
      rutasCliente(perfilBase, {
        "GET /api/v1/mi-cuenta/pedidos?page=1": () =>
          json({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 }),
      }),
    );
    comoCliente();
    await renderCargado();

    const panel = screen.getByRole("tabpanel", { name: "Compras" });
    expect(await within(panel).findByText("Todavía no hiciste compras.")).toBeInTheDocument();
    expect(within(panel).getByText("Cuando hagas un pedido en la tienda, lo vas a ver acá.")).toBeInTheDocument();
    expect(within(panel).getByRole("link", { name: "Ver accesorios" })).toHaveAttribute("href", "/tienda");
  });

  it("las compras se piden recién al abrir la pestaña", async () => {
    const fetchMock = stubServidor(
      rutasCliente(perfilBase, {
        "GET /api/v1/mi-cuenta/pedidos?page=1": () =>
          json({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 }),
      }),
    );
    comoCliente();
    await renderCargado();

    expect(llamadasA(fetchMock, "GET", "/api/v1/mi-cuenta/pedidos?page=1")).toHaveLength(0);
    fireEvent.click(screen.getByRole("tab", { name: "Compras" }));
    expect(await screen.findByText("Todavía no hiciste compras.")).toBeInTheDocument();
    expect(llamadasA(fetchMock, "GET", "/api/v1/mi-cuenta/pedidos?page=1")).toHaveLength(1);
  });

  it("las pestañas van en orden: Reparaciones, Compras, Canjes y Mis datos", async () => {
    stubServidor(rutasCliente(perfilBase));
    comoCliente();
    await renderCargado();

    expect(screen.getAllByRole("tab").map((tab) => tab.textContent)).toEqual([
      "Reparaciones",
      "Compras",
      "Canjes",
      "Mis datos",
    ]);
  });

  it("?pestana=canjes abre la pestaña Canjes", async () => {
    mocks.query = "pestana=canjes";
    stubServidor(
      rutasCliente(perfilBase, {
        "GET /api/v1/mi-cuenta/canjes?page=1": () =>
          json({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 }),
      }),
    );
    comoCliente();
    await renderCargado();

    expect(pestana("Canjes")).toHaveAttribute("aria-selected", "true");
    const panel = screen.getByRole("tabpanel", { name: "Canjes" });
    expect(await within(panel).findByText("Todavía no pediste canjes.")).toBeInTheDocument();
    expect(within(panel).getByRole("link", { name: "Ver el Plan canje" })).toHaveAttribute("href", "/plan-canje");
  });

  it("los canjes se piden recién al abrir la pestaña", async () => {
    const fetchMock = stubServidor(
      rutasCliente(perfilBase, {
        "GET /api/v1/mi-cuenta/canjes?page=1": () =>
          json({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 }),
      }),
    );
    comoCliente();
    await renderCargado();

    expect(llamadasA(fetchMock, "GET", "/api/v1/mi-cuenta/canjes?page=1")).toHaveLength(0);
    fireEvent.click(pestana("Canjes"));
    expect(await screen.findByText("Todavía no pediste canjes.")).toBeInTheDocument();
    expect(llamadasA(fetchMock, "GET", "/api/v1/mi-cuenta/canjes?page=1")).toHaveLength(1);
  });

  it("sin apellido avisa que complete los datos y el botón abre Mis datos", async () => {
    stubServidor(rutasCliente({ ...perfilBase, apellido: null }));
    comoCliente();
    await renderCargado();

    expect(screen.getByText("Completá tus datos para que podamos ubicarte rápido.")).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Completar mis datos" }));

    expect(pestana("Mis datos")).toHaveAttribute("aria-selected", "true");
    expect(screen.getByRole("tabpanel")).toHaveAccessibleName("Mis datos");
  });

  it("con apellido no muestra el aviso", async () => {
    stubServidor(rutasCliente(perfilBase));
    comoCliente();
    await renderCargado();

    expect(screen.queryByText("Completá tus datos para que podamos ubicarte rápido.")).not.toBeInTheDocument();
  });
});

describe("MiCuenta: Mis datos", () => {
  beforeEach(() => {
    mocks.query = "pestana=datos";
  });

  it("carga las provincias del servidor y el email queda solo lectura", async () => {
    stubServidor(rutasCliente(perfilBase));
    comoCliente();
    await renderCargado();

    const provincia = screen.getByLabelText("Provincia");
    await waitFor(() => expect(within(provincia).getAllByRole("option")).toHaveLength(4));
    expect(within(provincia).getAllByRole("option")[0]).toHaveTextContent("Elegí tu provincia");
    expect(provincia).toHaveValue("santa_fe");
    expect(screen.getByLabelText("Email")).toHaveAttribute("readonly");
    expect(screen.getByLabelText("Email")).toHaveAccessibleDescription(
      "Lo cambiás desde tu cuenta de Google o de ingreso",
    );
    expect(screen.getByLabelText("Teléfono (WhatsApp)")).toHaveValue("3498 456789");
  });

  it("guardar está deshabilitado sin cambios; al guardar envía los datos y confirma", async () => {
    const fetchMock = stubServidor(
      rutasCliente(perfilBase, {
        "PUT /api/v1/mi-cuenta/perfil": () =>
          json({ ...perfilBase, localidad: "Rosario", provincia: "santa_fe", provinciaNombre: "Santa Fe" }),
      }),
    );
    comoCliente();
    await renderCargado();
    const guardar = screen.getByRole("button", { name: "Guardar cambios" });
    expect(guardar).toBeDisabled();

    fireEvent.change(screen.getByLabelText("Localidad"), { target: { value: "  Rosario " } });
    expect(guardar).toBeEnabled();
    fireEvent.click(guardar);

    expect(await screen.findByText("Guardamos tus datos.")).toBeInTheDocument();
    const [, init] = llamadasA(fetchMock, "PUT", "/api/v1/mi-cuenta/perfil")[0];
    expect(JSON.parse(init?.body as string)).toEqual({
      nombre: "Ana",
      apellido: "Gómez",
      telefono: "3498 456789",
      localidad: "Rosario",
      provincia: "santa_fe",
    });
    expect(screen.getByRole("button", { name: "Guardar cambios" })).toBeDisabled();
    // La cabecera usa el perfil nuevo.
    expect(screen.getByText("Cuenta de cliente · Rosario, Santa Fe")).toBeInTheDocument();
  });

  it("muestra «Guardando…» mientras guarda", async () => {
    stubServidor(rutasCliente(perfilBase, { "PUT /api/v1/mi-cuenta/perfil": () => new Promise<Response>(() => undefined) }));
    comoCliente();
    await renderCargado();

    fireEvent.change(screen.getByLabelText(/Nombre/), { target: { value: "Ana María" } });
    fireEvent.click(screen.getByRole("button", { name: "Guardar cambios" }));

    expect(await screen.findByRole("button", { name: "Guardando…" })).toBeDisabled();
  });

  it("los obligatorios vacíos se avisan sin llamar al servidor", async () => {
    const fetchMock = stubServidor(rutasCliente(perfilBase));
    comoCliente();
    await renderCargado();

    fireEvent.change(screen.getByLabelText(/Nombre/), { target: { value: "  " } });
    fireEvent.click(screen.getByRole("button", { name: "Guardar cambios" }));

    const nombre = screen.getByLabelText(/Nombre/);
    expect(nombre).toHaveAttribute("aria-invalid", "true");
    expect(nombre).toHaveAccessibleDescription("Escribí tu nombre (hasta 60 caracteres).");
    expect(nombre).toHaveFocus();
    expect(llamadasA(fetchMock, "PUT", "/api/v1/mi-cuenta/perfil")).toHaveLength(0);
  });

  it.each([
    ["telefono_invalido", "Teléfono (WhatsApp)", "El teléfono no es válido."],
    ["apellido_invalido", /Apellido/, "El apellido no es válido."],
    ["localidad_invalida", "Localidad", "La localidad es demasiado larga."],
    ["provincia_invalida", "Provincia", "Esa provincia no existe."],
  ] as const)("el error %s del servidor queda junto a su campo", async (codigo, etiqueta, texto) => {
    stubServidor(rutasCliente(perfilBase, { "PUT /api/v1/mi-cuenta/perfil": () => problema(400, codigo, { title: texto }) }));
    comoCliente();
    await renderCargado();

    fireEvent.change(screen.getByLabelText("Localidad"), { target: { value: "Otra" } });
    fireEvent.click(screen.getByRole("button", { name: "Guardar cambios" }));

    await waitFor(() => expect(screen.getByLabelText(etiqueta)).toHaveAttribute("aria-invalid", "true"));
    expect(screen.getByLabelText(etiqueta)).toHaveAccessibleDescription(texto);
    expect(screen.queryByText("Guardamos tus datos.")).not.toBeInTheDocument();
  });

  it("sin texto del servidor usa el mensaje propio del código", async () => {
    stubServidor(rutasCliente(perfilBase, { "PUT /api/v1/mi-cuenta/perfil": () => problema(400, "telefono_invalido") }));
    comoCliente();
    await renderCargado();

    fireEvent.change(screen.getByLabelText("Teléfono (WhatsApp)"), { target: { value: "12" } });
    fireEvent.click(screen.getByRole("button", { name: "Guardar cambios" }));

    await waitFor(() =>
      expect(screen.getByLabelText("Teléfono (WhatsApp)")).toHaveAccessibleDescription(
        "Revisá el teléfono: tiene que tener al menos 8 números.",
      ),
    );
  });
});

describe("MiCuenta: Reparaciones", () => {
  it("sin vincular pide el código; al vincular muestra las reparaciones", async () => {
    const vinculado = { ...perfilBase, vinculada: true, clienteNombre: "Ana" };
    const fetchMock = stubServidor(
      rutasCliente(perfilBase, {
        "POST /api/v1/mi-cuenta/vincular": () => json(vinculado),
        "GET /api/v1/mi-cuenta/reparaciones": () => json(portal),
      }),
    );
    comoCliente();
    await renderCargado();

    expect(screen.getByRole("heading", { name: "Vinculá tus reparaciones" })).toBeInTheDocument();
    expect(
      screen.getByText(
        "Escribí una sola vez el código de seguimiento que te dimos en el local y vas a ver tus equipos acá, sin volver a buscarlo.",
      ),
    ).toBeInTheDocument();

    fireEvent.click(screen.getByRole("button", { name: "Vincular" }));
    expect(screen.getByRole("alert")).toHaveTextContent("Ingresá el código que te enviamos.");
    expect(llamadasA(fetchMock, "POST", "/api/v1/mi-cuenta/vincular")).toHaveLength(0);

    fireEvent.change(screen.getByLabelText("Código de seguimiento"), { target: { value: "  ABCD-1234  " } });
    fireEvent.click(screen.getByRole("button", { name: "Vincular" }));

    expect(await screen.findByRole("heading", { name: "Orden 101" })).toBeInTheDocument();
    expect(screen.getByText("Vinculada con la ficha de Ana")).toBeInTheDocument();
    const [, init] = llamadasA(fetchMock, "POST", "/api/v1/mi-cuenta/vincular")[0];
    expect(JSON.parse(init?.body as string)).toEqual({ codigo: "ABCD-1234" });
    // El portal reutilizado no repite el saludo: el único h1 es el de la cabecera.
    expect(screen.getAllByRole("heading", { level: 1 })).toHaveLength(1);
  });

  it("código inválido: muestra el texto del servidor (o el del portal si no viene)", async () => {
    let conTitulo = true;
    stubServidor(
      rutasCliente(perfilBase, {
        "POST /api/v1/mi-cuenta/vincular": () =>
          problema(404, "codigo_invalido", conTitulo ? { title: "Ese código no es válido." } : {}),
      }),
    );
    comoCliente();
    await renderCargado();

    fireEvent.change(screen.getByLabelText("Código de seguimiento"), { target: { value: "MAL" } });
    fireEvent.click(screen.getByRole("button", { name: "Vincular" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("Ese código no es válido.");
    expect(screen.getByLabelText("Código de seguimiento")).toHaveAttribute("aria-invalid", "true");

    conTitulo = false;
    fireEvent.click(screen.getByRole("button", { name: "Vincular" }));
    await waitFor(() => expect(screen.getByRole("alert")).toHaveTextContent(MENSAJE_CODIGO_INVALIDO));
  });

  it("demasiados intentos: dice cuánto esperar", async () => {
    stubServidor(
      rutasCliente(perfilBase, {
        "POST /api/v1/mi-cuenta/vincular": () =>
          problema(429, "demasiados_intentos", { title: "Too many", reintentarEnSegundos: 120 }),
      }),
    );
    comoCliente();
    await renderCargado();

    fireEvent.change(screen.getByLabelText("Código de seguimiento"), { target: { value: "ABCD" } });
    fireEvent.click(screen.getByRole("button", { name: "Vincular" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("Probá de nuevo en 2 minutos.");
  });

  it("código de otra cuenta: muestra el aviso del contrato", async () => {
    stubServidor(
      rutasCliente(perfilBase, { "POST /api/v1/mi-cuenta/vincular": () => problema(409, "cliente_ya_vinculado") }),
    );
    comoCliente();
    await renderCargado();

    fireEvent.change(screen.getByLabelText("Código de seguimiento"), { target: { value: "ABCD" } });
    fireEvent.click(screen.getByRole("button", { name: "Vincular" }));

    expect(await screen.findByRole("alert")).toHaveTextContent(
      "Ese código ya está vinculado a otra cuenta. Pedí ayuda en el local.",
    );
  });

  it("vinculada: reutiliza el portal y responde el presupuesto por Mi cuenta", async () => {
    const aprobado: PortalData = {
      ...portal,
      reparaciones: [
        {
          ...reparacion,
          estado: "aprobado",
          presupuesto: { ...reparacion.presupuesto!, estado: "aprobado", respondidoEn: "2026-11-12T10:00:00Z" },
        },
      ],
    };
    const fetchMock = stubServidor(
      rutasCliente(
        { ...perfilBase, vinculada: true, clienteNombre: "Ana" },
        {
          "GET /api/v1/mi-cuenta/reparaciones": () => json(portal),
          "POST /api/v1/mi-cuenta/presupuesto/respuesta": () => json(aprobado),
        },
      ),
    );
    comoCliente();
    await renderCargado();

    fireEvent.click(await screen.findByRole("button", { name: "Aceptar reparación" }));
    fireEvent.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Sí, aceptar" }));

    expect(await screen.findByText("¡Listo! Registramos tu aprobación del presupuesto.")).toBeInTheDocument();
    const [, init] = llamadasA(fetchMock, "POST", "/api/v1/mi-cuenta/presupuesto/respuesta")[0];
    expect(JSON.parse(init?.body as string)).toEqual({ numeroOrden: 101, versionPresupuesto: 2, aprobado: true });
    expect((init?.headers as Record<string, string>).Authorization).toBe("Bearer token-ana");
    expect(fetchMock.mock.calls.some(([url]) => url.includes("/api/v1/portal/"))).toBe(false);
  });

  it("desvincular pide confirmación accesible y vuelve al formulario del código", async () => {
    const fetchMock = stubServidor(
      rutasCliente(
        { ...perfilBase, vinculada: true, clienteNombre: "Ana" },
        {
          "GET /api/v1/mi-cuenta/reparaciones": () => json(portal),
          "DELETE /api/v1/mi-cuenta/vincular": () => json(perfilBase),
        },
      ),
    );
    comoCliente();
    await renderCargado();
    await screen.findByRole("heading", { name: "Orden 101" });

    fireEvent.click(screen.getByRole("button", { name: "Desvincular" }));
    let dialogo = screen.getByRole("dialog", { name: "¿Desvincular tus reparaciones de esta cuenta?" });
    expect(dialogo).toHaveAttribute("aria-modal", "true");
    expect(within(dialogo).getByRole("button", { name: "Sí, desvincular" })).toHaveFocus();

    fireEvent.keyDown(document, { key: "Escape" });
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    expect(llamadasA(fetchMock, "DELETE", "/api/v1/mi-cuenta/vincular")).toHaveLength(0);

    fireEvent.click(screen.getByRole("button", { name: "Desvincular" }));
    dialogo = screen.getByRole("dialog");
    fireEvent.click(within(dialogo).getByRole("button", { name: "Volver" }));
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();

    fireEvent.click(screen.getByRole("button", { name: "Desvincular" }));
    fireEvent.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Sí, desvincular" }));

    expect(await screen.findByRole("heading", { name: "Vinculá tus reparaciones" })).toBeInTheDocument();
    expect(llamadasA(fetchMock, "DELETE", "/api/v1/mi-cuenta/vincular")).toHaveLength(1);
  });

  it("si el servidor dice que ya no está vinculada, vuelve a leer el perfil", async () => {
    let perfil: PerfilDto = { ...perfilBase, vinculada: true, clienteNombre: "Ana" };
    stubServidor({
      "GET /api/v1/mi-cuenta/perfil": () => json(perfil),
      "GET /api/v1/mi-cuenta/provincias": () => json(provincias),
      "GET /api/v1/mi-cuenta/reparaciones": () => {
        perfil = perfilBase;
        return problema(404, "sin_vincular");
      },
    });
    comoCliente();
    await renderCargado();

    expect(await screen.findByRole("heading", { name: "Vinculá tus reparaciones" })).toBeInTheDocument();
  });
});
