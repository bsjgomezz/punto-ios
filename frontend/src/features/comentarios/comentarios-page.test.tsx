import { act, cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { API_BASE_URL } from "@/lib/api/config";
import { PermisosDeSesionContext } from "@/features/auth/permisos-de-sesion";
import { ConexionContext, type EstadoConexion } from "@/features/pwa/use-conexion";

const mocks = vi.hoisted(() => ({ user: { uid: "u", email: "a@b.com", getIdToken: async () => "tok" } }));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ status: "signedIn", user: mocks.user, signOut: vi.fn() }) }));
vi.mock("@/features/auth/session-bar", () => ({ SessionBar: () => null }));

import type { ComentarioDelLocal } from "./api";
import { ComentariosPage } from "./comentarios-page";
import { delLocalDeEjemplo, paginaDe } from "./ejemplos.test-utils";

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });
const TODOS = ["comentarios.gestionar", "reparaciones.ver", "pedidos.ver", "ventas_mostrador.registrar", "celulares.ver"];

let comentarios: ComentarioDelLocal[];
/** Para simular fallas: si devuelve algo, es la respuesta. */
let antes: (metodo: string, ruta: string) => Response | Promise<Response> | null;
const fetchMock = vi.fn<(url: string, init?: RequestInit) => Promise<Response>>();

/** Un local de mentira: borrar y mostrar mueven el comentario de una lista a la otra. */
beforeEach(() => {
  comentarios = [
    delLocalDeEjemplo(),
    delLocalDeEjemplo({ id: "c2", nombre: "Otra P.", texto: "Segundo texto de prueba.", motivo: "compra", equipo: null, referencia: { tipo: "pedido", id: "p1", numero: "PED-000041" } }),
  ];
  antes = () => null;
  fetchMock.mockReset();
  fetchMock.mockImplementation(async (url, init) => {
    const { pathname, searchParams } = new URL(url);
    const respuesta = antes(init?.method ?? "GET", pathname);
    if (respuesta) return respuesta;
    const accion = /\/api\/v1\/comentarios\/([^/]+)\/(borrar|mostrar)$/.exec(pathname);
    if (accion) {
      const borrado = accion[2] === "borrar";
      comentarios = comentarios.map((c) =>
        c.id === accion[1]
          ? { ...c, estado: borrado ? "borrado" : "visible", borradoPor: borrado ? "Lucía" : null, borradoEn: borrado ? "2026-12-23T12:00:00Z" : null }
          : c,
      );
      return json(comentarios.find((c) => c.id === accion[1]));
    }
    const q = (searchParams.get("q") ?? "").toLowerCase();
    const items = comentarios.filter(
      (c) => (c.estado === "borrado") === (searchParams.get("estado") === "borrados") && `${c.nombre} ${c.texto}`.toLowerCase().includes(q),
    );
    return json(paginaDe(items));
  });
  vi.stubGlobal("fetch", fetchMock);
});
afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

const montar = (permisos = TODOS, conexion: EstadoConexion = "en-linea") =>
  render(
    <ConexionContext.Provider value={conexion}>
      <PermisosDeSesionContext.Provider value={permisos}>
        <ComentariosPage />
      </PermisosDeSesionContext.Provider>
    </ConexionContext.Provider>,
  );
const filaDe = async (nombre: string) => (await screen.findByText(nombre)).closest("li")!;
const llamadasA = (metodo: string, fin: string) =>
  fetchMock.mock.calls.filter(([url, init]) => (init?.method ?? "GET") === metodo && url.replace(API_BASE_URL, "").endsWith(fin));

/** El foco se mueve apenas después de dibujar. */
const conFoco = (elemento: HTMLElement) => waitFor(() => expect(elemento).toHaveFocus());

