import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { PerfilDto } from "@/features/cuenta/api";
import { equipoDeEjemplo } from "@/features/catalogo/ejemplos.test-utils";
import { API_BASE_URL } from "@/lib/api/config";
import type { Canje, CanjeResumen, EstadoDeCanje, ModeloDeIphone } from "./api";

const mocks = vi.hoisted(() => ({
  query: "",
  sesion: { estado: "cargando" as string, sesion: null as unknown, recargar: (() => undefined) as () => void },
  // Mismo objeto en cada render, como el `user` de Firebase.
  user: { email: "ana@gmail.com", displayName: "Ana", getIdToken: () => Promise.resolve("token-ana") },
}));

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: vi.fn(), push: vi.fn() }),
  useSearchParams: () => new URLSearchParams(mocks.query),
  usePathname: () => "/plan-canje",
}));
vi.mock("@/features/auth/use-sesion", () => ({
  useSesion: () => mocks.sesion,
}));
vi.mock("@/features/auth/auth-provider", () => ({
  useAuth: () => ({ user: mocks.user, signOut: vi.fn() }),
}));

import { PlanCanje } from "./plan-canje";

const perfil: PerfilDto = {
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

const modelos: ModeloDeIphone[] = [
  { codigo: "iphone_13", nombre: "iPhone 13", capacidades: ["128 GB", "256 GB", "512 GB"] },
  { codigo: "iphone_12", nombre: "iPhone 12", capacidades: ["64 GB", "128 GB", "256 GB"] },
];

function resumen(estado: EstadoDeCanje, n: number): CanjeResumen {
  return {
    id: `s${n}`,
    numero: `CAN-00000${n}`,
    estado,
    modelo: "iphone_12",
    modeloNombre: "iPhone 12",
    almacenamiento: "128 GB",
    creadaEn: "2026-12-19T15:00:00Z",
    ofertaVigente: null,
    plazoFinalizado: false,
  };
}

const pagina = (items: CanjeResumen[]) => ({ items, page: 1, pageSize: 20, totalCount: items.length, totalPages: 1 });

const canjeCreado: Canje = {
  ...resumen("nueva", 4),
  modelo: "iphone_13",
  modeloNombre: "iPhone 13",
  porcentajeBateria: 87,
  imei: "356938035643809",
  sinHistorialDePiezas: true,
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

type Manejador = (init?: RequestInit) => Response | Promise<Response>;

function stubServidor(rutas: Record<string, Manejador> = {}) {
  const todas: Record<string, Manejador> = {
    "GET /api/v1/mi-cuenta/perfil": () => json(perfil),
    "GET /api/v1/publico/canjes/modelos": () => json(modelos),
    "GET /api/v1/mi-cuenta/canjes?page=1": () => json(pagina([])),
    "GET /api/v1/publico/celulares": () => json([equipoDeEjemplo({ id: "c1" })]),
    "POST /api/v1/mi-cuenta/canjes": () => json(canjeCreado, 201),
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

function comoCliente() {
  mocks.sesion = {
    estado: "cliente",
    sesion: { tipo: "cliente", email: "ana@gmail.com", nombre: "Ana" },
    recargar: vi.fn(),
  };
}

beforeEach(() => {
  mocks.query = "";
  mocks.sesion = { estado: "cargando", sesion: null, recargar: vi.fn() };
  vi.stubEnv("NEXT_PUBLIC_WHATSAPP_NUMERO", "5493498522613");
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.unstubAllEnvs();
  vi.restoreAllMocks();
});

describe("PlanCanje", () => {
  it("mientras se averigua la sesión muestra Cargando…", () => {
    stubServidor();
    render(<PlanCanje />);

    expect(screen.getByRole("status")).toHaveTextContent("Cargando…");
  });

  it("sin sesión ofrece ingresar y volver al plan con el equipo", () => {
    mocks.query = "equipo=c1";
    mocks.sesion = { estado: "sin-sesion", sesion: null, recargar: vi.fn() };
    const fetchMock = stubServidor();
    render(<PlanCanje />);

    expect(screen.getByText("Para pedir la cotización ingresá o creá tu cuenta.")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Ingresar o crear cuenta" })).toHaveAttribute(
      "href",
      "/ingresar?volver=%2Fplan-canje%3Fequipo%3Dc1",
    );
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("sin sesión y sin equipo vuelve al plan a secas", () => {
    mocks.sesion = { estado: "sin-sesion", sesion: null, recargar: vi.fn() };
    stubServidor();
    render(<PlanCanje />);

    expect(screen.getByRole("link", { name: "Ingresar o crear cuenta" })).toHaveAttribute(
      "href",
      "/ingresar?volver=%2Fplan-canje",
    );
  });

  it('la cuenta del personal ve "Las cuentas del personal no piden canjes."', () => {
    mocks.sesion = {
      estado: "personal",
      sesion: { tipo: "personal", nombre: "Bauti", rol: "Administrador", permisos: [] },
      recargar: vi.fn(),
    };
    const fetchMock = stubServidor();
    render(<PlanCanje />);

    expect(screen.getByText("Las cuentas del personal no piden canjes.")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Pedir cotización" })).not.toBeInTheDocument();
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("si no se pudo verificar la cuenta ofrece reintentar", () => {
    const recargar = vi.fn();
    mocks.sesion = { estado: "error", sesion: null, recargar };
    stubServidor();
    render(<PlanCanje />);

    expect(screen.getByRole("alert")).toHaveTextContent("No pudimos verificar tu cuenta. Probá de nuevo en unos minutos.");
    fireEvent.click(screen.getByRole("button", { name: "Reintentar" }));
    expect(recargar).toHaveBeenCalled();
  });

  it("un cliente carga perfil, modelos y sus canjes con su token y ve el formulario", async () => {
    comoCliente();
    mocks.query = "equipo=c1";
    const fetchMock = stubServidor();
    render(<PlanCanje />);

    expect(await screen.findByRole("button", { name: "Pedir cotización" })).toBeInTheDocument();
    expect(screen.getByLabelText("Modelo de tu iPhone")).toHaveTextContent("iPhone 13");
    await waitFor(() => expect(screen.getByLabelText("iPhone que te interesa (opcional)")).toHaveValue("c1"));

    const autenticadas = fetchMock.mock.calls.filter(([url]) => /\/mi-cuenta\//.test(url));
    expect(autenticadas).toHaveLength(2);
    for (const [, init] of autenticadas) expect(init?.headers).toMatchObject({ Authorization: "Bearer token-ana" });
  });

  it("sin teléfono en el perfil pide completar los datos", async () => {
    comoCliente();
    stubServidor({ "GET /api/v1/mi-cuenta/perfil": () => json({ ...perfil, telefono: null }) });
    render(<PlanCanje />);

    expect(await screen.findByText("Para pedir la cotización necesitamos tu nombre y tu teléfono.")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Completar mis datos" })).toHaveAttribute("href", "/mi-cuenta?pestana=datos");
    expect(screen.queryByRole("button", { name: "Pedir cotización" })).not.toBeInTheDocument();
  });

  it("sin nombre en el perfil también pide completar los datos", async () => {
    comoCliente();
    stubServidor({ "GET /api/v1/mi-cuenta/perfil": () => json({ ...perfil, nombre: "  " }) });
    render(<PlanCanje />);

    expect(await screen.findByRole("link", { name: "Completar mis datos" })).toBeInTheDocument();
  });

  it("con 3 abiertas no muestra el formulario", async () => {
    comoCliente();
    stubServidor({
      "GET /api/v1/mi-cuenta/canjes?page=1": () =>
        json(pagina([resumen("nueva", 1), resumen("cotizada", 2), resumen("aceptada", 3)])),
    });
    render(<PlanCanje />);

    expect(
      await screen.findByText("Ya tenés 3 solicitudes de canje abiertas. Esperá nuestra oferta o cancelá alguna."),
    ).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Ver mis canjes" })).toHaveAttribute("href", "/mi-cuenta?pestana=canjes");
    expect(screen.queryByRole("button", { name: "Pedir cotización" })).not.toBeInTheDocument();
  });

  it("con 2 abiertas y 1 rechazada sí muestra el formulario", async () => {
    comoCliente();
    stubServidor({
      "GET /api/v1/mi-cuenta/canjes?page=1": () =>
        json(pagina([resumen("nueva", 1), resumen("cotizada", 2), resumen("rechazada", 3), resumen("cancelada", 5)])),
    });
    render(<PlanCanje />);

    expect(await screen.findByRole("button", { name: "Pedir cotización" })).toBeInTheDocument();
  });

  it("si falla la carga ofrece reintentar", async () => {
    comoCliente();
    let falla = true;
    stubServidor({ "GET /api/v1/publico/canjes/modelos": () => (falla ? json({}, 503) : json(modelos)) });
    render(<PlanCanje />);

    expect(await screen.findByRole("alert")).toHaveTextContent(
      "No pudimos cargar el formulario. Verificá tu conexión e intentá de nuevo.",
    );
    falla = false;
    fireEvent.click(screen.getByRole("button", { name: "Reintentar" }));

    expect(await screen.findByRole("button", { name: "Pedir cotización" })).toBeInTheDocument();
  });

  it('envía y muestra "Recibimos tu solicitud CAN-000004" con el acceso a Mi cuenta > Canjes', async () => {
    comoCliente();
    stubServidor();
    render(<PlanCanje />);
    await screen.findByRole("button", { name: "Pedir cotización" });

    fireEvent.change(screen.getByLabelText("Modelo de tu iPhone"), { target: { value: "iphone_13" } });
    fireEvent.change(screen.getByLabelText("Almacenamiento"), { target: { value: "128 GB" } });
    fireEvent.change(screen.getByLabelText("Condición de la batería (%)"), { target: { value: "87" } });
    fireEvent.change(screen.getByLabelText("IMEI"), { target: { value: "356938035643809" } });
    fireEvent.click(screen.getByRole("checkbox", { name: "No me aparece esa sección" }));
    fireEvent.click(screen.getByRole("button", { name: "Pedir cotización" }));

    const titulo = await screen.findByRole("heading", { level: 2, name: "Recibimos tu solicitud CAN-000004" });
    await waitFor(() => expect(titulo).toHaveFocus());
    const exito = titulo.closest(".cat-aviso") as HTMLElement;
    expect(exito).toHaveTextContent("Seguí tu canje desde Mis canjes");
    expect(exito).toHaveTextContent("Ahí ves en qué estado está y la oferta que te mandemos");
    expect(within(exito).getByRole("link", { name: "Ir a Mis canjes" })).toHaveAttribute("href", "/mi-cuenta?pestana=canjes");
    const whatsapp = within(exito).getByRole("link", { name: "Escribinos por WhatsApp" });
    expect(whatsapp).toHaveAttribute(
      "href",
      `https://wa.me/5493498522613?text=${encodeURIComponent("Hola, hice la solicitud de canje CAN-000004.")}`,
    );
    expect(screen.queryByRole("button", { name: "Pedir cotización" })).not.toBeInTheDocument();
  });
});
