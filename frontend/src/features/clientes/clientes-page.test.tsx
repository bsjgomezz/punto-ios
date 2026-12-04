import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => ({
  getIdToken: vi.fn(),
  signOut: vi.fn(),
  push: vi.fn(),
}));

vi.mock("next/navigation", () => ({ useRouter: () => ({ replace: vi.fn(), push: mocks.push }) }));
vi.mock("@/features/auth/auth-provider", () => ({
  useAuth: () => ({ user: { email: "dueno@puntoios.com", getIdToken: mocks.getIdToken }, signOut: mocks.signOut }),
}));

import { ClientesPage } from "./clientes-page";

const ana = {
  id: "c1",
  nombre: "Ana",
  apellido: "Pérez",
  telefono: "3498 111111",
  email: "ana@mail.com",
  direccion: null,
  observaciones: null,
  creadoEn: "2026-11-07T12:00:00Z",
};

function pagina(items: unknown[], totalCount = items.length, page = 1, totalPages = 1) {
  return { items, page, pageSize: 20, totalCount, totalPages };
}

function me(permisos: string[]) {
  return { uid: "u", email: "dueno@puntoios.com", emailVerificado: true, nombre: null, usuarioId: "id", rol: "Administrador", permisos };
}

type Handler = (url: string, init?: RequestInit) => Response | Promise<Response>;

/** Responde según la ruta; devuelve el mock para inspeccionar las llamadas. */
function stubApi(handler: Handler) {
  const fetchMock = vi.fn((url: string, init?: RequestInit) => Promise.resolve(handler(url, init)));
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.clearAllMocks();
});

