import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  // Referencia estable, como el `user` real del AuthProvider: si cambiara en cada render,
  // los useEffect que dependen de [user] se re-ejecutarían sin parar y volverían a cargar la orden original.
  return { getIdToken, user: { email: "a@b.com", getIdToken } };
});

vi.mock("next/navigation", () => ({ useRouter: () => ({ replace: vi.fn(), push: vi.fn() }) }));
vi.mock("@/features/auth/auth-provider", () => ({
  useAuth: () => ({ user: mocks.user, signOut: vi.fn() }),
}));

import { formatearFecha, formatearMonto } from "./api";
import { OrdenDetalle } from "./orden-detalle";

const orden = {
  id: "o1",
  numero: 25,
  estado: "recibido",
  cliente: { id: "c1", nombre: "Ana", apellido: "Pérez", telefono: "3498 111111" },
  equipo: {
    id: "d1",
    clienteId: "c1",
    marca: "Apple",
    modelo: "iPhone 13",
    almacenamiento: null,
    color: null,
    imeiSerieEnmascarado: null,
    observaciones: null,
    creadoEn: "2026-11-07T12:00:00Z",
  },
  problemaInformado: "No carga",
  tiposReparacion: ["conector_carga", "otro"],
  otroTipoDescripcion: "Limpieza",
  tecnico: { id: "t1", nombre: "Técnico 1" },
  fechaEstimadaEntrega: "2026-11-10",
  desbloqueoTipo: "patron",
  creadoPor: "Recepción 1",
  creadoEn: "2026-11-07T12:00:00Z",
};

const me = (permisos: string[]) => ({
  uid: "u",
  email: "a@b.com",
  emailVerificado: true,
  nombre: null,
  usuarioId: "id",
  rol: "Técnico",
  permisos,
});

/** Monto como lo deja Testing Library al normalizar el texto (el espacio duro de Intl pasa a ser un espacio común). */
const montoEnPantalla = (monto: number) => formatearMonto(monto).replace(/\s/g, " ");

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });

