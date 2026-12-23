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

const otroAdmin = { ...dueno, id: "u-admin2", email: "paula@puntoios.com", nombre: "Paula" };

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
 * Responde /me, /roles, /usuarios, las cuentas de clientes (vacías por defecto) y la campana; `extra` resuelve
 * primero lo que el test necesite.
 */
function stubApi(
  permisos: string[],
  usuarios: unknown[],
  extra?: Handler,
  cuentas: unknown | ((url: string) => unknown) = pagina([]),
) {
  const fetchMock = vi.fn((url: string, init?: RequestInit) => {
    const propia = extra?.(url, init);
    if (propia) return Promise.resolve(propia);
    if (url.includes("/api/v1/me")) return Promise.resolve(json(me(permisos)));
    if (url.includes("/api/v1/roles")) return Promise.resolve(json(roles));
    // Antes que /api/v1/usuarios: la ruta de cuentas de clientes también lo contiene.
    if (url.includes("/api/v1/usuarios/cuentas-cliente")) {
      return Promise.resolve(json(typeof cuentas === "function" ? cuentas(url) : cuentas));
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
    stubApi(GESTION, [dueno, otroAdmin], (_url, init) =>
      init?.method === "PATCH"
        ? json({ title: "No se puede dejar el sistema sin un administrador activo.", codigo: "ultimo_administrador" }, 409)
        : undefined,
    );
    render(<UsuariosPage />);
    await screen.findByRole("combobox", { name: "Rol de Paula" });

    const fila = screen.getByText("Paula").closest("li")!;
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

  it("sobre uno mismo no ofrece cambiar el rol, desactivar ni eliminar", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(GESTION, [dueno, tecnico]);
    render(<UsuariosPage />);
    await screen.findByRole("combobox", { name: "Rol de Lucía" });

    const propia = screen.getByText(/Gustavo\s*\(vos\)/).closest("li")!;
    const otra = screen.getByText("Lucía").closest("li")!;
    expect(within(propia).queryByRole("button")).not.toBeInTheDocument();
    expect(within(propia).queryByRole("combobox")).not.toBeInTheDocument();
    expect(within(propia).getByText("Rol: Administrador")).toBeInTheDocument();
    expect(within(otra).getByRole("button", { name: "Eliminar" })).toBeInTheDocument();
  });

  it("quien no es Administrador no toca a uno ni puede dar ese rol, ni uno con más permisos que los suyos", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const conPermisos = [
      { ...roles[0], esAdministrador: true },
      { ...roles[1], esAdministrador: false, permisos: ["usuarios.ver"] },
      { id: "r-ges", nombre: "Gestión", descripcion: "Finanzas.", esDeSistema: false, esAdministrador: false, permisos: ["finanzas.ver"] },
    ];
    stubApi(GESTION, [{ ...otroAdmin }, tecnico], (url) => {
      if (url.includes("/api/v1/me")) return json({ ...me(GESTION), usuarioId: "u-enc", rol: "Encargado" });
      return url.includes("/api/v1/roles") ? json(conPermisos) : undefined;
    });
    render(<UsuariosPage />);

    const select = await screen.findByRole("combobox", { name: "Rol de Lucía" });
    await waitFor(() => expect(within(select).getAllByRole("option").map((o) => o.textContent)).toEqual(["Técnico"]));
    const admin = screen.getByText("Paula").closest("li")!;
    expect(within(admin).queryByRole("button")).not.toBeInTheDocument();
    expect(within(admin).queryByRole("combobox")).not.toBeInTheDocument();
    const alta = within(screen.getByRole("form", { name: "Registrar usuario" }));
    expect(alta.queryByRole("option", { name: "Administrador" })).not.toBeInTheDocument();
    expect(alta.queryByRole("option", { name: "Gestión" })).not.toBeInTheDocument();
  });

  it("explica por qué no pudo eliminar a un Administrador", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(GESTION, [dueno, tecnico], (_url, init) =>
      init?.method === "DELETE" ? json({ title: "No.", codigo: "solo_administrador" }, 403) : undefined,
    );
    render(<UsuariosPage />);
    await screen.findByRole("combobox", { name: "Rol de Lucía" });

    const fila = screen.getByText("Lucía").closest("li")!;
    fireEvent.click(within(fila).getByRole("button", { name: "Eliminar" }));
    fireEvent.click(within(fila).getByRole("button", { name: "Sí, eliminar" }));
    expect(await within(fila).findByRole("alert")).toHaveTextContent("Solo un Administrador puede eliminar a otro Administrador.");
  });
});

