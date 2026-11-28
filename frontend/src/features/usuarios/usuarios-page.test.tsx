import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  const signOut = vi.fn();
  return { getIdToken, signOut, user: { email: "dueno@puntoios.com", getIdToken } };
});

vi.mock("next/navigation", () => ({ useRouter: () => ({ replace: vi.fn() }) }));
vi.mock("@/features/auth/auth-provider", () => ({
  useAuth: () => ({ user: mocks.user, signOut: mocks.signOut }),
}));

import { UsuariosPage } from "./usuarios-page";

const roles = [
  { id: "r-admin", nombre: "Administrador", descripcion: "Puede hacer todo.", esDeSistema: true, permisos: [] },
  { id: "r-tec", nombre: "Técnico", descripcion: "Repara equipos y carga diagnósticos.", esDeSistema: true, permisos: [] },
];

const dueno = {
  id: "u-dueno",
  email: "dueno@puntoios.com",
  nombre: "Gustavo",
  activo: true,
  rolId: "r-admin",
  rol: "Administrador",
  vinculado: true,
  creadoEn: "2026-11-01T12:00:00Z",
  ultimoIngresoEn: "2026-11-25T15:30:00Z",
};

const tecnico = {
  id: "u-tec",
  email: "tecnico@puntoios.com",
  nombre: "Lucía",
  activo: true,
  rolId: "r-tec",
  rol: "Técnico",
  vinculado: false,
  creadoEn: "2026-11-20T12:00:00Z",
  ultimoIngresoEn: null,
};

const exEmpleado = { ...tecnico, id: "u-ex", email: "ex@puntoios.com", nombre: "Mario", activo: false, vinculado: true, ultimoIngresoEn: "2026-10-01T10:00:00Z" };

function pagina(items: unknown[], totalCount = items.length, page = 1, totalPages = 1) {
  return { items, page, pageSize: 20, totalCount, totalPages };
}

function me(permisos: string[]) {
  return { uid: "uid", email: "dueno@puntoios.com", emailVerificado: true, nombre: "Gustavo", usuarioId: "u-dueno", rol: "Administrador", permisos };
}

const GESTION = ["usuarios.ver", "usuarios.gestionar", "roles.ver"];

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });

type Handler = (url: string, init?: RequestInit) => Response | undefined;

/**
 * Responde /me, /roles, /usuarios, las cuentas pendientes (`solicitudes`, vacías por defecto; una función para que
 * cambien entre llamadas) y la campana; `extra` resuelve primero lo que el test necesite.
 */
