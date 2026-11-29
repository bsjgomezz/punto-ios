import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  // Referencia estable, como el `user` real del AuthProvider (los efectos dependen de [user]).
  return { getIdToken, user: { email: "a@b.com", getIdToken } };
});

vi.mock("next/navigation", () => ({ useRouter: () => ({ replace: vi.fn(), push: vi.fn() }) }));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user, signOut: vi.fn() }) }));

import { CelularDetalle } from "./celular-detalle";

const base = {
  id: "c1",
  marca: "Apple",
  modelo: "iPhone 13",
  almacenamiento: "128 GB",
  color: "Azul",
  estadoFisico: "muy_bueno",
  saludBateria: 87,
  imeiEnmascarado: "•••••••••••7518",
  defectos: "Rayón en el marco",
  accesorios: ["caja", "cable"],
  otrosAccesorios: "Funda de regalo",
  estado: "borrador",
  estadosDisponibles: ["disponible", "archivado"],
  editable: true,
  fotos: [] as { id: string; creadoEn: string }[],
  creadoEn: "2026-11-29T12:00:00Z",
};

const fotos = (n: number) => Array.from({ length: n }, (_, i) => ({ id: `f${i + 1}`, creadoEn: "2026-11-29T12:00:00Z" }));

function me(permisos: string[]) {
  return { uid: "u", email: "a@b.com", emailVerificado: true, nombre: null, usuarioId: "id", rol: "Gestión", permisos };
}

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });
const pagina = (items: unknown[]) => ({ items, page: 1, pageSize: 50, totalCount: items.length, totalPages: 1 });

type Extra = (url: string, init?: RequestInit) => Response | undefined;