function stubApi(permisos: string[], ordenPersonalizada: unknown = orden, fotos: { id: string; creadoEn: string }[] = []) {
  const fetchMock = vi.fn<(url: string, init?: RequestInit) => Promise<Response>>((url, init) => {
    if (url.includes("/api/v1/me")) return Promise.resolve(json(me(permisos)));
    if (init?.method === "POST") return Promise.resolve(json({ tipo: "patron", valor: "1-5-9" }));
    if (url.includes("/historial")) return Promise.resolve(json({ items: [] }));
    // Cuerpo como texto: un Blob de jsdom no sirve como cuerpo de Response en todas las versiones de Node.
    if (url.match(/\/fotos\/[^/]+$/)) return Promise.resolve(new Response("x", { headers: { "Content-Type": "image/jpeg" } }));
    if (url.endsWith("/fotos")) return Promise.resolve(json(fotos));
    return Promise.resolve(json(ordenPersonalizada));
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

/** Todas las acciones de estado (como un administrador): recepción, trabajo técnico, cancelar y presupuestos. */
const PERMISOS_ESTADO = [
  "reparaciones.ver",
  "reparaciones.recepcion",
  "reparaciones.trabajo_tecnico",
  "reparaciones.cancelar",
  "presupuestos.gestionar",
];

/** Endpoints de las acciones de estado (SDD §6). */
const RUTA_DE_ACCION = /\/reparaciones\/o1\/(recibir|diagnostico\/iniciar|no-realizar|terminar|cancelar)$/;

/** Orden (por defecto "recibido"); el POST de cualquier acción de estado responde `respuestaPost`. */
function stubCambioDeEstado(
  respuestaPost: () => Response,
  ordenInicial: unknown = orden,
  historial: unknown[] = [],
  permisos: string[] = PERMISOS_ESTADO,
) {
  const fetchMock = vi.fn<(url: string, init?: RequestInit) => Promise<Response>>((url, init) => {
    if (url.includes("/api/v1/me")) return Promise.resolve(json(me(permisos)));
    if (init?.method === "POST" && RUTA_DE_ACCION.test(url)) return Promise.resolve(respuestaPost());
    if (url.includes("/historial")) return Promise.resolve(json({ items: historial }));
    if (url.endsWith("/fotos")) return Promise.resolve(json([]));
    return Promise.resolve(json(ordenInicial));
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.clearAllMocks();
  vi.restoreAllMocks();
});

describe("OrdenDetalle", () => {
  it("muestra el número de orden, los datos y el aviso de la fecha estimada", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubApi(["reparaciones.ver"]);

    render(<OrdenDetalle id="o1" />);

    expect(await screen.findByRole("heading", { name: "Orden 25" })).toBeInTheDocument();
    expect(screen.getByText("Recibido")).toBeInTheDocument();
    expect(screen.getByText("Conector de carga, Otro: Limpieza")).toBeInTheDocument();
    expect(screen.getByText(/puede cambiar y se le avisa/)).toBeInTheDocument();
    expect(screen.getByText(/Patrón guardado/)).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Ver patrón" })).not.toBeInTheDocument();
  });

  it("con permiso muestra el patrón dibujado al pedirlo", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const fetchMock = stubApi(["reparaciones.ver", "reparaciones.ver_desbloqueo"]);
    render(<OrdenDetalle id="o1" />);

    fireEvent.click(await screen.findByRole("button", { name: "Ver patrón" }));

    expect(await screen.findByRole("group", { name: "Patrón guardado" })).toBeInTheDocument();
    expect(fetchMock.mock.calls.some(([url, init]) => init?.method === "POST" && url.endsWith("/reparaciones/o1/desbloqueo"))).toBe(true);
  });

  it("si el equipo no enciende avisa, no estima fecha, y muestra el checklist y las fotos", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    const ordenNoEnciende = {
      ...orden,
      fechaEstimadaEntrega: null,
      noEnciende: true,
      checklist: { items: { enciende: false }, saludBateria: 42, notas: "Vidrio roto" },
    };
    stubApi(["reparaciones.ver"], ordenNoEnciende, [{ id: "f1", creadoEn: "2026-11-07T12:00:00Z" }]);
    // La miniatura usa URL.createObjectURL, que depende del entorno (Node/jsdom): se fija para el test.
    vi.spyOn(URL, "createObjectURL").mockReturnValue("blob:foto-f1");
    vi.spyOn(URL, "revokeObjectURL").mockImplementation(() => {});

    render(<OrdenDetalle id="o1" />);

    await screen.findByRole("heading", { name: "Orden 25" });
    expect(screen.getByRole("alert")).toHaveTextContent("no enciende");
    expect(screen.getByText("No se puede determinar")).toBeInTheDocument();
    expect(screen.getByText((_, el) => el?.tagName === "LI" && el.textContent === "Enciende: no")).toBeInTheDocument();
    expect(screen.getByText("Salud de batería: 42%")).toBeInTheDocument();
    expect(screen.getByText("Notas: Vidrio roto")).toBeInTheDocument();
    expect(await screen.findByRole("img", { name: "Foto del equipo" }, { timeout: 3000 })).toBeInTheDocument();
  });

  describe("acciones de estado", () => {
    const TECNICO = ["reparaciones.ver", "reparaciones.reparar", "reparaciones.trabajo_tecnico", "presupuestos.gestionar"];
    const RECEPCION = ["reparaciones.ver", "reparaciones.crear", "reparaciones.recepcion", "presupuestos.gestionar"];
    const SOLO_VER = ["reparaciones.ver"];

    /** Botones de acción que muestra la sección Estado, en orden. */
    async function botonesDeAccion() {
      const seccion = within(await screen.findByRole("region", { name: "Estado de la orden" }));
      const lista = seccion.queryByRole("list", { name: "Acciones de la orden" });
      return lista ? within(lista).getAllByRole("button").map((b) => b.textContent) : [];
    }

    it.each([
      { estado: "esperando_recepcion", permisos: PERMISOS_ESTADO, botones: ["Dispositivo recibido", "Cancelar pedido"] },
      { estado: "esperando_recepcion", permisos: RECEPCION, botones: ["Dispositivo recibido"] },
      { estado: "esperando_recepcion", permisos: TECNICO, botones: [] },
      { estado: "recibido", permisos: PERMISOS_ESTADO, botones: ["Empezar a diagnosticar", "Cancelar"] },
      { estado: "recibido", permisos: TECNICO, botones: ["Empezar a diagnosticar"] },
      { estado: "recibido", permisos: RECEPCION, botones: [] },
      { estado: "diagnosticando", permisos: TECNICO, botones: ["Presupuestar reparación", "No realizarlo"] },
      { estado: "diagnosticando", permisos: RECEPCION, botones: ["Presupuestar reparación"] },
      { estado: "diagnosticando", permisos: SOLO_VER, botones: [] },
      { estado: "esperando_aprobacion", permisos: PERMISOS_ESTADO, botones: [] },
      { estado: "aprobado", permisos: TECNICO, botones: ["Reparación terminada"] },
      { estado: "aprobado", permisos: RECEPCION, botones: [] },
      { estado: "listo_para_retirar", permisos: RECEPCION, botones: ["Dispositivo entregado"] },
      { estado: "listo_para_retirar", permisos: TECNICO, botones: [] },
      { estado: "devolucion_sin_reparar", permisos: RECEPCION, botones: ["Dispositivo entregado"] },
      { estado: "devolucion_sin_reparar", permisos: TECNICO, botones: [] },
      { estado: "entregado", permisos: PERMISOS_ESTADO, botones: [] },
      { estado: "cancelado", permisos: PERMISOS_ESTADO, botones: [] },
    ])("en $estado con permisos [$permisos] ofrece $botones", async (caso) => {
      mocks.getIdToken.mockResolvedValue("t");
      stubCambioDeEstado(() => json({}), { ...orden, estado: caso.estado, presupuestoVigente: null }, [], caso.permisos);

      render(<OrdenDetalle id="o1" />);

      expect(await botonesDeAccion()).toEqual(caso.botones);
    });

    it("cada acción lleva su descripción breve", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubCambioDeEstado(() => json({}), { ...orden, estado: "diagnosticando", presupuestoVigente: null });

      render(<OrdenDetalle id="o1" />);

      expect(await screen.findByRole("button", { name: "Presupuestar reparación" })).toHaveAccessibleDescription(
        "Armá el presupuesto para que el cliente lo apruebe.",
      );
      expect(screen.getByRole("button", { name: "No realizarlo" })).toHaveAccessibleDescription(
        "No hay solución: el cliente verá tu informe y una disculpa.",
      );
    });

    it("en un estado final no ofrece acciones y lo dice", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubCambioDeEstado(() => json({}), { ...orden, estado: "entregado" });

      render(<OrdenDetalle id="o1" />);

      expect(await screen.findByText(/Entregado es un estado final/)).toBeInTheDocument();
      expect(screen.queryByRole("list", { name: "Acciones de la orden" })).not.toBeInTheDocument();
    });

    it("sin acciones para el rol lo dice, sin un selector de estado", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubCambioDeEstado(() => json({}), orden, [], SOLO_VER);

      render(<OrdenDetalle id="o1" />);

      const seccion = within(await screen.findByRole("region", { name: "Estado de la orden" }));
      expect(seccion.getByText("No hay otros cambios de estado disponibles.")).toBeInTheDocument();
      expect(screen.queryByRole("combobox", { name: "Pasar a" })).not.toBeInTheDocument();
    });

    it("Empezar a diagnosticar llama a su endpoint y muestra la orden que devuelve el backend", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      const fetchMock = stubCambioDeEstado(() => json({ ...orden, estado: "diagnosticando", presupuestoVigente: null }));

      render(<OrdenDetalle id="o1" />);

      fireEvent.click(await screen.findByRole("button", { name: "Empezar a diagnosticar" }));

      expect(await screen.findByText("Diagnosticando", { selector: ".estado-chip" })).toBeInTheDocument();
      expect(fetchMock.mock.calls.some(([url, init]) => init?.method === "POST" && url.endsWith("/reparaciones/o1/diagnostico/iniciar"))).toBe(
        true,
      );
      expect(await screen.findByRole("button", { name: "No realizarlo" })).toBeInTheDocument();
      expect(screen.queryByRole("button", { name: "Empezar a diagnosticar" })).not.toBeInTheDocument();
    });

    it("Dispositivo recibido llama a su endpoint", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      const fetchMock = stubCambioDeEstado(() => json(orden), { ...orden, estado: "esperando_recepcion" }, [], RECEPCION);

      render(<OrdenDetalle id="o1" />);

      fireEvent.click(await screen.findByRole("button", { name: "Dispositivo recibido" }));

      expect(await screen.findByText("Recibido", { selector: ".estado-chip" })).toBeInTheDocument();
      expect(fetchMock.mock.calls.some(([url, init]) => init?.method === "POST" && url.endsWith("/reparaciones/o1/recibir"))).toBe(true);
    });

    it("muestra el error del backend si la acción ya no corresponde", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubCambioDeEstado(() =>
        json({ title: 'La orden ya está en "Diagnosticando".', codigo: "ya_en_estado", status: 409 }, 409),
      );

      render(<OrdenDetalle id="o1" />);

      fireEvent.click(await screen.findByRole("button", { name: "Empezar a diagnosticar" }));

      expect(await screen.findByRole("alert")).toHaveTextContent('La orden ya está en "Diagnosticando".');
      expect(screen.getByText("Recibido", { selector: ".estado-chip" })).toBeInTheDocument();
    });

    it("No realizarlo pide un informe de al menos 10 caracteres y lo manda", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      const devuelta = {
        ...orden,
        estado: "devolucion_sin_reparar",
        presupuestoVigente: null,
        informeNoRealizado: "La placa tiene un corto y no tiene arreglo.",
      };
      const fetchMock = stubCambioDeEstado(() => json(devuelta), { ...orden, estado: "diagnosticando", presupuestoVigente: null });

      render(<OrdenDetalle id="o1" />);

      fireEvent.click(await screen.findByRole("button", { name: "No realizarlo" }));
      const dialogo = within(screen.getByRole("dialog", { name: "No realizar la reparación" }));
      const confirmar = dialogo.getByRole("button", { name: "Confirmar" });
      const informe = dialogo.getByLabelText("Informe para el cliente");
      expect(informe).toBeRequired();
      expect(confirmar).toBeDisabled();
      // Mientras el diálogo está abierto no se ofrece otra acción.
      expect(screen.getByRole("button", { name: "Presupuestar reparación" })).toBeDisabled();

      fireEvent.change(informe, { target: { value: "  corto   " } });
      expect(confirmar).toBeDisabled();
      fireEvent.change(informe, { target: { value: "  La placa tiene un corto y no tiene arreglo.  " } });
      expect(confirmar).toBeEnabled();
      fireEvent.click(confirmar);

      expect(await screen.findByText("Devolución sin reparar", { selector: ".estado-chip" })).toBeInTheDocument();
      const post = fetchMock.mock.calls.find(([url, init]) => init?.method === "POST" && url.endsWith("/reparaciones/o1/no-realizar"));
      expect(JSON.parse(String(post![1]!.body))).toEqual({ informe: "La placa tiene un corto y no tiene arreglo." });
      expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
      expect(screen.getByText("La placa tiene un corto y no tiene arreglo.")).toBeInTheDocument();
    });

    it("No realizarlo se puede cerrar sin mandar nada", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      const fetchMock = stubCambioDeEstado(() => json({}), { ...orden, estado: "diagnosticando", presupuestoVigente: null });

      render(<OrdenDetalle id="o1" />);

      fireEvent.click(await screen.findByRole("button", { name: "No realizarlo" }));
      fireEvent.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Volver" }));

      expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
      expect(fetchMock.mock.calls.some(([url, init]) => init?.method === "POST" && RUTA_DE_ACCION.test(url))).toBe(false);
    });

    it("Reparación terminada exige marcar que se volvió a testear", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      const fetchMock = stubCambioDeEstado(
        () => json({ ...orden, estado: "listo_para_retirar", presupuestoVigente: null }),
        { ...orden, estado: "aprobado", presupuestoVigente: null },
        [],
        TECNICO,
      );

      render(<OrdenDetalle id="o1" />);

      fireEvent.click(await screen.findByRole("button", { name: "Reparación terminada" }));
      const dialogo = within(screen.getByRole("dialog", { name: "Reparación terminada" }));
      const casilla = dialogo.getByRole("checkbox", {
        name: "Confirmo que la reparación está terminada y que el equipo se volvió a testear",
      });
      expect(casilla).toBeRequired();
      expect(casilla).not.toBeChecked();
      expect(dialogo.getByRole("button", { name: "Confirmar" })).toBeDisabled();

      fireEvent.click(casilla);
      fireEvent.click(dialogo.getByRole("button", { name: "Confirmar" }));

      expect(await screen.findByText("Listo para retirar", { selector: ".estado-chip" })).toBeInTheDocument();
      const post = fetchMock.mock.calls.find(([url, init]) => init?.method === "POST" && url.endsWith("/reparaciones/o1/terminar"));
      expect(JSON.parse(String(post![1]!.body))).toEqual({ confirmaTesteo: true });
    });

    it("Cancelar pide confirmación antes de cancelar la orden", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      const fetchMock = stubCambioDeEstado(() => json({ ...orden, estado: "cancelado" }));

      render(<OrdenDetalle id="o1" />);

      fireEvent.click(await screen.findByRole("button", { name: "Cancelar" }));
      const dialogo = within(screen.getByRole("dialog", { name: "Cancelar la orden" }));
      expect(fetchMock.mock.calls.some(([url, init]) => init?.method === "POST" && url.endsWith("/cancelar"))).toBe(false);
      fireEvent.click(dialogo.getByRole("button", { name: "Sí, cancelar la orden" }));

      expect(await screen.findByText("Cancelado", { selector: ".estado-chip" })).toBeInTheDocument();
      expect(fetchMock.mock.calls.some(([url, init]) => init?.method === "POST" && url.endsWith("/reparaciones/o1/cancelar"))).toBe(true);
      expect(screen.getByText(/Cancelado es un estado final/)).toBeInTheDocument();
    });

    it("Presupuestar reparación abre el formulario del presupuesto", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubCambioDeEstado(() => json({}), { ...orden, estado: "diagnosticando", presupuestoVigente: null }, [], TECNICO);

      render(<OrdenDetalle id="o1" />);

      fireEvent.click(await screen.findByRole("button", { name: "Presupuestar reparación" }));

      expect(screen.getByRole("group", { name: "Crear presupuesto" })).toBeInTheDocument();
      expect(screen.queryByRole("button", { name: "Presupuestar reparación" })).not.toBeInTheDocument();
    });

    it("esperando aprobación explica que responde el cliente desde su código", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubCambioDeEstado(() => json({}), { ...orden, estado: "esperando_aprobacion", presupuestoVigente: null });

      render(<OrdenDetalle id="o1" />);

      const seccion = within(await screen.findByRole("region", { name: "Estado de la orden" }));
      expect(seccion.getByText("Esperando que el cliente responda desde su código de seguimiento.")).toBeInTheDocument();
      expect(seccion.queryByText(/es un estado final/)).not.toBeInTheDocument();
      expect(seccion.queryByText("No hay otros cambios de estado disponibles.")).not.toBeInTheDocument();
    });

    it("un estado del flujo anterior se muestra con su nombre de antes", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubCambioDeEstado(() => json({}), { ...orden, estado: "en_reparacion" }, [], SOLO_VER);

      render(<OrdenDetalle id="o1" />);

      expect(await screen.findByText("En reparación", { selector: ".estado-chip" })).toBeInTheDocument();
    });
  });

  describe("datos técnicos", () => {
    const PERMISOS_TECNICO = ["reparaciones.ver", "reparaciones.reparar"];
    const ordenConDatos = {
      ...orden,
      pruebas: "Probé el cargador original",
      diagnostico: "Conector sulfatado",
      mediciones: null,
      componentesAfectados: ["Conector de carga"],
      trabajoRealizado: null,
      notasInternas: "Cliente apurado",
    };

    /** Orden con datos técnicos; el PUT responde `respuestaPut`. */
    function stubDatosTecnicos(respuestaPut: () => Response, permisos: string[] = PERMISOS_TECNICO, ordenInicial: unknown = ordenConDatos) {
      const fetchMock = vi.fn<(url: string, init?: RequestInit) => Promise<Response>>((url, init) => {
        if (url.includes("/api/v1/me")) return Promise.resolve(json(me(permisos)));
        if (init?.method === "PUT" && url.endsWith("/datos-tecnicos")) return Promise.resolve(respuestaPut());
        if (url.includes("/historial")) return Promise.resolve(json({ items: [] }));
        if (url.endsWith("/fotos")) return Promise.resolve(json([]));
        return Promise.resolve(json(ordenInicial));
      });
      vi.stubGlobal("fetch", fetchMock);
      return fetchMock;
    }

    it("con el permiso muestra la sección con los valores actuales", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubDatosTecnicos(() => json({}));

      render(<OrdenDetalle id="o1" />);

      const seccion = within(await screen.findByRole("region", { name: "Datos técnicos" }));
      expect(seccion.getByLabelText("Pruebas realizadas")).toHaveValue("Probé el cargador original");
      expect(seccion.getByLabelText("Diagnóstico")).toHaveValue("Conector sulfatado");
      expect(seccion.getByLabelText("Mediciones")).toHaveValue("");
      expect(seccion.getByLabelText("Trabajo realizado")).toHaveValue("");
      expect(seccion.getByLabelText("Notas internas")).toHaveValue("Cliente apurado");
      expect(seccion.getByText("Privadas: no las ve el cliente.")).toBeInTheDocument();
      const lista = within(seccion.getByRole("list", { name: "Componentes afectados" }));
      expect(lista.getAllByRole("listitem").map((li) => li.textContent?.replace("×", "").trim())).toEqual(["Conector de carga"]);
    });

    it("sin el permiso no muestra la sección", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubDatosTecnicos(() => json({}), ["reparaciones.ver", "reparaciones.trabajo_tecnico"]);

      render(<OrdenDetalle id="o1" />);

      await screen.findByRole("heading", { name: "Orden 25" });
      expect(screen.queryByRole("region", { name: "Datos técnicos" })).not.toBeInTheDocument();
      expect(screen.queryByText("Conector sulfatado")).not.toBeInTheDocument();
    });

    it("agrega y quita componentes afectados", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubDatosTecnicos(() => json({}));

      render(<OrdenDetalle id="o1" />);

      const input = await screen.findByRole("textbox", { name: "Componentes afectados" });
      fireEvent.change(input, { target: { value: "Batería" } });
      fireEvent.click(screen.getByRole("button", { name: "Agregar" }));
      fireEvent.change(input, { target: { value: "Flex de botones" } });
      fireEvent.keyDown(input, { key: "Enter" });

      const nombres = () =>
        within(screen.getByRole("list", { name: "Componentes afectados" }))
          .getAllByRole("listitem")
          .map((li) => li.textContent?.replace("×", "").trim());
      expect(nombres()).toEqual(["Conector de carga", "Batería", "Flex de botones"]);
      expect(input).toHaveValue("");

      fireEvent.click(screen.getByRole("button", { name: "Quitar Batería" }));
      expect(nombres()).toEqual(["Conector de carga", "Flex de botones"]);
    });

    it("guarda con PUT los seis campos y muestra lo que devuelve el backend", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      const actualizada = {
        ...ordenConDatos,
        diagnostico: "Conector roto, hay que cambiarlo",
        componentesAfectados: ["Conector de carga", "Batería"],
      };
      const fetchMock = stubDatosTecnicos(() => json(actualizada));

      render(<OrdenDetalle id="o1" />);

      fireEvent.change(await screen.findByLabelText("Diagnóstico"), { target: { value: "Conector roto" } });
      fireEvent.change(screen.getByRole("textbox", { name: "Componentes afectados" }), { target: { value: "Batería" } });
      fireEvent.click(screen.getByRole("button", { name: "Agregar" }));
      fireEvent.click(screen.getByRole("button", { name: "Guardar datos técnicos" }));

      expect(await screen.findByDisplayValue("Conector roto, hay que cambiarlo")).toBeInTheDocument();
      const put = fetchMock.mock.calls.find(([url, init]) => init?.method === "PUT" && url.endsWith("/reparaciones/o1/datos-tecnicos"));
      expect(put).toBeDefined();
      expect(JSON.parse(String(put![1]!.body))).toEqual({
        pruebas: "Probé el cargador original",
        diagnostico: "Conector roto",
        mediciones: null,
        componentesAfectados: ["Conector de carga", "Batería"],
        trabajoRealizado: null,
        notasInternas: "Cliente apurado",
      });
      expect(screen.queryByRole("alert")).not.toBeInTheDocument();
    });

    it("guarda el trabajo realizado y el historial muestra el cambio con su nombre", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      const actualizada = { ...ordenConDatos, trabajoRealizado: "Cambio de conector de carga" };
      let guardado = false;
      const fetchMock = vi.fn<(url: string, init?: RequestInit) => Promise<Response>>((url, init) => {
        if (url.includes("/api/v1/me")) return Promise.resolve(json(me(PERMISOS_TECNICO)));
        if (init?.method === "PUT" && url.endsWith("/datos-tecnicos")) {
          guardado = true;
          return Promise.resolve(json(actualizada));
        }
        if (url.includes("/historial")) {
          const items = guardado
            ? [
                {
                  id: "r1",
                  accion: "editado",
                  usuario: "Técnico 1",
                  fecha: "2026-11-12T12:00:00Z",
                  cambios: [{ campo: "trabajo_realizado", anterior: null, nuevo: "Cambio de conector de carga" }],
                },
              ]
            : [];
          return Promise.resolve(json({ items }));
        }
        if (url.endsWith("/fotos")) return Promise.resolve(json([]));
        return Promise.resolve(json(ordenConDatos));
      });
      vi.stubGlobal("fetch", fetchMock);

      render(<OrdenDetalle id="o1" />);

      fireEvent.change(await screen.findByLabelText("Trabajo realizado"), { target: { value: "Cambio de conector de carga" } });
      fireEvent.click(screen.getByRole("button", { name: "Guardar datos técnicos" }));

      const historial = within(await screen.findByRole("region", { name: "Historial de la orden" }));
      expect(
        await historial.findByText((_, el) => el?.tagName === "SPAN" && el.textContent === "Editó: Trabajo realizado"),
      ).toBeInTheDocument();
      expect(screen.getByLabelText("Trabajo realizado")).toHaveValue("Cambio de conector de carga");
      const put = fetchMock.mock.calls.find(([url, init]) => init?.method === "PUT" && url.endsWith("/reparaciones/o1/datos-tecnicos"));
      expect(JSON.parse(String(put![1]!.body))).toEqual({
        pruebas: "Probé el cargador original",
        diagnostico: "Conector sulfatado",
        mediciones: null,
        componentesAfectados: ["Conector de carga"],
        trabajoRealizado: "Cambio de conector de carga",
        notasInternas: "Cliente apurado",
      });
      expect(screen.queryByRole("alert")).not.toBeInTheDocument();
    });

    it("muestra el error si el rol no tiene permiso, sin romper la pantalla", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubDatosTecnicos(() => json({ title: "Forbidden", status: 403 }, 403));

      render(<OrdenDetalle id="o1" />);

      fireEvent.click(await screen.findByRole("button", { name: "Guardar datos técnicos" }));

      expect(await screen.findByRole("alert")).toHaveTextContent("Tu rol no permite editar los datos técnicos de la orden.");
      expect(screen.getByRole("heading", { name: "Orden 25" })).toBeInTheDocument();
      expect(screen.getByLabelText("Diagnóstico")).toHaveValue("Conector sulfatado");
    });

    it("muestra el título del error de validación del backend", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubDatosTecnicos(() =>
        json({ title: "No se pueden cargar más de 20 componentes.", codigo: "datos_tecnicos_invalidos", status: 400 }, 400),
      );

      render(<OrdenDetalle id="o1" />);

      fireEvent.click(await screen.findByRole("button", { name: "Guardar datos técnicos" }));

      expect(await screen.findByRole("alert")).toHaveTextContent("No se pueden cargar más de 20 componentes.");
    });
  });

  describe("presupuesto", () => {
    const PERMISOS_PRESUPUESTO = ["reparaciones.ver", "presupuestos.gestionar"];
    const vigente = {
      id: "v2",
      numero: 2,
      items: [
        { descripcion: "Cambio de módulo", tipo: "repuesto", monto: 15000 },
        { descripcion: "Colocación", tipo: "mano_obra", monto: 2500.5 },
      ],
      total: 17500.5,
      creadoPor: "Técnico 1",
      creadoEn: "2026-11-08T12:00:00Z",
      respuestaAprobada: null,
      respondidoEn: null,
      respondidoPor: null,
    };
    const anterior = {
      id: "v1",
      numero: 1,
      items: [{ descripcion: "Cambio de módulo", tipo: "repuesto", monto: 12000 }],
      total: 12000,
      creadoPor: "Técnico 1",
      creadoEn: "2026-11-07T12:00:00Z",
      respuestaAprobada: null,
      respondidoEn: null,
      respondidoPor: null,
    };
    const ordenSinPresupuesto = { ...orden, estado: "diagnosticando", presupuestoVigente: null };
    const PROVEEDORES = [
      { id: "p1", nombre: "Repuestos Ñandú" },
      { id: "p2", nombre: "Celulares Güemes" },
    ];
    /** Como compara el backend: sin espacios de más, mayúsculas ni tildes. */
    const normalizar = (texto: string) =>
      texto.trim().split(/\s+/).join(" ").toLowerCase().normalize("NFD").replace(/[\u0300-\u036f]/g, "");

    /**
     * El POST de presupuestos responde `respuestaPost`; el GET de presupuestos devuelve `versiones` (por defecto las
     * dos). El DELETE de la vigente responde `respuestaDelete`. El GET de proveedores filtra PROVEEDORES como el backend
     * y el POST de proveedores responde `respuestaProveedor`.
     */
    function stubPresupuesto(
      respuestaPost: () => Response,
      permisos: string[] = PERMISOS_PRESUPUESTO,
      ordenInicial: unknown = ordenSinPresupuesto,
      respuestaProveedor: (nombre: string) => Response = (nombre) => json({ id: "p9", nombre }, 201),
      respuestaDelete: () => Response = () => json({}),
      versiones: unknown[] = [vigente, anterior],
    ) {
      const fetchMock = vi.fn<(url: string, init?: RequestInit) => Promise<Response>>((url, init) => {
        if (url.includes("/api/v1/me")) return Promise.resolve(json(me(permisos)));
        if (url.includes("/api/v1/proveedores")) {
          if (init?.method === "POST") return Promise.resolve(respuestaProveedor(JSON.parse(String(init.body)).nombre));
          const buscar = normalizar(new URL(url, "http://localhost").searchParams.get("buscar") ?? "");
          return Promise.resolve(json(PROVEEDORES.filter((p) => normalizar(p.nombre).includes(buscar))));
        }
        if (init?.method === "POST" && url.endsWith("/presupuestos")) return Promise.resolve(respuestaPost());
        if (init?.method === "DELETE" && url.endsWith("/presupuestos/vigente")) return Promise.resolve(respuestaDelete());
        if (url.endsWith("/presupuestos")) return Promise.resolve(json(versiones));
        if (url.includes("/historial")) return Promise.resolve(json({ items: [] }));
        if (url.endsWith("/fotos")) return Promise.resolve(json([]));
        return Promise.resolve(json(ordenInicial));
      });
      vi.stubGlobal("fetch", fetchMock);
      return fetchMock;
    }

    /** Sin presupuesto: abre el formulario vacío con "Crear presupuesto" y lo devuelve. */
    async function abrirCrear() {
      fireEvent.click(await screen.findByRole("button", { name: "Crear presupuesto" }));
      return within(screen.getByRole("group", { name: "Crear presupuesto" }));
    }

    it("sin el permiso no ofrece crear un presupuesto", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubPresupuesto(() => json({}), ["reparaciones.ver"]);

      render(<OrdenDetalle id="o1" />);

      const seccion = within(await screen.findByRole("region", { name: "Presupuesto" }));
      expect(seccion.getByText("Todavía no se presupuestó esta orden.")).toBeInTheDocument();
      expect(seccion.queryByRole("button", { name: "Crear presupuesto" })).not.toBeInTheDocument();
      expect(seccion.queryByRole("button", { name: "Guardar y enviar" })).not.toBeInTheDocument();
    });

    it("sin el permiso no ofrece editar ni eliminar el presupuesto vigente", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubPresupuesto(() => json({}), ["reparaciones.ver"], { ...ordenSinPresupuesto, presupuestoVigente: vigente });

      render(<OrdenDetalle id="o1" />);

      const seccion = within(await screen.findByRole("region", { name: "Presupuesto" }));
      expect(seccion.getByText("Versión 2")).toBeInTheDocument();
      expect(seccion.queryByRole("button", { name: "Editar presupuesto" })).not.toBeInTheDocument();
      expect(seccion.queryByRole("button", { name: "Eliminar presupuesto" })).not.toBeInTheDocument();
    });

    it("sin presupuesto ofrece crearlo: el formulario se abre con el botón y Cancelar lo cierra", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      const fetchMock = stubPresupuesto(() => json({}));

      render(<OrdenDetalle id="o1" />);

      const seccion = within(await screen.findByRole("region", { name: "Presupuesto" }));
      expect(await seccion.findByText("Todavía no se presupuestó esta orden.")).toBeInTheDocument();
      expect(seccion.queryByText(/Versiones anteriores/)).not.toBeInTheDocument();
      // El formulario no está a la vista hasta pedirlo, y ya no hay un título "Nueva versión".
      expect(seccion.queryByRole("group", { name: "Ítem 1" })).not.toBeInTheDocument();
      expect(seccion.queryByText("Nueva versión")).not.toBeInTheDocument();
      expect(await seccion.findByRole("button", { name: "Crear presupuesto" })).toHaveClass("btn");

      const form = await abrirCrear();
      expect(form.getByRole("group", { name: "Ítem 1" })).toBeInTheDocument();
      expect(seccion.queryByRole("button", { name: "Crear presupuesto" })).not.toBeInTheDocument();

      fireEvent.click(form.getByRole("button", { name: "Cancelar" }));
      expect(seccion.queryByRole("group", { name: "Crear presupuesto" })).not.toBeInTheDocument();
      expect(seccion.getByRole("button", { name: "Crear presupuesto" })).toBeInTheDocument();
      // Sin vigente no se piden las versiones.
      expect(fetchMock.mock.calls.some(([url]) => url.endsWith("/reparaciones/o1/presupuestos"))).toBe(false);
    });

    it("muestra los ítems y el total de la versión vigente, y las anteriores en un desplegable", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      const fetchMock = stubPresupuesto(() => json({}), ["reparaciones.ver"], { ...ordenSinPresupuesto, presupuestoVigente: vigente });

      render(<OrdenDetalle id="o1" />);

      const seccion = within(await screen.findByRole("region", { name: "Presupuesto" }));
      expect(seccion.getByText("Versión 2")).toBeInTheDocument();
      const items = within(seccion.getByRole("list", { name: "Ítems del presupuesto vigente" }))
        .getAllByRole("listitem")
        .map((li) => li.textContent);
      expect(items).toEqual([
        `Repuesto: Cambio de módulo — ${formatearMonto(15000)}`,
        `Mano de obra: Colocación — ${formatearMonto(2500.5)}`,
      ]);
      expect(seccion.getByText(montoEnPantalla(17500.5), { selector: "strong" })).toBeInTheDocument();
      expect(seccion.getByText(/Creado por Técnico 1 el/)).toBeInTheDocument();

      // La cantidad de versiones anteriores se ve en el resumen del desplegable (se piden al cargar).
      const resumen = await seccion.findByText("Versiones anteriores (1)");
      expect(resumen.tagName).toBe("SUMMARY");
      expect(resumen.closest("details")).not.toHaveAttribute("open");
      expect(fetchMock.mock.calls.some(([url]) => url.endsWith("/reparaciones/o1/presupuestos"))).toBe(true);
      fireEvent.click(resumen);

      const lista = within(seccion.getByRole("list", { name: "Versiones anteriores del presupuesto" }));
      expect(lista.getAllByRole("listitem")).toHaveLength(1);
      expect(lista.getByText(/Versión 1/)).toBeInTheDocument();
      expect(lista.getByText(montoEnPantalla(12000))).toBeInTheDocument();
      expect(lista.queryByText("Eliminada")).not.toBeInTheDocument();
    });

    it("sin versiones anteriores no muestra el desplegable", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      const fetchMock = stubPresupuesto(() => json({}), ["reparaciones.ver"], { ...ordenSinPresupuesto, presupuestoVigente: vigente }, undefined, undefined, [
        vigente,
      ]);

      render(<OrdenDetalle id="o1" />);

      expect(await screen.findByText("Versión 2")).toBeInTheDocument();
      await waitFor(() => expect(fetchMock.mock.calls.some(([url]) => url.endsWith("/reparaciones/o1/presupuestos"))).toBe(true));
      expect(screen.queryByText(/Versiones anteriores/)).not.toBeInTheDocument();
    });

    it("marca como Eliminada una versión anterior eliminada", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      const eliminada = { ...vigente, eliminadaEn: "2026-11-09T12:00:00Z", eliminadaPor: "Técnico 1" };
      stubPresupuesto(() => json({}), PERMISOS_PRESUPUESTO, { ...ordenSinPresupuesto, presupuestoVigente: anterior }, undefined, undefined, [
        eliminada,
        anterior,
      ]);

      render(<OrdenDetalle id="o1" />);

      fireEvent.click(await screen.findByText("Versiones anteriores (1)"));
      const fila = within(screen.getByRole("list", { name: "Versiones anteriores del presupuesto" })).getByRole("listitem");
      expect(fila).toHaveTextContent("Versión 2");
      expect(within(fila).getByText("Eliminada")).toHaveClass("version-eliminada");
    });

    const actualizada = { ...ordenSinPresupuesto, estado: "esperando_aprobacion", presupuestoVigente: { ...vigente, numero: 1, id: "v1" } };

    const postDePresupuesto = (fetchMock: ReturnType<typeof stubPresupuesto>) =>
      fetchMock.mock.calls.find(([url, init]) => init?.method === "POST" && url.endsWith("/reparaciones/o1/presupuestos"));

    const pedidosDeProveedores = (fetchMock: ReturnType<typeof stubPresupuesto>) =>
      fetchMock.mock.calls.filter(([url]) => url.includes("/api/v1/proveedores"));

    /** Pasa la fila a repuesto y completa descripción, marca y monto (el proveedor lo elige cada test). */
    function completarRepuesto(item: ReturnType<typeof within>, descripcion = "Cambio de módulo", marca = "Samsung", monto = "15000") {
      fireEvent.change(item.getByRole("combobox", { name: "Tipo" }), { target: { value: "repuesto" } });
      fireEvent.change(item.getByRole("textbox", { name: "Descripción" }), { target: { value: descripcion } });
      fireEvent.change(item.getByRole("textbox", { name: "Marca" }), { target: { value: marca } });
      fireEvent.change(item.getByRole("textbox", { name: "Monto" }), { target: { value: monto } });
    }

    /** Escribe en el campo de proveedor y elige la sugerencia con ese nombre (con clic). */
    async function elegirProveedor(item: ReturnType<typeof within>, texto: string, nombre: string) {
      fireEvent.change(item.getByRole("combobox", { name: "Proveedor" }), { target: { value: texto } });
      fireEvent.click(await item.findByRole("option", { name: nombre }));
    }

    it("con el permiso arma los ítems, muestra el total en vivo y guarda la versión", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      const fetchMock = stubPresupuesto(() => json(actualizada));

      render(<OrdenDetalle id="o1" />);

      const form = await abrirCrear();
      // Arranca con la mano de obra base del local (S30a-bis): ya se puede guardar.
      expect(within(form.getByRole("group", { name: "Ítem 1" })).getByRole("textbox", { name: "Monto" })).toHaveValue("20.000");
      expect(form.getByRole("button", { name: "Guardar y enviar" })).toBeEnabled();

      const item1 = within(form.getByRole("group", { name: "Ítem 1" }));
      completarRepuesto(item1);
      fireEvent.change(item1.getByLabelText("Calidad"), { target: { value: "OLED" } });
      await elegirProveedor(item1, "nandu", "Repuestos Ñandú");

      fireEvent.click(form.getByRole("button", { name: "Agregar ítem" }));
      const item2 = within(form.getByRole("group", { name: "Ítem 2" }));
      fireEvent.change(item2.getByRole("textbox", { name: "Monto" }), { target: { value: "2500,50" } });

      expect(form.getByText(montoEnPantalla(17500.5), { selector: "strong" })).toBeInTheDocument();
      fireEvent.click(form.getByRole("button", { name: "Guardar y enviar" }));

      expect(await screen.findByText("Esperando aprobación", { selector: ".estado-chip" })).toBeInTheDocument();
      const post = fetchMock.mock.calls.find(([url, init]) => init?.method === "POST" && url.endsWith("/reparaciones/o1/presupuestos"));
      expect(post).toBeDefined();
      expect(JSON.parse(String(post![1]!.body))).toEqual({
        items: [
          { tipo: "repuesto", descripcion: "Cambio de módulo", monto: 15000, marca: "Samsung", calidad: "OLED", proveedorId: "p1" },
          { tipo: "mano_obra", monto: 2500.5 },
        ],
        enviar: true,
      });
      expect(screen.getByText("Versión 1")).toBeInTheDocument();
      // Guardado, el formulario se cierra y quedan las acciones sobre la vigente.
      expect(screen.queryByRole("group", { name: "Crear presupuesto" })).not.toBeInTheDocument();
      expect(screen.getByRole("button", { name: "Editar presupuesto" })).toBeInTheDocument();
      expect(screen.queryByRole("alert")).not.toBeInTheDocument();
    });

    it("muestra tal cual el error de validación del backend", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubPresupuesto(() =>
        json({ title: "La descripción de un ítem no puede superar los 200 caracteres.", codigo: "presupuesto_invalido", status: 400 }, 400),
      );

      render(<OrdenDetalle id="o1" />);

      await abrirCrear();
      const item1 = within(await screen.findByRole("group", { name: "Ítem 1" }));
      fireEvent.change(item1.getByRole("textbox", { name: "Monto" }), { target: { value: "100" } });
      fireEvent.click(screen.getByRole("button", { name: "Guardar y enviar" }));

      expect(await screen.findByRole("alert")).toHaveTextContent("La descripción de un ítem no puede superar los 200 caracteres.");
      expect(item1.getByRole("textbox", { name: "Monto" })).toHaveValue("100");
    });

    it("muestra un mensaje de permiso si el rol no puede presupuestar", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubPresupuesto(() => json({ title: "Forbidden", status: 403 }, 403));

      render(<OrdenDetalle id="o1" />);

      await abrirCrear();
      const item1 = within(await screen.findByRole("group", { name: "Ítem 1" }));
      fireEvent.change(item1.getByRole("textbox", { name: "Monto" }), { target: { value: "100" } });
      fireEvent.click(screen.getByRole("button", { name: "Guardar y enviar" }));

      expect(await screen.findByRole("alert")).toHaveTextContent("Tu rol no permite crear presupuestos de la orden.");
      expect(screen.getByRole("heading", { name: "Orden 25" })).toBeInTheDocument();
    });

    it("la mano de obra pide solo el monto y se manda sin descripción", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      const fetchMock = stubPresupuesto(() => json(actualizada));

      render(<OrdenDetalle id="o1" />);

      await abrirCrear();
      const item1 = within(await screen.findByRole("group", { name: "Ítem 1" }));
      expect(item1.getByRole("combobox", { name: "Tipo" })).toHaveValue("mano_obra");
      expect(item1.queryByRole("textbox", { name: "Descripción" })).not.toBeInTheDocument();
      expect(item1.queryByRole("textbox", { name: "Marca" })).not.toBeInTheDocument();
      expect(item1.queryByRole("combobox", { name: "Proveedor" })).not.toBeInTheDocument();
      const monto = item1.getByRole("textbox", { name: "Monto" });
      expect(monto).toHaveClass("presupuesto-monto-input");
      fireEvent.change(monto, { target: { value: "1500" } });
      fireEvent.click(screen.getByRole("button", { name: "Guardar y enviar" }));

      expect(await screen.findByText("Esperando aprobación", { selector: ".estado-chip" })).toBeInTheDocument();
      expect(JSON.parse(String(postDePresupuesto(fetchMock)![1]!.body))).toEqual({ items: [{ tipo: "mano_obra", monto: 1500 }], enviar: true });
      // Los proveedores no se piden si no se usa el campo.
      expect(pedidosDeProveedores(fetchMock)).toHaveLength(0);
    });

    it("un repuesto sin marca o sin proveedor elegido lo marca en la fila y no llama a la API", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      const fetchMock = stubPresupuesto(() => json(actualizada));

      render(<OrdenDetalle id="o1" />);

      await abrirCrear();
      const item1 = within(await screen.findByRole("group", { name: "Ítem 1" }));
      completarRepuesto(item1, "Pantalla", "");
      fireEvent.click(screen.getByRole("button", { name: "Guardar y enviar" }));

      expect(await screen.findByRole("alert")).toHaveTextContent("Completá lo que le falta a cada repuesto.");
      expect(item1.getByText("Falta la marca y elegir el proveedor de la lista (o agregarlo con +).")).toBeInTheDocument();
      expect(item1.getByRole("textbox", { name: "Marca" })).toHaveAttribute("aria-invalid", "true");
      expect(item1.getByRole("combobox", { name: "Proveedor" })).toHaveAttribute("aria-invalid", "true");

      // Escrito pero no elegido de la lista: sigue faltando.
      fireEvent.change(item1.getByRole("textbox", { name: "Marca" }), { target: { value: "Samsung" } });
      fireEvent.change(item1.getByRole("combobox", { name: "Proveedor" }), { target: { value: "Repuestos Ñandú" } });
      expect(item1.getByText("Falta elegir el proveedor de la lista (o agregarlo con +).")).toBeInTheDocument();
      expect(item1.getByRole("textbox", { name: "Marca" })).not.toHaveAttribute("aria-invalid");
      fireEvent.click(screen.getByRole("button", { name: "Guardar y enviar" }));

      expect(postDePresupuesto(fetchMock)).toBeUndefined();
    });

    it("sugiere proveedores al escribir, sin importar tildes, y el elegido va en el POST", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      const fetchMock = stubPresupuesto(() => json(actualizada));

      render(<OrdenDetalle id="o1" />);

      await abrirCrear();
      const item1 = within(await screen.findByRole("group", { name: "Ítem 1" }));
      completarRepuesto(item1);
      const proveedor = item1.getByRole("combobox", { name: "Proveedor" });
      expect(pedidosDeProveedores(fetchMock)).toHaveLength(0);

      fireEvent.change(proveedor, { target: { value: "ÑANDU" } });
      const opcion = await item1.findByRole("option", { name: "Repuestos Ñandú" });
      expect(item1.queryByRole("option", { name: "Celulares Güemes" })).not.toBeInTheDocument();
      expect(pedidosDeProveedores(fetchMock).at(-1)![0]).toContain(`buscar=${encodeURIComponent("ÑANDU")}`);
      expect(proveedor).toHaveAttribute("aria-expanded", "true");

      // Flechas y Enter eligen; Escape cierra.
      fireEvent.keyDown(proveedor, { key: "ArrowDown" });
      expect(proveedor).toHaveAttribute("aria-activedescendant", opcion.id);
      expect(opcion).toHaveAttribute("aria-selected", "true");
      fireEvent.keyDown(proveedor, { key: "Enter" });
      expect(proveedor).toHaveValue("Repuestos Ñandú");
      expect(item1.queryByRole("listbox")).not.toBeInTheDocument();

      fireEvent.change(proveedor, { target: { value: "celu" } });
      expect(await item1.findByRole("option", { name: "Celulares Güemes" })).toBeInTheDocument();
      fireEvent.keyDown(proveedor, { key: "Escape" });
      expect(item1.queryByRole("listbox")).not.toBeInTheDocument();

      // Escribir de nuevo borró la elección: no se puede guardar hasta volver a elegir.
      fireEvent.click(screen.getByRole("button", { name: "Guardar y enviar" }));
      expect(item1.getByText("Falta elegir el proveedor de la lista (o agregarlo con +).")).toBeInTheDocument();
      expect(postDePresupuesto(fetchMock)).toBeUndefined();

      await elegirProveedor(item1, "repuestos", "Repuestos Ñandú");
      fireEvent.click(screen.getByRole("button", { name: "Guardar y enviar" }));

      expect(await screen.findByText("Esperando aprobación", { selector: ".estado-chip" })).toBeInTheDocument();
      expect(JSON.parse(String(postDePresupuesto(fetchMock)![1]!.body)).items[0]).toEqual({
        tipo: "repuesto",
        descripcion: "Cambio de módulo",
        monto: 15000,
        marca: "Samsung",
        proveedorId: "p1",
      });
    });

    it("el + agrega el proveedor escrito y lo elige, y no se ofrece si ya hay uno igual", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      const fetchMock = stubPresupuesto(() => json(actualizada));

      render(<OrdenDetalle id="o1" />);

      await abrirCrear();
      const item1 = within(await screen.findByRole("group", { name: "Ítem 1" }));
      completarRepuesto(item1);
      const proveedor = item1.getByRole("combobox", { name: "Proveedor" });
      const agregar = item1.getByRole("button", { name: "Agregar proveedor" });
      expect(agregar).toBeDisabled();

      fireEvent.change(proveedor, { target: { value: "repuestos  NANDU" } });
      await item1.findByRole("option", { name: "Repuestos Ñandú" });
      expect(agregar).toBeDisabled();

      fireEvent.change(proveedor, { target: { value: "  Distribuidora   Norte " } });
      expect(agregar).toBeEnabled();
      fireEvent.click(agregar);

      await waitFor(() => expect(proveedor).toHaveValue("Distribuidora Norte"));
      const alta = pedidosDeProveedores(fetchMock).find(([, init]) => init?.method === "POST");
      expect(JSON.parse(String(alta![1]!.body))).toEqual({ nombre: "Distribuidora Norte" });
      expect(agregar).toBeDisabled();

      fireEvent.click(screen.getByRole("button", { name: "Guardar y enviar" }));
      expect(await screen.findByText("Esperando aprobación", { selector: ".estado-chip" })).toBeInTheDocument();
      expect(JSON.parse(String(postDePresupuesto(fetchMock)![1]!.body)).items[0].proveedorId).toBe("p9");
    });

    it("si el proveedor ya existía (409) elige el existente", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      const fetchMock = stubPresupuesto(() => json(actualizada), PERMISOS_PRESUPUESTO, ordenSinPresupuesto, () =>
        json(
          {
            title: "Ese proveedor ya está cargado.",
            codigo: "proveedor_existente",
            status: 409,
            proveedor: { id: "p1", nombre: "Repuestos Ñandú" },
          },
          409,
        ),
      );

      render(<OrdenDetalle id="o1" />);

      await abrirCrear();
      const item1 = within(await screen.findByRole("group", { name: "Ítem 1" }));
      completarRepuesto(item1);
      const proveedor = item1.getByRole("combobox", { name: "Proveedor" });
      // Se aprieta + antes de que lleguen las sugerencias: el backend avisa que ya existe y se elige ese.
      fireEvent.change(proveedor, { target: { value: "repuestos ñandu" } });
      fireEvent.click(item1.getByRole("button", { name: "Agregar proveedor" }));

      await waitFor(() => expect(proveedor).toHaveValue("Repuestos Ñandú"));
      expect(screen.queryByRole("alert")).not.toBeInTheDocument();

      fireEvent.click(screen.getByRole("button", { name: "Guardar y enviar" }));
      expect(await screen.findByText("Esperando aprobación", { selector: ".estado-chip" })).toBeInTheDocument();
      expect(JSON.parse(String(postDePresupuesto(fetchMock)![1]!.body)).items[0].proveedorId).toBe("p1");
    });

    it("la versión vigente muestra marca, calidad y proveedor de los repuestos en una segunda línea", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      const conDetalle = {
        ...vigente,
        items: [
          {
            descripcion: "Pantalla",
            tipo: "repuesto",
            monto: 15000,
            marca: "Samsung",
            calidad: "OLED",
            proveedorId: "p1",
            proveedorNombre: "Repuestos Ñandú",
          },
          { descripcion: "Mano de obra", tipo: "mano_obra", monto: 2500.5, marca: null, calidad: null, proveedorId: null, proveedorNombre: null },
        ],
      };
      stubPresupuesto(() => json({}), ["reparaciones.ver"], { ...ordenSinPresupuesto, presupuestoVigente: conDetalle });

      render(<OrdenDetalle id="o1" />);

      const items = within(await screen.findByRole("list", { name: "Ítems del presupuesto vigente" })).getAllByRole("listitem");
      expect(items[0]).toHaveTextContent(`Repuesto: Pantalla — ${montoEnPantalla(15000)}`);
      expect(within(items[0]).getByText("Marca Samsung · Calidad OLED · Proveedor Repuestos Ñandú")).toHaveClass("client-meta");
      expect(items[1].textContent).toBe(`Mano de obra — ${formatearMonto(2500.5)}`);
    });

    describe("borrador y envío", () => {
      const borrador = { ...vigente, enviadaEn: null, enviadaPor: null };
      const enviada = { ...vigente, enviadaEn: "2026-11-08T13:00:00Z", enviadaPor: "Técnico 1" };

      it("Guardar borrador manda enviar: false y la orden no cambia de estado", async () => {
        mocks.getIdToken.mockResolvedValue("t");
        const conBorrador = { ...ordenSinPresupuesto, presupuestoVigente: { ...borrador, id: "v1", numero: 1 } };
        const fetchMock = stubPresupuesto(() => json(conBorrador));

        render(<OrdenDetalle id="o1" />);

        const form = await abrirCrear();
        const guardarBorrador = form.getByRole("button", { name: "Guardar borrador" });
        const guardarYEnviar = form.getByRole("button", { name: "Guardar y enviar" });
        expect(guardarBorrador).toHaveClass("btn-quiet");
        expect(guardarYEnviar).toHaveClass("btn-enviar");
        // Sin monto en la única fila no hay nada que guardar.
        fireEvent.change(within(form.getByRole("group", { name: "Ítem 1" })).getByRole("textbox", { name: "Monto" }), {
          target: { value: "" },
        });
        expect(guardarBorrador).toBeDisabled();

        fireEvent.change(within(form.getByRole("group", { name: "Ítem 1" })).getByRole("textbox", { name: "Monto" }), {
          target: { value: "1500" },
        });
        fireEvent.click(guardarBorrador);

        const seccion = within(screen.getByRole("region", { name: "Presupuesto" }));
        expect(await seccion.findByText("Borrador")).toHaveClass("version-borrador");
        expect(seccion.getByText("El cliente todavía no lo ve: falta enviarlo.")).toBeInTheDocument();
        expect(JSON.parse(String(postDePresupuesto(fetchMock)![1]!.body))).toEqual({
          items: [{ tipo: "mano_obra", monto: 1500 }],
          enviar: false,
        });
        expect(screen.getByText("Diagnosticando", { selector: ".estado-chip" })).toBeInTheDocument();
        expect(seccion.getByRole("button", { name: "Enviar presupuesto" })).toHaveClass("btn-enviar");
      });

      it("Enviar presupuesto manda el borrador vigente y muestra la orden esperando aprobación", async () => {
        mocks.getIdToken.mockResolvedValue("t");
        const fetchMock = vi.fn<(url: string, init?: RequestInit) => Promise<Response>>((url, init) => {
          if (url.includes("/api/v1/me")) return Promise.resolve(json(me(PERMISOS_PRESUPUESTO)));
          if (init?.method === "POST" && url.endsWith("/presupuestos/vigente/enviar")) {
            return Promise.resolve(json({ ...ordenSinPresupuesto, estado: "esperando_aprobacion", presupuestoVigente: enviada }));
          }
          if (url.endsWith("/presupuestos")) return Promise.resolve(json([borrador]));
          if (url.includes("/historial")) return Promise.resolve(json({ items: [] }));
          if (url.endsWith("/fotos")) return Promise.resolve(json([]));
          return Promise.resolve(json({ ...ordenSinPresupuesto, presupuestoVigente: borrador }));
        });
        vi.stubGlobal("fetch", fetchMock);

        render(<OrdenDetalle id="o1" />);

        const seccion = within(await screen.findByRole("region", { name: "Presupuesto" }));
        // Un borrador no se aprueba ni se rechaza.
        expect(seccion.queryByRole("button", { name: "Aprobar" })).not.toBeInTheDocument();
        fireEvent.click(await seccion.findByRole("button", { name: "Enviar presupuesto" }));

        expect(await screen.findByText("Esperando aprobación", { selector: ".estado-chip" })).toBeInTheDocument();
        expect(
          fetchMock.mock.calls.some(([url, init]) => init?.method === "POST" && url.endsWith("/reparaciones/o1/presupuestos/vigente/enviar")),
        ).toBe(true);
        expect(seccion.queryByText("Borrador")).not.toBeInTheDocument();
        expect(seccion.queryByRole("button", { name: "Enviar presupuesto" })).not.toBeInTheDocument();
        expect(seccion.getByRole("button", { name: "Aprobar" })).toBeInTheDocument();
      });

      it("con un borrador esperando aprobación no ofrece aprobarlo ni rechazarlo", async () => {
        mocks.getIdToken.mockResolvedValue("t");
        stubPresupuesto(() => json({}), PERMISOS_PRESUPUESTO, { ...ordenSinPresupuesto, estado: "esperando_aprobacion", presupuestoVigente: borrador });

        render(<OrdenDetalle id="o1" />);

        const seccion = within(await screen.findByRole("region", { name: "Presupuesto" }));
        expect(await seccion.findByRole("button", { name: "Enviar presupuesto" })).toBeInTheDocument();
        expect(seccion.queryByRole("button", { name: "Aprobar" })).not.toBeInTheDocument();
        expect(seccion.queryByRole("button", { name: "Rechazar" })).not.toBeInTheDocument();
      });

      it.each(["listo_para_retirar", "devolucion_sin_reparar", "entregado", "cancelado", "recibido"])(
        "en %s no ofrece ningún botón del presupuesto",
        async (estado) => {
          mocks.getIdToken.mockResolvedValue("t");
          stubPresupuesto(() => json({}), PERMISOS_PRESUPUESTO, { ...ordenSinPresupuesto, estado, presupuestoVigente: borrador });

          render(<OrdenDetalle id="o1" />);

          const seccion = within(await screen.findByRole("region", { name: "Presupuesto" }));
          expect(seccion.getByText("Versión 2")).toBeInTheDocument();
          for (const nombre of ["Editar presupuesto", "Eliminar presupuesto", "Enviar presupuesto", "Aprobar", "Rechazar"]) {
            expect(seccion.queryByRole("button", { name: nombre })).not.toBeInTheDocument();
          }
        },
      );

      it.each(["entregado", "cancelado"])("sin presupuesto en %s no ofrece crearlo", async (estado) => {
        mocks.getIdToken.mockResolvedValue("t");
        stubPresupuesto(() => json({}), PERMISOS_PRESUPUESTO, { ...ordenSinPresupuesto, estado });

        render(<OrdenDetalle id="o1" />);

        const seccion = within(await screen.findByRole("region", { name: "Presupuesto" }));
        expect(seccion.getByText("Todavía no se presupuestó esta orden.")).toBeInTheDocument();
        expect(seccion.queryByRole("button", { name: "Crear presupuesto" })).not.toBeInTheDocument();
      });

      it("una versión anterior en borrador se marca como Borrador", async () => {
        mocks.getIdToken.mockResolvedValue("t");
        stubPresupuesto(() => json({}), ["reparaciones.ver"], { ...ordenSinPresupuesto, presupuestoVigente: enviada }, undefined, undefined, [
          enviada,
          { ...anterior, enviadaEn: null },
        ]);

        render(<OrdenDetalle id="o1" />);

        const versiones = within(await screen.findByRole("list", { name: "Versiones anteriores del presupuesto" }));
        expect(versiones.getByText("Borrador")).toHaveClass("version-borrador");
      });
    });

    describe("editar y eliminar", () => {
      /** Vigente con un repuesto completo y una mano de obra con descripción propia. */
      const vigenteCompleta = {
        ...vigente,
        items: [
          {
            descripcion: "Pantalla",
            tipo: "repuesto",
            monto: 15000,
            marca: "Samsung",
            calidad: "OLED",
            proveedorId: "p1",
            proveedorNombre: "Repuestos Ñandú",
          },
          { descripcion: "Colocación", tipo: "mano_obra", monto: 2500.5, marca: null, calidad: null, proveedorId: null, proveedorNombre: null },
        ],
      };
      const ordenConVigente = { ...ordenSinPresupuesto, estado: "esperando_aprobacion", presupuestoVigente: vigenteCompleta };

      const pedidoDelete = (fetchMock: ReturnType<typeof stubPresupuesto>) =>
        fetchMock.mock.calls.find(([url, init]) => init?.method === "DELETE" && url.endsWith("/reparaciones/o1/presupuestos/vigente"));

      it("Editar abre el formulario con los ítems de la vigente y Guardar y enviar crea una versión nueva", async () => {
        mocks.getIdToken.mockResolvedValue("t");
        const conV3 = { ...ordenConVigente, presupuestoVigente: { ...vigenteCompleta, id: "v3", numero: 3, total: 18000 } };
        const fetchMock = stubPresupuesto(() => json(conV3), PERMISOS_PRESUPUESTO, ordenConVigente);

        render(<OrdenDetalle id="o1" />);

        fireEvent.click(await screen.findByRole("button", { name: "Editar presupuesto" }));
        const form = within(screen.getByRole("group", { name: "Editar presupuesto" }));
        expect(form.queryByText("Al enviarlo, el cliente va a tener que aprobarlo de nuevo.")).not.toBeInTheDocument();
        // Mientras se edita no se ofrecen las acciones sobre la vigente.
        expect(screen.queryByRole("button", { name: "Editar presupuesto" })).not.toBeInTheDocument();
        expect(screen.queryByRole("button", { name: "Eliminar presupuesto" })).not.toBeInTheDocument();

        const item1 = within(form.getByRole("group", { name: "Ítem 1" }));
        expect(item1.getByRole("combobox", { name: "Tipo" })).toHaveValue("repuesto");
        expect(item1.getByRole("textbox", { name: "Descripción" })).toHaveValue("Pantalla");
        expect(item1.getByRole("textbox", { name: "Marca" })).toHaveValue("Samsung");
        expect(item1.getByLabelText("Calidad")).toHaveValue("OLED");
        expect(item1.getByRole("combobox", { name: "Proveedor" })).toHaveValue("Repuestos Ñandú");
        expect(item1.getByRole("textbox", { name: "Monto" })).toHaveValue("15.000");
        const item2 = within(form.getByRole("group", { name: "Ítem 2" }));
        expect(item2.getByRole("combobox", { name: "Tipo" })).toHaveValue("mano_obra");
        expect(item2.getByRole("textbox", { name: "Monto" })).toHaveValue("2.500,5");

        fireEvent.change(item2.getByRole("textbox", { name: "Monto" }), { target: { value: "3000" } });
        fireEvent.click(form.getByRole("button", { name: "Guardar y enviar" }));

        expect(await screen.findByText("Versión 3")).toBeInTheDocument();
        const post = fetchMock.mock.calls.find(([url, init]) => init?.method === "POST" && url.endsWith("/reparaciones/o1/presupuestos"));
        expect(JSON.parse(String(post![1]!.body))).toEqual({
          items: [
            { tipo: "repuesto", descripcion: "Pantalla", monto: 15000, marca: "Samsung", calidad: "OLED", proveedorId: "p1" },
            // La descripción propia de la mano de obra se conserva en la versión nueva.
            { tipo: "mano_obra", descripcion: "Colocación", monto: 3000 },
          ],
          enviar: true,
        });
        expect(screen.queryByRole("group", { name: "Editar presupuesto" })).not.toBeInTheDocument();
        expect(screen.getByRole("button", { name: "Editar presupuesto" })).toBeInTheDocument();
      });

      it("con la vigente aprobada avisa que hay que volver a aprobarla, no ofrece eliminarla y Cancelar no guarda", async () => {
        mocks.getIdToken.mockResolvedValue("t");
        const aprobada = {
          ...ordenConVigente,
          estado: "aprobado",
          presupuestoVigente: { ...vigenteCompleta, respuestaAprobada: true, respondidoEn: "2026-11-09T15:00:00Z", respondidoPor: "Recepción 1" },
        };
        const fetchMock = stubPresupuesto(() => json({}), PERMISOS_PRESUPUESTO, aprobada);

        render(<OrdenDetalle id="o1" />);

        fireEvent.click(await screen.findByRole("button", { name: "Editar presupuesto" }));
        expect(screen.queryByRole("button", { name: "Eliminar presupuesto" })).not.toBeInTheDocument();
        const form = within(screen.getByRole("group", { name: "Editar presupuesto" }));
        expect(form.getByText("Al enviarlo, el cliente va a tener que aprobarlo de nuevo.")).toBeInTheDocument();

        fireEvent.change(within(form.getByRole("group", { name: "Ítem 2" })).getByRole("textbox", { name: "Monto" }), {
          target: { value: "1" },
        });
        fireEvent.click(form.getByRole("button", { name: "Cancelar" }));

        expect(screen.queryByRole("group", { name: "Editar presupuesto" })).not.toBeInTheDocument();
        expect(fetchMock.mock.calls.some(([, init]) => init?.method === "POST")).toBe(false);
        // Al volver a abrir, arranca de nuevo con lo de la vigente.
        fireEvent.click(screen.getByRole("button", { name: "Editar presupuesto" }));
        expect(
          within(screen.getByRole("group", { name: "Ítem 2" })).getByRole("textbox", { name: "Monto" }),
        ).toHaveValue("2.500,5");
        expect(screen.queryByRole("button", { name: "Eliminar presupuesto" })).not.toBeInTheDocument();
      });

      it("Eliminar pide confirmación, llama al DELETE y muestra la orden que devuelve el backend", async () => {
        mocks.getIdToken.mockResolvedValue("t");
        const sinVigente = { ...ordenConVigente, estado: "diagnosticando", presupuestoVigente: null };
        const fetchMock = stubPresupuesto(() => json({}), PERMISOS_PRESUPUESTO, ordenConVigente, undefined, () => json(sinVigente));

        render(<OrdenDetalle id="o1" />);

        const seccion = within(await screen.findByRole("region", { name: "Presupuesto" }));
        fireEvent.click(await seccion.findByRole("button", { name: "Eliminar presupuesto" }));
        const dialogo = seccion.getByRole("dialog", { name: "¿Eliminar el presupuesto vigente?" });
        expect(dialogo).toHaveTextContent("Queda registrado en el historial.");
        expect(seccion.queryByRole("button", { name: "Editar presupuesto" })).not.toBeInTheDocument();

        // Volver no llama a la API.
        fireEvent.click(seccion.getByRole("button", { name: "Volver" }));
        expect(seccion.queryByText(/¿Eliminar el presupuesto vigente?/)).not.toBeInTheDocument();
        expect(pedidoDelete(fetchMock)).toBeUndefined();

        fireEvent.click(seccion.getByRole("button", { name: "Eliminar presupuesto" }));
        fireEvent.click(seccion.getByRole("button", { name: "Sí, eliminar" }));

        expect(await seccion.findByText("Todavía no se presupuestó esta orden.")).toBeInTheDocument();
        expect(pedidoDelete(fetchMock)).toBeDefined();
        expect(screen.getByText("Diagnosticando", { selector: ".estado-chip" })).toBeInTheDocument();
        expect(seccion.getByRole("button", { name: "Crear presupuesto" })).toBeInTheDocument();
        expect(seccion.queryByText(/Versiones anteriores/)).not.toBeInTheDocument();
        expect(screen.queryByRole("alert")).not.toBeInTheDocument();
      });

      it("Eliminar muestra el error del backend", async () => {
        mocks.getIdToken.mockResolvedValue("t");
        stubPresupuesto(() => json({}), PERMISOS_PRESUPUESTO, ordenConVigente, undefined, () =>
          json(
            {
              title: "No se puede eliminar un presupuesto aprobado. Editalo para crear una versión nueva.",
              codigo: "presupuesto_aprobado",
              status: 409,
            },
            409,
          ),
        );

        render(<OrdenDetalle id="o1" />);

        fireEvent.click(await screen.findByRole("button", { name: "Eliminar presupuesto" }));
        fireEvent.click(screen.getByRole("button", { name: "Sí, eliminar" }));

        expect(await screen.findByRole("alert")).toHaveTextContent(
          "No se puede eliminar un presupuesto aprobado. Editalo para crear una versión nueva.",
        );
        expect(screen.getByText("Versión 2")).toBeInTheDocument();
      });

      it("Eliminar sin permiso muestra un mensaje de permiso", async () => {
        mocks.getIdToken.mockResolvedValue("t");
        stubPresupuesto(() => json({}), PERMISOS_PRESUPUESTO, ordenConVigente, undefined, () => json({ title: "Forbidden", status: 403 }, 403));

        render(<OrdenDetalle id="o1" />);

        fireEvent.click(await screen.findByRole("button", { name: "Eliminar presupuesto" }));
        fireEvent.click(screen.getByRole("button", { name: "Sí, eliminar" }));

        expect(await screen.findByRole("alert")).toHaveTextContent("Tu rol no permite eliminar presupuestos de la orden.");
      });
    });

    describe("aprobación o rechazo", () => {
      const ordenEsperando = { ...orden, estado: "esperando_aprobacion", presupuestoVigente: vigente };

      /** Orden esperando aprobación; el POST de respuesta responde `respuestaPost`. */
      function stubRespuesta(
        respuestaPost: () => Response,
        permisos: string[] = PERMISOS_PRESUPUESTO,
        ordenInicial: unknown = ordenEsperando,
      ) {
        const fetchMock = vi.fn<(url: string, init?: RequestInit) => Promise<Response>>((url, init) => {
          if (url.includes("/api/v1/me")) return Promise.resolve(json(me(permisos)));
          if (init?.method === "POST" && url.endsWith("/presupuestos/respuesta")) return Promise.resolve(respuestaPost());
          if (url.includes("/historial")) return Promise.resolve(json({ items: [] }));
          if (url.endsWith("/fotos")) return Promise.resolve(json([]));
          return Promise.resolve(json(ordenInicial));
        });
        vi.stubGlobal("fetch", fetchMock);
        return fetchMock;
      }

      const postDeRespuesta = (fetchMock: ReturnType<typeof stubRespuesta>) =>
        fetchMock.mock.calls.find(([url, init]) => init?.method === "POST" && url.endsWith("/reparaciones/o1/presupuestos/respuesta"));

      it.each([
        { boton: "Aprobar", aprobado: true, estadoNuevo: "aprobado", nombreEstado: "Aprobado", texto: /^Aprobado por Recepción 1 el/ },
        {
          boton: "Rechazar",
          aprobado: false,
          estadoNuevo: "devolucion_sin_reparar",
          nombreEstado: "Devolución sin reparar",
          texto: /^Rechazado por Recepción 1 el/,
        },
      ])("con el permiso, al tocar $boton manda la respuesta y muestra la orden que devuelve el backend", async (caso) => {
        mocks.getIdToken.mockResolvedValue("t");
        const actualizada = {
          ...ordenEsperando,
          estado: caso.estadoNuevo,
          presupuestoVigente: {
            ...vigente,
            respuestaAprobada: caso.aprobado,
            respondidoEn: "2026-11-09T15:00:00Z",
            respondidoPor: "Recepción 1",
          },
        };
        const fetchMock = stubRespuesta(() => json(actualizada));

        render(<OrdenDetalle id="o1" />);

        const seccion = within(await screen.findByRole("region", { name: "Presupuesto" }));
        expect(seccion.getByRole("button", { name: "Aprobar" })).toBeEnabled();
        expect(seccion.getByRole("button", { name: "Rechazar" })).toBeEnabled();

        fireEvent.click(seccion.getByRole("button", { name: caso.boton }));

        expect(await screen.findByText(caso.nombreEstado, { selector: ".estado-chip" })).toBeInTheDocument();
        const post = postDeRespuesta(fetchMock);
        expect(post).toBeDefined();
        expect(JSON.parse(String(post![1]!.body))).toEqual({ aprobado: caso.aprobado });
        expect(seccion.getByText(caso.texto)).toBeInTheDocument();
        expect(seccion.queryByRole("button", { name: "Aprobar" })).not.toBeInTheDocument();
        expect(seccion.queryByRole("button", { name: "Rechazar" })).not.toBeInTheDocument();
        expect(screen.queryByRole("alert")).not.toBeInTheDocument();
      });

      it("sin el permiso no muestra los botones, aunque la orden esté esperando aprobación", async () => {
        mocks.getIdToken.mockResolvedValue("t");
        stubRespuesta(() => json({}), ["reparaciones.ver"]);

        render(<OrdenDetalle id="o1" />);

        const seccion = within(await screen.findByRole("region", { name: "Presupuesto" }));
        expect(seccion.getByText("Versión 2")).toBeInTheDocument();
        expect(seccion.queryByRole("button", { name: "Aprobar" })).not.toBeInTheDocument();
        expect(seccion.queryByRole("button", { name: "Rechazar" })).not.toBeInTheDocument();
      });

      it("no muestra los botones si la orden no está esperando aprobación", async () => {
        mocks.getIdToken.mockResolvedValue("t");
        stubRespuesta(() => json({}), PERMISOS_PRESUPUESTO, { ...ordenEsperando, estado: "diagnosticando" });

        render(<OrdenDetalle id="o1" />);

        const seccion = within(await screen.findByRole("region", { name: "Presupuesto" }));
        expect(seccion.getByText("Versión 2")).toBeInTheDocument();
        expect(seccion.queryByRole("button", { name: "Aprobar" })).not.toBeInTheDocument();
      });

      it("muestra un mensaje de permiso si el rol no puede responder", async () => {
        mocks.getIdToken.mockResolvedValue("t");
        stubRespuesta(() => json({ title: "Forbidden", status: 403 }, 403));

        render(<OrdenDetalle id="o1" />);

        fireEvent.click(await screen.findByRole("button", { name: "Aprobar" }));

        expect(await screen.findByRole("alert")).toHaveTextContent("Tu rol no permite aprobar o rechazar presupuestos.");
        expect(screen.getByText("Esperando aprobación", { selector: ".estado-chip" })).toBeInTheDocument();
        expect(screen.getByRole("button", { name: "Aprobar" })).toBeEnabled();
      });

      it("muestra tal cual el conflicto que informa el backend", async () => {
        mocks.getIdToken.mockResolvedValue("t");
        stubRespuesta(() =>
          json({ title: "Esta versión del presupuesto ya fue respondida.", codigo: "presupuesto_ya_respondido", status: 409 }, 409),
        );

        render(<OrdenDetalle id="o1" />);

        fireEvent.click(await screen.findByRole("button", { name: "Rechazar" }));

        expect(await screen.findByRole("alert")).toHaveTextContent("Esta versión del presupuesto ya fue respondida.");
        expect(screen.getByRole("heading", { name: "Orden 25" })).toBeInTheDocument();
      });

      it.each([
        { respuestaAprobada: true, texto: /^Aprobado por Recepción 1 el/ },
        { respuestaAprobada: false, texto: /^Rechazado por Recepción 1 el/ },
      ])("con la versión ya respondida ($respuestaAprobada) muestra quién y cuándo, sin botones", async (caso) => {
        mocks.getIdToken.mockResolvedValue("t");
        stubRespuesta(() => json({}), PERMISOS_PRESUPUESTO, {
          ...ordenEsperando,
          presupuestoVigente: {
            ...vigente,
            respuestaAprobada: caso.respuestaAprobada,
            respondidoEn: "2026-11-09T15:00:00Z",
            respondidoPor: "Recepción 1",
          },
        });

        render(<OrdenDetalle id="o1" />);

        const seccion = within(await screen.findByRole("region", { name: "Presupuesto" }));
        expect(seccion.getByText(caso.texto)).toBeInTheDocument();
        expect(seccion.queryByRole("button", { name: "Aprobar" })).not.toBeInTheDocument();
        expect(seccion.queryByRole("button", { name: "Rechazar" })).not.toBeInTheDocument();
      });

      it.each([
        { respuestaAprobada: true, texto: /^Aprobado por el cliente desde el portal el/ },
        { respuestaAprobada: false, texto: /^Rechazado por el cliente desde el portal el/ },
      ])("si la respondió el cliente desde el portal ($respuestaAprobada) lo dice en vez del usuario", async (caso) => {
        mocks.getIdToken.mockResolvedValue("t");
        stubRespuesta(() => json({}), PERMISOS_PRESUPUESTO, {
          ...ordenEsperando,
          estado: caso.respuestaAprobada ? "aprobado" : "devolucion_sin_reparar",
          presupuestoVigente: {
            ...vigente,
            respuestaAprobada: caso.respuestaAprobada,
            respondidoEn: "2026-11-09T15:00:00Z",
            respondidoPor: null,
            respondidoDesdePortal: true,
          },
        });

        render(<OrdenDetalle id="o1" />);

        const seccion = within(await screen.findByRole("region", { name: "Presupuesto" }));
        expect(seccion.getByText(caso.texto)).toBeInTheDocument();
        expect(seccion.queryByText(/null|undefined/)).not.toBeInTheDocument();
      });
    });
  });

  describe("entrega", () => {
    const PERMISOS_ENTREGA = ["reparaciones.ver", "reparaciones.recepcion", "precios.definir"];
    /** Como Recepción: entrega, pero cobra lo que dice el presupuesto. */
    const SIN_PRECIOS = ["reparaciones.ver", "reparaciones.recepcion"];
    const aprobado = {
      id: "v1",
      numero: 1,
      items: [{ descripcion: "Cambio de módulo", tipo: "repuesto", monto: 17500.5 }],
      total: 17500.5,
      creadoPor: "Técnico 1",
      creadoEn: "2026-11-08T12:00:00Z",
      respuestaAprobada: true,
      respondidoEn: "2026-11-09T12:00:00Z",
      respondidoPor: "Recepción 1",
    };
    const sinEntregar = {
      garantiaCodigo: null,
      garantiaDias: null,
      garantiaVenceEn: null,
      montoCobrado: null,
      metodoPago: null,
      entregadoEn: null,
    };
    const ordenLista = { ...orden, ...sinEntregar, estado: "listo_para_retirar", presupuestoVigente: aprobado };
    const ordenEntregada = {
      ...ordenLista,
      estado: "entregado",
      garantiaCodigo: "30_dias",
      garantiaDias: 30,
      garantiaVenceEn: "2026-12-10",
      montoCobrado: 17500.5,
      metodoPago: "transferencia_bancaria",
      entregadoEn: "2026-11-10T15:00:00Z",
    };

    /** El POST de entrega responde `respuestaPost`. */
    function stubEntrega(
      respuestaPost: () => Response,
      permisos: string[] = PERMISOS_ENTREGA,
      ordenInicial: unknown = ordenLista,
      historial: unknown[] = [],
    ) {
      const fetchMock = vi.fn<(url: string, init?: RequestInit) => Promise<Response>>((url, init) => {
        if (url.includes("/api/v1/me")) return Promise.resolve(json(me(permisos)));
        if (init?.method === "POST" && url.endsWith("/entrega")) return Promise.resolve(respuestaPost());
        if (url.includes("/historial")) return Promise.resolve(json({ items: historial }));
        if (url.endsWith("/fotos")) return Promise.resolve(json([]));
        return Promise.resolve(json(ordenInicial));
      });
      vi.stubGlobal("fetch", fetchMock);
      return fetchMock;
    }

    const postDeEntrega = (fetchMock: ReturnType<typeof stubEntrega>) =>
      fetchMock.mock.calls.find(([url, init]) => init?.method === "POST" && url.endsWith("/reparaciones/o1/entrega"));

    /** "Dispositivo entregado" abre el formulario de la entrega; devuelve la sección. */
    async function abrirEntrega() {
      fireEvent.click(await screen.findByRole("button", { name: "Dispositivo entregado" }));
      return within(screen.getByRole("region", { name: "Entrega" }));
    }

    it("sin el permiso no muestra el formulario aunque la orden esté lista para retirar", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubEntrega(() => json({}), ["reparaciones.ver"]);

      render(<OrdenDetalle id="o1" />);

      await screen.findByRole("heading", { name: "Orden 25" });
      expect(screen.queryByRole("region", { name: "Entrega" })).not.toBeInTheDocument();
      expect(screen.queryByRole("button", { name: "Entregar equipo" })).not.toBeInTheDocument();
    });

    it("con el permiso pero en un estado no entregable no muestra el formulario", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubEntrega(() => json({}), PERMISOS_ENTREGA, { ...ordenLista, estado: "aprobado" });

      render(<OrdenDetalle id="o1" />);

      await screen.findByRole("heading", { name: "Orden 25" });
      expect(screen.queryByRole("region", { name: "Entrega" })).not.toBeInTheDocument();
    });

    it("con presupuesto aprobado prellena el monto y no habilita el botón hasta elegir garantía y método", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubEntrega(() => json({}));

      render(<OrdenDetalle id="o1" />);

      const seccion = await abrirEntrega();
      expect(seccion.getByLabelText("Monto cobrado")).toHaveValue("17.500,5");
      expect(seccion.getByLabelText("Garantía")).toHaveValue("");
      expect(seccion.getByLabelText("Método de pago")).toHaveValue("");
      const boton = seccion.getByRole("button", { name: "Entregar equipo" });
      expect(boton).toBeDisabled();

      fireEvent.change(seccion.getByLabelText("Garantía"), { target: { value: "30_dias" } });
      expect(boton).toBeDisabled();
      fireEvent.change(seccion.getByLabelText("Método de pago"), { target: { value: "efectivo" } });
      expect(boton).toBeEnabled();

      fireEvent.change(seccion.getByLabelText("Monto cobrado"), { target: { value: "" } });
      expect(boton).toBeDisabled();
    });

    it("sin permiso de precios cobra el total aprobado, que se lee y no se cambia", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      const fetchMock = stubEntrega(() => json(ordenEntregada), SIN_PRECIOS);
      render(<OrdenDetalle id="o1" />);

      const seccion = await abrirEntrega();
      expect(seccion.getByRole("group", { name: "Monto cobrado" })).toHaveTextContent(
        `${montoEnPantalla(17500.5)}Es el total del presupuesto aprobado. El precio lo cambia Gestión.`,
      );
      expect(seccion.queryByRole("textbox")).not.toBeInTheDocument();
      fireEvent.change(seccion.getByLabelText("Garantía"), { target: { value: "30_dias" } });
      fireEvent.change(seccion.getByLabelText("Método de pago"), { target: { value: "efectivo" } });
      fireEvent.click(seccion.getByRole("button", { name: "Entregar equipo" }));
      await waitFor(() => expect(postDeEntrega(fetchMock)).toBeDefined());
      expect(JSON.parse(String(postDeEntrega(fetchMock)![1]!.body))).toMatchObject({ montoCobrado: 17500.5 });
    });

    it("sin permiso de precios y sin presupuesto aprobado el monto se escribe como siempre", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      const respuestas = [() => json({ title: "No.", codigo: "precio_no_permitido", precio: 20000 }, 403), () => json(ordenEntregada)];
      const fetchMock = stubEntrega(() => respuestas.shift()!(), SIN_PRECIOS, { ...ordenLista, presupuestoVigente: null });
      render(<OrdenDetalle id="o1" />);

      const seccion = await abrirEntrega();
      fireEvent.change(seccion.getByLabelText("Monto cobrado"), { target: { value: "5.000" } });
      fireEvent.change(seccion.getByLabelText("Garantía"), { target: { value: "30_dias" } });
      fireEvent.change(seccion.getByLabelText("Método de pago"), { target: { value: "efectivo" } });
      fireEvent.click(seccion.getByRole("button", { name: "Entregar equipo" }));
      // El servidor sabe de un presupuesto aprobado que la ficha no mostraba: dice cuánto es y lo deja escrito.
      expect(await seccion.findByRole("alert")).toHaveTextContent(`El precio que corresponde es ${montoEnPantalla(20000)}.`);
      expect(seccion.getByLabelText("Monto cobrado")).toHaveValue("20.000");
      expect(postDeEntrega(fetchMock)).toBeDefined();
    });

    it("envía la entrega y muestra la orden entregada con el resumen", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      const fetchMock = stubEntrega(() => json(ordenEntregada));

      render(<OrdenDetalle id="o1" />);

      const seccion = await abrirEntrega();
      fireEvent.change(seccion.getByLabelText("Garantía"), { target: { value: "30_dias" } });
      fireEvent.change(seccion.getByLabelText("Método de pago"), { target: { value: "transferencia_bancaria" } });
      fireEvent.click(seccion.getByRole("button", { name: "Entregar equipo" }));

      expect(await screen.findByText("Entregado", { selector: ".estado-chip" })).toBeInTheDocument();
      const post = postDeEntrega(fetchMock);
      expect(post).toBeDefined();
      expect(JSON.parse(String(post![1]!.body))).toEqual({
        garantiaCodigo: "30_dias",
        montoCobrado: 17500.5,
        metodoPago: "transferencia_bancaria",
      });
      const resumen = within(screen.getByRole("region", { name: "Entrega" }));
      expect(resumen.queryByRole("button", { name: "Entregar equipo" })).not.toBeInTheDocument();
      expect(resumen.getByText("30 días")).toBeInTheDocument();
      expect(resumen.getByText(`· vence el ${formatearFecha("2026-12-10")}`)).toBeInTheDocument();
      expect(resumen.getByText(montoEnPantalla(17500.5))).toBeInTheDocument();
      expect(resumen.getByText("Transferencia bancaria")).toBeInTheDocument();
      expect(screen.queryByRole("alert")).not.toBeInTheDocument();
    });

    it("cobrar otra cosa que el presupuesto aprobado pide confirmar mostrando la diferencia", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      const fetchMock = stubEntrega(() => json({ ...ordenEntregada, montoCobrado: 15000 }));

      render(<OrdenDetalle id="o1" />);

      const seccion = await abrirEntrega();
      fireEvent.change(seccion.getByLabelText("Garantía"), { target: { value: "30_dias" } });
      fireEvent.change(seccion.getByLabelText("Método de pago"), { target: { value: "efectivo" } });
      fireEvent.change(seccion.getByLabelText("Monto cobrado"), { target: { value: "15000" } });
      fireEvent.click(seccion.getByRole("button", { name: "Entregar equipo" }));

      expect(seccion.getByRole("alert")).toHaveTextContent(
        `El presupuesto aprobado es de ${montoEnPantalla(17500.5)} y vas a cobrar ${montoEnPantalla(15000)}.`,
      );
      expect(postDeEntrega(fetchMock)).toBeUndefined();

      fireEvent.click(seccion.getByRole("button", { name: `Sí, cobrar ${formatearMonto(15000)}` }));
      expect(await screen.findByText("Entregado", { selector: ".estado-chip" })).toBeInTheDocument();
      expect(JSON.parse(String(postDeEntrega(fetchMock)![1]!.body))).toMatchObject({ montoCobrado: 15000 });
    });

    it("acepta un monto de 0 con garantía y método", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      const fetchMock = stubEntrega(() => json({ ...ordenEntregada, montoCobrado: 0 }), PERMISOS_ENTREGA, {
        ...ordenLista,
        presupuestoVigente: null,
      });

      render(<OrdenDetalle id="o1" />);

      const seccion = await abrirEntrega();
      expect(seccion.getByLabelText("Monto cobrado")).toHaveValue("");
      fireEvent.change(seccion.getByLabelText("Garantía"), { target: { value: "sin_garantia" } });
      fireEvent.change(seccion.getByLabelText("Método de pago"), { target: { value: "efectivo" } });
      const boton = seccion.getByRole("button", { name: "Entregar equipo" });
      expect(boton).toBeDisabled();

      fireEvent.change(seccion.getByLabelText("Monto cobrado"), { target: { value: "0" } });
      expect(boton).toBeEnabled();
      fireEvent.click(boton);

      expect(await screen.findByText("Entregado", { selector: ".estado-chip" })).toBeInTheDocument();
      expect(JSON.parse(String(postDeEntrega(fetchMock)![1]!.body))).toEqual({
        garantiaCodigo: "sin_garantia",
        montoCobrado: 0,
        metodoPago: "efectivo",
      });
    });

    it("una devolución sin reparar se entrega sin garantía y sin cobro", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      const devuelta = { ...ordenLista, estado: "devolucion_sin_reparar", presupuestoVigente: null };
      const fetchMock = stubEntrega(
        () => json({ ...ordenEntregada, garantiaCodigo: "sin_garantia", garantiaDias: null, garantiaVenceEn: null, montoCobrado: null, metodoPago: null }),
        PERMISOS_ENTREGA,
        devuelta,
      );

      render(<OrdenDetalle id="o1" />);

      const seccion = await abrirEntrega();
      expect(seccion.queryByLabelText("Garantía")).not.toBeInTheDocument();
      expect(seccion.getByLabelText("Monto cobrado (opcional)")).toHaveValue("");
      const boton = seccion.getByRole("button", { name: "Entregar equipo" });
      expect(boton).toBeEnabled();
      fireEvent.click(boton);

      expect(await screen.findByText("Entregado", { selector: ".estado-chip" })).toBeInTheDocument();
      expect(JSON.parse(String(postDeEntrega(fetchMock)![1]!.body))).toEqual({
        garantiaCodigo: null,
        montoCobrado: null,
        metodoPago: null,
      });
    });

    it("en una devolución sin reparar con cobro pide el método de pago", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      const fetchMock = stubEntrega(() => json(ordenEntregada), PERMISOS_ENTREGA, {
        ...ordenLista,
        estado: "devolucion_sin_reparar",
        presupuestoVigente: null,
      });

      render(<OrdenDetalle id="o1" />);

      const seccion = await abrirEntrega();
      fireEvent.change(seccion.getByLabelText("Monto cobrado (opcional)"), { target: { value: "5000" } });
      const boton = seccion.getByRole("button", { name: "Entregar equipo" });
      expect(boton).toBeDisabled();
      fireEvent.change(seccion.getByLabelText("Método de pago"), { target: { value: "efectivo" } });
      expect(boton).toBeEnabled();
      fireEvent.click(boton);

      await screen.findByText("Entregado", { selector: ".estado-chip" });
      expect(JSON.parse(String(postDeEntrega(fetchMock)![1]!.body))).toEqual({
        garantiaCodigo: null,
        montoCobrado: 5000,
        metodoPago: "efectivo",
      });
    });

    it("muestra un mensaje de permiso si el rol no puede entregar", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubEntrega(() => json({ title: "Forbidden", status: 403 }, 403));

      render(<OrdenDetalle id="o1" />);

      const seccion = await abrirEntrega();
      fireEvent.change(seccion.getByLabelText("Garantía"), { target: { value: "15_dias" } });
      fireEvent.change(seccion.getByLabelText("Método de pago"), { target: { value: "efectivo" } });
      fireEvent.click(seccion.getByRole("button", { name: "Entregar equipo" }));

      expect(await screen.findByRole("alert")).toHaveTextContent("Tu rol no permite entregar equipos ni registrar cobros.");
      expect(screen.getByText("Listo para retirar", { selector: ".estado-chip" })).toBeInTheDocument();
      expect(screen.getByRole("button", { name: "Entregar equipo" })).toBeEnabled();
    });

    it.each([
      { status: 409, codigo: "fuera_de_estado_entregable", title: 'No se puede entregar una orden en estado "Aprobado".' },
      { status: 400, codigo: "entrega_invalida", title: "El monto cobrado no puede tener más de dos decimales." },
    ])("muestra tal cual el error $status que informa el backend", async (caso) => {
      mocks.getIdToken.mockResolvedValue("t");
      stubEntrega(() => json({ title: caso.title, codigo: caso.codigo, status: caso.status }, caso.status));

      render(<OrdenDetalle id="o1" />);

      const seccion = await abrirEntrega();
      fireEvent.change(seccion.getByLabelText("Garantía"), { target: { value: "15_dias" } });
      fireEvent.change(seccion.getByLabelText("Método de pago"), { target: { value: "efectivo" } });
      fireEvent.click(seccion.getByRole("button", { name: "Entregar equipo" }));

      expect(await screen.findByRole("alert")).toHaveTextContent(caso.title);
      expect(screen.getByRole("heading", { name: "Orden 25" })).toBeInTheDocument();
    });

    it("una orden ya entregada muestra el resumen aunque el rol no pueda entregar", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubEntrega(() => json({}), ["reparaciones.ver"], ordenEntregada);

      render(<OrdenDetalle id="o1" />);

      const seccion = within(await screen.findByRole("region", { name: "Entrega" }));
      expect(seccion.getByText("30 días")).toBeInTheDocument();
      expect(seccion.getByText(`· vence el ${formatearFecha("2026-12-10")}`)).toBeInTheDocument();
      expect(seccion.getByText(montoEnPantalla(17500.5))).toBeInTheDocument();
      expect(seccion.getByText("Transferencia bancaria")).toBeInTheDocument();
      expect(seccion.queryByRole("button", { name: "Entregar equipo" })).not.toBeInTheDocument();
      expect(seccion.queryByLabelText("Garantía")).not.toBeInTheDocument();
    });

    it("una orden entregada sin garantía no muestra vencimiento", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubEntrega(() => json({}), ["reparaciones.ver"], {
        ...ordenEntregada,
        garantiaCodigo: "sin_garantia",
        garantiaDias: null,
        garantiaVenceEn: null,
        montoCobrado: 0,
        metodoPago: "efectivo",
      });

      render(<OrdenDetalle id="o1" />);

      const seccion = within(await screen.findByRole("region", { name: "Entrega" }));
      expect(seccion.getByText("Sin garantía")).toBeInTheDocument();
      expect(seccion.queryByText(/vence el/)).not.toBeInTheDocument();
      expect(seccion.getByText(montoEnPantalla(0))).toBeInTheDocument();
      expect(seccion.getByText("Efectivo")).toBeInTheDocument();
    });

    it("el formulario de entrega se abre con Dispositivo entregado y Cancelar lo cierra sin mandar nada", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      const fetchMock = stubEntrega(() => json({}));

      render(<OrdenDetalle id="o1" />);

      expect(await screen.findByRole("button", { name: "Dispositivo entregado" })).toHaveAccessibleDescription(
        "El cliente retiró el equipo.",
      );
      expect(screen.queryByRole("region", { name: "Entrega" })).not.toBeInTheDocument();

      const seccion = await abrirEntrega();
      expect(screen.queryByRole("button", { name: "Dispositivo entregado" })).not.toBeInTheDocument();
      fireEvent.click(seccion.getByRole("button", { name: "Cancelar" }));

      expect(screen.queryByRole("region", { name: "Entrega" })).not.toBeInTheDocument();
      expect(screen.getByRole("button", { name: "Dispositivo entregado" })).toBeInTheDocument();
      expect(postDeEntrega(fetchMock)).toBeUndefined();
    });

    it("muestra en el historial el registro de la entrega con nombres legibles", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubEntrega(() => json({}), ["reparaciones.ver"], ordenEntregada, [
        {
          id: "r1",
          accion: "entrega_registrada",
          usuario: "Recepción 1",
          fecha: "2026-11-10T15:00:00Z",
          cambios: [
            { campo: "garantia", anterior: null, nuevo: "30 días" },
            { campo: "monto_cobrado", anterior: null, nuevo: "17500.50" },
            { campo: "metodo_pago", anterior: null, nuevo: "Transferencia bancaria" },
          ],
        },
      ]);

      render(<OrdenDetalle id="o1" />);

      const historial = within(await screen.findByRole("region", { name: "Historial de la orden" }));
      const texto = `Registró la entrega: Garantía: 30 días · Monto cobrado: ${formatearMonto(17500.5)} · Método de pago: Transferencia bancaria`;
      expect(historial.getByText((_, el) => el?.tagName === "SPAN" && el.textContent === texto)).toBeInTheDocument();
    });
  });

  it.each([
    { respuesta: "aprobado", texto: "Aprobó la versión 3 del presupuesto" },
    { respuesta: "rechazado", texto: "Rechazó la versión 3 del presupuesto" },
  ])("muestra en el historial la respuesta al presupuesto ($respuesta)", async (caso) => {
    mocks.getIdToken.mockResolvedValue("t");
    stubCambioDeEstado(() => json({}), { ...orden }, [
      {
        id: "r1",
        accion: "presupuesto_respondido",
        usuario: "Recepción 1",
        fecha: "2026-11-09T15:00:00Z",
        cambios: [
          { campo: "version_presupuesto", anterior: null, nuevo: "3" },
          { campo: "respuesta", anterior: null, nuevo: caso.respuesta },
        ],
      },
    ]);

    render(<OrdenDetalle id="o1" />);

    const historial = within(await screen.findByRole("region", { name: "Historial de la orden" }));
    expect(historial.getByText((_, el) => el?.tagName === "SPAN" && el.textContent === caso.texto)).toBeInTheDocument();
  });

  it("muestra en el historial una respuesta al presupuesto hecha por el cliente desde el portal (sin usuario)", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubCambioDeEstado(() => json({}), { ...orden }, [
      {
        id: "r1",
        accion: "presupuesto_respondido",
        usuario: null,
        fecha: "2026-11-09T15:00:00Z",
        cambios: [
          { campo: "version_presupuesto", anterior: null, nuevo: "3" },
          { campo: "respuesta", anterior: null, nuevo: "aprobado" },
          { campo: "canal", anterior: null, nuevo: "portal" },
        ],
      },
    ]);

    render(<OrdenDetalle id="o1" />);

    const historial = within(await screen.findByRole("region", { name: "Historial de la orden" }));
    expect(
      historial.getByText((_, el) => el?.tagName === "SPAN" && el.textContent === "Aprobó la versión 3 del presupuesto desde el portal"),
    ).toBeInTheDocument();
    expect(historial.getByText(/^por el cliente ·/)).toBeInTheDocument();
    expect(historial.queryByText(/null|undefined/)).not.toBeInTheDocument();
  });

  it("muestra en el historial la creación de una versión del presupuesto", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubCambioDeEstado(() => json({}), { ...orden }, [
      {
        id: "r1",
        accion: "presupuesto_creado",
        usuario: "Técnico 1",
        fecha: "2026-11-08T12:00:00Z",
        cambios: [
          { campo: "version_presupuesto", anterior: "1", nuevo: "2" },
          { campo: "total_presupuesto", anterior: "12000.00", nuevo: "17500.50" },
        ],
      },
    ]);

    render(<OrdenDetalle id="o1" />);

    const historial = within(await screen.findByRole("region", { name: "Historial de la orden" }));
    expect(
      historial.getByText(
        (_, el) => el?.tagName === "SPAN" && el.textContent === `Creó la versión 2 del presupuesto por ${formatearMonto(17500.5)}`,
      ),
    ).toBeInTheDocument();
  });

  it("muestra en el historial la eliminación de una versión del presupuesto", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubCambioDeEstado(() => json({}), { ...orden }, [
      {
        id: "r1",
        accion: "presupuesto_eliminado",
        usuario: "Técnico 1",
        fecha: "2026-11-09T12:00:00Z",
        cambios: [{ campo: "version_presupuesto", anterior: "2", nuevo: "1" }],
      },
    ]);

    render(<OrdenDetalle id="o1" />);

    const historial = within(await screen.findByRole("region", { name: "Historial de la orden" }));
    expect(
      historial.getByText((_, el) => el?.tagName === "SPAN" && el.textContent === "Eliminó la versión 2 del presupuesto"),
    ).toBeInTheDocument();
    expect(historial.getByText(/^por Técnico 1 ·/)).toBeInTheDocument();
  });

  it("muestra en el historial los cambios de estado con el nombre de cada estado", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubCambioDeEstado(() => json({}), { ...orden }, [
      {
        id: "r1",
        accion: "estado_cambiado",
        usuario: "Técnico 1",
        fecha: "2026-11-08T12:00:00Z",
        cambios: [{ campo: "estado", anterior: "recibido", nuevo: "en_diagnostico" }],
      },
    ]);

    render(<OrdenDetalle id="o1" />);

    const historial = within(await screen.findByRole("region", { name: "Historial de la orden" }));
    expect(
      historial.getByText((_, el) => el?.tagName === "SPAN" && el.textContent === "Cambió el estado de Recibido a En diagnóstico"),
    ).toBeInTheDocument();
  });

  it("muestra en el historial el envío del presupuesto y los estados nuevos y viejos con su nombre", async () => {
    mocks.getIdToken.mockResolvedValue("t");
    stubCambioDeEstado(() => json({}), orden, [
      {
        id: "r3",
        accion: "estado_cambiado",
        usuario: "Técnico 1",
        fecha: "2026-11-29T12:00:00Z",
        cambios: [{ campo: "estado", anterior: "diagnosticando", nuevo: "devolucion_sin_reparar" }],
      },
      {
        id: "r2",
        accion: "presupuesto_enviado",
        usuario: "Técnico 1",
        fecha: "2026-11-29T11:00:00Z",
        cambios: [{ campo: "version_presupuesto", anterior: null, nuevo: "2" }],
      },
      {
        id: "r1",
        accion: "estado_cambiado",
        usuario: "Técnico 1",
        fecha: "2026-11-20T12:00:00Z",
        cambios: [{ campo: "estado", anterior: "irreparable", nuevo: "presupuesto_rechazado" }],
      },
    ]);

    render(<OrdenDetalle id="o1" />);

    const historial = within(await screen.findByRole("region", { name: "Historial de la orden" }));
    const textoDe = (texto: string) => historial.getByText((_, el) => el?.tagName === "SPAN" && el.textContent === texto);
    expect(textoDe("Cambió el estado de Diagnosticando a Devolución sin reparar")).toBeInTheDocument();
    expect(textoDe("Envió al cliente la versión 2 del presupuesto")).toBeInTheDocument();
    expect(textoDe("Cambió el estado de Irreparable a Presupuesto rechazado")).toBeInTheDocument();
  });

  describe("quitar fotos", () => {
    const FOTOS = [
      { id: "f1", creadoEn: "2026-11-07T12:00:00Z" },
      { id: "f2", creadoEn: "2026-11-07T12:05:00Z" },
    ];

    /** Orden con dos fotos; el DELETE de una foto responde `respuestaDelete`. */
    function stubFotos(permisos: string[], ordenInicial: unknown, respuestaDelete: () => Response, historial: unknown[] = []) {
      const fetchMock = vi.fn<(url: string, init?: RequestInit) => Promise<Response>>((url, init) => {
        if (url.includes("/api/v1/me")) return Promise.resolve(json(me(permisos)));
        if (init?.method === "DELETE") return Promise.resolve(respuestaDelete());
        if (url.includes("/historial")) return Promise.resolve(json({ items: historial }));
        if (url.match(/\/fotos\/[^/]+$/)) return Promise.resolve(new Response("x", { headers: { "Content-Type": "image/jpeg" } }));
        if (url.endsWith("/fotos")) return Promise.resolve(json(FOTOS));
        return Promise.resolve(json(ordenInicial));
      });
      vi.stubGlobal("fetch", fetchMock);
      vi.spyOn(URL, "createObjectURL").mockReturnValue("blob:foto");
      vi.spyOn(URL, "revokeObjectURL").mockImplementation(() => {});
      return fetchMock;
    }

    it("con reparaciones.crear pide confirmación, llama al DELETE y la saca de la galería", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      const fetchMock = stubFotos(["reparaciones.ver", "reparaciones.crear"], orden, () => new Response(null, { status: 204 }), [
        { id: "h1", accion: "foto_eliminada", usuarioId: "u1", usuario: "Laura", fecha: "2026-11-07T13:00:00Z", cambios: [] },
      ]);
      render(<OrdenDetalle id="o1" />);
      const seccion = await screen.findByRole("region", { name: "Fotos del equipo" });

      fireEvent.click(await within(seccion).findByRole("button", { name: "Quitar la foto 2" }));
      expect(fetchMock.mock.calls.some(([, init]) => init?.method === "DELETE")).toBe(false);
      fireEvent.click(within(seccion).getByRole("button", { name: "Sí, quitar" }));

      await waitFor(() =>
        expect(fetchMock.mock.calls.some(([url, init]) => init?.method === "DELETE" && url.endsWith("/reparaciones/o1/fotos/f2"))).toBe(true),
      );
      await waitFor(() => expect(within(seccion).getAllByRole("img", { name: "Foto del equipo" })).toHaveLength(1));
      expect(within(seccion).queryByRole("button", { name: "Quitar la foto 2" })).not.toBeInTheDocument();
      const historial = screen.getByRole("region", { name: "Historial de la orden" });
      expect(within(historial).getByText("Quitó una foto")).toBeInTheDocument();
    });

    it("decir que no deja la foto como estaba", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      const fetchMock = stubFotos(["reparaciones.ver", "reparaciones.crear"], orden, () => new Response(null, { status: 204 }));
      render(<OrdenDetalle id="o1" />);
      const seccion = await screen.findByRole("region", { name: "Fotos del equipo" });

      fireEvent.click(await within(seccion).findByRole("button", { name: "Quitar la foto 1" }));
      fireEvent.click(within(seccion).getByRole("button", { name: "No" }));

      expect(within(seccion).getByRole("button", { name: "Quitar la foto 1" })).toBeInTheDocument();
      expect(fetchMock.mock.calls.some(([, init]) => init?.method === "DELETE")).toBe(false);
    });

    it("sin reparaciones.crear no ofrece quitar fotos", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubFotos(["reparaciones.ver"], orden, () => new Response(null, { status: 204 }));
      render(<OrdenDetalle id="o1" />);

      const seccion = await screen.findByRole("region", { name: "Fotos del equipo" });
      await waitFor(() => expect(within(seccion).getAllByRole("img", { name: "Foto del equipo" })).toHaveLength(2));
      expect(within(seccion).queryByRole("button", { name: /Quitar/ })).not.toBeInTheDocument();
    });

    it.each(["entregado", "cancelado"])("con la orden %s no ofrece quitar fotos", async (estadoFinal) => {
      mocks.getIdToken.mockResolvedValue("t");
      stubFotos(["reparaciones.ver", "reparaciones.crear"], { ...orden, estado: estadoFinal }, () =>
        new Response(null, { status: 204 }),
      );
      render(<OrdenDetalle id="o1" />);

      const seccion = await screen.findByRole("region", { name: "Fotos del equipo" });
      await waitFor(() => expect(within(seccion).getAllByRole("img", { name: "Foto del equipo" })).toHaveLength(2));
      expect(within(seccion).queryByRole("button", { name: /Quitar/ })).not.toBeInTheDocument();
    });

    it("si el backend no la deja quitar muestra su mensaje y la foto sigue", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubFotos(["reparaciones.ver", "reparaciones.crear"], orden, () =>
        json({ title: "La orden ya está entregada o cancelada: sus fotos no se pueden quitar.", codigo: "fotos_no_editables" }, 409),
      );
      render(<OrdenDetalle id="o1" />);
      const seccion = await screen.findByRole("region", { name: "Fotos del equipo" });

      fireEvent.click(await within(seccion).findByRole("button", { name: "Quitar la foto 1" }));
      fireEvent.click(within(seccion).getByRole("button", { name: "Sí, quitar" }));

      expect(await within(seccion).findByRole("alert")).toHaveTextContent(
        "La orden ya está entregada o cancelada: sus fotos no se pueden quitar.",
      );
      expect(within(seccion).getAllByRole("img", { name: "Foto del equipo" })).toHaveLength(2);
    });
  });

  describe("pedido web (S23.4)", () => {
    const solicitudWeb = {
      nombre: "Ana",
      apellido: "Pérez",
      telefono: "3498 111111",
      marca: "Apple",
      modelo: "iPhone 13 Pro",
      creadaEn: "2026-11-30T15:00:00Z",
    };

    it("muestra el recuadro con lo que informó la persona y la etiqueta Pedido web", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubApi(["reparaciones.ver"], { ...orden, solicitudWeb });

      render(<OrdenDetalle id="o1" />);

      const seccion = await screen.findByRole("region", { name: "Datos del pedido web" });
      expect(within(seccion).getByRole("heading", { name: "Datos del pedido web" })).toBeInTheDocument();
      expect(within(seccion).getByText("3498 111111")).toBeInTheDocument();
      expect(within(seccion).getByText("Apple iPhone 13 Pro")).toBeInTheDocument();
      expect(within(seccion).getByText("30 de noviembre de 2026")).toBeInTheDocument();
      expect(screen.getByText("Pedido web")).toBeInTheDocument();
      expect(seccion).not.toHaveTextContent("El nombre informado no coincide");
    });

    it("avisa cuando el nombre informado difiere del cliente registrado (sin importar tildes)", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubApi(["reparaciones.ver"], { ...orden, solicitudWeb: { ...solicitudWeb, nombre: "Ana Maria" } });

      render(<OrdenDetalle id="o1" />);

      const seccion = await screen.findByRole("region", { name: "Datos del pedido web" });
      expect(within(seccion).getByRole("alert")).toHaveTextContent(
        "El nombre informado no coincide con el cliente registrado con ese teléfono. Verificalo al recibir el equipo.",
      );
    });
  });

  describe("plazo de retiro (S23.5)", () => {
    const plazo = { plazoRetiroDesde: "2026-10-31T15:00:00Z", plazoRetiroHasta: "2026-11-30T15:00:00Z" };

    it("en listo para retirar muestra la fecha de vencimiento mientras el plazo está vigente", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubApi(["reparaciones.ver"], { ...orden, estado: "listo_para_retirar", ...plazo, plazoVencido: false });

      render(<OrdenDetalle id="o1" />);

      expect(await screen.findByText("Retirar antes del 30 de noviembre de 2026")).toBeInTheDocument();
      expect(screen.queryByText(/Plazo vencido el/)).not.toBeInTheDocument();
    });

    it("en devolución sin reparar destaca el plazo vencido", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubApi(["reparaciones.ver"], { ...orden, estado: "devolucion_sin_reparar", ...plazo, plazoVencido: true });

      render(<OrdenDetalle id="o1" />);

      const aviso = await screen.findByRole("alert");
      expect(aviso).toHaveTextContent("Plazo vencido el 30 de noviembre de 2026");
      expect(aviso).toHaveClass("aviso-destacado");
    });

    it("no muestra el aviso fuera de los estados de retiro", async () => {
      mocks.getIdToken.mockResolvedValue("t");
      stubApi(["reparaciones.ver"], { ...orden, ...plazo, plazoVencido: false });

      render(<OrdenDetalle id="o1" />);

      await screen.findByRole("heading", { name: "Orden 25" });
      expect(screen.queryByText(/Retirar antes del|Plazo vencido el/)).not.toBeInTheDocument();
    });
  });
});
