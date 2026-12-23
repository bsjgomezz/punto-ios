import { act, cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { ConexionContext, type EstadoConexion } from "@/features/pwa/use-conexion";
import { ApiError } from "@/lib/api/client";
import type { MisComentarios } from "./api";
import { Comentar } from "./comentar";
import { misComentariosDeEjemplo } from "./ejemplos.test-utils";
import { useMisComentarios, type FuenteDeComentarios } from "./use-mis-comentarios";

afterEach(cleanup);

const TEXTO = "Me atendieron bárbaro y quedó como nuevo.";
const reparacion = misComentariosDeEjemplo().paraComentar[0];
const soloReparacion = misComentariosDeEjemplo({ paraComentar: [reparacion] });
const hecho = {
  id: "c9",
  tipo: "reparacion" as const,
  referenciaId: reparacion.id,
  titulo: reparacion.titulo,
  numero: reparacion.numero,
  estrellas: 3,
  texto: "Lo que escribí la otra vez.",
  fecha: "2026-12-20T10:00:00Z",
  quitadoPorElLocal: false,
};
const yaHecho = (cambios: Partial<typeof hecho> = {}): MisComentarios =>
  misComentariosDeEjemplo({ paraComentar: [], hechos: [{ ...hecho, ...cambios }] });

function fuenteFalsa(cambios: Partial<FuenteDeComentarios> = {}) {
  return {
    consultar: vi.fn(async () => soloReparacion),
    publicar: vi.fn(async (): Promise<unknown> => ({ ...hecho, estrellas: 4, texto: TEXTO })),
    borrar: vi.fn(async () => undefined),
    ...cambios,
  };
}

function Pantalla({ fuente }: { fuente: FuenteDeComentarios }) {
  const mis = useMisComentarios(fuente);
  return (
    <>
      <h1>Pantalla</h1>
      {mis?.entradas.map((entrada) => (
        <Comentar key={entrada.clave} entrada={entrada} mis={mis} />
      ))}
    </>
  );
}

const montar = (fuente: FuenteDeComentarios, conexion: EstadoConexion = "en-linea") =>
  render(
    <ConexionContext.Provider value={conexion}>
      <Pantalla fuente={fuente} />
    </ConexionContext.Provider>,
  );

const abrir = async () => fireEvent.click(await screen.findByRole("button", { name: /^Contanos cómo te fue/ }));
const campo = () => screen.getByRole("textbox", { name: "Tu comentario" });
const escribir = (texto: string) => fireEvent.change(campo(), { target: { value: texto } });
const elegir = (nombre: string) => fireEvent.click(screen.getByRole("radio", { name: nombre }));
const publicar = () => fireEvent.click(screen.getByRole("button", { name: "Publicar" }));

/** El foco se mueve apenas después de dibujar. */
const conFoco = (elemento: HTMLElement) => waitFor(() => expect(elemento).toHaveFocus());

describe("Comentar una compra o reparación", () => {
  it("abre ahí mismo las estrellas, el texto y cómo va a aparecer el nombre", async () => {
    montar(fuenteFalsa());
    await abrir();

    const estrellas = screen.getByRole("radiogroup", { name: "¿Cuántas estrellas nos das?" });
    const radios = within(estrellas).getAllByRole("radio");
    expect(radios.map((r) => r.closest("label")?.textContent)).toEqual([1, 2, 3, 4, 5].map((n) => `${n} de 5 estrellas`));
    expect(radios[0]).toHaveFocus();
    // Un solo grupo de radios del navegador: las flechas andan solas.
    expect(new Set(radios.map((r) => r.getAttribute("name"))).size).toBe(1);
    expect(screen.getByText(/Se publica como/)).toHaveTextContent("Se publica como Ana P.");
  });

  it("publica una sola vez aunque se toque dos veces, y muestra el comentario", async () => {
    let responder: (v: unknown) => void = () => {};
    const fuente = fuenteFalsa({ publicar: vi.fn(() => new Promise<unknown>((r) => (responder = r))) });
    montar(fuente);
    await abrir();
    elegir("4 de 5 estrellas");
    escribir(`  ${TEXTO}  `);
    publicar();
    fireEvent.submit(campo().closest("form")!);

    expect(fuente.publicar).toHaveBeenCalledTimes(1);
    expect(fuente.publicar).toHaveBeenCalledWith({ tipo: "reparacion", id: "rep-77" }, { estrellas: 4, texto: TEXTO });
    await act(async () => responder({ ...hecho, estrellas: 4, texto: TEXTO }));

    await conFoco(await screen.findByText("¡Gracias! Ya se ve en la página."));
    expect(screen.getByRole("img", { name: "4 de 5 estrellas" })).toBeInTheDocument();
    expect(screen.getByText(TEXTO)).toBeInTheDocument();
    expect(screen.queryByRole("textbox")).not.toBeInTheDocument();
  });

  it("sin estrellas o con un texto corto no manda nada, avisa en el lugar y lleva el foco", async () => {
    const fuente = fuenteFalsa();
    montar(fuente);
    await abrir();
    publicar();
    expect(screen.getByRole("radiogroup")).toHaveAccessibleDescription("Elegí cuántas estrellas nos das.");
    expect(screen.getByRole("radio", { name: "1 de 5 estrellas" })).toHaveFocus();

    elegir("5 de 5 estrellas");
    escribir("corto");
    publicar();
    expect(campo()).toHaveAttribute("aria-invalid", "true");
    expect(campo()).toHaveAccessibleDescription(/al menos 10 caracteres/);
    expect(campo()).toHaveFocus();
    expect(fuente.publicar).not.toHaveBeenCalled();
  });

  it("si falla, queda todo lo escrito y se puede probar de nuevo", async () => {
    const fuente = fuenteFalsa({
      publicar: vi.fn().mockRejectedValueOnce(new TypeError("Failed to fetch")).mockResolvedValueOnce({ ...hecho, texto: TEXTO }),
    });
    montar(fuente);
    await abrir();
    elegir("3 de 5 estrellas");
    escribir(TEXTO);
    publicar();

    expect(await screen.findByRole("alert")).toHaveTextContent("Lo que escribiste sigue acá");
    expect(campo()).toHaveValue(TEXTO);
    expect(screen.getByRole("radio", { name: "3 de 5 estrellas" })).toBeChecked();
    publicar();
    expect(await screen.findByText("¡Gracias! Ya se ve en la página.")).toBeInTheDocument();
  });

  it("con el tope de comentarios del día lo explica y no se pierde lo escrito", async () => {
    const tope = new ApiError(429, {
      title: "Escribiste muchos comentarios hoy. Probá de nuevo mañana.",
      codigo: "demasiadas_consultas",
      reintentarEnSegundos: 50_000,
    });
    montar(fuenteFalsa({ publicar: vi.fn().mockRejectedValue(tope) }));
    await abrir();
    elegir("5 de 5 estrellas");
    escribir(TEXTO);
    publicar();
    expect(await screen.findByRole("alert")).toHaveTextContent("Escribiste muchos comentarios hoy. Probá de nuevo mañana.");
    expect(campo()).toHaveValue(TEXTO);
    expect(screen.getByRole("radio", { name: "5 de 5 estrellas" })).toBeChecked();
  });

  it("un enlace lo marca el servidor, en el texto", async () => {
    montar(fuenteFalsa({ publicar: vi.fn().mockRejectedValue(new ApiError(400, { codigo: "texto_con_enlaces" })) }));
    await abrir();
    elegir("3 de 5 estrellas");
    escribir("Entren a sitio.com que está bueno");
    publicar();
    await waitFor(() => expect(campo()).toHaveAccessibleDescription(/No se pueden poner enlaces/));
    expect(campo()).toHaveFocus();
  });

  it("ya_comentado muestra el que ya está", async () => {
    const consultar = vi.fn<() => Promise<MisComentarios>>().mockResolvedValueOnce(soloReparacion).mockResolvedValueOnce(yaHecho());
    montar(fuenteFalsa({ consultar, publicar: vi.fn().mockRejectedValue(new ApiError(409, { codigo: "ya_comentado" })) }));
    await abrir();
    elegir("5 de 5 estrellas");
    escribir(TEXTO);
    publicar();

    await conFoco(await screen.findByText("Ya habías dejado este comentario."));
    expect(screen.getByText("Lo que escribí la otra vez.")).toBeInTheDocument();
    expect(screen.queryByText(TEXTO)).not.toBeInTheDocument();
  });

  it("cerrar sin publicar conserva el borrador y devuelve el foco", async () => {
    montar(fuenteFalsa());
    await abrir();
    elegir("2 de 5 estrellas");
    escribir("Voy por la mitad");
    fireEvent.click(screen.getByRole("button", { name: "Ahora no" }));
    expect(screen.getByRole("button", { name: /^Contanos cómo te fue/ })).toHaveFocus();
    await abrir();
    expect(campo()).toHaveValue("Voy por la mitad");
    expect(screen.getByRole("radio", { name: "2 de 5 estrellas" })).toBeChecked();
  });

  it("el contador aparece recién cuando queda poco y no corta lo que se pegó", async () => {
    montar(fuenteFalsa());
    await abrir();
    escribir("a".repeat(300));
    expect(screen.queryByText(/^Te quedan/)).not.toBeInTheDocument();
    escribir("a".repeat(420));
    expect(screen.getByText("Te quedan 80")).toBeInTheDocument();
    escribir("a".repeat(503));
    expect(screen.getByText("Te pasaste por 3")).toBeInTheDocument();
    expect(campo()).toHaveValue("a".repeat(503));
  });

  it("sin conexión no se publica y dice por qué", async () => {
    const fuente = fuenteFalsa();
    montar(fuente, "sin-internet");
    await abrir();
    elegir("5 de 5 estrellas");
    escribir(TEXTO);
    expect(screen.getByRole("button", { name: "Publicar" })).toBeDisabled();
    expect(screen.getByText("Sin conexión: esperá a que vuelva para guardar.")).toBeInTheDocument();
    fireEvent.submit(campo().closest("form")!);
    expect(fuente.publicar).not.toHaveBeenCalled();
  });
});

describe("el comentario ya hecho", () => {
  it("se borra con confirmación y se puede escribir otro", async () => {
    const fuente = fuenteFalsa({ consultar: vi.fn(async () => yaHecho()) });
    montar(fuente);
    fireEvent.click(await screen.findByRole("button", { name: "Borrar tu comentario" }));
    const dialogo = screen.getByRole("dialog", { name: "¿Borrar tu comentario?" });
    expect(dialogo).toHaveTextContent("Se quita de la página ahora. Después podés escribir otro.");
    expect(fuente.borrar).not.toHaveBeenCalled();

    const confirmar = within(dialogo).getByRole("button", { name: "Sí, borrar" });
    fireEvent.click(confirmar);
    fireEvent.click(confirmar);
    await conFoco(await screen.findByRole("button", { name: /^Contanos cómo te fue/ }));
    expect(fuente.borrar).toHaveBeenCalledTimes(1);
    expect(fuente.borrar).toHaveBeenCalledWith("c9");
    expect(screen.queryByText("Lo que escribí la otra vez.")).not.toBeInTheDocument();
  });

  it("volver del diálogo no borra nada y devuelve el foco al botón", async () => {
    const fuente = fuenteFalsa({ consultar: vi.fn(async () => yaHecho()) });
    montar(fuente);
    fireEvent.click(await screen.findByRole("button", { name: "Borrar tu comentario" }));
    fireEvent.keyDown(document, { key: "Escape" });
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Borrar tu comentario" })).toHaveFocus();
    expect(fuente.borrar).not.toHaveBeenCalled();
  });

  it("si no se pudo borrar, sigue ahí y avisa", async () => {
    montar(fuenteFalsa({ consultar: vi.fn(async () => yaHecho()), borrar: vi.fn().mockRejectedValue(new TypeError("red")) }));
    fireEvent.click(await screen.findByRole("button", { name: "Borrar tu comentario" }));
    fireEvent.click(screen.getByRole("button", { name: "Sí, borrar" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("No pudimos borrar tu comentario. Probá de nuevo.");
    expect(screen.getByText("Lo que escribí la otra vez.")).toBeInTheDocument();
  });

  it("si mientras tanto lo quitó el local, lo dice en vez de pedir que pruebe de nuevo", async () => {
    const borrar = vi.fn().mockRejectedValue(new ApiError(409, { codigo: "quitado_por_el_local" }));
    montar(fuenteFalsa({ consultar: vi.fn(async () => yaHecho()), borrar }));
    fireEvent.click(await screen.findByRole("button", { name: "Borrar tu comentario" }));
    fireEvent.click(screen.getByRole("button", { name: "Sí, borrar" }));
    await conFoco(await screen.findByText("El local quitó este comentario."));
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
    expect(screen.queryByRole("button")).not.toBeInTheDocument();
  });

  it("si ya lo había borrado desde otro lado, queda borrado", async () => {
    const borrar = vi.fn().mockRejectedValue(new ApiError(404, { codigo: "comentario_inexistente" }));
    montar(fuenteFalsa({ consultar: vi.fn(async () => yaHecho()), borrar }));
    fireEvent.click(await screen.findByRole("button", { name: "Borrar tu comentario" }));
    fireEvent.click(screen.getByRole("button", { name: "Sí, borrar" }));
    expect(await screen.findByRole("button", { name: /^Contanos cómo te fue/ })).toBeInTheDocument();
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
  });

  it("con el código de seguimiento no se puede borrar: no aparece Borrar", async () => {
    montar(fuenteFalsa({ consultar: vi.fn(async () => yaHecho()), borrar: undefined }));
    expect(await screen.findByText("Lo que escribí la otra vez.")).toBeInTheDocument();
    expect(screen.queryByRole("button")).not.toBeInTheDocument();
  });

  it("si lo quitó el local lo dice, y no se puede escribir otro ni borrarlo", async () => {
    montar(fuenteFalsa({ consultar: vi.fn(async () => yaHecho({ quitadoPorElLocal: true })) }));
    expect(await screen.findByText("El local quitó este comentario.")).toBeInTheDocument();
    expect(screen.queryByRole("button")).not.toBeInTheDocument();
  });

  it("el texto se muestra como texto, nunca como HTML", async () => {
    const texto = '<img src=x onerror="alert(1)"> <b>hola</b>';
    montar(fuenteFalsa({ consultar: vi.fn(async () => yaHecho({ texto })) }));
    expect(await screen.findByText(texto)).toBeInTheDocument();
    expect(document.querySelector("img, b")).toBeNull();
  });

  it("si la respuesta de publicar no trae el comentario, se vuelve a pedir para poder borrarlo", async () => {
    const consultar = vi
      .fn<() => Promise<MisComentarios>>()
      .mockResolvedValueOnce(soloReparacion)
      .mockResolvedValueOnce(yaHecho({ texto: TEXTO, estrellas: 5 }));
    montar(fuenteFalsa({ consultar, publicar: vi.fn(async () => undefined) }));
    await abrir();
    elegir("5 de 5 estrellas");
    escribir(TEXTO);
    publicar();
    expect(await screen.findByText("¡Gracias! Ya se ve en la página.")).toBeInTheDocument();
    expect(await screen.findByRole("button", { name: "Borrar tu comentario" })).toBeInTheDocument();
  });
});

describe("servidor anterior o caído", () => {
  it.each([new ApiError(404), new ApiError(500), new TypeError("red")])("con %s la pantalla sigue como estaba", async (error) => {
    const fuente = fuenteFalsa({ consultar: vi.fn().mockRejectedValue(error) });
    const { container } = montar(fuente);
    await waitFor(() => expect(fuente.consultar).toHaveBeenCalled());
    await act(async () => {});
    expect(container).toHaveTextContent(/^Pantalla$/);
  });
});