/** Responde /me, la ficha, su historial y las fotos; `extra` atiende primero (POST, PUT, DELETE…). */
function stubApi(permisos: string[], celular: typeof base, extra?: Extra, historial: unknown[] = []) {
  const fetchMock = vi.fn((url: string, init?: RequestInit) => {
    const propia = extra?.(url, init);
    if (propia) return Promise.resolve(propia);
    if (url.includes("/api/v1/me")) return Promise.resolve(json(me(permisos)));
    if (url.includes("/historial")) return Promise.resolve(json(pagina(historial)));
    // Cuerpo como texto: un Blob de jsdom no sirve como cuerpo de Response en todas las versiones de Node.
    if (url.includes("/fotos/")) return Promise.resolve(new Response("jpeg", { status: 200 }));
    return Promise.resolve(json(celular));
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

function stubMiniaturas() {
  // Las fotos usan URL.createObjectURL, que depende del entorno (Node/jsdom): se fija para el test.
  vi.spyOn(URL, "createObjectURL").mockReturnValue("blob:foto");
  vi.spyOn(URL, "revokeObjectURL").mockImplementation(() => {});
}

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
  vi.clearAllMocks();
});

describe("CelularDetalle", () => {
  it("muestra la ficha con el IMEI enmascarado y sin acciones para quien solo ve", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(["celulares.ver"], base);

    render(<CelularDetalle id="c1" />);

    expect(await screen.findByRole("heading", { name: "Apple iPhone 13 128 GB" })).toBeInTheDocument();
    expect(screen.getByLabelText("IMEI enmascarado")).toHaveTextContent("•••••••••••7518");
    expect(screen.getByText("Muy bueno")).toBeInTheDocument();
    expect(screen.getByText("87 %")).toBeInTheDocument();
    expect(screen.getByText("Caja, Cable, Funda de regalo")).toBeInTheDocument();
    expect(screen.getByText("0 de 6 fotos")).toBeInTheDocument();
    await waitFor(() => expect(screen.queryByRole("button", { name: "Ver IMEI" })).not.toBeInTheDocument());
    expect(screen.queryByRole("button", { name: "Editar datos" })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Publicar" })).not.toBeInTheDocument();
    expect(screen.queryByText("Agregar fotos")).not.toBeInTheDocument();
  });

  it("con celulares.ver_imei revela el IMEI completo y lo vuelve a ocultar", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(["celulares.ver", "celulares.ver_imei"], base, (url, init) =>
      init?.method === "POST" && url.endsWith("/api/v1/celulares/c1/imei") ? json({ imei: "490154203237518" }) : undefined,
    );
    render(<CelularDetalle id="c1" />);

    fireEvent.click(await screen.findByRole("button", { name: "Ver IMEI" }));

    expect(await screen.findByLabelText("IMEI completo")).toHaveTextContent("490154203237518");
    expect(fetchMock.mock.calls.some(([url, init]) => url.endsWith("/c1/imei") && init?.method === "POST")).toBe(true);
    fireEvent.click(screen.getByRole("button", { name: "Ocultar" }));
    expect(screen.getByLabelText("IMEI enmascarado")).toHaveTextContent("•••••••••••7518");
  });

  it("publicar sin fotos muestra el aviso del backend", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(["celulares.ver", "celulares.gestionar"], base, (url, init) =>
      init?.method === "POST" && url.endsWith("/estado")
        ? json({ title: "Cargá al menos una foto antes de publicarlo.", codigo: "faltan_fotos" }, 409)
        : undefined,
    );
    render(<CelularDetalle id="c1" />);

    expect(await screen.findByText("Para publicarlo hace falta al menos una foto.")).toBeInTheDocument();
    expect(await screen.findByRole("button", { name: "Archivar" })).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Publicar" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("Cargá al menos una foto antes de publicarlo.");
  });

  it("publicar manda el nuevo estado y avisa el resultado", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubMiniaturas();
    const conFoto = { ...base, fotos: fotos(1) };
    const fetchMock = stubApi(["celulares.ver", "celulares.gestionar"], conFoto, (url, init) =>
      init?.method === "POST" && url.endsWith("/estado")
        ? json({ ...conFoto, estado: "disponible", estadosDisponibles: ["oculto", "borrador"] })
        : undefined,
    );
    render(<CelularDetalle id="c1" />);

    fireEvent.click(await screen.findByRole("button", { name: "Publicar" }));

    expect(await screen.findByText("Estado actualizado: Disponible.")).toBeInTheDocument();
    const [, init] = fetchMock.mock.calls.find(([url, i]) => url.endsWith("/c1/estado") && i?.method === "POST")!;
    expect(JSON.parse(String(init!.body))).toEqual({ nuevoEstado: "disponible" });
  });

  it("un archivado no se edita y ofrece restaurarlo", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(["celulares.ver", "celulares.gestionar"], {
      ...base,
      estado: "archivado",
      estadosDisponibles: ["borrador"],
      editable: false,
    });
    render(<CelularDetalle id="c1" />);

    expect(await screen.findByText('Un celular en estado "Archivado" no se puede editar.')).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Restaurar" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Editar datos" })).not.toBeInTheDocument();
    expect(screen.queryByText("Agregar fotos")).not.toBeInTheDocument();
  });

  it("vendido o reservado no tienen cambios de estado manuales", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(["celulares.ver", "celulares.gestionar"], { ...base, estado: "vendido", estadosDisponibles: [], editable: false });
    render(<CelularDetalle id="c1" />);

    expect(await screen.findByText("Vendido: el estado lo maneja el sistema con las reservas y ventas.")).toBeInTheDocument();
    expect(await screen.findByText('Un celular en estado "Vendido" no se puede editar.')).toBeInTheDocument();
  });

  it("con 6 fotos no ofrece agregar más", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubMiniaturas();
    stubApi(["celulares.ver", "celulares.gestionar"], { ...base, fotos: fotos(6) });
    render(<CelularDetalle id="c1" />);

    expect(await screen.findByText("6 de 6 fotos · la primera es la portada")).toBeInTheDocument();
    await screen.findByRole("button", { name: "Quitar la foto 1" }); // el perfil ya cargó: puede gestionar
    expect(screen.queryByText("Agregar fotos")).not.toBeInTheDocument();
    expect(await screen.findByRole("img", { name: "Portada del celular" })).toBeInTheDocument();
  });

  it("si el backend rechaza la foto por el límite muestra su mensaje", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubMiniaturas();
    stubApi(["celulares.ver", "celulares.gestionar"], { ...base, fotos: fotos(5) }, (url, init) =>
      init?.method === "POST" && url.endsWith("/c1/fotos")
        ? json({ title: "Cada celular admite hasta 6 fotos.", codigo: "maximo_fotos" }, 409)
        : undefined,
    );
    const { container } = render(<CelularDetalle id="c1" />);
    await screen.findByText("5 de 6 fotos · la primera es la portada");
    await screen.findByText("Agregar fotos");

    const entrada = container.querySelector<HTMLInputElement>('input[type="file"]')!;
    fireEvent.change(entrada, { target: { files: [new File(["x"], "a.jpg", { type: "image/jpeg" })] } });

    expect(await screen.findByRole("alert")).toHaveTextContent("Cada celular admite hasta 6 fotos.");
  });

  it("quitar una foto pide confirmación y llama al DELETE", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubMiniaturas();
    const fetchMock = stubApi(["celulares.ver", "celulares.gestionar"], { ...base, fotos: fotos(2) }, (url, init) =>
      init?.method === "DELETE" ? new Response(null, { status: 204 }) : undefined,
    );
    render(<CelularDetalle id="c1" />);

    fireEvent.click(await screen.findByRole("button", { name: "Quitar la foto 2" }));
    fireEvent.click(screen.getByRole("button", { name: "Sí, quitar" }));

    await waitFor(() =>
      expect(fetchMock.mock.calls.some(([url, init]) => init?.method === "DELETE" && url.endsWith("/c1/fotos/f2"))).toBe(true),
    );
  });

  it("editar deja el IMEI como está si no se escribe uno nuevo y muestra el bloqueo del backend", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(["celulares.ver", "celulares.gestionar"], base, (url, init) =>
      init?.method === "PUT"
        ? json({ title: 'Un celular en estado "Vendido" no se puede editar.', codigo: "celular_no_editable" }, 409)
        : undefined,
    );
    render(<CelularDetalle id="c1" />);

    fireEvent.click(await screen.findByRole("button", { name: "Editar datos" }));
    const form = screen.getByRole("form", { name: "Editar celular" });
    expect(within(form).getByLabelText("IMEI nuevo (opcional)")).toHaveAttribute("placeholder", "Sin cambios (termina en 7518)");
    expect(within(form).getByRole("checkbox", { name: "Caja" })).toBeChecked();
    fireEvent.change(within(form).getByLabelText("Modelo"), { target: { value: "iPhone 13 Pro" } });
    fireEvent.click(within(form).getByRole("button", { name: "Guardar cambios" }));

    expect(await within(form).findByRole("alert")).toHaveTextContent('Un celular en estado "Vendido" no se puede editar.');
    const [, init] = fetchMock.mock.calls.find(([, i]) => i?.method === "PUT")!;
    const cuerpo = JSON.parse(String(init!.body));
    expect(cuerpo).toMatchObject({ modelo: "iPhone 13 Pro", actualizarImei: false, accesorios: ["caja", "cable"] });
    expect(cuerpo.imei).toBeUndefined();
  });

  it("el historial muestra los cambios de estado y de datos con nombres legibles", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(["celulares.ver"], base, undefined, [
      {
        id: "h2",
        accion: "estado_cambiado",
        usuarioId: "u1",
        usuario: "Laura",
        fecha: "2026-11-29T13:00:00Z",
        cambios: [{ campo: "estado", anterior: "borrador", nuevo: "disponible" }],
      },
      {
        id: "h1",
        accion: "editado",
        usuarioId: "u1",
        usuario: "Laura",
        fecha: "2026-11-29T12:30:00Z",
        cambios: [{ campo: "estado_fisico", anterior: "bueno", nuevo: "muy_bueno" }],
      },
    ]);
    render(<CelularDetalle id="c1" />);

    const historial = await screen.findByRole("region", { name: "Historial del celular" });
    expect(within(historial).getByText("Estado: Borrador → Disponible")).toBeInTheDocument();
    expect(within(historial).getByText("Datos editados")).toBeInTheDocument();
    expect(within(historial).getByText("Bueno")).toBeInTheDocument();
    expect(within(historial).getByText("Muy bueno")).toBeInTheDocument();
  });
});
