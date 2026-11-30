import { afterEach, describe, expect, it, vi } from "vitest";
import { ApiError } from "@/lib/api/client";
import { ESTADOS } from "@/features/reparaciones/api";
import {
  avisoDePlazoDevolucion,
  avisoDePlazoListo,
  avisoDePlazoVencido,
  consultarPortal,
  convieneActualizarTrasResponder,
  esCodigoInvalido,
  esCodigoInvalidoAlResponder,
  formatearFechaPlazo,
  formatearMontoPortal,
  mensajeDeErrorDelPortal,
  mensajeDeErrorDeRespuesta,
  mensajeDeRepuestoMasBarato,
  responderPresupuestoPortal,
  textoDeEstadoParaCliente,
} from "./api";

const portal = { nombre: "Ana", equipos: [], reparaciones: [] };
const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });

afterEach(() => {
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

describe("mensajeDeErrorDelPortal", () => {
  it("404: código inválido o vencido", () => {
    expect(mensajeDeErrorDelPortal(new ApiError(404, { codigo: "codigo_invalido" }))).toBe(
      "El código no es válido o ya no está vigente. Revisá el link que te enviamos o pedinos uno nuevo por WhatsApp.",
    );
  });

  it("429 con 30 segundos: 1 minuto (singular)", () => {
    const error = new ApiError(429, { codigo: "demasiados_intentos", reintentarEnSegundos: 30 });
    expect(mensajeDeErrorDelPortal(error)).toBe("Hiciste demasiadas consultas. Probá de nuevo en 1 minuto.");
  });

  it("429 con 90 segundos: redondea hacia arriba a 2 minutos", () => {
    const error = new ApiError(429, { codigo: "demasiados_intentos", reintentarEnSegundos: 90 });
    expect(mensajeDeErrorDelPortal(error)).toBe("Hiciste demasiadas consultas. Probá de nuevo en 2 minutos.");
  });

  it("429 sin el dato de espera", () => {
    expect(mensajeDeErrorDelPortal(new ApiError(429, { codigo: "demasiados_intentos" }))).toBe(
      "Hiciste demasiadas consultas. Esperá un momento y volvé a intentar.",
    );
  });

  it("cualquier otro error: mensaje genérico", () => {
    const generico = "No pudimos cargar la información. Verificá tu conexión e intentá de nuevo.";
    expect(mensajeDeErrorDelPortal(new ApiError(500))).toBe(generico);
    expect(mensajeDeErrorDelPortal(new TypeError("Failed to fetch"))).toBe(generico);
  });
});

describe("consultarPortal", () => {
  it("hace POST anónimo a /api/v1/portal/consulta con el código en el cuerpo", async () => {
    const fetchMock = vi.fn<(url: string, init?: RequestInit) => Promise<Response>>(() => Promise.resolve(json(portal)));
    vi.stubGlobal("fetch", fetchMock);

    await expect(consultarPortal("ABCD-1234")).resolves.toEqual(portal);

    expect(fetchMock).toHaveBeenCalledTimes(1);
    const [url, init] = fetchMock.mock.calls[0];
    expect(url).toMatch(/\/api\/v1\/portal\/consulta$/);
    expect(init?.method).toBe("POST");
    expect(JSON.parse(String(init?.body))).toEqual({ codigo: "ABCD-1234" });
    const headers = new Headers(init?.headers);
    expect(headers.has("Authorization")).toBe(false);
    expect(headers.get("Content-Type")).toBe("application/json");
  });

  it("lanza ApiError con el status y el cuerpo del problema", async () => {
    vi.stubGlobal("fetch", vi.fn(() => Promise.resolve(json({ title: "x", codigo: "codigo_invalido" }, 404))));
    await expect(consultarPortal("ERROR-404")).rejects.toMatchObject({ status: 404, problem: { codigo: "codigo_invalido" } });
  });

  it("deduplica consultas en vuelo del mismo código y no cachea las terminadas", async () => {
    let responder: (r: Response) => void = () => {};
    const fetchMock = vi.fn(
      () =>
        new Promise<Response>((resolve) => {
          responder = resolve;
        }),
    );
    vi.stubGlobal("fetch", fetchMock);

    const primera = consultarPortal("DEDUP-1");
    const segunda = consultarPortal(" DEDUP-1 ");
    expect(fetchMock).toHaveBeenCalledTimes(1);

    responder(json(portal));
    await expect(primera).resolves.toEqual(portal);
    await expect(segunda).resolves.toEqual(portal);

    const tercera = consultarPortal("DEDUP-1");
    expect(fetchMock).toHaveBeenCalledTimes(2);
    responder(json(portal));
    await expect(tercera).resolves.toEqual(portal);
  });

  it("el corte de un consumidor no cancela la consulta compartida", async () => {
    let responder: (r: Response) => void = () => {};
    const fetchMock = vi.fn(
      () =>
        new Promise<Response>((resolve) => {
          responder = resolve;
        }),
    );
    vi.stubGlobal("fetch", fetchMock);

    const control = new AbortController();
    const cortada = consultarPortal("CORTE-1", control.signal);
    const otra = consultarPortal("CORTE-1");
    control.abort();

    await expect(cortada).rejects.toMatchObject({ name: "AbortError" });
    responder(json(portal));
    await expect(otra).resolves.toEqual(portal);
    expect(fetchMock).toHaveBeenCalledTimes(1);
  });
});

describe("responderPresupuestoPortal", () => {
  it("hace POST anónimo a /api/v1/portal/presupuesto/respuesta con el cuerpo exacto", async () => {
    const fetchMock = vi.fn<(url: string, init?: RequestInit) => Promise<Response>>(() => Promise.resolve(json(portal)));
    vi.stubGlobal("fetch", fetchMock);

    await expect(responderPresupuestoPortal(" ABCD-1234 ", 101, 2, true)).resolves.toEqual(portal);

    expect(fetchMock).toHaveBeenCalledTimes(1);
    const [url, init] = fetchMock.mock.calls[0];
    expect(url).toMatch(/\/api\/v1\/portal\/presupuesto\/respuesta$/);
    expect(init?.method).toBe("POST");
    expect(JSON.parse(String(init?.body))).toEqual({ codigo: "ABCD-1234", numeroOrden: 101, versionPresupuesto: 2, aprobado: true });
    const headers = new Headers(init?.headers);
    expect(headers.has("Authorization")).toBe(false);
    expect(headers.get("Content-Type")).toBe("application/json");
  });

  it("manda aprobado=false al rechazar y no deduplica (cada llamada va al servidor)", async () => {
    const fetchMock = vi.fn<(url: string, init?: RequestInit) => Promise<Response>>(() => Promise.resolve(json(portal)));
    vi.stubGlobal("fetch", fetchMock);

    await Promise.all([responderPresupuestoPortal("X", 5, 1, false), responderPresupuestoPortal("X", 5, 1, false)]);

    expect(fetchMock).toHaveBeenCalledTimes(2);
    expect(JSON.parse(String(fetchMock.mock.calls[0][1]?.body))).toEqual({
      codigo: "X",
      numeroOrden: 5,
      versionPresupuesto: 1,
      aprobado: false,
    });
  });

  it("lanza ApiError con el status y el código del problema", async () => {
    vi.stubGlobal("fetch", vi.fn(() => Promise.resolve(json({ title: "x", codigo: "presupuesto_desactualizado" }, 409))));
    await expect(responderPresupuestoPortal("X", 5, 1, true)).rejects.toMatchObject({
      status: 409,
      problem: { codigo: "presupuesto_desactualizado" },
    });
  });
});

describe("mensajeDeErrorDeRespuesta", () => {
  const generico = "No pudimos registrar tu respuesta. Verificá tu conexión e intentá de nuevo.";

  it.each([
    {
      status: 409,
      codigo: "presupuesto_desactualizado",
      texto: "El presupuesto cambió mientras lo mirabas. Actualizá la información para ver el nuevo antes de responder.",
    },
    {
      status: 409,
      codigo: "presupuesto_ya_respondido",
      texto: "Este presupuesto ya tiene una respuesta distinta registrada. Si fue un error, escribinos por WhatsApp.",
    },
    {
      status: 409,
      codigo: "fuera_de_esperando_aprobacion",
      texto: "Este presupuesto ya no se puede responder desde acá. Escribinos por WhatsApp si necesitás ayuda.",
    },
    {
      status: 409,
      codigo: "sin_presupuesto_vigente",
      texto: "Este presupuesto ya no se puede responder desde acá. Escribinos por WhatsApp si necesitás ayuda.",
    },
    {
      status: 404,
      codigo: "orden_inexistente",
      texto: "No encontramos esa reparación. Actualizá la información e intentá de nuevo.",
    },
    {
      status: 404,
      codigo: "codigo_invalido",
      texto: "El código no es válido o ya no está vigente. Revisá el link que te enviamos o pedinos uno nuevo por WhatsApp.",
    },
    { status: 400, codigo: "solicitud_invalida", texto: generico },
    { status: 500, codigo: undefined, texto: generico },
  ])("$status $codigo", ({ status, codigo, texto }) => {
    expect(mensajeDeErrorDeRespuesta(new ApiError(status, codigo ? { codigo } : undefined))).toBe(texto);
  });

  it("429: los mismos minutos que la consulta", () => {
    const error = new ApiError(429, { codigo: "demasiados_intentos", reintentarEnSegundos: 90 });
    expect(mensajeDeErrorDeRespuesta(error)).toBe("Hiciste demasiadas consultas. Probá de nuevo en 2 minutos.");
    expect(mensajeDeErrorDeRespuesta(new ApiError(429, { codigo: "demasiados_intentos" }))).toBe(
      "Hiciste demasiadas consultas. Esperá un momento y volvé a intentar.",
    );
  });

  it("error de red: mensaje genérico", () => {
    expect(mensajeDeErrorDeRespuesta(new TypeError("Failed to fetch"))).toBe(generico);
  });
});

describe("orden_inexistente no es código inválido", () => {
  it("esCodigoInvalido y esCodigoInvalidoAlResponder lo distinguen por el código del problema", () => {
    const ordenInexistente = new ApiError(404, { codigo: "orden_inexistente" });
    expect(esCodigoInvalido(ordenInexistente)).toBe(false);
    expect(esCodigoInvalidoAlResponder(ordenInexistente)).toBe(false);
    expect(mensajeDeErrorDelPortal(ordenInexistente)).not.toMatch(/código no es válido/);

    const codigoInvalido = new ApiError(404, { codigo: "codigo_invalido" });
    expect(esCodigoInvalido(codigoInvalido)).toBe(true);
    expect(esCodigoInvalidoAlResponder(codigoInvalido)).toBe(true);
  });

  it("al responder, un 400 no es código inválido (en la consulta sí, como en S18)", () => {
    const solicitudInvalida = new ApiError(400, { codigo: "solicitud_invalida" });
    expect(esCodigoInvalidoAlResponder(solicitudInvalida)).toBe(false);
    expect(esCodigoInvalido(solicitudInvalida)).toBe(true);
  });
});

describe("convieneActualizarTrasResponder", () => {
  it.each(["presupuesto_desactualizado", "presupuesto_ya_respondido", "fuera_de_esperando_aprobacion", "sin_presupuesto_vigente", "orden_inexistente"])(
    "%s: sí",
    (codigo) => {
      expect(convieneActualizarTrasResponder(new ApiError(codigo === "orden_inexistente" ? 404 : 409, { codigo }))).toBe(true);
    },
  );

  it("429, código inválido, 400, 500 y error de red: no", () => {
    expect(convieneActualizarTrasResponder(new ApiError(429, { codigo: "demasiados_intentos" }))).toBe(false);
    expect(convieneActualizarTrasResponder(new ApiError(404, { codigo: "codigo_invalido" }))).toBe(false);
    expect(convieneActualizarTrasResponder(new ApiError(400, { codigo: "solicitud_invalida" }))).toBe(false);
    expect(convieneActualizarTrasResponder(new ApiError(500))).toBe(false);
    expect(convieneActualizarTrasResponder(new TypeError("Failed to fetch"))).toBe(false);
  });
});

describe("textoDeEstadoParaCliente", () => {
  it("tiene una frase para cada estado del catálogo", () => {
    for (const { codigo } of ESTADOS) {
      const texto = textoDeEstadoParaCliente(codigo);
      expect(texto.trim(), codigo).not.toBe("");
      expect(texto, codigo).not.toBe(codigo);
    }
  });

  it("frases clave", () => {
    expect(textoDeEstadoParaCliente("recibido")).toBe("Recibimos tu equipo.");
    expect(textoDeEstadoParaCliente("listo_para_retirar")).toBe("¡Tu equipo está listo para retirar!");
    expect(textoDeEstadoParaCliente("esperando_aprobacion")).toBe("Te enviamos el presupuesto: esperamos tu respuesta.");
    expect(textoDeEstadoParaCliente("entregado")).toBe("Entregado.");
    expect(textoDeEstadoParaCliente("cancelado")).toBe("Cancelada.");
    expect(textoDeEstadoParaCliente("diagnosticando")).toBe("Nuestro técnico está revisando tu equipo.");
    expect(textoDeEstadoParaCliente("aprobado")).toBe("Aprobaste el presupuesto. Estamos reparando tu equipo.");
    expect(textoDeEstadoParaCliente("devolucion_sin_reparar")).toBe(
      "Tu equipo no se va a reparar. Escribinos para coordinar el retiro.",
    );
  });

  it("un estado del flujo anterior se muestra con su nombre de antes", () => {
    expect(textoDeEstadoParaCliente("irreparable")).toBe("Irreparable");
  });

  it("con un estado desconocido devuelve algo (el código tal cual, como nombreDeEstado)", () => {
    expect(textoDeEstadoParaCliente("estado_nuevo")).toBe("estado_nuevo");
    expect(textoDeEstadoParaCliente("toString")).toBe("toString");
  });
});

describe("textos y formatos del portal (S23.3)", () => {
  it("muestra pesos sin centavos y la fecha del plazo en es-AR", () => {
    expect(formatearMontoPortal(100000).replace(/\s+/g, " ")).toBe("$ 100.000");
    expect(formatearFechaPlazo(new Date(2026, 10, 28, 12).toISOString())).toBe("28 de noviembre de 2026");
  });

  it("arma los tres avisos del plazo con la fecha que recibe", () => {
    expect(avisoDePlazoListo("28 de noviembre de 2026")).toBe(
      "Tenés hasta el 28 de noviembre de 2026 para retirarlo. Si no lo retirás dentro de los 30 días, las piezas empleadas en la reparación se retirarán para cubrir los gastos, y el precio final tendrá un recargo por el espacio que ocupa tu dispositivo y la devaluación de la moneda.",
    );
    expect(avisoDePlazoDevolucion("28 de noviembre de 2026")).toBe(
      "Tenés tiempo de retirar tu dispositivo hasta el 28 de noviembre de 2026. Pasados los 30 días, el local se reserva el derecho de admisión del mismo.",
    );
    expect(avisoDePlazoVencido("28 de noviembre de 2026")).toBe(
      "El plazo de retiro venció el 28 de noviembre de 2026. Comunicate con el local.",
    );
  });

  it("el mensaje de WhatsApp usa nombre, apellido y modelo exactos", () => {
    expect(mensajeDeRepuestoMasBarato("Ana", "Gómez", "iPhone 13")).toBe(
      "Hola, buenas. Soy el cliente Ana Gómez que dejó el dispositivo iPhone 13. Necesito saber si se puede gestionar un repuesto más barato para mi dispositivo. Quedo a la espera.",
    );
  });
});