function stubApi(permisos: string[], usuarios: unknown[], extra?: Handler, solicitudes: unknown[] | (() => unknown[]) = []) {
  const fetchMock = vi.fn((url: string, init?: RequestInit) => {
    const propia = extra?.(url, init);
    if (propia) return Promise.resolve(propia);
    if (url.includes("/api/v1/me")) return Promise.resolve(json(me(permisos)));
    if (url.includes("/api/v1/roles")) return Promise.resolve(json(roles));
    // Antes que /api/v1/usuarios: la ruta de las cuentas pendientes también lo contiene.
    if (url.includes("/api/v1/usuarios/solicitudes")) {
      return Promise.resolve(json(typeof solicitudes === "function" ? solicitudes() : solicitudes));
    }
    if (url.includes("/api/v1/usuarios")) return Promise.resolve(json(pagina(usuarios)));
    if (url.includes("/notificaciones")) return Promise.resolve(url.includes("no-leidas") ? json({ cantidad: 0 }) : json(pagina([])));
    return Promise.resolve(new Response("", { status: 404 }));
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

function llamadas(fetchMock: ReturnType<typeof stubApi>, metodo: string) {
  return fetchMock.mock.calls.filter(([, init]) => init?.method === metodo);
}

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.clearAllMocks();
});

describe("UsuariosPage", () => {
  it("sin permiso usuarios.ver muestra solo el aviso", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(["clientes.ver"], [dueno]);

    render(<UsuariosPage />);

    expect(await screen.findByText("Tu rol no permite ver los usuarios.")).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Usuarios" })).not.toBeInTheDocument();
    expect(fetchMock.mock.calls.some(([url]) => url.includes("/api/v1/usuarios"))).toBe(false);
  });

  it("lista los usuarios con su estado y último ingreso, y marca al usuario actual", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(GESTION, [dueno, tecnico, exEmpleado]);

    render(<UsuariosPage />);

    expect(await screen.findByText("Lucía")).toBeInTheDocument();
    expect(screen.getByText("3 usuarios")).toBeInTheDocument();
    expect(screen.getByText("Todavía no ingresó")).toBeInTheDocument();
    expect(screen.getByText("Desactivado")).toBeInTheDocument();
    expect(screen.getByText("Último ingreso: Nunca")).toBeInTheDocument();
    expect(screen.getByText(/Gustavo\s*\(vos\)/)).toBeInTheDocument();
    expect(screen.queryByText(/Lucía\s*\(vos\)/)).not.toBeInTheDocument();
  });

  it("registra un usuario con el body exacto, limpia el formulario y recarga la lista", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(GESTION, [dueno], (_url, init) =>
      init?.method === "POST" ? json({ ...tecnico, nombre: "Lucía", email: "lucia@puntoios.com" }, 201) : undefined,
    );
    render(<UsuariosPage />);
    await screen.findByText(/Gustavo\s*\(vos\)/);

    const form = screen.getByRole("form", { name: "Registrar usuario" });
    await waitFor(() => expect(within(form).getByRole("option", { name: "Técnico" })).toBeInTheDocument());
    fireEvent.change(within(form).getByLabelText("Nombre"), { target: { value: "Lucía" } });
    fireEvent.change(within(form).getByLabelText("Email"), { target: { value: "lucia@puntoios.com" } });
    fireEvent.change(within(form).getByLabelText("Rol"), { target: { value: "r-tec" } });
    expect(within(form).getByText("Repara equipos y carga diagnósticos.")).toBeInTheDocument();

    const listadosAntes = fetchMock.mock.calls.filter(([url]) => url.includes("/api/v1/usuarios?")).length;
    fireEvent.click(within(form).getByRole("button", { name: "Registrar usuario" }));

    expect(await screen.findByText("Listo. Lucía ya puede ingresar con lucia@puntoios.com.")).toBeInTheDocument();
    const [post] = llamadas(fetchMock, "POST");
    expect(post[0]).toMatch(/\/api\/v1\/usuarios$/);
    expect(JSON.parse(post[1]!.body as string)).toEqual({ email: "lucia@puntoios.com", nombre: "Lucía", rolId: "r-tec" });
    await waitFor(() =>
      expect(fetchMock.mock.calls.filter(([url]) => url.includes("/api/v1/usuarios?")).length).toBeGreaterThan(listadosAntes),
    );
    expect(within(form).getByLabelText("Nombre")).toHaveValue("");
    expect(within(form).getByLabelText("Email")).toHaveValue("");
    expect(within(form).getByLabelText("Rol")).toHaveValue("");
  });

  it("no manda nada si faltan datos", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(GESTION, [dueno]);
    render(<UsuariosPage />);
    await screen.findByText(/Gustavo\s*\(vos\)/);

    const form = screen.getByRole("form", { name: "Registrar usuario" });
    fireEvent.click(within(form).getByRole("button", { name: "Registrar usuario" }));

    expect(await within(form).findByText("Completá el nombre, el email y el rol.")).toBeInTheDocument();
    expect(llamadas(fetchMock, "POST")).toHaveLength(0);
  });

  it("muestra el título del backend si el email ya está registrado", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(GESTION, [dueno], (_url, init) =>
      init?.method === "POST" ? json({ title: "Ya hay un usuario con ese email.", codigo: "email_duplicado" }, 409) : undefined,
    );
    render(<UsuariosPage />);
    await screen.findByText(/Gustavo\s*\(vos\)/);

    const form = screen.getByRole("form", { name: "Registrar usuario" });
    await waitFor(() => expect(within(form).getByRole("option", { name: "Técnico" })).toBeInTheDocument());
    fireEvent.change(within(form).getByLabelText("Nombre"), { target: { value: "Gustavo" } });
    fireEvent.change(within(form).getByLabelText("Email"), { target: { value: "dueno@puntoios.com" } });
    fireEvent.change(within(form).getByLabelText("Rol"), { target: { value: "r-admin" } });
    fireEvent.click(within(form).getByRole("button", { name: "Registrar usuario" }));

    expect(await within(form).findByText("Ya hay un usuario con ese email.")).toBeInTheDocument();
  });

  it("cambia el rol con PATCH { rolId }", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(GESTION, [dueno, tecnico], (_url, init) =>
      init?.method === "PATCH" ? json({ ...tecnico, rolId: "r-admin", rol: "Administrador" }) : undefined,
    );
    render(<UsuariosPage />);

    const select = await screen.findByRole("combobox", { name: "Rol de Lucía" });
    await waitFor(() => expect(within(select).getByRole("option", { name: "Administrador" })).toBeInTheDocument());
    fireEvent.change(select, { target: { value: "r-admin" } });

    await waitFor(() => expect(llamadas(fetchMock, "PATCH")).toHaveLength(1));
    const [patch] = llamadas(fetchMock, "PATCH");
    expect(patch[0]).toMatch(/\/api\/v1\/usuarios\/u-tec$/);
    expect(JSON.parse(patch[1]!.body as string)).toEqual({ rolId: "r-admin" });
    await waitFor(() => expect(screen.getByRole("combobox", { name: "Rol de Lucía" })).toHaveValue("r-admin"));
  });

  it("desactivar pide confirmación y manda PATCH { activo: false }", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(GESTION, [dueno, tecnico], (_url, init) =>
      init?.method === "PATCH" ? json({ ...tecnico, activo: false }) : undefined,
    );
    render(<UsuariosPage />);
    await screen.findByRole("combobox", { name: "Rol de Lucía" });

    const fila = screen.getByText("Lucía").closest("li")!;
    fireEvent.click(within(fila).getByRole("button", { name: "Desactivar" }));

    expect(within(fila).getByText("¿Desactivar a Lucía? No va a poder ingresar hasta que lo actives de nuevo.")).toBeInTheDocument();
    expect(llamadas(fetchMock, "PATCH")).toHaveLength(0);

    fireEvent.click(within(fila).getByRole("button", { name: "Sí, desactivar" }));

    await waitFor(() => expect(llamadas(fetchMock, "PATCH")).toHaveLength(1));
    expect(JSON.parse(llamadas(fetchMock, "PATCH")[0][1]!.body as string)).toEqual({ activo: false });
    expect(await within(fila).findByText("Desactivado")).toBeInTheDocument();
    expect(within(fila).getByRole("button", { name: "Activar" })).toBeInTheDocument();
  });

  it("muestra en la fila el error de último administrador", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(GESTION, [dueno, tecnico], (_url, init) =>
      init?.method === "PATCH"
        ? json({ title: "No se puede dejar el sistema sin un administrador activo.", codigo: "ultimo_administrador" }, 409)
        : undefined,
    );
    render(<UsuariosPage />);
    await screen.findByRole("combobox", { name: "Rol de Gustavo" });

    const fila = screen.getByText(/Gustavo\s*\(vos\)/).closest("li")!;
    fireEvent.click(within(fila).getByRole("button", { name: "Desactivar" }));
    fireEvent.click(within(fila).getByRole("button", { name: "Sí, desactivar" }));

    expect(await within(fila).findByRole("alert")).toHaveTextContent("No se puede dejar el sistema sin un administrador activo.");
    expect(within(fila).getByText("Activo")).toBeInTheDocument();
  });

  it("con usuarios.ver solamente no hay formulario ni controles", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(["usuarios.ver"], [dueno, tecnico]);

    render(<UsuariosPage />);

    expect(await screen.findByText("Lucía")).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Usuarios" })).toBeInTheDocument();
    expect(screen.queryByRole("form", { name: "Registrar usuario" })).not.toBeInTheDocument();
    expect(screen.queryByRole("combobox")).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Desactivar" })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Eliminar" })).not.toBeInTheDocument();
    expect(screen.getByText("Rol: Técnico")).toBeInTheDocument();
    expect(fetchMock.mock.calls.some(([url]) => url.includes("/api/v1/roles"))).toBe(false);
  });

  it("eliminar pide confirmación, manda DELETE y saca la fila de la lista", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(GESTION, [dueno, tecnico], (_url, init) =>
      init?.method === "DELETE" ? new Response(null, { status: 204 }) : undefined,
    );
    render(<UsuariosPage />);
    await screen.findByRole("combobox", { name: "Rol de Lucía" });

    const fila = screen.getByText("Lucía").closest("li")!;
    fireEvent.click(within(fila).getByRole("button", { name: "Eliminar" }));

    expect(
      within(fila).getByText(
        "¿Eliminar a tecnico@puntoios.com? Se borra su acceso. Si vuelve a necesitarlo, hay que registrarlo de nuevo.",
      ),
    ).toBeInTheDocument();
    expect(llamadas(fetchMock, "DELETE")).toHaveLength(0);

    fireEvent.click(within(fila).getByRole("button", { name: "Sí, eliminar" }));

    await waitFor(() => expect(llamadas(fetchMock, "DELETE")).toHaveLength(1));
    expect(llamadas(fetchMock, "DELETE")[0][0]).toMatch(/\/api\/v1\/usuarios\/u-tec$/);
    await waitFor(() => expect(screen.queryByText("Lucía")).not.toBeInTheDocument());
    expect(screen.getByText("Listo. Se eliminó el acceso de tecnico@puntoios.com.")).toBeInTheDocument();
    expect(screen.getByText("1 usuario")).toBeInTheDocument();
    expect(screen.getByText(/Gustavo\s*\(vos\)/)).toBeInTheDocument();
  });

  it("cancelar la eliminación no manda nada y vuelve a los controles", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(GESTION, [dueno, tecnico]);
    render(<UsuariosPage />);
    await screen.findByRole("combobox", { name: "Rol de Lucía" });

    const fila = screen.getByText("Lucía").closest("li")!;
    fireEvent.click(within(fila).getByRole("button", { name: "Eliminar" }));
    fireEvent.click(within(fila).getByRole("button", { name: "Cancelar" }));

    expect(within(fila).queryByText(/¿Eliminar a/)).not.toBeInTheDocument();
    expect(within(fila).getByRole("button", { name: "Eliminar" })).toBeInTheDocument();
    expect(within(fila).getByRole("combobox", { name: "Rol de Lucía" })).toBeInTheDocument();
    expect(llamadas(fetchMock, "DELETE")).toHaveLength(0);
  });

  it("si el usuario tiene actividad muestra el aviso en la fila y la conserva", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(GESTION, [dueno, tecnico], (_url, init) =>
      init?.method === "DELETE"
        ? json({ title: "Este usuario ya tiene actividad registrada.", codigo: "usuario_con_historial" }, 409)
        : undefined,
    );
    render(<UsuariosPage />);
    await screen.findByRole("combobox", { name: "Rol de Lucía" });

    const fila = screen.getByText("Lucía").closest("li")!;
    fireEvent.click(within(fila).getByRole("button", { name: "Eliminar" }));
    fireEvent.click(within(fila).getByRole("button", { name: "Sí, eliminar" }));

    expect(await within(fila).findByRole("alert")).toHaveTextContent(
      "Este usuario ya tiene actividad registrada. Desactivalo en lugar de eliminarlo.",
    );
    expect(screen.getByText("Lucía")).toBeInTheDocument();
    expect(screen.getByText("2 usuarios")).toBeInTheDocument();
    expect(within(fila).getByRole("button", { name: "Desactivar" })).toBeInTheDocument();
  });

  it("no ofrece eliminar la propia cuenta", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(GESTION, [dueno, tecnico]);
    render(<UsuariosPage />);
    await screen.findByRole("combobox", { name: "Rol de Lucía" });

    const propia = screen.getByText(/Gustavo\s*\(vos\)/).closest("li")!;
    const otra = screen.getByText("Lucía").closest("li")!;
    expect(within(propia).queryByRole("button", { name: "Eliminar" })).not.toBeInTheDocument();
    expect(within(propia).getByRole("button", { name: "Desactivar" })).toBeInTheDocument();
    expect(within(otra).getByRole("button", { name: "Eliminar" })).toBeInTheDocument();
  });
});

