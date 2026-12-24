import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { renderConservada } from "@/lib/pantalla-conservada.test-utils";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  return { getIdToken, user: { uid: "u", email: "a@b.com", getIdToken } };
});
vi.mock("next/navigation", () => ({ useRouter: () => ({ replace: vi.fn(), push: vi.fn() }) }));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user, signOut: vi.fn() }) }));

import { OrdenDetalle } from "./orden-detalle";

const ORDEN = {
  id: "o1", numero: 25, estado: "diagnosticando",
  cliente: { id: "c1", nombre: "Ana", apellido: "Pérez", telefono: "3498 111111" },
  equipo: { id: "d1", clienteId: "c1", marca: "Apple", modelo: "iPhone 13", almacenamiento: null, color: null, imeiSerieEnmascarado: null, observaciones: null, creadoEn: "2026-11-07T12:00:00Z" },
  problemaInformado: "No carga", tiposReparacion: ["pantalla"], tecnico: null, fechaEstimadaEntrega: null, desbloqueoTipo: "pin",
  creadoPor: "R", creadoEn: "2026-11-07T12:00:00Z", notasInternas: "vieja",
};
const PERMISOS = [
  "reparaciones.ver", "reparaciones.reparar", "reparaciones.ver_desbloqueo", "reparaciones.recepcion", "reparaciones.trabajo_tecnico",
  "presupuestos.gestionar",
];

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });

/** Token que Firebase daría ahora: pasada una hora es otro y el servidor rechaza el viejo. */
let vigente: string;
let orden: Record<string, unknown>;
let sinRed: boolean;
let envios: { metodo: string; ruta: string; token: string; cuerpo: Record<string, unknown> | null }[];

beforeEach(() => {
  vigente = "t1";
  orden = ORDEN;
  sinRed = false;
  envios = [];
  mocks.getIdToken.mockImplementation(async () => vigente);
  vi.stubGlobal(
    "fetch",
    vi.fn(async (url: string, init?: RequestInit) => {
      if (sinRed) throw new TypeError("Failed to fetch");
      const token = (init?.headers as Record<string, string>).Authorization.replace("Bearer ", "");
      const ruta = new URL(url, "http://x").pathname;
      if (init?.method && init.method !== "GET") {
        envios.push({ metodo: init.method, ruta, token, cuerpo: typeof init.body === "string" ? JSON.parse(init.body) : null });
      }
      if (token !== vigente) return new Response("", { status: 401 });
      if (ruta.endsWith("/me")) return json({ uid: "u", email: "a", emailVerificado: true, nombre: null, usuarioId: "i", rol: "T", permisos: PERMISOS });
      if (ruta.endsWith("/historial")) return json({ items: [] });
      if (ruta.endsWith("/fotos")) return json([]);
      if (ruta.endsWith("/versiones")) return json([]);
      if (ruta.endsWith("/no-leidas")) return json({ cantidad: 0 });
      if (ruta.endsWith("/ajustes")) return json({ multiplicadorRepuesto: 2, manoDeObraBase: 20000, bloqueado: false });
      if (ruta.endsWith("/desbloqueo")) return json({ tipo: "pin", valor: "1234" });
      return json(orden);
    }),
  );
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.clearAllMocks();
});

const diagnostico = () => screen.findByLabelText("Diagnóstico");
const escribir = (campo: HTMLElement, valor: string) => fireEvent.change(campo, { target: { value: valor } });

describe("la sesión se renueva sola", () => {
  it("con la ficha abierta más de una hora, cada acción usa el token de ese momento", async () => {
    render(<OrdenDetalle id="o1" />);
    escribir(await diagnostico(), "IC de carga en corto");
    vigente = "t2";
    fireEvent.click(screen.getByRole("button", { name: "Guardar datos técnicos" }));
    await waitFor(() => expect(envios).toHaveLength(1));
    expect(envios[0]).toMatchObject({ metodo: "PUT", token: "t2", cuerpo: { diagnostico: "IC de carga en corto" } });

    fireEvent.click(await screen.findByRole("button", { name: "Presupuestar reparación" }));
    escribir(within(screen.getByRole("group", { name: "Ítem 1" })).getByLabelText("Monto"), "45.000");
    vigente = "t3";
    fireEvent.click(screen.getByRole("button", { name: "Guardar borrador" }));
    await waitFor(() => expect(envios).toHaveLength(2));
    expect(envios[1]).toMatchObject({ metodo: "POST", token: "t3", cuerpo: { items: [{ tipo: "mano_obra", monto: 45000 }] } });
  });

  it("si igual lo rechaza, avisa y lo escrito sigue", async () => {
    render(<OrdenDetalle id="o1" />);
    escribir(await diagnostico(), "IC de carga en corto");
    mocks.getIdToken.mockResolvedValue("vencido");
    fireEvent.click(screen.getByRole("button", { name: "Guardar datos técnicos" }));
    expect(await screen.findByRole("alert")).toBeInTheDocument();
    expect(await diagnostico()).toHaveValue("IC de carga en corto");
  });
});