describe("ClientesPage", () => {
  it("lista los clientes con el token de la sesión", async () => {
    mocks.getIdToken.mockResolvedValue("token-123");
    const fetchMock = stubApi((url) =>
      url.includes("/api/v1/me") ? json(me(["clientes.ver"])) : json(pagina([ana])),
    );

    render(<ClientesPage />);

    expect(await screen.findByText("Pérez, Ana")).toBeInTheDocument();
    expect(screen.getByText("1 cliente")).toBeInTheDocument();
    const llamada = fetchMock.mock.calls.find(([url]) => url.includes("/api/v1/clientes"))!;
    expect((llamada[1]!.headers as Record<string, string>).Authorization).toBe("Bearer token-123");
  });

  it("busca al enviar el formulario de búsqueda", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi((url) =>
      url.includes("/api/v1/me") ? json(me(["clientes.ver"])) : json(pagina([ana])),
    );
    render(<ClientesPage />);
    await screen.findByText("Pérez, Ana");

    fireEvent.change(screen.getByLabelText("Buscar clientes"), { target: { value: "ana gómez" } });
    fireEvent.click(screen.getByRole("button", { name: "Buscar" }));

    await waitFor(() =>
      expect(fetchMock.mock.calls.some(([url]) => url.includes("q=ana+g%C3%B3mez"))).toBe(true),
    );
  });

  it("explica cuando no hay resultados", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi((url) => (url.includes("/api/v1/me") ? json(me(["clientes.ver"])) : json(pagina([]))));

    render(<ClientesPage />);

    expect(await screen.findByText("Todavía no hay clientes cargados.")).toBeInTheDocument();
  });

  it("oculta 'Nuevo cliente' si el rol no puede crear", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi((url) => (url.includes("/api/v1/me") ? json(me(["clientes.ver"])) : json(pagina([ana]))));

    render(<ClientesPage />);
    await screen.findByText("Pérez, Ana");

    expect(screen.queryByRole("button", { name: "Nuevo cliente" })).not.toBeInTheDocument();
  });

  it("avisa si el rol no permite ver clientes (403)", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi((url) => (url.includes("/api/v1/me") ? json(me([])) : new Response("", { status: 403 })));

    render(<ClientesPage />);

    expect(await screen.findByText("Tu rol no permite ver clientes.")).toBeInTheDocument();
  });

  it("registra un cliente nuevo y refresca la lista", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi((url, init) => {
      if (url.includes("/api/v1/me")) return json(me(["clientes.ver", "clientes.crear"]));
      if (init?.method === "POST") return json({ ...ana, id: "c2", nombre: "Luis", apellido: "Gómez" }, 201);
      return json(pagina([ana]));
    });
    render(<ClientesPage />);
    await screen.findByText("Pérez, Ana");

    fireEvent.click(await screen.findByRole("button", { name: "Nuevo cliente" }));
    const form = screen.getByRole("form", { name: "Nuevo cliente" });
    fireEvent.change(within(form).getByLabelText("Nombre"), { target: { value: "Luis" } });
    fireEvent.change(within(form).getByLabelText("Apellido"), { target: { value: "Gómez" } });
    fireEvent.change(within(form).getByLabelText("Teléfono"), { target: { value: "3498 222222" } });
    fireEvent.click(within(form).getByRole("button", { name: "Guardar cliente" }));

    expect(await screen.findByText("Cliente guardado: Gómez, Luis.")).toBeInTheDocument();
    const post = fetchMock.mock.calls.find(([, init]) => init?.method === "POST")!;
    expect(JSON.parse(post[1]!.body as string)).toMatchObject({
      nombre: "Luis",
      apellido: "Gómez",
      telefono: "3498 222222",
      permitirDuplicado: false,
    });
    expect(screen.queryByRole("form", { name: "Nuevo cliente" })).not.toBeInTheDocument();
  });

  it("si el teléfono ya existe muestra quién lo tiene y permite guardarlo igual", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    let intentos = 0;
    const fetchMock = stubApi((url, init) => {
      if (url.includes("/api/v1/me")) return json(me(["clientes.ver", "clientes.crear"]));
      if (init?.method === "POST") {
        intentos += 1;
        return intentos === 1
          ? json(
              {
                title: "Ya hay un cliente con ese teléfono.",
                codigo: "telefono_duplicado",
                coincidencias: [{ id: "c1", nombre: "Ana", apellido: "Pérez", telefono: "3498 111111" }],
              },
              409,
            )
          : json({ ...ana, id: "c3", nombre: "Marta", apellido: "Pérez" }, 201);
      }
      return json(pagina([ana]));
    });
    render(<ClientesPage />);
    await screen.findByText("Pérez, Ana");

    fireEvent.click(await screen.findByRole("button", { name: "Nuevo cliente" }));
    const form = screen.getByRole("form", { name: "Nuevo cliente" });
    fireEvent.change(within(form).getByLabelText("Nombre"), { target: { value: "Marta" } });
    fireEvent.change(within(form).getByLabelText("Apellido"), { target: { value: "Pérez" } });
    fireEvent.change(within(form).getByLabelText("Teléfono"), { target: { value: "3498 111111" } });
    fireEvent.click(within(form).getByRole("button", { name: "Guardar cliente" }));

    const aviso = await screen.findByText(/Ya hay un cliente con ese teléfono:/);
    expect(aviso).toBeInTheDocument();
    expect(within(form).getByText(/Pérez, Ana/)).toBeInTheDocument();

    fireEvent.click(within(form).getByRole("button", { name: "Es otra persona: guardar igual" }));

    expect(await screen.findByText("Cliente guardado: Pérez, Marta.")).toBeInTheDocument();
    const posts = fetchMock.mock.calls.filter(([, init]) => init?.method === "POST");
    expect(JSON.parse(posts[1][1]!.body as string).permitirDuplicado).toBe(true);
  });

  it("muestra el mensaje del servidor si los datos son inválidos", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi((url, init) => {
      if (url.includes("/api/v1/me")) return json(me(["clientes.ver", "clientes.crear"]));
      if (init?.method === "POST") return json({ title: "El teléfono debe tener entre 6 y 15 dígitos.", codigo: "telefono_invalido" }, 400);
      return json(pagina([]));
    });
    render(<ClientesPage />);

    fireEvent.click(await screen.findByRole("button", { name: "Nuevo cliente" }));
    const form = screen.getByRole("form", { name: "Nuevo cliente" });
    fireEvent.change(within(form).getByLabelText("Nombre"), { target: { value: "Ana" } });
    fireEvent.change(within(form).getByLabelText("Apellido"), { target: { value: "Pérez" } });
    fireEvent.change(within(form).getByLabelText("Teléfono"), { target: { value: "123" } });
    fireEvent.click(within(form).getByRole("button", { name: "Guardar cliente" }));

    expect(await screen.findByText("El teléfono debe tener entre 6 y 15 dígitos.")).toBeInTheDocument();
  });

  it("en el alta permite cargar el equipo que trae y lo envía junto con el cliente", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi((url, init) => {
      if (url.includes("/api/v1/me")) return json(me(["clientes.ver", "clientes.crear"]));
      if (init?.method === "POST") return json({ ...ana, id: "c7", nombre: "Luis", apellido: "Gómez" }, 201);
      return json(pagina([ana]));
    });
    render(<ClientesPage />);
    await screen.findByText("Pérez, Ana");

    fireEvent.click(await screen.findByRole("button", { name: "Nuevo cliente" }));
    const form = screen.getByRole("form", { name: "Nuevo cliente" });
    fireEvent.change(within(form).getByLabelText("Nombre"), { target: { value: "Luis" } });
    fireEvent.change(within(form).getByLabelText("Apellido"), { target: { value: "Gómez" } });
    fireEvent.change(within(form).getByLabelText("Teléfono"), { target: { value: "3498 222222" } });
    expect(within(form).getByLabelText("Marca")).toHaveValue("Apple");
    fireEvent.change(within(form).getByLabelText("Modelo"), { target: { value: "iPhone 14" } });
    fireEvent.change(within(form).getByLabelText("IMEI o número de serie (opcional)"), { target: { value: "490154203237518" } });
    fireEvent.click(within(form).getByRole("button", { name: "Guardar cliente" }));

    expect(await screen.findByText("Cliente guardado: Gómez, Luis.")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Ver ficha" })).toHaveAttribute("href", "/clientes/c7");
    const post = fetchMock.mock.calls.find(([, init]) => init?.method === "POST")!;
    expect(JSON.parse(post[1]!.body as string).equipo).toEqual({
      marca: "Apple",
      modelo: "iPhone 14",
      imeiSerie: "490154203237518",
    });
  });

  it("si no se completa el equipo no lo envía", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi((url, init) => {
      if (url.includes("/api/v1/me")) return json(me(["clientes.ver", "clientes.crear"]));
      if (init?.method === "POST") return json({ ...ana, id: "c8" }, 201);
      return json(pagina([ana]));
    });
    render(<ClientesPage />);
    await screen.findByText("Pérez, Ana");

    fireEvent.click(await screen.findByRole("button", { name: "Nuevo cliente" }));
    const form = screen.getByRole("form", { name: "Nuevo cliente" });
    fireEvent.change(within(form).getByLabelText("Nombre"), { target: { value: "Ana" } });
    fireEvent.change(within(form).getByLabelText("Apellido"), { target: { value: "Pérez" } });
    fireEvent.change(within(form).getByLabelText("Teléfono"), { target: { value: "3498 333333" } });
    fireEvent.click(within(form).getByRole("button", { name: "Guardar cliente" }));

    await screen.findByText("Cliente guardado: Pérez, Ana.");
    const post = fetchMock.mock.calls.find(([, init]) => init?.method === "POST")!;
    expect(JSON.parse(post[1]!.body as string)).not.toHaveProperty("equipo");
  });

  it("si el IMEI del equipo ya está registrado avisa de quién es y no se guarda nada", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi((url, init) => {
      if (url.includes("/api/v1/me")) return json(me(["clientes.ver", "clientes.crear"]));
      if (init?.method === "POST")
        return json(
          {
            title: "Ese IMEI o número de serie ya está registrado en otro equipo.",
            codigo: "imei_duplicado",
            cliente: { id: "c1", nombre: "Ana", apellido: "Pérez", telefono: "3498 111111" },
          },
          409,
        );
      return json(pagina([ana]));
    });
    render(<ClientesPage />);
    await screen.findByText("Pérez, Ana");

    fireEvent.click(await screen.findByRole("button", { name: "Nuevo cliente" }));
    const form = screen.getByRole("form", { name: "Nuevo cliente" });
    fireEvent.change(within(form).getByLabelText("Nombre"), { target: { value: "Luis" } });
    fireEvent.change(within(form).getByLabelText("Apellido"), { target: { value: "Gómez" } });
    fireEvent.change(within(form).getByLabelText("Teléfono"), { target: { value: "3498 222222" } });
    fireEvent.change(within(form).getByLabelText("Modelo"), { target: { value: "iPhone 14" } });
    fireEvent.change(within(form).getByLabelText("IMEI o número de serie (opcional)"), { target: { value: "490154203237518" } });
    fireEvent.click(within(form).getByRole("button", { name: "Guardar cliente" }));

    expect(await within(form).findByRole("link", { name: "Pérez, Ana" })).toHaveAttribute("href", "/clientes/c1");
    expect(within(form).queryByRole("button", { name: "Es otra persona: guardar igual" })).not.toBeInTheDocument();
  });

  describe("cuentas web", () => {
    const cuenta = {
      id: "w1",
      email: "luis@mail.com",
      nombre: "Luis",
      apellido: "Gómez",
      telefono: "3498 222222",
      localidad: "San Justo",
      provinciaNombre: "Santa Fe",
      creadaEn: "2026-12-01T12:00:00Z",
    };

    const duplicado = (coincidencias = [{ id: "c1", nombre: "Ana", apellido: "Pérez", telefono: "3498 111111" }]) =>
      json({ title: "Ya hay un cliente con ese teléfono.", codigo: "telefono_duplicado", coincidencias }, 409);

    /** API con fichas (`ana`) y cuentas web (`cuenta`); `extra` atiende lo demás (POST, búsquedas puntuales). */
    function stubConCuentas(
      permisos: string[],
      extra?: (url: string, init?: RequestInit) => Response | undefined,
      cuentas: unknown[] = [cuenta]) {
      return stubApi((url, init) => {
        const respuesta = extra?.(url, init);
        if (respuesta) return respuesta;
        if (url.includes("/api/v1/me")) return json(me(permisos));
        if (url.includes("/clientes/cuentas-web/w1")) return json(cuenta);
        if (url.includes("/clientes/cuentas-web")) return json(pagina(cuentas));
        return json(pagina([ana]));
      });
    }

    function seccionCuentas() {
      return screen.findByRole("region", { name: "Cuentas web sin ficha" });
    }

    it("muestra las cuentas web sin ficha con sus datos y acciones", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubConCuentas(["clientes.ver", "clientes.crear", "clientes.editar"]);
      render(<ClientesPage />);

      const seccion = within(await seccionCuentas());
      expect(seccion.getByText("Personas que se registraron en la web y todavía no tienen ficha en el local.")).toBeInTheDocument();
      expect(seccion.getByText("Luis Gómez")).toBeInTheDocument();
      expect(seccion.getByText("luis@mail.com")).toBeInTheDocument();
      expect(seccion.getByText("3498 222222")).toBeInTheDocument();
      expect(seccion.getByText("San Justo")).toBeInTheDocument();
      expect(seccion.getByRole("button", { name: "Crear ficha" })).toBeInTheDocument();
      expect(seccion.getByRole("button", { name: "Vincular con una ficha" })).toBeInTheDocument();
    });

    it("sin nombre muestra el email y sin permisos de alta o edición no muestra las acciones", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubConCuentas(["clientes.ver"], undefined, [{ ...cuenta, nombre: null, apellido: null, telefono: null, localidad: null }]);
      render(<ClientesPage />);

      const seccion = within(await seccionCuentas());
      expect(seccion.getAllByText("luis@mail.com")).toHaveLength(2);
      expect(seccion.queryByRole("button", { name: "Crear ficha" })).not.toBeInTheDocument();
      expect(seccion.queryByRole("button", { name: "Vincular con una ficha" })).not.toBeInTheDocument();
    });

    it("la misma búsqueda filtra fichas y cuentas web", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      const fetchMock = stubConCuentas(["clientes.ver"]);
      render(<ClientesPage />);
      await seccionCuentas();

      fireEvent.change(screen.getByLabelText("Buscar clientes"), { target: { value: "luis" } });
      fireEvent.click(screen.getByRole("button", { name: "Buscar" }));

      await waitFor(() => {
        const urls = fetchMock.mock.calls.map(([url]) => url);
        expect(urls.some((u) => u.includes("/clientes/cuentas-web?") && u.includes("buscar=luis"))).toBe(true);
        expect(urls.some((u) => !u.includes("cuentas-web") && u.includes("/api/v1/clientes?") && u.includes("q=luis"))).toBe(true);
      });
    });

    it("si no hay cuentas web sin ficha la sección no se muestra", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      const fetchMock = stubConCuentas(["clientes.ver", "clientes.crear"], undefined, []);
      render(<ClientesPage />);
      await screen.findByText("Pérez, Ana");
      await waitFor(() => expect(fetchMock.mock.calls.some(([url]) => url.includes("cuentas-web"))).toBe(true));

      expect(screen.queryByRole("region", { name: "Cuentas web sin ficha" })).not.toBeInTheDocument();
      expect(screen.queryByText(/Personas que se registraron en la web/)).not.toBeInTheDocument();
    });

    it("marca con 'Cuenta web' las fichas unidas a una cuenta", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubConCuentas(["clientes.ver"], (url) =>
        !url.includes("cuentas-web") && url.includes("/api/v1/clientes?")
          ? json(pagina([{ ...ana, cuentaWeb: { id: "w9", email: "ana@mail.com" } }, { ...ana, id: "c2", nombre: "Marta" }]))
          : undefined,
      );
      render(<ClientesPage />);

      const fila = (await screen.findByRole("link", { name: "Pérez, Ana" })).closest("li")!;
      expect(within(fila).getByText("Cuenta web")).toBeInTheDocument();
      const otra = screen.getByRole("link", { name: "Pérez, Marta" }).closest("li")!;
      expect(within(otra).queryByText("Cuenta web")).not.toBeInTheDocument();
    });

    it("'Crear ficha' abre el alta precargada, envía cuentaWebId y abre la ficha nueva", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      const fetchMock = stubConCuentas(["clientes.ver", "clientes.crear"], (_url, init) =>
        init?.method === "POST" ? json({ ...ana, id: "c9", nombre: "Luis", apellido: "Gómez" }, 201) : undefined,
      );
      render(<ClientesPage />);

      fireEvent.click(within(await seccionCuentas()).getByRole("button", { name: "Crear ficha" }));
      const form = await screen.findByRole("form", { name: "Nuevo cliente" });
      expect(within(form).getByLabelText("Nombre")).toHaveValue("Luis");
      expect(within(form).getByLabelText("Apellido")).toHaveValue("Gómez");
      expect(within(form).getByLabelText("Teléfono")).toHaveValue("3498 222222");
      expect(within(form).getByLabelText("Email (opcional)")).toHaveValue("luis@mail.com");
      expect(fetchMock.mock.calls.some(([url]) => url.endsWith("/api/v1/clientes/cuentas-web/w1"))).toBe(true);

      fireEvent.click(within(form).getByRole("button", { name: "Guardar cliente" }));

      await waitFor(() => expect(mocks.push).toHaveBeenCalledWith("/clientes/c9"));
      const post = fetchMock.mock.calls.find(([, init]) => init?.method === "POST")!;
      expect(post[0]).toMatch(/\/api\/v1\/clientes$/);
      expect(JSON.parse(post[1]!.body as string)).toMatchObject({
        nombre: "Luis",
        apellido: "Gómez",
        telefono: "3498 222222",
        email: "luis@mail.com",
        cuentaWebId: "w1",
      });
    });

    it("'Nuevo cliente' en blanco no manda cuentaWebId ni anularClienteId", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      const fetchMock = stubConCuentas(["clientes.ver", "clientes.crear"], (_url, init) =>
        init?.method === "POST" ? json({ ...ana, id: "c9" }, 201) : undefined,
      );
      render(<ClientesPage />);
      await seccionCuentas();

      fireEvent.click(screen.getByRole("button", { name: "Nuevo cliente" }));
      const form = screen.getByRole("form", { name: "Nuevo cliente" });
      fireEvent.change(within(form).getByLabelText("Nombre"), { target: { value: "Ana" } });
      fireEvent.change(within(form).getByLabelText("Apellido"), { target: { value: "Pérez" } });
      fireEvent.change(within(form).getByLabelText("Teléfono"), { target: { value: "3498 999999" } });
      fireEvent.click(within(form).getByRole("button", { name: "Guardar cliente" }));

      await screen.findByText("Cliente guardado: Pérez, Ana.");
      const cuerpo = JSON.parse(fetchMock.mock.calls.find(([, init]) => init?.method === "POST")![1]!.body as string);
      expect(cuerpo).not.toHaveProperty("cuentaWebId");
      expect(cuerpo).not.toHaveProperty("anularClienteId");
      expect(mocks.push).not.toHaveBeenCalled();
    });

    it("'Vincular con una ficha' busca la ficha, pide confirmación y la une con la cuenta", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      const fetchMock = stubConCuentas(["clientes.ver", "clientes.editar"], (url, init) => {
        if (init?.method === "POST") return json({ ...ana, cuentaWeb: { id: "w1", email: "luis@mail.com" } });
        if (url.includes("q=ana")) return json(pagina([ana, { ...ana, id: "c5", nombre: "Ana María", cuentaWeb: { id: "w7", email: "x@mail.com" } }]));
        return undefined;
      });
      render(<ClientesPage />);

      fireEvent.click(within(await seccionCuentas()).getByRole("button", { name: "Vincular con una ficha" }));
      const dialogo = await screen.findByRole("dialog", { name: "Vincular con una ficha" });
      expect(within(dialogo).getByLabelText("Buscar ficha")).toHaveFocus();

      fireEvent.change(within(dialogo).getByLabelText("Buscar ficha"), { target: { value: "ana" } });
      fireEvent.click(within(dialogo).getByRole("button", { name: "Buscar" }));

      const resultados = within(await within(dialogo).findByRole("list", { name: "Fichas encontradas" }));
      // La que ya tiene otra cuenta no se puede elegir.
      const yaUnida = resultados.getByText("Pérez, Ana María").closest("li")!;
      expect(within(yaUnida).queryByRole("button", { name: "Elegir esta ficha" })).not.toBeInTheDocument();
      fireEvent.click(within(resultados.getByText("Pérez, Ana").closest("li")!).getByRole("button", { name: "Elegir esta ficha" }));

      expect(
        within(dialogo).getByText(
          "¿Unir la cuenta luis@mail.com con la ficha de Pérez, Ana? Va a poder ver sus reparaciones desde su cuenta.",
        ),
      ).toBeInTheDocument();
      fireEvent.click(within(dialogo).getByRole("button", { name: "Sí, unir" }));

      expect(await screen.findByText(/Cuenta luis@mail.com unida con la ficha de Pérez, Ana\./)).toBeInTheDocument();
      expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
      const post = fetchMock.mock.calls.find(([, init]) => init?.method === "POST")!;
      expect(post[0]).toMatch(/\/api\/v1\/clientes\/c1\/cuenta-web$/);
      expect(JSON.parse(post[1]!.body as string)).toEqual({ cuentaWebId: "w1" });
    });

    it("al vincular muestra el error del servidor (409) y Escape cierra el diálogo", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubConCuentas(["clientes.ver", "clientes.editar"], (url, init) => {
        if (init?.method === "POST")
          return json({ title: "Esa ficha ya está unida a otra cuenta web.", codigo: "cliente_ya_vinculado" }, 409);
        if (url.includes("q=ana")) return json(pagina([ana]));
        return undefined;
      });
      render(<ClientesPage />);

      fireEvent.click(within(await seccionCuentas()).getByRole("button", { name: "Vincular con una ficha" }));
      const dialogo = await screen.findByRole("dialog", { name: "Vincular con una ficha" });
      fireEvent.change(within(dialogo).getByLabelText("Buscar ficha"), { target: { value: "ana" } });
      fireEvent.click(within(dialogo).getByRole("button", { name: "Buscar" }));
      fireEvent.click(await within(dialogo).findByRole("button", { name: "Elegir esta ficha" }));
      fireEvent.click(within(dialogo).getByRole("button", { name: "Sí, unir" }));

      expect(await within(dialogo).findByText("Esa ficha ya está unida a otra cuenta web.")).toBeInTheDocument();

      fireEvent.keyDown(document, { key: "Escape" });
      await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    });

    it("teléfono duplicado: ofrece usar la ficha, anularla (con permiso) y guardar igual", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      const posts: Record<string, unknown>[] = [];
      stubConCuentas(["clientes.ver", "clientes.crear", "clientes.anular"], (_url, init) => {
        if (init?.method !== "POST") return undefined;
        const cuerpo = JSON.parse(init.body as string);
        posts.push(cuerpo);
        return cuerpo.anularClienteId ? json({ ...ana, id: "c10", nombre: "Marta" }, 201) : duplicado();
      });
      render(<ClientesPage />);
      await seccionCuentas();

      fireEvent.click(screen.getByRole("button", { name: "Nuevo cliente" }));
      const form = screen.getByRole("form", { name: "Nuevo cliente" });
      fireEvent.change(within(form).getByLabelText("Nombre"), { target: { value: "Marta" } });
      fireEvent.change(within(form).getByLabelText("Apellido"), { target: { value: "Pérez" } });
      fireEvent.change(within(form).getByLabelText("Teléfono"), { target: { value: "3498 111111" } });
      fireEvent.click(within(form).getByRole("button", { name: "Guardar cliente" }));

      await within(form).findByText(/Ya hay un cliente con ese teléfono:/);
      const coincidencia = within(within(form).getByText(/Pérez, Ana/).closest("li")!);
      expect(coincidencia.getByRole("button", { name: "Usar esta ficha" })).toBeInTheDocument();
      expect(within(form).getAllByRole("button", { name: "Es otra persona: guardar igual" })).toHaveLength(1);

      fireEvent.click(coincidencia.getByRole("button", { name: "Anular esta ficha y crear la nueva" }));
      const dialogo = await screen.findByRole("dialog", { name: "Anular esta ficha y crear la nueva" });
      expect(
        within(dialogo).getByText(
          "La ficha de Pérez, Ana se va a anular. Sus equipos, reparaciones y código de seguimiento pasan a la ficha nueva.",
        ),
      ).toBeInTheDocument();
      fireEvent.click(within(dialogo).getByRole("button", { name: "Sí, anular y crear" }));

      expect(await screen.findByText("Cliente guardado: Pérez, Marta.")).toBeInTheDocument();
      expect(posts).toHaveLength(2);
      expect(posts[0]).not.toHaveProperty("anularClienteId");
      expect(posts[1]).toMatchObject({ nombre: "Marta", telefono: "3498 111111", anularClienteId: "c1", permitirDuplicado: false });
    });

    it("sin clientes.anular no ofrece anular la ficha duplicada", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubConCuentas(["clientes.ver", "clientes.crear"], (_url, init) => (init?.method === "POST" ? duplicado() : undefined));
      render(<ClientesPage />);
      await seccionCuentas();

      fireEvent.click(screen.getByRole("button", { name: "Nuevo cliente" }));
      const form = screen.getByRole("form", { name: "Nuevo cliente" });
      fireEvent.change(within(form).getByLabelText("Nombre"), { target: { value: "Marta" } });
      fireEvent.change(within(form).getByLabelText("Apellido"), { target: { value: "Pérez" } });
      fireEvent.change(within(form).getByLabelText("Teléfono"), { target: { value: "3498 111111" } });
      fireEvent.click(within(form).getByRole("button", { name: "Guardar cliente" }));

      expect(await within(form).findByRole("button", { name: "Usar esta ficha" })).toBeInTheDocument();
      expect(within(form).queryByRole("button", { name: "Anular esta ficha y crear la nueva" })).not.toBeInTheDocument();
      expect(within(form).getByRole("button", { name: "Es otra persona: guardar igual" })).toBeInTheDocument();
    });

    it("si anular falla muestra el mensaje del servidor sin perder las opciones", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubConCuentas(["clientes.ver", "clientes.crear", "clientes.anular"], (_url, init) => {
        if (init?.method !== "POST") return undefined;
        return JSON.parse(init.body as string).anularClienteId
          ? json({ title: "Esa ficha ya está anulada.", codigo: "ficha_anulada" }, 409)
          : duplicado();
      });
      render(<ClientesPage />);
      await seccionCuentas();

      fireEvent.click(screen.getByRole("button", { name: "Nuevo cliente" }));
      const form = screen.getByRole("form", { name: "Nuevo cliente" });
      fireEvent.change(within(form).getByLabelText("Nombre"), { target: { value: "Marta" } });
      fireEvent.change(within(form).getByLabelText("Apellido"), { target: { value: "Pérez" } });
      fireEvent.change(within(form).getByLabelText("Teléfono"), { target: { value: "3498 111111" } });
      fireEvent.click(within(form).getByRole("button", { name: "Guardar cliente" }));
      fireEvent.click(await within(form).findByRole("button", { name: "Anular esta ficha y crear la nueva" }));
      fireEvent.click(within(await screen.findByRole("dialog")).getByRole("button", { name: "Sí, anular y crear" }));

      expect(await within(form).findByText("Esa ficha ya está anulada.")).toBeInTheDocument();
      expect(within(form).getByRole("button", { name: "Usar esta ficha" })).toBeInTheDocument();
      expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    });

    it("'Usar esta ficha' desde 'Nuevo cliente' abre la ficha existente sin vincular nada", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      const fetchMock = stubConCuentas(["clientes.ver", "clientes.crear"], (_url, init) =>
        init?.method === "POST" ? duplicado() : undefined,
      );
      render(<ClientesPage />);
      await seccionCuentas();

      fireEvent.click(screen.getByRole("button", { name: "Nuevo cliente" }));
      const form = screen.getByRole("form", { name: "Nuevo cliente" });
      fireEvent.change(within(form).getByLabelText("Nombre"), { target: { value: "Ana" } });
      fireEvent.change(within(form).getByLabelText("Apellido"), { target: { value: "Pérez" } });
      fireEvent.change(within(form).getByLabelText("Teléfono"), { target: { value: "3498 111111" } });
      fireEvent.click(within(form).getByRole("button", { name: "Guardar cliente" }));
      fireEvent.click(await within(form).findByRole("button", { name: "Usar esta ficha" }));

      await waitFor(() => expect(mocks.push).toHaveBeenCalledWith("/clientes/c1"));
      expect(fetchMock.mock.calls.filter(([, init]) => init?.method === "POST")).toHaveLength(1);
      expect(fetchMock.mock.calls.some(([url]) => url.includes("/cuenta-web"))).toBe(false);
    });

    it("'Usar esta ficha' desde una cuenta web la une con esa ficha y la abre", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      const fetchMock = stubConCuentas(["clientes.ver", "clientes.crear", "clientes.editar"], (url, init) => {
        if (init?.method !== "POST") return undefined;
        return url.includes("/cuenta-web") ? json({ ...ana, cuentaWeb: { id: "w1", email: "luis@mail.com" } }) : duplicado();
      });
      render(<ClientesPage />);

      fireEvent.click(within(await seccionCuentas()).getByRole("button", { name: "Crear ficha" }));
      const form = await screen.findByRole("form", { name: "Nuevo cliente" });
      fireEvent.click(within(form).getByRole("button", { name: "Guardar cliente" }));
      fireEvent.click(await within(form).findByRole("button", { name: "Usar esta ficha" }));

      await waitFor(() => expect(mocks.push).toHaveBeenCalledWith("/clientes/c1"));
      const vincular = fetchMock.mock.calls.find(([url, init]) => init?.method === "POST" && url.includes("/cuenta-web"))!;
      expect(vincular[0]).toMatch(/\/api\/v1\/clientes\/c1\/cuenta-web$/);
      expect(JSON.parse(vincular[1]!.body as string)).toEqual({ cuentaWebId: "w1" });
    });

    it("'Usar esta ficha' desde una cuenta web muestra el error si la ficha ya tiene cuenta", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubConCuentas(["clientes.ver", "clientes.crear", "clientes.editar"], (url, init) => {
        if (init?.method !== "POST") return undefined;
        return url.includes("/cuenta-web")
          ? json({ title: "Esa ficha ya está unida a otra cuenta web.", codigo: "cliente_ya_vinculado" }, 409)
          : duplicado();
      });
      render(<ClientesPage />);

      fireEvent.click(within(await seccionCuentas()).getByRole("button", { name: "Crear ficha" }));
      const form = await screen.findByRole("form", { name: "Nuevo cliente" });
      fireEvent.click(within(form).getByRole("button", { name: "Guardar cliente" }));
      fireEvent.click(await within(form).findByRole("button", { name: "Usar esta ficha" }));

      expect(await within(form).findByText("Esa ficha ya está unida a otra cuenta web.")).toBeInTheDocument();
      expect(mocks.push).not.toHaveBeenCalled();
    });
  });
});