const pendienteAna = {
  id: "s-ana",
  email: "ana@gmail.com",
  emailVerificado: true,
  nombre: "Ana Gómez",
  creadaEn: "2026-11-27T10:00:00Z",
  ultimaVezEn: "2026-11-28T09:00:00Z",
};

const pendienteSinVerificar = {
  id: "s-beto",
  email: "beto@gmail.com",
  emailVerificado: false,
  nombre: null,
  creadaEn: "2026-11-26T10:00:00Z",
  ultimaVezEn: "2026-11-27T09:00:00Z",
};

const llamadasASolicitudes = (fetchMock: ReturnType<typeof stubApi>) =>
  fetchMock.mock.calls.filter(([url, init]) => url.includes("/api/v1/usuarios/solicitudes") && init?.method === "GET");

describe("Cuentas pendientes de habilitar", () => {
  async function formulario() {
    const form = await screen.findByRole("form", { name: "Registrar usuario" });
    await waitFor(() => expect(within(form).getByRole("option", { name: "Técnico" })).toBeInTheDocument());
    return form;
  }

  it("muestra el desplegable con las cuentas pendientes y marca las que no verificaron el email", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(GESTION, [dueno], undefined, [pendienteAna, pendienteSinVerificar]);
    render(<UsuariosPage />);
    const form = await formulario();

    const select = await within(form).findByRole("combobox", { name: "Cuentas pendientes de habilitar" });
    expect(within(select).getAllByRole("option").map((o) => o.textContent)).toEqual([
      "Elegí una cuenta…",
      "ana@gmail.com — Ana Gómez",
      "beto@gmail.com (sin verificar)",
    ]);
    expect(select).toHaveValue("");
    expect(
      within(form).getByText(
        "Las cuentas sin verificar se pueden registrar, pero la persona tiene que verificar su email antes de poder ingresar.",
      ),
    ).toBeInTheDocument();
    expect(within(form).getByRole("button", { name: "Descartar" })).toBeDisabled();
  });

  it("elegir una cuenta completa el email y el nombre, sin pisar un nombre ya escrito", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(GESTION, [dueno], undefined, [pendienteAna, pendienteSinVerificar]);
    render(<UsuariosPage />);
    const form = await formulario();
    const select = await within(form).findByRole("combobox", { name: "Cuentas pendientes de habilitar" });

    fireEvent.change(select, { target: { value: "s-ana" } });
    expect(within(form).getByLabelText("Email")).toHaveValue("ana@gmail.com");
    expect(within(form).getByLabelText("Nombre")).toHaveValue("Ana Gómez");

    fireEvent.change(within(form).getByLabelText("Nombre"), { target: { value: "Beto" } });
    fireEvent.change(select, { target: { value: "s-beto" } });
    expect(within(form).getByLabelText("Email")).toHaveValue("beto@gmail.com");
    expect(within(form).getByLabelText("Nombre")).toHaveValue("Beto");
  });

  it("registrar la cuenta elegida manda el body exacto y la lista se recarga sin ella", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    let pendientes: unknown[] = [pendienteAna, pendienteSinVerificar];
    const fetchMock = stubApi(
      GESTION,
      [dueno],
      (_url, init) => {
        if (init?.method !== "POST") return undefined;
        pendientes = [pendienteSinVerificar];
        return json({ ...tecnico, id: "u-ana", nombre: "Ana Gómez", email: "ana@gmail.com" }, 201);
      },
      () => pendientes,
    );
    render(<UsuariosPage />);
    const form = await formulario();
    const select = await within(form).findByRole("combobox", { name: "Cuentas pendientes de habilitar" });

    fireEvent.change(select, { target: { value: "s-ana" } });
    fireEvent.change(within(form).getByLabelText("Rol"), { target: { value: "r-tec" } });
    const cargasAntes = llamadasASolicitudes(fetchMock).length;
    fireEvent.click(within(form).getByRole("button", { name: "Registrar usuario" }));

    expect(await screen.findByText("Listo. Ana Gómez ya puede ingresar con ana@gmail.com.")).toBeInTheDocument();
    const [post] = llamadas(fetchMock, "POST");
    expect(post[0]).toMatch(/\/api\/v1\/usuarios$/);
    expect(JSON.parse(post[1]!.body as string)).toEqual({ email: "ana@gmail.com", nombre: "Ana Gómez", rolId: "r-tec" });
    await waitFor(() => expect(llamadasASolicitudes(fetchMock).length).toBeGreaterThan(cargasAntes));
    await waitFor(() =>
      expect(within(form).queryByRole("option", { name: "ana@gmail.com — Ana Gómez" })).not.toBeInTheDocument(),
    );
    expect(within(form).getByRole("option", { name: "beto@gmail.com (sin verificar)" })).toBeInTheDocument();
    expect(within(form).getByRole("combobox", { name: "Cuentas pendientes de habilitar" })).toHaveValue("");
  });

  it("Descartar manda DELETE y saca la cuenta del desplegable", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(
      GESTION,
      [dueno],
      (_url, init) => (init?.method === "DELETE" ? new Response(null, { status: 204 }) : undefined),
      [pendienteAna, pendienteSinVerificar],
    );
    render(<UsuariosPage />);
    const form = await formulario();
    const select = await within(form).findByRole("combobox", { name: "Cuentas pendientes de habilitar" });

    fireEvent.change(select, { target: { value: "s-beto" } });
    fireEvent.click(within(form).getByRole("button", { name: "Descartar" }));

    await waitFor(() => expect(llamadas(fetchMock, "DELETE")).toHaveLength(1));
    expect(llamadas(fetchMock, "DELETE")[0][0]).toMatch(/\/api\/v1\/usuarios\/solicitudes\/s-beto$/);
    await waitFor(() =>
      expect(within(form).queryByRole("option", { name: "beto@gmail.com (sin verificar)" })).not.toBeInTheDocument(),
    );
    expect(within(form).getByRole("combobox", { name: "Cuentas pendientes de habilitar" })).toHaveValue("");
    expect(within(form).getByRole("option", { name: "ana@gmail.com — Ana Gómez" })).toBeInTheDocument();
    expect(within(form).queryByRole("alert")).not.toBeInTheDocument();
  });

  it("si no se puede descartar muestra el error y conserva la cuenta", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(
      GESTION,
      [dueno],
      (_url, init) => (init?.method === "DELETE" ? json({ title: "Error interno" }, 500) : undefined),
      [pendienteAna],
    );
    render(<UsuariosPage />);
    const form = await formulario();
    const select = await within(form).findByRole("combobox", { name: "Cuentas pendientes de habilitar" });

    fireEvent.change(select, { target: { value: "s-ana" } });
    fireEvent.click(within(form).getByRole("button", { name: "Descartar" }));

    expect(await within(form).findByRole("alert")).toHaveTextContent(
      "No se pudo descartar la cuenta. Verificá que el backend esté corriendo e intentá de nuevo.",
    );
    expect(within(form).getByRole("option", { name: "ana@gmail.com — Ana Gómez" })).toBeInTheDocument();
  });

  it("sin cuentas pendientes no muestra el desplegable", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(GESTION, [dueno]);
    render(<UsuariosPage />);
    const form = await formulario();

    await waitFor(() => expect(llamadasASolicitudes(fetchMock).length).toBeGreaterThan(0));
    expect(within(form).queryByRole("combobox", { name: "Cuentas pendientes de habilitar" })).not.toBeInTheDocument();
    expect(within(form).queryByRole("button", { name: "Descartar" })).not.toBeInTheDocument();
  });

  it("si no se pueden cargar las cuentas pendientes el formulario sigue funcionando", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(GESTION, [dueno], (url, init) =>
      url.includes("/api/v1/usuarios/solicitudes") && init?.method === "GET" ? json({ title: "Error" }, 500) : undefined,
    );
    render(<UsuariosPage />);
    const form = await formulario();

    await waitFor(() => expect(llamadasASolicitudes(fetchMock).length).toBeGreaterThan(0));
    expect(within(form).queryByRole("combobox", { name: "Cuentas pendientes de habilitar" })).not.toBeInTheDocument();
    expect(within(form).queryByRole("alert")).not.toBeInTheDocument();
    expect(within(form).getByRole("button", { name: "Registrar usuario" })).toBeEnabled();
  });
});