describe("lo escrito sin guardar no se pierde", () => {
  it("al tocar «Ver PIN»", async () => {
    render(<OrdenDetalle id="o1" />);
    escribir(await diagnostico(), "IC de carga en corto");
    fireEvent.click(screen.getByRole("button", { name: "Ver pin" }));
    expect(await screen.findByLabelText("Código de desbloqueo")).toHaveTextContent("1234");
    await waitFor(() => expect(vi.mocked(fetch).mock.calls.filter(([u]) => String(u).endsWith("/reparaciones/o1"))).toHaveLength(2));
    await waitFor(async () => expect(await diagnostico()).toHaveValue("IC de carga en corto"));
  });

  it("al ir a la ficha del cliente y volver; lo que cambió otra persona sí se actualiza", async () => {
    const { irse, volver } = renderConservada(() => <OrdenDetalle id="o1" />);
    escribir(await diagnostico(), "IC de carga en corto");
    irse();
    orden = { ...ORDEN, notasInternas: "nueva", diagnostico: "otro" };
    volver();
    await waitFor(() => expect(screen.getByLabelText("Notas internas")).toHaveValue("nueva"));
    expect(await diagnostico()).toHaveValue("IC de carga en corto");
  });

  it("si al volver no hay internet, la ficha y lo escrito siguen a la vista", async () => {
    const { irse, volver } = renderConservada(() => <OrdenDetalle id="o1" />);
    escribir(await diagnostico(), "IC de carga en corto");
    irse();
    sinRed = true;
    const antes = vi.mocked(fetch).mock.calls.length;
    volver();
    await waitFor(() => expect(vi.mocked(fetch).mock.calls.length).toBeGreaterThan(antes));
    await new Promise((r) => setTimeout(r, 20));
    expect(screen.getByLabelText("Diagnóstico")).toHaveValue("IC de carga en corto");
  });
});

describe("montos de la orden", () => {
  async function abrirEntrega() {
    orden = { ...ORDEN, estado: "listo_para_retirar" };
    render(<OrdenDetalle id="o1" />);
    fireEvent.click(await screen.findByRole("button", { name: "Dispositivo entregado" }));
    fireEvent.change(screen.getByLabelText("Garantía"), { target: { value: (screen.getByLabelText("Garantía") as HTMLSelectElement).options[1].value } });
    fireEvent.change(screen.getByLabelText("Método de pago"), { target: { value: (screen.getByLabelText("Método de pago") as HTMLSelectElement).options[1].value } });
  }

  it.each([
    ["45.000", 45000],
    ["1.250.000", 1250000],
    ["45000,50", 45000.5],
    ["45.000,50", 45000.5],
  ])("al entregar, «%s» se cobra como %d", async (texto, monto) => {
    await abrirEntrega();
    escribir(screen.getByLabelText("Monto cobrado"), texto);
    fireEvent.click(screen.getByRole("button", { name: "Entregar equipo" }));
    await waitFor(() => expect(envios).toHaveLength(1));
    expect(envios[0].cuerpo).toMatchObject({ montoCobrado: monto });
  });

  it.each(["45.00", "45,000", "4500.0.0", "45 mil"])("al entregar, «%s» no se adivina: lo dice y no deja entregar", async (texto) => {
    await abrirEntrega();
    escribir(screen.getByLabelText("Monto cobrado"), texto);
    expect(screen.getByText('Escribilo como "40.000" o "1.500,50".')).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Entregar equipo" })).toBeDisabled();
  });

  it("en el presupuesto, el costo y el monto con punto de miles, y uno dudoso no se guarda", async () => {
    render(<OrdenDetalle id="o1" />);
    fireEvent.click(await screen.findByRole("button", { name: "Presupuestar reparación" }));
    const fila = within(screen.getByRole("group", { name: "Ítem 1" }));
    expect(fila.getByLabelText("Monto")).toHaveValue("20.000");
    escribir(fila.getByLabelText("Tipo"), "repuesto");
    escribir(fila.getByLabelText("Costo"), "15.000");
    escribir(fila.getByLabelText("Monto"), "");
    await waitFor(() => expect(fila.getByLabelText("Monto")).toHaveAttribute("placeholder", "30.000"));
    expect(screen.getByText(/^Costo: se guarda como/)).toHaveTextContent(/15\.000/);

    escribir(fila.getByLabelText("Descripción"), "Módulo");
    escribir(fila.getByLabelText("Marca"), "X");
    escribir(fila.getByLabelText("Monto"), "45.00");
    fireEvent.click(screen.getByRole("button", { name: "Guardar borrador" }));
    expect(screen.getByText('Monto: escribilo como "40.000" o "1.500,50".')).toBeInTheDocument();
    expect(envios).toHaveLength(0);
  });
});

describe("diálogos de la orden", () => {
  it("«No realizarlo»: el foco entra, Escape cierra y el foco vuelve al botón", async () => {
    render(<OrdenDetalle id="o1" />);
    fireEvent.click(await screen.findByRole("button", { name: "No realizarlo" }));
    const dialogo = screen.getByRole("dialog", { name: "No realizar la reparación" });
    expect(within(dialogo).getByLabelText("Informe para el cliente")).toHaveFocus();
    expect(within(dialogo).getByRole("button", { name: "Confirmar" })).toBeDisabled();
    fireEvent.keyDown(document, { key: "Escape" });
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: "No realizarlo" })).toHaveFocus();
  });

  it("«Reparación terminada»: no se confirma sin marcar el testeo y Tab no sale", async () => {
    orden = { ...ORDEN, estado: "aprobado" };
    render(<OrdenDetalle id="o1" />);
    fireEvent.click(await screen.findByRole("button", { name: "Reparación terminada" }));
    const dialogo = within(screen.getByRole("dialog", { name: "Reparación terminada" }));
    expect(dialogo.getByRole("checkbox")).toHaveFocus();
    fireEvent.keyDown(document, { key: "Tab", shiftKey: true });
    expect(dialogo.getByRole("button", { name: "Volver" })).toHaveFocus();
    expect(dialogo.getByRole("button", { name: "Confirmar" })).toBeDisabled();
    fireEvent.click(dialogo.getByRole("checkbox"));
    expect(dialogo.getByRole("button", { name: "Confirmar" })).toBeEnabled();
  });
});
