import { cleanup, fireEvent, render, screen, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { SolicitarReparacionForm } from "./solicitar-reparacion-form";

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });
const NUMERO = "5493498522613";

const validos = {
  nombre: "Ana",
  apellido: "Pérez",
  telefono: "3498 111111",
  modelo: "iPhone 13 Pro",
  problema: "La pantalla dejó de responder al tacto.",
};

function completar(datos: typeof validos = validos) {
  fireEvent.change(screen.getByLabelText("Nombre"), { target: { value: datos.nombre } });
  fireEvent.change(screen.getByLabelText("Apellido"), { target: { value: datos.apellido } });
  fireEvent.change(screen.getByLabelText("Teléfono (WhatsApp)"), { target: { value: datos.telefono } });
  fireEvent.change(screen.getByLabelText("Modelo del equipo"), { target: { value: datos.modelo } });
  fireEvent.change(screen.getByLabelText("¿Qué le pasa?"), { target: { value: datos.problema } });
}

function stubFetch(respuesta: () => Promise<Response>) {
  const fetchMock = vi.fn<(url: string, init?: RequestInit) => Promise<Response>>(() => respuesta());
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

beforeEach(() => {
  vi.stubEnv("NEXT_PUBLIC_WHATSAPP_NUMERO", NUMERO);
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.unstubAllEnvs();
  vi.clearAllMocks();
});

describe("SolicitarReparacionForm", () => {
  it("muestra la bajada y valida cada campo junto a él sin llamar al backend", () => {
    const fetchMock = stubFetch(async () => json({ numeroOrden: 1 }, 202));
    render(<SolicitarReparacionForm />);

    fireEvent.click(screen.getByRole("button", { name: "Enviar pedido" }));

    expect(screen.getByText("Escribí tu nombre (hasta 60 caracteres).")).toBeInTheDocument();
    expect(screen.getByText("Escribí tu apellido (hasta 60 caracteres).")).toBeInTheDocument();
    expect(screen.getByText("Escribí un teléfono de WhatsApp válido (al menos 8 dígitos).")).toBeInTheDocument();
    expect(screen.getByText("Escribí el modelo (por ejemplo, iPhone 13 Pro).")).toBeInTheDocument();
    expect(screen.getByText("Contanos qué le pasa con 10 a 1000 caracteres.")).toBeInTheDocument();
    expect(screen.getByLabelText("Nombre")).toHaveAttribute("aria-invalid", "true");
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("cuenta los caracteres del problema y limpia el error al corregir el campo", () => {
    stubFetch(async () => json({ numeroOrden: 1 }, 202));
    render(<SolicitarReparacionForm />);

    const problema = screen.getByLabelText("¿Qué le pasa?");
    fireEvent.change(problema, { target: { value: "No carga" } });
    expect(screen.getByText("8/1000")).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Enviar pedido" }));
    expect(screen.getByText("Contanos qué le pasa con 10 a 1000 caracteres.")).toBeInTheDocument();

    fireEvent.change(problema, { target: { value: validos.problema } });
    expect(screen.queryByText("Contanos qué le pasa con 10 a 1000 caracteres.")).not.toBeInTheDocument();
  });

  it("envía el pedido anónimo con los datos y el tiempo desde que se montó", async () => {
    const fetchMock = stubFetch(async () => json({ numeroOrden: 1 }, 202));
    render(<SolicitarReparacionForm />);
    completar();

    fireEvent.click(screen.getByRole("button", { name: "Enviar pedido" }));

    expect(await screen.findByText(/¡Listo! Recibimos tu pedido N° 1\./)).toBeInTheDocument();
    const [url, init] = fetchMock.mock.calls[0];
    expect(url).toContain("/api/v1/publico/solicitudes-reparacion");
    expect(new Headers(init?.headers).has("Authorization")).toBe(false);
    const body = JSON.parse(String(init?.body));
    expect(body).toMatchObject({ ...validos, sitioWeb: "" });
    expect(body.marca).toBeUndefined();
    expect(typeof body.abiertoHaceMs).toBe("number");
    expect(body.abiertoHaceMs).toBeGreaterThanOrEqual(0);
  });

  it("el campo trampa no es visible ni accesible", () => {
    const { container } = render(<SolicitarReparacionForm />);
    const trampa = container.querySelector<HTMLInputElement>('input[name="sitioWeb"]');

    expect(trampa).not.toBeNull();
    expect(trampa).toHaveAttribute("aria-hidden", "true");
    expect(trampa).toHaveAttribute("tabindex", "-1");
    expect(trampa).toHaveAttribute("autocomplete", "off");
    expect(trampa?.closest('[aria-hidden="true"]')).not.toBeNull();
    expect(screen.queryByRole("textbox", { name: "Sitio web" })).not.toBeInTheDocument();
  });

  it("muestra el éxito exacto y el WhatsApp del local con el número de orden", async () => {
    stubFetch(async () => json({ numeroOrden: 44 }, 202));
    render(<SolicitarReparacionForm />);
    completar();

    fireEvent.click(screen.getByRole("button", { name: "Enviar pedido" }));

    expect(
      await screen.findByText(
        "¡Listo! Recibimos tu pedido N° 44. Te vamos a escribir por WhatsApp para coordinar cuándo traer el equipo.",
      ),
    ).toBeInTheDocument();
    const enlace = screen.getByRole("link", { name: "Escribinos por WhatsApp" });
    expect(enlace).toHaveAttribute(
      "href",
      `https://wa.me/${NUMERO}?text=${encodeURIComponent("Hola, hice el pedido de reparación N° 44 desde la web.")}`,
    );
  });

  it("un 409 con pedidos pendientes se muestra en castellano", async () => {
    stubFetch(
      async () =>
        json(
          { title: "Ya tenemos pedidos tuyos pendientes. Escribinos por WhatsApp.", codigo: "pedido_pendiente" },
          409,
        ),
    );
    render(<SolicitarReparacionForm />);
    completar();

    fireEvent.click(screen.getByRole("button", { name: "Enviar pedido" }));

    expect(await screen.findByRole("alert")).toHaveTextContent(
      "Ya tenemos pedidos tuyos pendientes. Escribinos por WhatsApp.",
    );
    expect(screen.getByRole("button", { name: "Enviar pedido" })).toBeEnabled();
  });

  it("un 429 usa el detail del backend y permite volver a intentar", async () => {
    stubFetch(
      async () =>
        json(
          {
            title: "Demasiadas solicitudes",
            detail: "Hiciste demasiados pedidos. Probá de nuevo en 2 minutos.",
            codigo: "demasiados_pedidos",
            reintentarEnSegundos: 120,
          },
          429,
        ),
    );
    render(<SolicitarReparacionForm />);
    completar();

    fireEvent.click(screen.getByRole("button", { name: "Enviar pedido" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("Hiciste demasiados pedidos. Probá de nuevo en 2 minutos.");
    expect(screen.getByLabelText("Nombre")).toHaveValue("Ana");
  });

  it("un 400 con errores por campo los muestra junto a cada campo", async () => {
    stubFetch(
      async () =>
        json(
          {
            title: "Datos inválidos",
            codigo: "telefono_invalido",
            errors: { telefono: ["Escribí un teléfono de WhatsApp válido."] },
          },
          400,
        ),
    );
    render(<SolicitarReparacionForm />);
    completar();

    fireEvent.click(screen.getByRole("button", { name: "Enviar pedido" }));

    expect(await screen.findByText("Escribí un teléfono de WhatsApp válido.")).toBeInTheDocument();
    expect(screen.getByLabelText("Teléfono (WhatsApp)")).toHaveAttribute("aria-invalid", "true");
    expect(screen.queryByRole("status")).not.toBeInTheDocument();
  });

  it("no envía dos veces aunque apreten Enviar pedido dos veces", async () => {
    let resolver!: (respuesta: Response) => void;
    const fetchMock = vi.fn<(url: string, init?: RequestInit) => Promise<Response>>(
      () => new Promise<Response>((resolve) => (resolver = resolve)),
    );
    vi.stubGlobal("fetch", fetchMock);
    render(<SolicitarReparacionForm />);
    completar();

    const boton = screen.getByRole("button", { name: "Enviar pedido" });
    fireEvent.click(boton);
    expect(boton).toBeDisabled();
    fireEvent.click(boton);
    expect(fetchMock).toHaveBeenCalledTimes(1);

    resolver(json({ numeroOrden: 9 }, 202));
    expect(await screen.findByText(/¡Listo! Recibimos tu pedido N° 9\./)).toBeInTheDocument();
    expect(within(screen.getByRole("status")).getAllByRole("link")).toHaveLength(1);
  });
});
