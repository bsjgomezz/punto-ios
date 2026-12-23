import { cleanup, fireEvent, render, screen, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { renderConservada } from "@/lib/pantalla-conservada.test-utils";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  return { getIdToken, user: { email: "a@b.com", getIdToken } };
});

vi.mock("next/navigation", () => ({ useRouter: () => ({ replace: vi.fn(), push: vi.fn() }) }));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user, signOut: vi.fn() }) }));

import { ProveedoresPage } from "./proveedores-page";

const rosario = { id: "p1", nombre: "Repuestos Rosario", telefono: "341 555-1234", nota: "Entrega los martes", activo: true };
const viejo = { id: "p2", nombre: "Celu Parts", telefono: null, nota: null, activo: false };

function me(permisos: string[]) {
  return { uid: "u", email: "a@b.com", emailVerificado: true, nombre: null, usuarioId: "id", rol: "Gestión", permisos };
}

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });
const pagina = (items: unknown[]) => ({ items, page: 1, pageSize: 20, totalCount: items.length, totalPages: 1 });

type Extra = (url: string, init?: RequestInit) => Response | undefined;

function stubApi(permisos: string[], extra?: Extra) {
  const fetchMock = vi.fn((url: string, init?: RequestInit) => {
    const propia = extra?.(url, init);
    if (propia) return Promise.resolve(propia);
    if (url.includes("/api/v1/me")) return Promise.resolve(json(me(permisos)));
    if (url.includes("/api/v1/proveedores/listado")) {
      const conInactivos = url.includes("incluirInactivos=true");
      return Promise.resolve(json(pagina(conInactivos ? [viejo, rosario] : [rosario])));
    }
    return Promise.resolve(json({}, 404));
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

const posts = (fetchMock: ReturnType<typeof stubApi>) =>
  fetchMock.mock.calls.filter(([, init]) => init?.method === "POST").map(([url, init]) => ({ url: String(url), init: init! }));

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.clearAllMocks();
});

describe("ProveedoresPage", () => {
  it("lista los activos con teléfono, nota y estado; sin compras.gestionar no ofrece cambios", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(["compras.ver"]);

    render(<ProveedoresPage />);

    const fila = await screen.findByRole("listitem", { name: "Repuestos Rosario" });
    expect(fila).toHaveTextContent("341 555-1234");
    expect(fila).toHaveTextContent("Entrega los martes");
    expect(within(fila).getByText("Activo")).toHaveAttribute("data-estado", "activo");
    expect(screen.queryByRole("button", { name: "Nuevo proveedor" })).not.toBeInTheDocument();
    expect(within(fila).queryByRole("button")).not.toBeInTheDocument();

    fireEvent.click(screen.getByLabelText("Mostrar dados de baja"));
    const baja = await screen.findByRole("listitem", { name: "Celu Parts" });
    expect(within(baja).getByText("Dado de baja")).toHaveAttribute("data-estado", "inactivo");
    expect(fetchMock.mock.calls.some(([url]) => String(url).includes("incluirInactivos=true"))).toBe(true);
  });

  it("al volver sin internet, el proveedor que se estaba editando sigue ahí", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    let caido = false;
    stubApi(["compras.ver", "compras.gestionar"], () => (caido ? json({ title: "x" }, 503) : undefined));
    const { irse, volver } = renderConservada(() => <ProveedoresPage />);
    fireEvent.click(await screen.findByRole("button", { name: "Editar Repuestos Rosario" }));
    fireEvent.change(screen.getByLabelText(/^Teléfono/), { target: { value: "341 999" } });
    irse();
    caido = true;
    volver();
    await new Promise((r) => setTimeout(r, 20));
    expect(screen.getByLabelText(/^Teléfono/)).toHaveValue("341 999");
  });

  it("da de alta un proveedor con nombre, teléfono y nota", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(["compras.ver", "compras.gestionar"], (url, init) =>
      init?.method === "POST" && url.endsWith("/api/v1/proveedores")
        ? json({ id: "p3", nombre: "Importadora Sur", telefono: "11 4444-0000", nota: null, activo: true }, 201)
        : undefined,
    );

    render(<ProveedoresPage />);

    fireEvent.click(await screen.findByRole("button", { name: "Nuevo proveedor" }));
    const form = screen.getByRole("form", { name: "Nuevo proveedor" });
    fireEvent.change(within(form).getByLabelText("Nombre"), { target: { value: "  Importadora   Sur " } });
    fireEvent.change(within(form).getByLabelText("Teléfono (opcional)"), { target: { value: "11 4444-0000" } });
    fireEvent.click(within(form).getByRole("button", { name: "Guardar proveedor" }));

    expect(await screen.findByText("Proveedor agregado: Importadora Sur.")).toBeInTheDocument();
    const [alta] = posts(fetchMock);
    expect(JSON.parse(String(alta.init.body))).toEqual({ nombre: "Importadora Sur", telefono: "11 4444-0000" });
    expect(screen.queryByRole("form", { name: "Nuevo proveedor" })).not.toBeInTheDocument();
  });

  it("si el nombre ya existe muestra el aviso en el formulario", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(["compras.ver", "compras.gestionar"], (url, init) =>
      init?.method === "POST" ? json({ codigo: "proveedor_existente", title: "Ya existe.", proveedor: rosario }, 409) : undefined,
    );

    render(<ProveedoresPage />);

    fireEvent.click(await screen.findByRole("button", { name: "Nuevo proveedor" }));
    const form = screen.getByRole("form", { name: "Nuevo proveedor" });
    fireEvent.change(within(form).getByLabelText("Nombre"), { target: { value: "repuestos rosario" } });
    fireEvent.click(within(form).getByRole("button", { name: "Guardar proveedor" }));

    expect(await within(form).findByRole("alert")).toHaveTextContent("Ya hay un proveedor con ese nombre");
  });

  it("da de baja y vuelve a dar de alta", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(["compras.ver", "compras.gestionar"], (url, init) => {
      if (init?.method === "POST" && url.endsWith("/p1/baja")) return json({ ...rosario, activo: false });
      if (init?.method === "POST" && url.endsWith("/p2/alta")) return json({ ...viejo, activo: true });
      return undefined;
    });

    render(<ProveedoresPage />);

    fireEvent.click(await screen.findByRole("button", { name: "Dar de baja a Repuestos Rosario" }));
    expect(await screen.findByText("Repuestos Rosario quedó dado de baja.")).toBeInTheDocument();

    fireEvent.click(screen.getByLabelText("Mostrar dados de baja"));
    fireEvent.click(await screen.findByRole("button", { name: "Volver a dar de alta a Celu Parts" }));
    expect(await screen.findByText("Celu Parts volvió a estar dado de alta.")).toBeInTheDocument();

    expect(posts(fetchMock).map((p) => p.url.replace(/^.*\/api\/v1/, ""))).toEqual(["/proveedores/p1/baja", "/proveedores/p2/alta"]);
  });

  it("edita en el lugar", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(["compras.ver", "compras.gestionar"], (url, init) =>
      init?.method === "PUT" ? json({ ...rosario, telefono: "341 000-0000" }) : undefined,
    );

    render(<ProveedoresPage />);

    fireEvent.click(await screen.findByRole("button", { name: "Editar Repuestos Rosario" }));
    const form = screen.getByRole("form", { name: "Editar Repuestos Rosario" });
    fireEvent.change(within(form).getByLabelText("Teléfono (opcional)"), { target: { value: "341 000-0000" } });
    fireEvent.click(within(form).getByRole("button", { name: "Guardar cambios" }));

    expect(await screen.findByText("Cambios guardados: Repuestos Rosario.")).toBeInTheDocument();
    const put = fetchMock.mock.calls.find(([, init]) => init?.method === "PUT")!;
    expect(String(put[0])).toContain("/api/v1/proveedores/p1");
    expect(JSON.parse(String(put[1]!.body))).toEqual({ nombre: "Repuestos Rosario", telefono: "341 000-0000", nota: "Entrega los martes" });
  });
});
