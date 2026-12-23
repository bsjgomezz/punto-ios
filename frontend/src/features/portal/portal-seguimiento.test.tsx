import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { misComentariosDeEjemplo } from "@/features/comentarios/ejemplos.test-utils";
import { AVISO_FECHA_ESTIMADA } from "@/features/reparaciones/api";
import { formatearMontoPortal, type PortalData, type ReparacionPortal } from "./api";
import { PortalSeguimiento } from "./portal-seguimiento";

const iphone = { marca: "Apple", modelo: "iPhone 13", almacenamiento: "128 GB", color: "Azul", imeiUltimosDigitos: "4321" };
const iphoneViejo = { marca: "Apple", modelo: "iPhone X", almacenamiento: null, color: null, imeiUltimosDigitos: null };

const activa: ReparacionPortal = {
  numero: 101,
  estado: "esperando_aprobacion",
  activa: true,
  equipo: iphone,
  problemaInformado: "Se cayó y no da imagen",
  tiposReparacion: ["pantalla", "otro"],
  otroTipoDescripcion: "Cambio de vidrio trasero",
  fechaEstimadaEntrega: "2026-11-20",
  ingresoEn: "2026-11-10T15:00:00Z",
  entregadoEn: null,
  presupuesto: {
    numero: 2,
    items: [
      { descripcion: "Módulo de pantalla", tipo: "repuesto", monto: 85000 },
      { descripcion: "Colocación", tipo: "mano_obra", monto: 15000 },
    ],
    total: 100000,
    estado: "pendiente",
    respondidoEn: null,
  },
};

const cerrada: ReparacionPortal = {
  numero: 77,
  estado: "entregado",
  activa: false,
  equipo: iphoneViejo,
  problemaInformado: "Batería",
  tiposReparacion: ["bateria"],
  otroTipoDescripcion: null,
  fechaEstimadaEntrega: null,
  ingresoEn: "2026-05-02T12:00:00Z",
  entregadoEn: "2026-05-06T18:00:00Z",
  presupuesto: null,
};

const datos: PortalData = {
  nombre: "Ana",
  apellido: "Gómez",
  equipos: [iphone, iphoneViejo],
  reparaciones: [activa, cerrada],
};

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });

function stubFetch(...respuestas: (() => Promise<Response>)[]) {
  let i = 0;
  const fetchMock = vi.fn<(url: string, init?: RequestInit) => Promise<Response>>(() => {
    const respuesta = respuestas[Math.min(i, respuestas.length - 1)];
    i += 1;
    return respuesta();
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

/** Las consultas del portal; con algo entregado hay además una de comentarios. */
const consultas = (fetchMock: ReturnType<typeof stubFetch>) =>
  fetchMock.mock.calls.filter(([url]) => url.endsWith("/api/v1/portal/consulta"));

const ok = (cuerpo: unknown) => () => Promise.resolve(json(cuerpo));

/** Testing Library normaliza los espacios (Intl usa espacio duro entre "$" y el número). */
const monto = (valor: number) => formatearMontoPortal(valor).replace(/\s+/g, " ");

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.unstubAllEnvs();
  vi.restoreAllMocks();
});

describe("PortalSeguimiento", () => {
  it("muestra el estado de carga mientras consulta", async () => {
    let responder: (r: Response) => void = () => {};
    stubFetch(() => new Promise<Response>((resolve) => (responder = resolve)));

    render(<PortalSeguimiento codigo="CARGA-1" />);
    expect(screen.getByRole("status")).toHaveTextContent("Cargando tus equipos…");

    responder(json(datos));
    expect(await screen.findByRole("heading", { level: 1, name: "Hola, Ana" })).toBeInTheDocument();
  });

  it("consulta sin Authorization y con el código en el cuerpo", async () => {
    const fetchMock = stubFetch(ok(datos));

    render(<PortalSeguimiento codigo="ABCD-EFGH" />);
    await screen.findByRole("heading", { level: 1 });

    expect(consultas(fetchMock)).toHaveLength(1);
    const [url, init] = fetchMock.mock.calls[0];
    expect(url).toMatch(/\/api\/v1\/portal\/consulta$/);
    expect(new Headers(init?.headers).has("Authorization")).toBe(false);
    expect(JSON.parse(String(init?.body))).toEqual({ codigo: "ABCD-EFGH" });
  });

  it("saluda solo con el nombre y muestra las reparaciones en curso con sus datos", async () => {
    stubFetch(ok(datos));
    render(<PortalSeguimiento codigo="LISTO-1" />);

    const saludo = await screen.findByRole("heading", { level: 1 });
    expect(saludo).toHaveTextContent(/^Hola, Ana$/);
    expect(screen.getByText("Acá podés seguir el estado de tus equipos.")).toBeInTheDocument();

    const enCurso = screen.getByRole("region", { name: "En curso" });
    const tarjeta = within(enCurso).getByRole("article", { name: "Orden 101" });
    expect(within(tarjeta).getByText("Esperando aprobación")).toHaveAttribute("data-estado", "esperando_aprobacion");
    expect(within(tarjeta).getByText("Te enviamos el presupuesto: esperamos tu respuesta.")).toBeInTheDocument();
    expect(within(tarjeta).getByText("Apple iPhone 13 · 128 GB · Azul · IMEI …4321")).toBeInTheDocument();
    expect(within(tarjeta).getByText("Se cayó y no da imagen")).toBeInTheDocument();
    expect(within(tarjeta).getByText("Pantalla, Otro: Cambio de vidrio trasero")).toBeInTheDocument();
    expect(within(tarjeta).getByText("20 de noviembre de 2026")).toBeInTheDocument();
    expect(within(tarjeta).getByText(AVISO_FECHA_ESTIMADA)).toBeInTheDocument();

    // Las activas van antes que el historial.
    const historial = screen.getByRole("region", { name: "Historial" });
    expect(enCurso.compareDocumentPosition(historial) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it("muestra el presupuesto pendiente con ítems, total y los botones para responder", async () => {
    stubFetch(ok(datos));
    render(<PortalSeguimiento codigo="PRESU-1" />);

    const presupuesto = await screen.findByRole("region", { name: /Presupuesto/ });
    expect(presupuesto).toHaveTextContent("versión 2");
    expect(within(presupuesto).getByText("Módulo de pantalla")).toBeInTheDocument();
    expect(presupuesto).toHaveTextContent("Repuesto");
    expect(presupuesto).toHaveTextContent("Mano de obra");
    expect(within(presupuesto).getByText(monto(85000))).toBeInTheDocument();
    expect(within(presupuesto).getByText(monto(100000))).toBeInTheDocument();
    expect(within(presupuesto).getByText("Pendiente de tu respuesta")).toBeInTheDocument();
    // S19: con la orden esperando aprobación la leyenda de WhatsApp se reemplazó por los botones.
    expect(within(presupuesto).queryByText("Para responder, comunicate con nosotros por WhatsApp.")).not.toBeInTheDocument();
    expect(within(presupuesto).getByRole("button", { name: "Aceptar reparación" })).toBeEnabled();
    expect(within(presupuesto).getByRole("button", { name: "Rechazar" })).toBeEnabled();
  });

  it("muestra el presupuesto aprobado y el rechazado", async () => {
    const aprobada: ReparacionPortal = {
      ...activa,
      numero: 201,
      estado: "aprobado",
      presupuesto: { ...activa.presupuesto!, estado: "aprobado", respondidoEn: "2026-11-11T14:00:00Z" },
    };
    const rechazada: ReparacionPortal = {
      ...activa,
      numero: 202,
      estado: "devolucion_sin_reparar",
      presupuesto: { ...activa.presupuesto!, estado: "rechazado", respondidoEn: "2026-11-11T14:00:00Z" },
    };
    stubFetch(ok({ ...datos, reparaciones: [aprobada, rechazada] }));
    render(<PortalSeguimiento codigo="PRESU-2" />);

    const tarjetaAprobada = await screen.findByRole("article", { name: "Orden 201" });
    // El chip del estado de la orden también dice "Aprobado": se busca el estado del presupuesto.
    expect(within(tarjetaAprobada).getByText(/^Aprobado/, { selector: ".portal-presupuesto-estado" })).toBeInTheDocument();
    expect(within(tarjetaAprobada).queryByText("Pendiente de tu respuesta")).not.toBeInTheDocument();

    const tarjetaRechazada = screen.getByRole("article", { name: "Orden 202" });
    const estadoRechazo = within(tarjetaRechazada).getByText(/^Rechazado/);
    expect(estadoRechazo).toHaveTextContent(/noviembre de 2026/);
    expect(within(tarjetaRechazada).queryByText("Para responder, comunicate con nosotros por WhatsApp.")).not.toBeInTheDocument();
  });

  it("muestra el historial de las cerradas y la lista de equipos", async () => {
    stubFetch(ok(datos));
    render(<PortalSeguimiento codigo="HIST-1" />);

    const historial = await screen.findByRole("region", { name: "Historial" });
    expect(within(historial).getByText("Orden 77")).toBeInTheDocument();
    expect(within(historial).getByText("Entregado")).toHaveAttribute("data-estado", "entregado");
    expect(historial).toHaveTextContent("Apple iPhone X");
    expect(historial).toHaveTextContent(/Entregado el .*mayo de 2026/);
    expect(within(historial).queryByText(/Presupuesto/)).not.toBeInTheDocument();

    const equipos = screen.getByRole("region", { name: "Tus equipos" });
    expect(within(equipos).getAllByRole("listitem")).toHaveLength(2);
    expect(within(equipos).getByText("Apple iPhone 13 · 128 GB · Azul · IMEI …4321")).toBeInTheDocument();
    expect(screen.getByText("Cualquier consulta, escribinos por WhatsApp.")).toBeInTheDocument();
  });

  it("sin reparaciones lo dice, y muestra igual los equipos", async () => {
    stubFetch(ok({ nombre: "Juan", equipos: [iphone], reparaciones: [] }));
    render(<PortalSeguimiento codigo="VACIO-1" />);

    expect(await screen.findByText("Todavía no tenés reparaciones registradas.")).toBeInTheDocument();
    expect(screen.queryByRole("region", { name: "En curso" })).not.toBeInTheDocument();
    expect(screen.queryByRole("region", { name: "Historial" })).not.toBeInTheDocument();
    expect(screen.getByRole("region", { name: "Tus equipos" })).toHaveTextContent("Apple iPhone 13");
  });

  it("con 404 muestra el mensaje de código inválido y no ofrece reintentar", async () => {
    stubFetch(() => Promise.resolve(json({ title: "Código inválido", codigo: "codigo_invalido" }, 404)));
    render(<PortalSeguimiento codigo="NOEXISTE" />);

    expect(await screen.findByRole("alert")).toHaveTextContent(
      "El código no es válido o ya no está vigente. Revisá el link que te enviamos o pedinos uno nuevo por WhatsApp.",
    );
    expect(screen.queryByRole("button", { name: "Reintentar" })).not.toBeInTheDocument();
  });

  it("con 429 dice cuántos minutos esperar", async () => {
    stubFetch(() =>
      Promise.resolve(json({ title: "Demasiados intentos", codigo: "demasiados_intentos", reintentarEnSegundos: 90 }, 429)),
    );
    render(<PortalSeguimiento codigo="LIMITE-1" />);

    expect(await screen.findByRole("alert")).toHaveTextContent("Hiciste demasiadas consultas. Probá de nuevo en 2 minutos.");
  });

  it("con error de red ofrece reintentar y al hacerlo vuelve a consultar", async () => {
    const fetchMock = stubFetch(() => Promise.reject(new TypeError("Failed to fetch")), ok(datos));
    render(<PortalSeguimiento codigo="RED-1" />);

    expect(await screen.findByRole("alert")).toHaveTextContent(
      "No pudimos cargar la información. Verificá tu conexión e intentá de nuevo.",
    );
    expect(fetchMock).toHaveBeenCalledTimes(1);

    fireEvent.click(screen.getByRole("button", { name: "Reintentar" }));

    expect(await screen.findByRole("heading", { level: 1, name: "Hola, Ana" })).toBeInTheDocument();
    await waitFor(() => expect(consultas(fetchMock)).toHaveLength(2));
  });

  it("no consulta si el código está vacío", () => {
    const fetchMock = stubFetch(ok(datos));
    render(<PortalSeguimiento codigo="   " />);

    expect(screen.getByRole("alert")).toHaveTextContent("El código no es válido");
    expect(fetchMock).not.toHaveBeenCalled();
  });
});

/** Respuestas en orden para cada ruta del portal; la última se repite si se pide de más. */
function stubPortal(rutas: { consulta: (() => Promise<Response>)[]; respuesta?: (() => Promise<Response>)[] }) {
  const indices = { consulta: 0, respuesta: 0 };
  const fetchMock = vi.fn<(url: string, init?: RequestInit) => Promise<Response>>((url) => {
    const ruta = url.endsWith("/portal/presupuesto/respuesta") ? "respuesta" : "consulta";
    const lista = rutas[ruta] ?? [];
    if (lista.length === 0) return Promise.reject(new Error(`Ruta inesperada: ${url}`));
    const respuesta = lista[Math.min(indices[ruta], lista.length - 1)];
    indices[ruta] += 1;
    return respuesta();
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

const llamadasA = (fetchMock: ReturnType<typeof stubPortal>, ruta: RegExp) =>
  fetchMock.mock.calls.filter(([url]) => ruta.test(url));
const RUTA_RESPUESTA = /\/api\/v1\/portal\/presupuesto\/respuesta$/;
const RUTA_CONSULTA = /\/api\/v1\/portal\/consulta$/;

const errorJson = (cuerpo: unknown, status: number) => () => Promise.resolve(json(cuerpo, status));

function datosConRespuesta(estadoOrden: string, estadoPresupuesto: "aprobado" | "rechazado"): PortalData {
  return {
    ...datos,
    reparaciones: [
      {
        ...activa,
        estado: estadoOrden,
        presupuesto: { ...activa.presupuesto!, estado: estadoPresupuesto, respondidoEn: "2026-11-12T10:00:00Z" },
      },
      cerrada,
    ],
  };
}

describe("PortalSeguimiento: responder el presupuesto (S19)", () => {
  it("con el presupuesto pendiente pero la orden en otro estado no hay botones, solo 'Pendiente'", async () => {
    const enDiagnostico: ReparacionPortal = { ...activa, estado: "en_diagnostico" };
    stubPortal({ consulta: [ok({ ...datos, reparaciones: [enDiagnostico] })] });
    render(<PortalSeguimiento codigo="S19-OTRO-ESTADO" />);

    const presupuesto = await screen.findByRole("region", { name: /Presupuesto/ });
    expect(within(presupuesto).getByText("Pendiente")).toHaveAttribute("data-estado", "pendiente");
    expect(within(presupuesto).queryByRole("button")).not.toBeInTheDocument();
  });

  it.each([
    {
      boton: "Aceptar reparación",
      confirmar: "Sí, aceptar",
      grupo: "Confirmar aprobación",
      pregunta: `¿Confirmás que aceptás la reparación de ${monto(100000)}?`,
      aprobado: true,
      estadoOrden: "aprobado",
      estadoPresupuesto: "aprobado" as const,
      exito: "¡Listo! Registramos tu aprobación del presupuesto.",
      textoEstado: /^Aprobado/,
    },
    {
      boton: "Rechazar",
      confirmar: "Sí, rechazar",
      grupo: "Confirmar rechazo",
      pregunta: `¿Confirmás que rechazás el presupuesto de ${monto(100000)}? Vamos a avisarle al taller que no querés avanzar con la reparación.`,
      aprobado: false,
      estadoOrden: "devolucion_sin_reparar",
      estadoPresupuesto: "rechazado" as const,
      exito: "Registramos que rechazaste el presupuesto.",
      textoEstado: /^Rechazado/,
    },
  ])("$boton: confirma en pantalla, envía la respuesta y muestra el estado nuevo", async (caso) => {
    const codigo = `S19-${caso.aprobado ? "APRUEBA" : "RECHAZA"}`;
    const fetchMock = stubPortal({
      consulta: [ok(datos)],
      respuesta: [ok(datosConRespuesta(caso.estadoOrden, caso.estadoPresupuesto))],
    });
    render(<PortalSeguimiento codigo={codigo} />);

    const tarjeta = await screen.findByRole("article", { name: "Orden 101" });
    fireEvent.click(within(tarjeta).getByRole("button", { name: caso.boton }));

    const confirmacion = within(tarjeta).getByRole("dialog", { name: caso.grupo });
    expect(confirmacion).toHaveTextContent(caso.pregunta);
    expect(llamadasA(fetchMock, RUTA_RESPUESTA)).toHaveLength(0);

    fireEvent.click(within(confirmacion).getByRole("button", { name: caso.confirmar }));

    // Mientras envía hay otro status ("Enviando…"): se espera directamente el texto de éxito.
    expect(await within(tarjeta).findByText(caso.exito)).toHaveAttribute("role", "status");
    const posts = llamadasA(fetchMock, RUTA_RESPUESTA);
    expect(posts).toHaveLength(1);
    expect(posts[0][1]?.method).toBe("POST");
    expect(JSON.parse(String(posts[0][1]?.body))).toEqual({
      codigo,
      numeroOrden: 101,
      versionPresupuesto: 2,
      aprobado: caso.aprobado,
    });

    // Los datos mostrados son los que devolvió el backend.
    expect(within(tarjeta).getByText(caso.textoEstado, { selector: ".portal-presupuesto-estado" })).toHaveAttribute(
      "data-estado",
      caso.estadoPresupuesto,
    );
    expect(within(tarjeta).getByText(caso.estadoOrden === "aprobado" ? "Aprobado" : "Devolución sin reparar", { selector: ".estado-chip" })).toBeInTheDocument();
    expect(within(tarjeta).queryByRole("button", { name: caso.boton })).not.toBeInTheDocument();
    expect(within(tarjeta).queryByRole("dialog")).not.toBeInTheDocument();
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();

    // Nunca se manda Authorization: ni en la consulta ni en la respuesta.
    for (const [, init] of fetchMock.mock.calls) expect(new Headers(init?.headers).has("Authorization")).toBe(false);
  });

  it("'Volver' cierra la confirmación sin enviar nada", async () => {
    const fetchMock = stubPortal({ consulta: [ok(datos)], respuesta: [ok(datos)] });
    render(<PortalSeguimiento codigo="S19-VOLVER" />);

    const tarjeta = await screen.findByRole("article", { name: "Orden 101" });
    fireEvent.click(within(tarjeta).getByRole("button", { name: "Rechazar" }));
    fireEvent.click(within(tarjeta).getByRole("button", { name: "Volver" }));

    expect(within(tarjeta).queryByRole("dialog")).not.toBeInTheDocument();
    expect(llamadasA(fetchMock, RUTA_RESPUESTA)).toHaveLength(0);
    expect(within(tarjeta).getByRole("button", { name: "Aceptar reparación" })).toBeEnabled();
  });

  it("solo hay una confirmación abierta: tocar el otro botón la reemplaza", async () => {
    stubPortal({ consulta: [ok(datos)] });
    render(<PortalSeguimiento codigo="S19-UNA-SOLA" />);

    const tarjeta = await screen.findByRole("article", { name: "Orden 101" });
    fireEvent.click(within(tarjeta).getByRole("button", { name: "Aceptar reparación" }));
    fireEvent.click(within(tarjeta).getByRole("button", { name: "Rechazar" }));

    expect(within(tarjeta).getAllByRole("dialog")).toHaveLength(1);
    expect(within(tarjeta).getByRole("dialog", { name: "Confirmar rechazo" })).toBeInTheDocument();
  });

  it("mientras envía deshabilita todos los botones y un doble clic manda una sola respuesta", async () => {
    let responder: (r: Response) => void = () => {};
    const fetchMock = stubPortal({
      consulta: [ok(datos)],
      respuesta: [() => new Promise<Response>((resolve) => (responder = resolve))],
    });
    render(<PortalSeguimiento codigo="S19-DOBLE" />);

    const tarjeta = await screen.findByRole("article", { name: "Orden 101" });
    fireEvent.click(within(tarjeta).getByRole("button", { name: "Aceptar reparación" }));
    const confirmar = within(tarjeta).getByRole("button", { name: "Sí, aceptar" });
    fireEvent.click(confirmar);
    fireEvent.click(confirmar);

    expect(within(tarjeta).getByRole("status")).toHaveTextContent("Enviando…");
    for (const nombre of ["Aceptar reparación", "Rechazar", "Sí, aceptar", "Volver"]) {
      expect(within(tarjeta).getByRole("button", { name: nombre })).toBeDisabled();
    }
    // Ni siquiera reabrir la confirmación con el botón deshabilitado vuelve a enviar.
    fireEvent.click(within(tarjeta).getByRole("button", { name: "Rechazar" }));
    expect(llamadasA(fetchMock, RUTA_RESPUESTA)).toHaveLength(1);

    responder(json(datosConRespuesta("aprobado", "aprobado")));
    expect(await within(tarjeta).findByText("¡Listo! Registramos tu aprobación del presupuesto.")).toBeInTheDocument();
    expect(llamadasA(fetchMock, RUTA_RESPUESTA)).toHaveLength(1);
  });

  it("409 desactualizado: muestra el mensaje y 'Actualizar información' vuelve a consultar y muestra lo nuevo", async () => {
    const version3: PortalData = {
      ...datos,
      reparaciones: [
        { ...activa, presupuesto: { ...activa.presupuesto!, numero: 3, total: 120000 } },
        cerrada,
      ],
    };
    const fetchMock = stubPortal({
      consulta: [ok(datos), ok(version3)],
      respuesta: [errorJson({ title: "El presupuesto cambió", codigo: "presupuesto_desactualizado" }, 409)],
    });
    render(<PortalSeguimiento codigo="S19-DESACT" />);

    const tarjeta = await screen.findByRole("article", { name: "Orden 101" });
    fireEvent.click(within(tarjeta).getByRole("button", { name: "Aceptar reparación" }));
    fireEvent.click(within(tarjeta).getByRole("button", { name: "Sí, aceptar" }));

    expect(await within(tarjeta).findByRole("alert")).toHaveTextContent(
      "El presupuesto cambió mientras lo mirabas. Actualizá la información para ver el nuevo antes de responder.",
    );
    // Responder de nuevo lo mismo no tiene sentido: los botones quedan deshabilitados hasta actualizar.
    expect(within(tarjeta).getByRole("button", { name: "Aceptar reparación" })).toBeDisabled();
    expect(within(tarjeta).getByRole("button", { name: "Rechazar" })).toBeDisabled();
    expect(llamadasA(fetchMock, RUTA_CONSULTA)).toHaveLength(1);

    fireEvent.click(within(tarjeta).getByRole("button", { name: "Actualizar información" }));

    expect(await within(tarjeta).findByText("versión 3", { exact: false })).toBeInTheDocument();
    expect(within(tarjeta).getByText(monto(120000))).toBeInTheDocument();
    expect(llamadasA(fetchMock, RUTA_CONSULTA)).toHaveLength(2);
    expect(within(tarjeta).queryByRole("alert")).not.toBeInTheDocument();
    expect(within(tarjeta).getByRole("button", { name: "Aceptar reparación" })).toBeEnabled();
    expect(llamadasA(fetchMock, RUTA_RESPUESTA)).toHaveLength(1);
  });

  it("error de red: muestra el mensaje, no ofrece actualizar y deja reintentar", async () => {
    const fetchMock = stubPortal({
      consulta: [ok(datos)],
      respuesta: [() => Promise.reject(new TypeError("Failed to fetch")), ok(datosConRespuesta("aprobado", "aprobado"))],
    });
    render(<PortalSeguimiento codigo="S19-RED" />);

    const tarjeta = await screen.findByRole("article", { name: "Orden 101" });
    fireEvent.click(within(tarjeta).getByRole("button", { name: "Aceptar reparación" }));
    fireEvent.click(within(tarjeta).getByRole("button", { name: "Sí, aceptar" }));

    expect(await within(tarjeta).findByRole("alert")).toHaveTextContent(
      "No pudimos registrar tu respuesta. Verificá tu conexión e intentá de nuevo.",
    );
    expect(within(tarjeta).queryByRole("button", { name: "Actualizar información" })).not.toBeInTheDocument();

    const aprobar = within(tarjeta).getByRole("button", { name: "Aceptar reparación" });
    expect(aprobar).toBeEnabled();
    fireEvent.click(aprobar);
    fireEvent.click(within(tarjeta).getByRole("button", { name: "Sí, aceptar" }));

    expect(await within(tarjeta).findByText("¡Listo! Registramos tu aprobación del presupuesto.")).toBeInTheDocument();
    expect(llamadasA(fetchMock, RUTA_RESPUESTA)).toHaveLength(2);
    expect(llamadasA(fetchMock, RUTA_CONSULTA)).toHaveLength(1);
  });

  it("429: dice cuántos minutos esperar y no ofrece actualizar", async () => {
    const fetchMock = stubPortal({
      consulta: [ok(datos)],
      respuesta: [errorJson({ title: "Demasiados intentos", codigo: "demasiados_intentos", reintentarEnSegundos: 90 }, 429)],
    });
    render(<PortalSeguimiento codigo="S19-LIMITE" />);

    const tarjeta = await screen.findByRole("article", { name: "Orden 101" });
    fireEvent.click(within(tarjeta).getByRole("button", { name: "Rechazar" }));
    fireEvent.click(within(tarjeta).getByRole("button", { name: "Sí, rechazar" }));

    expect(
      await within(tarjeta).findByText("Hiciste demasiadas consultas. Probá de nuevo en 2 minutos."),
    ).toHaveAttribute("role", "alert");
    expect(within(tarjeta).queryByRole("button", { name: "Actualizar información" })).not.toBeInTheDocument();
    expect(llamadasA(fetchMock, RUTA_CONSULTA)).toHaveLength(1);
  });
});

describe("PortalSeguimiento: S23.3 (plazo de retiro, devolución y WhatsApp)", () => {
  const fechaPlazo = new Date(2026, 10, 28, 12).toISOString();
  const fechaTexto = "28 de noviembre de 2026";
  const avisoListo = `Tenés hasta el ${fechaTexto} para retirarlo. Si no lo retirás dentro de los 30 días, las piezas empleadas en la reparación se retirarán para cubrir los gastos, y el precio final tendrá un recargo por el espacio que ocupa tu dispositivo y la devaluación de la moneda.`;
  const avisoDevolucion = `Tenés tiempo de retirar tu dispositivo hasta el ${fechaTexto}. Pasados los 30 días, el local se reserva el derecho de admisión del mismo.`;
  const avisoVencido = `El plazo de retiro venció el ${fechaTexto}. Comunicate con el local.`;
  const mensajeRepuesto =
    "Hola, buenas. Soy el cliente Ana Gómez que dejó el dispositivo iPhone 13. Necesito saber si se puede gestionar un repuesto más barato para mi dispositivo. Quedo a la espera.";

  const solo = (reparacion: ReparacionPortal): PortalData => ({ ...datos, reparaciones: [reparacion] });

  const listo: ReparacionPortal = {
    ...activa,
    numero: 102,
    estado: "listo_para_retirar",
    presupuesto: null,
    plazoRetiroHasta: fechaPlazo,
    plazoVencido: false,
  };

  it("muestra el pedido de repuesto más barato con el mensaje exacto y codificado", async () => {
    vi.stubEnv("NEXT_PUBLIC_WHATSAPP_NUMERO", "+54 9 3498 52-2613");
    const fetchMock = stubFetch(ok(solo(activa)));
    render(<PortalSeguimiento codigo="S23-WHATSAPP" />);

    const enlace = await screen.findByRole("link", { name: "Gestionar una reparación más barata" });
    expect(enlace).toHaveAttribute("href", `https://wa.me/5493498522613?text=${encodeURIComponent(mensajeRepuesto)}`);
    expect(enlace).toHaveClass("btn-whatsapp");
    expect(within(screen.getByRole("article", { name: "Orden 101" })).getByRole("button", { name: "Aceptar reparación" })).toHaveClass(
      "portal-btn-aceptar",
    );
    expect(fetchMock).toHaveBeenCalledTimes(1);
  });

  it("oculta el enlace de WhatsApp si el local no tiene número", async () => {
    vi.stubEnv("NEXT_PUBLIC_WHATSAPP_NUMERO", "");
    stubFetch(ok(solo(activa)));
    render(<PortalSeguimiento codigo="S23-SIN-NUMERO" />);

    await screen.findByRole("button", { name: "Aceptar reparación" });
    expect(screen.queryByRole("link", { name: "Gestionar una reparación más barata" })).not.toBeInTheDocument();
  });

  it("destaca 'listo para retirar' y muestra el aviso con la fecha límite", async () => {
    stubFetch(ok(solo(listo)));
    render(<PortalSeguimiento codigo="S23-LISTO" />);

    const tarjeta = await screen.findByRole("article", { name: "Orden 102" });
    expect(tarjeta).toHaveClass("portal-orden-listo");
    expect(within(tarjeta).getByText("¡Tu equipo está listo para retirar!")).toHaveClass("portal-frase-destacada");
    expect(within(tarjeta).getByText(avisoListo)).toBeInTheDocument();
    expect(within(tarjeta).getByRole("alert")).toHaveTextContent(avisoListo);
    const fecha = within(tarjeta).getByText(fechaTexto, { exact: false });
    expect(fecha.tagName).toBe("P");
  });

  it("con el plazo vencido reemplaza la fecha y ofrece WhatsApp", async () => {
    vi.stubEnv("NEXT_PUBLIC_WHATSAPP_NUMERO", "5493498522613");
    stubFetch(ok(solo({ ...listo, plazoVencido: true })));
    render(<PortalSeguimiento codigo="S23-VENCIDO" />);

    const tarjeta = await screen.findByRole("article", { name: "Orden 102" });
    expect(within(tarjeta).getByText(avisoVencido)).toBeInTheDocument();
    expect(within(tarjeta).queryByText(/Tenés hasta el/)).not.toBeInTheDocument();
    expect(within(tarjeta).getByRole("link", { name: "Comunicate por WhatsApp" })).toHaveAttribute(
      "href",
      `https://wa.me/5493498522613?text=${encodeURIComponent(avisoVencido)}`,
    );
  });

  it("sin solución: disculpa, informe del técnico y aviso de devolución", async () => {
    stubFetch(
      ok(
        solo({
          ...listo,
          numero: 103,
          estado: "devolucion_sin_reparar",
          motivoDevolucion: "sin_solucion",
          informeNoRealizado: "No enciende ni con cargador externo.",
        }),
      ),
    );
    render(<PortalSeguimiento codigo="S23-SIN-SOLUCION" />);

    const tarjeta = await screen.findByRole("article", { name: "Orden 103" });
    expect(within(tarjeta).getByText("Lamentamos informarte que no pudimos darle solución a tu dispositivo.")).toBeInTheDocument();
    expect(within(tarjeta).getByRole("region", { name: "Informe del técnico" })).toHaveTextContent(
      "No enciende ni con cargador externo.",
    );
    expect(within(tarjeta).getByText(avisoDevolucion)).toBeInTheDocument();
    expect(within(tarjeta).getByRole("alert")).toHaveTextContent(avisoDevolucion);
  });

  it("rechazo del cliente: texto propio y nunca el informe del técnico", async () => {
    stubFetch(
      ok(
        solo({
          ...listo,
          numero: 104,
          estado: "devolucion_sin_reparar",
          presupuesto: { ...activa.presupuesto!, estado: "rechazado" },
          motivoDevolucion: "rechazado_por_cliente",
          informeNoRealizado: "Nota que no debe mostrarse",
        }),
      ),
    );
    render(<PortalSeguimiento codigo="S23-RECHAZO" />);

    const tarjeta = await screen.findByRole("article", { name: "Orden 104" });
    expect(
      within(tarjeta).getByText("Rechazaste el presupuesto. Tu equipo está listo para que lo retires sin reparar."),
    ).toBeInTheDocument();
    expect(within(tarjeta).queryByText("Informe del técnico")).not.toBeInTheDocument();
    expect(within(tarjeta).queryByText("Nota que no debe mostrarse")).not.toBeInTheDocument();
    expect(within(tarjeta).getByRole("alert")).toHaveTextContent(avisoDevolucion);
  });

  it("el diálogo de rechazo avisa sobre los 30 días, atrapa el foco y Escape lo cierra", async () => {
    const fetchMock = stubPortal({ consulta: [ok(solo(activa))] });
    render(<PortalSeguimiento codigo="S23-DIALOGO" />);

    const tarjeta = await screen.findByRole("article", { name: "Orden 101" });
    fireEvent.click(within(tarjeta).getByRole("button", { name: "Rechazar" }));

    const dialogo = within(tarjeta).getByRole("dialog", { name: "Confirmar rechazo" });
    expect(dialogo).toHaveAttribute("aria-modal", "true");
    expect(dialogo).toHaveTextContent("Pasados los 30 días, el local se reserva el derecho de admisión del mismo.");
    const confirmar = within(dialogo).getByRole("button", { name: "Sí, rechazar" });
    const volver = within(dialogo).getByRole("button", { name: "Volver" });
    expect(document.activeElement).toBe(confirmar);

    fireEvent.keyDown(document.activeElement as Element, { key: "Tab", shiftKey: true });
    expect(document.activeElement).toBe(volver);
    fireEvent.keyDown(document.activeElement as Element, { key: "Tab" });
    expect(document.activeElement).toBe(confirmar);

    fireEvent.keyDown(document.activeElement as Element, { key: "Escape" });
    expect(within(tarjeta).queryByRole("dialog")).not.toBeInTheDocument();
    expect(llamadasA(fetchMock, RUTA_RESPUESTA)).toHaveLength(0);
  });

  it.each([
    ["diagnosticando", "Nuestro técnico está revisando tu equipo."],
    ["aprobado", "Aprobaste el presupuesto. Estamos reparando tu equipo."],
  ])("en %s muestra la frase en lenguaje de cliente", async (estado, frase) => {
    stubFetch(ok(solo({ ...activa, estado, presupuesto: null })));
    render(<PortalSeguimiento codigo={`S23-${estado}`} />);

    const tarjeta = await screen.findByRole("article", { name: "Orden 101" });
    expect(within(tarjeta).getByText(frase)).toBeInTheDocument();
  });
});

describe("comentar una reparación desde el seguimiento", () => {
  const CODIGO = "SECRETO-9";
  const [deLaOrden77] = misComentariosDeEjemplo().paraComentar;

  /** El portal con `portal` y los comentarios con `comentarios`. */
  function stubServidor(comentarios: () => Response, portal: PortalData = datos) {
    const fetchMock = vi.fn(async (url: string, init?: RequestInit) => {
      if (url.endsWith("/api/v1/portal/consulta")) return json(portal);
      if (url.endsWith("/api/v1/portal/comentarios/consulta")) return comentarios();
      if (url.endsWith("/api/v1/portal/comentarios") && init?.method === "POST") return json({ id: "c1", estrellas: 5 }, 201);
      return json({}, 500);
    });
    vi.stubGlobal("fetch", fetchMock);
    return fetchMock;
  }
  const filaDe = (orden: string) => screen.getByText(orden).closest("li")!;

  it("la entregada ofrece comentar en su fila y publica con el código en el cuerpo, nunca en la dirección", async () => {
    const fetchMock = stubServidor(() => json(misComentariosDeEjemplo({ paraComentar: [deLaOrden77] })));
    render(<PortalSeguimiento codigo={CODIGO} />);

    fireEvent.click(await screen.findByRole("button", { name: /^Contanos cómo te fue/ }));
    const fila = within(filaDe("Orden 77"));
    fireEvent.click(fila.getByRole("radio", { name: "5 de 5 estrellas" }));
    fireEvent.change(fila.getByRole("textbox"), { target: { value: "Impecable, volvería a ir." } });
    fireEvent.click(fila.getByRole("button", { name: "Publicar" }));

    expect(await fila.findByText("¡Gracias! Ya se ve en la página.")).toBeInTheDocument();
    expect(fila.queryByRole("button")).not.toBeInTheDocument();
    const [url, init] = fetchMock.mock.lastCall!;
    expect(url).toMatch(/\/api\/v1\/portal\/comentarios$/);
    expect(JSON.parse(String(init?.body))).toEqual({
      codigo: CODIGO,
      id: "rep-77",
      estrellas: 5,
      texto: "Impecable, volvería a ir.",
    });
    expect(fetchMock.mock.calls.some(([direccion]) => direccion.includes(CODIGO))).toBe(false);
    expect(document.body).not.toHaveTextContent("Otras reparaciones");
  });

  it("lo que no encuentra su fila va aparte, abajo", async () => {
    stubServidor(() => json(misComentariosDeEjemplo({ paraComentar: [{ ...deLaOrden77, titulo: "iPhone SE", numero: 5 }] })));
    render(<PortalSeguimiento codigo="APARTE-1" />);
    const aparte = await screen.findByRole("region", { name: "Otras reparaciones" });
    expect(within(aparte).getByText("iPhone SE")).toBeInTheDocument();
    expect(within(aparte).getByRole("button", { name: /^Contanos cómo te fue/ })).toBeInTheDocument();
    expect(within(filaDe("Orden 77")).queryByRole("button")).not.toBeInTheDocument();
  });

  it("con el servidor anterior (404) la pantalla queda como estaba", async () => {
    const fetchMock = stubServidor(() => json({ title: "Not Found" }, 404));
    render(<PortalSeguimiento codigo="ANTES-1" />);
    await screen.findByRole("heading", { level: 1, name: "Hola, Ana" });
    await waitFor(() => expect(fetchMock).toHaveBeenCalledTimes(2));
    expect(screen.queryByRole("button", { name: /Contanos/ })).not.toBeInTheDocument();
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
  });

  it("sin nada entregado no gasta una consulta del límite", async () => {
    const fetchMock = stubServidor(() => json(misComentariosDeEjemplo()), { ...datos, reparaciones: [activa] });
    render(<PortalSeguimiento codigo="SINNADA-1" />);
    await screen.findByRole("heading", { level: 1, name: "Hola, Ana" });
    expect(fetchMock).toHaveBeenCalledTimes(1);
  });
});