const cuentaAna = {
  id: "c-ana",
  email: "ana@gmail.com",
  emailVerificado: true,
  nombre: "Ana Gómez",
  creadaEn: "2026-11-27T10:00:00Z",
  ultimoIngresoEn: "2026-11-28T09:00:00Z",
};

const cuentaBeto = {
  id: "c-beto",
  email: "beto@gmail.com",
  emailVerificado: false,
  nombre: null,
  creadaEn: "2026-11-26T10:00:00Z",
  ultimoIngresoEn: null,
};

const llamadasACuentas = (fetchMock: ReturnType<typeof stubApi>) =>
  fetchMock.mock.calls.filter(
    ([url, init]) => url.includes("/api/v1/usuarios/cuentas-cliente") && init?.method === "GET",
  );

describe("Cuentas de clientes", () => {
  async function seccion() {
    const region = await screen.findByRole("region", { name: "Cuentas de clientes" });
    await waitFor(() => expect(within(region).queryByText("Cargando cuentas…")).not.toBeInTheDocument());
    return region;
  }

  it("lista email, nombre y si verificó el email, y sin verificar no ofrece pasarla a personal", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(GESTION, [dueno], undefined, pagina([cuentaAna, cuentaBeto]));
    render(<UsuariosPage />);

    const region = await seccion();
    expect(within(region).getByText("ana@gmail.com")).toBeInTheDocument();
    expect(within(region).getByText("Ana Gómez")).toBeInTheDocument();
    expect(within(region).getByText("beto@gmail.com")).toBeInTheDocument();
    expect(within(region).getByText("Sin nombre")).toBeInTheDocument();
    expect(within(region).getByText("Verificó su email")).toBeInTheDocument();
    expect(within(region).getByText(/^Todavía no verificó su email/)).toBeInTheDocument();
    expect(within(region).getByLabelText("Buscar cuenta de cliente")).toBeInTheDocument();
    const deBeto = within(region).getByText("beto@gmail.com").closest("li")!;
    expect(within(region).getAllByRole("button", { name: "Pasar a personal" })).toHaveLength(1);
    expect(within(deBeto).queryByRole("button")).not.toBeInTheDocument();
  });

  it("el buscador pide la primera página con el texto buscado", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(GESTION, [dueno], undefined, pagina([cuentaAna]));
    render(<UsuariosPage />);
    const region = await seccion();

    fireEvent.change(within(region).getByLabelText("Buscar cuenta de cliente"), { target: { value: "ana" } });

    await waitFor(() =>
      expect(
        llamadasACuentas(fetchMock).some(([url]) => url.includes("buscar=ana") && url.includes("pagina=1")),
      ).toBe(true),
    );
  });

  it("pagina las cuentas con Anterior y Siguiente", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(GESTION, [dueno], undefined, (url: string) => {
      const segunda = url.includes("pagina=2");
      return pagina([segunda ? cuentaBeto : cuentaAna], 1, segunda ? 2 : 1, 2);
    });
    render(<UsuariosPage />);
    const region = await seccion();

    fireEvent.click(within(region).getByRole("button", { name: "Siguiente" }));

    await waitFor(() => expect(within(region).getByText("Página 2 de 2")).toBeInTheDocument());
    expect(llamadasACuentas(fetchMock).some(([url]) => url.includes("pagina=2"))).toBe(true);
  });

  it("el diálogo avisa del riesgo y se cierra con Escape", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(GESTION, [dueno], undefined, pagina([cuentaAna]));
    render(<UsuariosPage />);
    const region = await seccion();

    fireEvent.click(within(region).getByRole("button", { name: "Pasar a personal" }));

    const dialogo = await screen.findByRole("dialog", { name: "Pasar a personal" });
    expect(dialogo).toHaveAttribute("aria-modal", "true");
    expect(dialogo.contains(document.activeElement)).toBe(true);
    expect(
      within(dialogo).getByText("Esta persona va a poder entrar al panel con los permisos del rol que elijas."),
    ).toBeInTheDocument();
    expect(llamadas(fetchMock, "POST")).toHaveLength(0);

    fireEvent.keyDown(document, { key: "Escape" });

    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    expect(llamadas(fetchMock, "POST")).toHaveLength(0);
  });

  it("elegir rol y confirmar manda el pase y recarga la lista sin esa cuenta", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    let items = [cuentaAna, cuentaBeto];
    const fetchMock = stubApi(
      GESTION,
      [dueno],
      (_url, init) => {
        if (init?.method !== "POST") return undefined;
        items = [cuentaBeto];
        return json({ ...tecnico, id: "u-ana", nombre: "Ana Gómez", email: "ana@gmail.com" }, 201);
      },
      () => pagina(items),
    );
    render(<UsuariosPage />);
    const region = await seccion();

    fireEvent.click(within(region).getAllByRole("button", { name: "Pasar a personal" })[0]);
    const dialogo = await screen.findByRole("dialog", { name: "Pasar a personal" });
    fireEvent.change(within(dialogo).getByLabelText("Rol"), { target: { value: "r-tec" } });
    fireEvent.click(within(dialogo).getByRole("button", { name: "Pasar a personal" }));

    await waitFor(() => expect(llamadas(fetchMock, "POST")).toHaveLength(1));
    const [post] = llamadas(fetchMock, "POST");
    expect(post[0]).toMatch(/\/api\/v1\/usuarios\/desde-cuenta\/c-ana$/);
    expect(JSON.parse(post[1]!.body as string)).toEqual({ rolId: "r-tec", nombre: "Ana Gómez" });
    expect(await screen.findByText("Listo. Ana Gómez ya puede ingresar con ana@gmail.com.")).toBeInTheDocument();
    await waitFor(() => expect(within(region).queryByText("ana@gmail.com")).not.toBeInTheDocument());
    expect(within(region).getByText("beto@gmail.com")).toBeInTheDocument();
  });

  it.each([
    ["cuenta_inexistente", 404, "Esa cuenta ya no existe. Recargá la lista para ver las cuentas actuales."],
    ["ya_es_personal", 409, "Esa persona ya es personal. Recargá la lista de usuarios."],
    ["rol_inexistente", 422, "Ese rol ya no existe. Elegí otro rol e intentá de nuevo."],
    ["email_sin_verificar", 409, "Esa persona todavía no confirmó su email."],
    ["solo_administrador", 403, "Solo un Administrador puede dar el rol Administrador."],
    ["rol_con_mas_permisos", 403, "Ese rol tiene permisos que vos no tenés."],
  ])("explica el error %s al pasar a personal", async (codigo, status, mensaje) => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(
      GESTION,
      [dueno],
      (_url, init) =>
        init?.method === "POST" ? json({ title: "No se pudo", codigo }, status as number) : undefined,
      pagina([cuentaAna]),
    );
    render(<UsuariosPage />);
    const region = await seccion();

    fireEvent.click(within(region).getByRole("button", { name: "Pasar a personal" }));
    const dialogo = await screen.findByRole("dialog", { name: "Pasar a personal" });
    fireEvent.change(within(dialogo).getByLabelText("Rol"), { target: { value: "r-tec" } });
    fireEvent.click(within(dialogo).getByRole("button", { name: "Pasar a personal" }));

    expect(await within(dialogo).findByRole("alert")).toHaveTextContent(mensaje as string);
    expect(screen.getByRole("dialog")).toBeInTheDocument();
  });

  it("sin cuentas no ofrece el pase", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(GESTION, [dueno]);
    render(<UsuariosPage />);

    const region = await seccion();
    expect(within(region).getByText("No hay cuentas de clientes por acá.")).toBeInTheDocument();
    expect(within(region).queryByRole("button", { name: "Pasar a personal" })).not.toBeInTheDocument();
  });

  it("si no se pueden cargar las cuentas lo dice sin romper el alta de personal", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(GESTION, [dueno], (url, init) =>
      url.includes("/api/v1/usuarios/cuentas-cliente") && init?.method === "GET"
        ? json({ title: "Error" }, 500)
        : undefined,
    );
    render(<UsuariosPage />);

    const region = await seccion();
    expect(within(region).getByRole("alert")).toHaveTextContent(
      "No se pudieron cargar las cuentas de clientes. Intentá de nuevo.",
    );
    expect(screen.getByRole("form", { name: "Registrar usuario" })).toBeInTheDocument();
  });
});