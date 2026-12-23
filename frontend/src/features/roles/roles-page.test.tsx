import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { renderConservada } from "@/lib/pantalla-conservada.test-utils";
import type { GrupoPermisos, RolGestion } from "./api";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  const signOut = vi.fn();
  return { getIdToken, signOut, user: { email: "dueno@puntoios.com", getIdToken } };
});

vi.mock("next/navigation", () => ({ useRouter: () => ({ replace: vi.fn(), push: vi.fn() }) }));
vi.mock("@/features/auth/auth-provider", () => ({
  useAuth: () => ({ user: mocks.user, signOut: mocks.signOut }),
}));

import { RolesPage } from "./roles-page";

const GESTION = ["roles.ver", "roles.gestionar"];

const CATALOGO: GrupoPermisos[] = [
  {
    nombre: "Usuarios y roles",
    permisos: [
      { codigo: "roles.ver", descripcion: "Ver roles y sus permisos", grupo: "Usuarios y roles" },
      {
        codigo: "roles.gestionar",
        descripcion: "Crear, renombrar y eliminar roles y cambiar sus permisos",
        grupo: "Usuarios y roles",
      },
    ],
  },
  {
    nombre: "Reparaciones",
    permisos: [
      {
        codigo: "reparaciones.trabajo_tecnico",
        descripcion: "Empezar a diagnosticar, no realizar la reparación (con informe) y marcarla terminada (queda registrado)",
        grupo: "Reparaciones",
      },
    ],
  },
];

const TODOS_LOS_CODIGOS = CATALOGO.flatMap((grupo) => grupo.permisos.map((permiso) => permiso.codigo));

function rol(valores: Partial<RolGestion> = {}): RolGestion {
  return {
    id: "r-1",
    nombre: "Recepción",
    descripcion: "Atiende a los clientes.",
    esDeSistema: false,
    esAdministrador: false,
    permisos: ["roles.ver"],
    cantidadUsuarios: 0,
    version: "10",
    ...valores,
  };
}

function me(permisos: string[]) {
  return {
    uid: "uid",
    email: "dueno@puntoios.com",
    emailVerificado: true,
    nombre: "Gustavo",
    usuarioId: "u-dueno",
    rol: "Administrador",
    permisos,
  };
}

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });

type Respuesta = (url: string, init?: RequestInit) => Response | undefined;

