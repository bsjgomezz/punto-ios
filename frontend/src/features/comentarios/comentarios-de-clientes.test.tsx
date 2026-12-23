import { act, cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { API_BASE_URL } from "@/lib/api/config";
import { ComentariosDeClientes } from "./comentarios-de-clientes";
import { comentarioDeEjemplo, paginaDe, variosComentarios } from "./ejemplos.test-utils";

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });

/** Responde cada pedido con la función que toque; el último se repite. */
function stubFetch(...respuestas: (() => Response | Promise<Response>)[]) {
  let pedidos = 0;
  const fetchMock = vi.fn<(url: string) => Promise<Response>>(async () => respuestas[Math.min(pedidos++, respuestas.length - 1)]());
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

afterEach(() => {
  cleanup();
  vi.restoreAllMocks();
  vi.unstubAllGlobals();
});

const seccion = () => screen.findByRole("region", { name: "Lo que dicen nuestros clientes" });
const voces = () => screen.getAllByRole("listitem");

describe("Lo que dicen nuestros clientes", () => {
  it("muestra las palabras y de quién son, sin promedio ni cantidad", async () => {
    stubFetch(() => json(paginaDe([comentarioDeEjemplo({ estrellas: 4 }), comentarioDeEjemplo({ id: "c2", motivo: "compra", equipo: null, mes: "2027-01" })])));
    render(<ComentariosDeClientes />);

    const region = await seccion();
    const [primera, segunda] = voces();
    expect(primera).toHaveTextContent("Texto de prueba número uno.");
    expect(within(primera).getByText("Prueba P.")).toBeInTheDocument();
    expect(within(primera).getByRole("img", { name: "4 de 5 estrellas" })).toBeInTheDocument();
    expect(primera).toHaveTextContent("Reparación · iPhone 13 · diciembre de 2026");
    expect(within(primera).getByText("diciembre de 2026")).toHaveAttribute("datetime", "2026-12");
    expect(segunda).toHaveTextContent("Compra");
    expect(segunda).toHaveTextContent("enero de 2027");
    expect(region).not.toHaveTextContent(/promedio|\d+ comentarios/i);
    expect(screen.queryByRole("button", { name: "Ver más" })).not.toBeInTheDocument();
  });

  it.each([
    ["no hay ninguno", () => json(paginaDe([]))],
    ["el servidor es anterior", () => json({ title: "Not Found" }, 404)],
    ["el servidor falla", () => json({}, 500)],
    ["no hay red", () => Promise.reject(new TypeError("Failed to fetch"))],
    ["la respuesta es rara", () => json({ items: "hola" })],
  ])("si %s no se ve nada", async (_, respuesta) => {
    const fetchMock = stubFetch(respuesta);
    const { container } = render(<ComentariosDeClientes />);
    await waitFor(() => expect(fetchMock).toHaveBeenCalledWith(`${API_BASE_URL}/api/v1/publico/comentarios?page=1&pageSize=12`, expect.anything()));
    await act(async () => {});
    expect(container).toHaveTextContent(/^$/);
    expect(screen.queryByRole("region")).not.toBeInTheDocument();
  });

  it("muestra los tres más nuevos; Ver más muestra el resto y después trae la página que sigue", async () => {
    const fetchMock = stubFetch(
      () => json(paginaDe(variosComentarios(12), 1, 2)),
      // El 12 se repite: entre un pedido y otro alguien comentó.
      () => json(paginaDe(variosComentarios(3, 12), 2, 2)),
    );
    render(<ComentariosDeClientes />);
    await seccion();
    expect(voces()).toHaveLength(3);

    fireEvent.click(screen.getByRole("button", { name: "Ver más" }));
    expect(voces()).toHaveLength(12);
    expect(voces()[3]).toHaveFocus();
    expect(fetchMock).toHaveBeenCalledTimes(1);

    fireEvent.click(screen.getByRole("button", { name: "Ver más" }));
    await waitFor(() => expect(voces()).toHaveLength(14));
    expect(fetchMock.mock.lastCall?.[0]).toContain("page=2&pageSize=12");
    expect(voces()[12]).toHaveFocus();
    await waitFor(() => expect(screen.queryByRole("button", { name: "Ver más" })).not.toBeInTheDocument());
  });

  it("si Ver más falla, avisa ahí y deja probar de nuevo", async () => {
    stubFetch(
      () => json(paginaDe(variosComentarios(12), 1, 2)),
      () => json({}, 500),
      () => json(paginaDe(variosComentarios(1, 13), 2, 2)),
    );
    render(<ComentariosDeClientes />);
    await seccion();
    fireEvent.click(screen.getByRole("button", { name: "Ver más" }));
    fireEvent.click(screen.getByRole("button", { name: "Ver más" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("No pudimos traer más comentarios. Probá de nuevo.");
    fireEvent.click(screen.getByRole("button", { name: "Ver más" }));
    await waitFor(() => expect(voces()).toHaveLength(13));
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
  });

  it("si llegan cuando la persona ya está mirando el final de la página, esperan a que se mueva", async () => {
    vi.spyOn(window, "scrollY", "get").mockReturnValue(900);
    const lugar = vi.spyOn(Element.prototype, "getBoundingClientRect").mockReturnValue({ top: 300 } as DOMRect);
    const fetchMock = stubFetch(() => json(paginaDe([comentarioDeEjemplo()])));
    render(<ComentariosDeClientes />);
    await waitFor(() => expect(fetchMock).toHaveBeenCalled());
    await act(async () => {});
    expect(screen.queryByRole("region")).not.toBeInTheDocument();

    lugar.mockReturnValue({ top: window.innerHeight + 50 } as DOMRect);
    fireEvent.scroll(window);
    expect(await seccion()).toBeInTheDocument();
  });

  it("el texto se muestra como texto, nunca como HTML", async () => {
    const texto = '<img src=x onerror="alert(1)"> <b>hola</b>';
    stubFetch(() => json(paginaDe([comentarioDeEjemplo({ texto, nombre: "<i>Ana</i>" })])));
    render(<ComentariosDeClientes />);
    await seccion();
    expect(screen.getByText(texto)).toBeInTheDocument();
    expect(screen.getByText("<i>Ana</i>")).toBeInTheDocument();
    expect(document.querySelector("img, b, i")).toBeNull();
  });
});