describe("Ajustes → Comentarios", () => {
  it("muestra los publicados con sus estrellas, el texto y de qué fue", async () => {
    montar();
    const fila = within(await filaDe("Prueba P."));
    expect(fila.getByRole("img", { name: "4 de 5 estrellas" })).toBeInTheDocument();
    expect(fila.getByText("Texto de prueba para el local.")).toBeInTheDocument();
    expect(fila.getByText(/Reparación · iPhone 13/)).toBeInTheDocument();
    expect(screen.getByText("2 comentarios publicados")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Publicados" })).toHaveAttribute("aria-pressed", "true");
  });

  it.each([
    ["reparacion", "1042", "reparaciones.ver", "Orden 1042", "/reparaciones/x1"],
    ["pedido", "PED-000041", "pedidos.ver", "Pedido PED-000041", "/pedidos/x1"],
    ["venta", "V-000123", "ventas_mostrador.registrar", "Venta V-000123", "/mostrador?venta=x1"],
    ["celular", null, "celulares.ver", "Venta de celular", "/celulares/x1"],
  ] as const)("%s: enlaza la compra solo si el usuario la puede ver", async (tipo, numero, permiso, texto, href) => {
    comentarios = [delLocalDeEjemplo({ referencia: { tipo, id: "x1", numero } })];
    montar(["comentarios.gestionar", permiso]);
    expect(await screen.findByRole("link", { name: texto })).toHaveAttribute("href", href);
    cleanup();

    montar(TODOS.filter((p) => p !== permiso));
    const fila = within(await filaDe("Prueba P."));
    expect(fila.queryByRole("link")).not.toBeInTheDocument();
    expect(fila.getByText(new RegExp(texto))).toBeInTheDocument();
  });

  it("borrar pide confirmar, sale una sola vez y se puede volver a mostrar desde Borrados", async () => {
    montar();
    fireEvent.click(within(await filaDe("Prueba P.")).getByRole("button", { name: "Borrar el comentario de Prueba P." }));
    const dialogo = screen.getByRole("dialog", { name: "¿Borrar el comentario de Prueba P.?" });
    expect(dialogo).toHaveTextContent("Se quita de la página ahora.");
    expect(llamadasA("POST", "/borrar")).toHaveLength(0);

    const confirmar = within(dialogo).getByRole("button", { name: "Sí, borrar" });
    fireEvent.click(confirmar);
    fireEvent.click(confirmar);
    const aviso = await screen.findByText("Listo: el comentario de Prueba P. ya no se ve en la página. Si fue un error, está en Borrados.");
    await conFoco(aviso);
    await waitFor(() => expect(screen.queryByText("Texto de prueba para el local.")).not.toBeInTheDocument());
    expect(screen.getByText("1 comentario publicado")).toBeInTheDocument();
    expect(llamadasA("POST", "/comentarios/c1/borrar")).toHaveLength(1);

    fireEvent.click(screen.getByRole("button", { name: "Borrados" }));
    const borrado = within(await filaDe("Prueba P."));
    expect(borrado.getByText(/Lo borró Lucía el 23 dic 2026/)).toBeInTheDocument();
    fireEvent.click(borrado.getByRole("button", { name: "Volver a mostrar el comentario de Prueba P." }));
    expect(await screen.findByText("Listo: el comentario de Prueba P. se ve de nuevo en la página.")).toBeInTheDocument();
    expect(await screen.findByText("No hay comentarios borrados.")).toBeInTheDocument();
    expect(llamadasA("POST", "/comentarios/c1/mostrar")).toHaveLength(1);
  });

  it("Escape cierra la confirmación sin borrar y el foco vuelve a Borrar", async () => {
    montar();
    const boton = within(await filaDe("Prueba P.")).getByRole("button", { name: /^Borrar/ });
    fireEvent.click(boton);
    fireEvent.keyDown(document, { key: "Escape" });
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    await waitFor(() => expect(screen.getByRole("button", { name: "Borrar el comentario de Prueba P." })).toHaveFocus());
    expect(llamadasA("POST", "/borrar")).toHaveLength(0);
  });

  it("si no se pudo borrar, el comentario sigue ahí y lo dice", async () => {
    antes = (metodo) => (metodo === "POST" ? json({}, 500) : null);
    montar();
    fireEvent.click(within(await filaDe("Prueba P.")).getByRole("button", { name: /^Borrar/ }));
    fireEvent.click(screen.getByRole("button", { name: "Sí, borrar" }));
    const fila = within(await filaDe("Prueba P."));
    expect(await fila.findByRole("alert")).toHaveTextContent("No se pudo borrar: se sigue viendo en la página. Probá de nuevo.");
  });

  it("si el cliente ya lo había borrado, sale de la lista y lo dice", async () => {
    antes = (metodo) => {
      if (metodo !== "POST") return null;
      comentarios = comentarios.slice(1);
      return json({ title: "No encontramos ese comentario.", codigo: "comentario_inexistente" }, 404);
    };
    montar();
    fireEvent.click(within(await filaDe("Prueba P.")).getByRole("button", { name: /^Borrar/ }));
    fireEvent.click(screen.getByRole("button", { name: "Sí, borrar" }));
    await conFoco(await screen.findByText("El comentario de Prueba P. ya no está: lo borró el cliente."));
    await waitFor(() => expect(screen.getByText("1 comentario publicado")).toBeInTheDocument());
    expect(screen.queryByText("Texto de prueba para el local.")).not.toBeInTheDocument();
  });

  it("sin conexión no se puede borrar ni volver a mostrar", async () => {
    comentarios[1] = { ...comentarios[1], estado: "borrado", borradoEn: "2026-12-23T12:00:00Z", borradoPor: null };
    montar(TODOS, "sin-internet");
    expect(within(await filaDe("Prueba P.")).getByRole("button", { name: /^Borrar/ })).toBeDisabled();
    fireEvent.click(screen.getByRole("button", { name: "Borrados" }));
    const borrado = within(await filaDe("Otra P."));
    expect(borrado.getByRole("button", { name: /^Volver a mostrar/ })).toBeDisabled();
    expect(borrado.getByText("Borrado el 23 dic 2026")).toBeInTheDocument();
  });

  it("busca por nombre o palabra y se puede quitar el filtro", async () => {
    montar();
    await filaDe("Prueba P.");
    fireEvent.change(screen.getByRole("searchbox", { name: "Buscar comentarios" }), { target: { value: "segundo" } });
    fireEvent.submit(screen.getByRole("search"));
    await waitFor(() => expect(screen.queryByText("Prueba P.")).not.toBeInTheDocument());
    expect(screen.getByText("Otra P.")).toBeInTheDocument();
    fireEvent.change(screen.getByRole("searchbox"), { target: { value: "zzz" } });
    fireEvent.submit(screen.getByRole("search"));
    expect(await screen.findByText("Ningún comentario coincide con la búsqueda.")).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Quitar filtro" }));
    expect(await screen.findByText("Prueba P.")).toBeInTheDocument();
  });

  it("vacío lo explica; sin permiso y con el servidor caído, también", async () => {
    comentarios = [];
    montar();
    expect(await screen.findByText("Todavía no hay comentarios. Cuando un cliente deje uno, lo vas a ver acá.")).toBeInTheDocument();
    cleanup();

    antes = () => json({ title: "x" }, 403);
    montar([]);
    expect(await screen.findByRole("alert")).toHaveTextContent("Tu rol no permite ver los comentarios.");
    cleanup();

    antes = () => json({}, 500);
    montar();
    expect(await screen.findByRole("alert")).toHaveTextContent("No se pudieron cargar los comentarios.");
    antes = () => null;
    comentarios = [delLocalDeEjemplo()];
    fireEvent.click(screen.getByRole("button", { name: "Reintentar" }));
    expect(await screen.findByText("Prueba P.")).toBeInTheDocument();
  });

  it("al borrar el último de una página vuelve a la anterior", async () => {
    let quedan = 21;
    antes = (metodo, ruta) => {
      if (metodo === "POST") {
        quedan = 20;
        return null;
      }
      const page = Number(new URL(fetchMock.mock.lastCall![0]).searchParams.get("page"));
      const items = page === 1 ? [comentarios[1]] : quedan > 20 ? [comentarios[0]] : [];
      return ruta.endsWith("/comentarios") ? json({ items, page, pageSize: 20, totalCount: quedan, totalPages: quedan > 20 ? 2 : 1 }) : null;
    };
    montar();
    await filaDe("Otra P.");
    fireEvent.click(screen.getByRole("button", { name: "Siguiente" }));
    fireEvent.click(within(await filaDe("Prueba P.")).getByRole("button", { name: /^Borrar/ }));
    fireEvent.click(screen.getByRole("button", { name: "Sí, borrar" }));
    expect(await screen.findByText("Otra P.")).toBeInTheDocument();
    await act(async () => {});
    expect(screen.queryByRole("button", { name: "Siguiente" })).not.toBeInTheDocument();
  });

  it("el texto se muestra como texto, nunca como HTML", async () => {
    const texto = '<img src=x onerror="alert(1)"> <b>hola</b>';
    comentarios = [delLocalDeEjemplo({ texto })];
    montar();
    expect(await screen.findByText(texto)).toBeInTheDocument();
    expect(document.querySelector("li img, li b")).toBeNull();
  });
});