/** Responde /me, /roles, el catálogo y la campana; `extra` resuelve primero. */
function stubApi(permisos: string[], roles: RolGestion[], extra?: Respuesta) {
  const fetchMock = vi.fn((url: string, init?: RequestInit) => {
    const propia = extra?.(url, init);
    if (propia) return Promise.resolve(propia);
    if (url.includes("/api/v1/me")) return Promise.resolve(json(me(permisos)));
    if (url.includes("/notificaciones")) return Promise.resolve(json({ cantidad: 0 }));
    if (url.includes("/api/v1/roles/permisos")) return Promise.resolve(json(CATALOGO));
    if (url.includes("/api/v1/roles")) {
      const metodo = init?.method ?? "GET";
      if (metodo === "GET") return Promise.resolve(json(roles));
      if (metodo === "DELETE") return Promise.resolve(new Response(null, { status: 204 }));
      const cuerpo = JSON.parse(String(init?.body)) as Record<string, unknown>;
      return Promise.resolve(json({ ...rol(), ...cuerpo, id: "r-nuevo", version: "11" }));
    }
    return Promise.resolve(new Response("", { status: 404 }));
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

function llamadas(fetchMock: ReturnType<typeof stubApi>, metodo: string, fragmento: string) {
  return fetchMock.mock.calls.filter(([url, init]) => (init?.method ?? "GET") === metodo && url.includes(fragmento));
}

beforeEach(() => {
  mocks.getIdToken.mockResolvedValue("t");
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.clearAllMocks();
});

describe("RolesPage", () => {
  it("lista roles con descripción, cantidad y marcas, y abre el editor con permisos agrupados", async () => {
    stubApi(GESTION, [
      rol({ id: "r-admin", nombre: "Administrador", esDeSistema: true, esAdministrador: true, cantidadUsuarios: 2 }),
      rol({ id: "r-tec", nombre: "Técnico", cantidadUsuarios: 1 }),
      rol({ id: "r-libre", nombre: "Recepción", cantidadUsuarios: 0 }),
    ]);

    render(<RolesPage />);

    expect(await screen.findByRole("heading", { name: "Roles y permisos" })).toBeInTheDocument();
    expect(screen.getByText("Del sistema")).toBeInTheDocument();
    expect(screen.getAllByText("Administrador").length).toBeGreaterThan(0);
    expect(screen.getAllByText("Atiende a los clientes.")).toHaveLength(3);
    expect(screen.getAllByText(/personas lo tienen/).length).toBeGreaterThan(0);

    fireEvent.click(screen.getByRole("button", { name: "Recepción" }));

    expect(await screen.findByRole("heading", { name: "Editar rol: Recepción" })).toBeInTheDocument();
    expect(screen.getByRole("group", { name: "Usuarios y roles" })).toBeInTheDocument();
    expect(screen.getByRole("group", { name: "Reparaciones" })).toBeInTheDocument();
    expect(screen.getByLabelText("Ver roles y sus permisos")).toBeInTheDocument();
    expect(
      screen.getByText("Crear, renombrar y eliminar roles y cambiar sus permisos", { selector: ".permiso-descripcion" }),
    ).toBeInTheDocument();
    expect(screen.getAllByRole("button", { name: "Marcar todos" })).toHaveLength(2);
    expect(screen.getAllByRole("button", { name: "Ninguno" })).toHaveLength(2);
  });

  it("con roles.ver pero sin roles.gestionar es solo lectura", async () => {
    stubApi(["roles.ver"], [rol({ nombre: "Solo lectura" })]);

    render(<RolesPage />);

    expect(await screen.findByText("Solo lectura")).toBeInTheDocument();
    expect(screen.getByText("Estás viendo los roles. Para cambiarlos necesitás permisos de gestión.")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Crear rol" })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Editar" })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Eliminar rol" })).not.toBeInTheDocument();
    fireEvent.click(screen.getByText("Solo lectura"));
    expect(screen.queryByRole("heading", { name: /Editar rol/ })).not.toBeInTheDocument();
  });

  it("el Administrador tiene todas las casillas marcadas y deshabilitadas, pero permite editar la descripción", async () => {
    const admin = rol({
      id: "r-admin",
      nombre: "Administrador",
      descripcion: "Puede hacer todo.",
      esDeSistema: true,
      esAdministrador: true,
      cantidadUsuarios: 2,
    });
    const fetchMock = stubApi(GESTION, [admin], (url, init) =>
      url.includes("/api/v1/roles/r-admin") && init?.method === "PUT"
        ? json({ ...admin, descripcion: "Nueva descripción", version: "11" })
        : undefined,
    );

    render(<RolesPage />);
    fireEvent.click(await screen.findByRole("button", { name: "Administrador" }));

    expect(await screen.findByText("El rol Administrador siempre tiene todos los permisos.")).toBeInTheDocument();
    expect(screen.getByLabelText("Nombre")).toBeDisabled();
    expect(screen.getByLabelText("Descripción")).not.toBeDisabled();
    for (const casilla of screen.getAllByRole("checkbox")) {
      expect(casilla).toBeChecked();
      expect(casilla).toBeDisabled();
    }
    expect(screen.getAllByRole("button", { name: "Marcar todos" }).every((boton) => (boton as HTMLButtonElement).disabled)).toBe(true);

    fireEvent.change(screen.getByLabelText("Descripción"), { target: { value: "Nueva descripción" } });
    fireEvent.click(screen.getByRole("button", { name: "Guardar cambios" }));

    await waitFor(() => expect(llamadas(fetchMock, "PUT", "/api/v1/roles/r-admin")).toHaveLength(1));
    const cuerpo = JSON.parse(String(llamadas(fetchMock, "PUT", "/api/v1/roles/r-admin")[0][1]?.body)) as {
      permisos: string[];
      version: string;
    };
    expect(cuerpo.permisos).toEqual(TODOS_LOS_CODIGOS);
    expect(cuerpo.version).toBe("10");
  });

  it("deshabilita eliminarroles del sistema o con personas, y pide confirmación accesible para el resto", async () => {
    const fetchMock = stubApi(GESTION, [
      rol({ id: "r-admin", nombre: "Administrador", esDeSistema: true, esAdministrador: true, cantidadUsuarios: 2 }),
      rol({ id: "r-sis", nombre: "Sistema", esDeSistema: true, cantidadUsuarios: 0 }),
      rol({ id: "r-ocupado", nombre: "Ocupado", cantidadUsuarios: 2 }),
      rol({ id: "r-libre", nombre: "Libre", cantidadUsuarios: 0 }),
    ]);

    render(<RolesPage />);
    await screen.findByRole("button", { name: "Libre" });
    const botones = screen.getAllByRole("button", { name: "Eliminar rol" });

    expect(botones[0]).toBeDisabled();
    expect(botones[1]).toBeDisabled();
    expect(botones[2]).toBeDisabled();
    expect(botones[3]).toBeEnabled();
    expect(screen.getByText(/No se puede eliminar: es el rol Administrador/)).toBeInTheDocument();
    expect(screen.getByText(/No se puede eliminar: es un rol del sistema/)).toBeInTheDocument();
    expect(screen.getByText(/2 personas lo tienen asignado/)).toBeInTheDocument();

    fireEvent.click(botones[3]);
    const dialogo = await screen.findByRole("dialog", { name: "Eliminar rol" });
    expect(dialogo).toHaveAttribute("aria-modal", "true");
    fireEvent.keyDown(document, { key: "Escape" });
    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());

    fireEvent.click(botones[3]);
    const dialogo2 = await screen.findByRole("dialog", { name: "Eliminar rol" });
    fireEvent.click(within(dialogo2).getByRole("button", { name: "Eliminar rol" }));

    await waitFor(() => expect(llamadas(fetchMock, "DELETE", "/api/v1/roles/r-libre")).toHaveLength(1));
  });

  it("muestra un 409 de eliminación en castellano y refresca la lista", async () => {
    const fetchMock = stubApi(GESTION, [rol({ nombre: "Libre", cantidadUsuarios: 0 })], (url, init) =>
      init?.method === "DELETE"
        ? json({ title: "Conflicto", codigo: "rol_con_usuarios", cantidadUsuarios: 2 }, 409)
        : undefined,
    );

    render(<RolesPage />);
    await screen.findByRole("button", { name: "Libre" });
    const lecturasAntes = llamadas(fetchMock, "GET", "/api/v1/roles").length;

    fireEvent.click(screen.getByRole("button", { name: "Eliminar rol" }));
    const dialogo = await screen.findByRole("dialog", { name: "Eliminar rol" });
    fireEvent.click(within(dialogo).getByRole("button", { name: "Eliminar rol" }));

    expect(await screen.findByText(/No se puede eliminar: 2 personas lo tienen asignado/)).toBeInTheDocument();
    await waitFor(() => expect(llamadas(fetchMock, "GET", "/api/v1/roles").length).toBeGreaterThan(lecturasAntes));
  });

  it("si otro cambió el rol muestra el aviso de concurrencia y Recargar reabre la versión actual", async () => {
    const rolesActuales = [rol({ nombre: "Recepción", descripcion: "Original", version: "10" })];
    const fetchMock = stubApi(GESTION, rolesActuales, (url, init) => {
      if (url.includes("/api/v1/roles/r-1") && init?.method === "PUT") {
        rolesActuales[0] = { ...rolesActuales[0], descripcion: "Actualizado por otra persona", version: "11" };
        return json({ title: "Conflicto", codigo: "rol_modificado" }, 409);
      }
      return undefined;
    });

    render(<RolesPage />);
    fireEvent.click(await screen.findByRole("button", { name: "Recepción" }));
    fireEvent.change(await screen.findByLabelText("Descripción"), { target: { value: "Mi cambio" } });
    fireEvent.click(screen.getByRole("button", { name: "Guardar cambios" }));

    expect(
      await screen.findByText("Otra persona cambió este rol mientras lo editabas. Recargá para ver los cambios."),
    ).toBeInTheDocument();
    const lecturasAntes = llamadas(fetchMock, "GET", "/api/v1/roles").length;
    fireEvent.click(screen.getByRole("button", { name: "Recargar" }));

    expect(await screen.findByDisplayValue("Actualizado por otra persona")).toBeInTheDocument();
    await waitFor(() => expect(llamadas(fetchMock, "GET", "/api/v1/roles").length).toBeGreaterThan(lecturasAntes));
  });

  it("avisa con un diálogo accesible si se quiere salir con cambios sin guardar", async () => {
    stubApi(GESTION, [rol({ nombre: "Recepción" })]);

    render(<RolesPage />);
    fireEvent.click(await screen.findByRole("button", { name: "Recepción" }));
    fireEvent.change(await screen.findByLabelText("Nombre"), { target: { value: "Nombre cambiado" } });

    const salida = new Event("beforeunload", { cancelable: true });
    window.dispatchEvent(salida);
    expect(salida.defaultPrevented).toBe(true);

    fireEvent.click(screen.getByRole("button", { name: "Crear rol" }));
    const dialogo = await screen.findByRole("dialog", { name: "Cambios sin guardar" });
    expect(dialogo).toHaveAttribute("aria-modal", "true");
    fireEvent.click(within(dialogo).getByRole("button", { name: "Seguir editando" }));
    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    expect(screen.getByRole("heading", { name: "Editar rol: Recepción" })).toBeInTheDocument();

    fireEvent.click(screen.getByRole("button", { name: "Crear rol" }));
    const dialogo2 = await screen.findByRole("dialog", { name: "Cambios sin guardar" });
    fireEvent.click(within(dialogo2).getByRole("button", { name: "Descartar cambios" }));

    expect(await screen.findByRole("heading", { name: "Crear rol" })).toBeInTheDocument();
  });
});

describe("RolesPage: al ir a otra pantalla y volver", () => {
  it("no deja dar un permiso que no se tiene, y si el servidor lo rechaza dice cuál", async () => {
    const conDeshacer: GrupoPermisos[] = [
      ...CATALOGO,
      {
        nombre: "Precios y entregas",
        permisos: [
          { codigo: "precios.definir", descripcion: "Poner y cambiar precios", grupo: "Precios y entregas" },
          { codigo: "futuro.nuevo", descripcion: "Algo que la pantalla no conoce", grupo: "Precios y entregas" },
        ],
      },
    ];
    const fetchMock = stubApi(GESTION, [rol()], (url, init) => {
      if (url.includes("/api/v1/me")) return json({ ...me([...GESTION, "futuro.nuevo"]), rol: "Encargado" });
      if (url.includes("/roles/permisos")) return json(conDeshacer);
      return init?.method === "PUT" ? json({ title: "No.", codigo: "permiso_que_no_tenes", permiso: "precios.definir" }, 403) : undefined;
    });
    render(<RolesPage />);
    fireEvent.click(await screen.findByRole("button", { name: "Editar" }));

    const grupo = within(screen.getByRole("group", { name: "Precios y entregas" }));
    expect(grupo.getByRole("checkbox", { name: "Poner y cambiar precios" })).toBeDisabled();
    expect(grupo.getByText("No lo tenés vos: lo puede dar un Administrador.")).toBeInTheDocument();
    // Un permiso que esta versión no conoce se nombra con lo que dice el servidor, no con el código.
    fireEvent.click(grupo.getByRole("button", { name: "Marcar todos" }));
    expect(grupo.getByRole("checkbox", { name: "Algo que la pantalla no conoce" })).toBeChecked();
    expect(grupo.getByRole("checkbox", { name: "Poner y cambiar precios" })).not.toBeChecked();

    fireEvent.click(screen.getByRole("button", { name: "Guardar cambios" }));
    expect(await screen.findByText(/No podés dar un permiso que vos no tenés: "Poner y cambiar precios"/)).toBeInTheDocument();
    expect(JSON.parse(String(llamadas(fetchMock, "PUT", "/roles/r-1")[0][1]?.body)).permisos).toEqual(["roles.ver", "futuro.nuevo"]);
  });

  it("guarda con la versión con la que se abrió el editor, para no pisar lo que cambió otra persona", async () => {
    const roles = [rol()];
    const fetchMock = stubApi(GESTION, roles);
    const { irse, volver } = renderConservada(() => <RolesPage />);
    fireEvent.click(await screen.findByRole("button", { name: "Editar" }));
    fireEvent.change(screen.getByLabelText(/^Nombre/), { target: { value: "Mostrador" } });
    irse();
    roles[0] = rol({ version: "12", cantidadUsuarios: 3 });
    volver();
    await screen.findByText("3 personas lo tienen");
    expect(screen.getByLabelText(/^Nombre/)).toHaveValue("Mostrador");
    fireEvent.click(screen.getByRole("button", { name: /^Guardar/ }));
    await waitFor(() => expect(llamadas(fetchMock, "PUT", "/roles/r-1")).toHaveLength(1));
    expect(JSON.parse(String(llamadas(fetchMock, "PUT", "/roles/r-1")[0][1]?.body))).toMatchObject({ nombre: "Mostrador", version: "10" });
  });
});
