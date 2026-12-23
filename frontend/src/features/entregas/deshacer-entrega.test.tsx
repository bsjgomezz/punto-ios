import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import type { ReactElement } from "react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  return { getIdToken, user: { email: "a@b.com", getIdToken } };
});

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: vi.fn(), push: vi.fn() }),
  useSearchParams: () => new URLSearchParams(),
}));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user, signOut: vi.fn() }) }));

import type { Celular } from "@/features/celulares/api";
import { CelularDetalle } from "@/features/celulares/celular-detalle";
import type { Venta } from "@/features/celulares/reservas-api";
import type { PedidoPanel } from "@/features/pedidos/api";
import { PedidoDetalle } from "@/features/pedidos/pedido-detalle";
import { OrdenDetalle } from "@/features/reparaciones/orden-detalle";
import { MENSAJE_EN_DUDA } from "@/lib/envio-unico";

const VER = ["reparaciones.ver", "pedidos.ver", "celulares.ver"];
const DESHACE = [...VER, "entregas.anular"];
/** Con microsegundos: tiene que volver tal cual, sin pasar por `Date`. */
const ENTREGADO_EN = "2026-12-20T15:30:12.345678+00:00";
const MOTIVO = "Se entregó otro equipo por error";

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });
const problema = (codigo: string, extras: object = {}, status = 409) => json({ title: `Título de ${codigo}.`, codigo, ...extras }, status);

const orden = {
  id: "x1",
  numero: 25,
  estado: "entregado",
  cliente: { id: "c1", nombre: "Ana", apellido: "Pérez", telefono: "3498 111111" },
  equipo: { id: "d1", clienteId: "c1", marca: "Apple", modelo: "iPhone 13", almacenamiento: null, color: null, imeiSerieEnmascarado: null, observaciones: null, creadoEn: "2026-11-07T12:00:00Z" },
  problemaInformado: "No carga",
  tiposReparacion: ["conector_carga"],
  otroTipoDescripcion: null,
  tecnico: null,
  fechaEstimadaEntrega: null,
  desbloqueoTipo: null,
  creadoPor: "Recepción 1",
  creadoEn: "2026-11-07T12:00:00Z",
  garantiaCodigo: "30_dias" as string | null,
  garantiaDias: 30,
  garantiaVenceEn: "2027-01-19",
  montoCobrado: 45000 as number | null,
  metodoPago: "efectivo" as string | null,
  entregadoEn: ENTREGADO_EN as string | null,
};
const ordenDeshecha = { ...orden, estado: "listo_para_retirar", garantiaCodigo: null, garantiaVenceEn: null, montoCobrado: null, metodoPago: null, entregadoEn: null };

const pedido: PedidoPanel = {
  id: "x1",
  numero: "PED-000012",
  estado: "entregado",
  entrega: "retiro",
  total: 65000,
  cantidadDeUnidades: 1,
  creadoEn: "2026-12-05T12:00:00Z",
  venceEn: "2026-12-07T12:00:00Z",
  direccion: null,
  nota: null,
  items: [{ varianteId: "v1", productoId: "p1", productoNombre: "Funda", varianteNombre: "Lila", precioUnitario: 65000, cantidad: 1, subtotal: 65000 }],
  preparadoEn: "2026-12-06T12:00:00Z",
  entregadoEn: ENTREGADO_EN,
  canceladoEn: null,
  canceladoPor: null,
  motivoCancelacion: null,
  cliente: { cuentaClienteId: "c1", clienteId: null, nombre: "Ana Pérez", telefono: "3498 123456", localidad: null, provincia: null, email: null },
  formaDePago: "transferencia",
  estadoDePago: "pagado",
  medioDePago: "transferencia",
  pagadoEn: "2026-12-05T14:00:00Z",
  devueltoEn: null,
  comprobantes: [],
  celulares: [],
};

const venta: Venta = {
  id: "v1",
  cliente: { id: "c1", nombre: "Ana Pérez", telefono: "3498 123456" } as Venta["cliente"],
  precioFinal: 880000,
  senaAplicada: 0,
  saldo: 880000,
  metodoPagoSaldo: "efectivo",
  garantia: "30_dias",
  garantiaVenceEn: null,
  vendidaEn: ENTREGADO_EN,
  pedido: null,
  ventaMostradorId: null,
};
const celular = (v: Partial<Venta> | null = {}, mas: Partial<Celular> = {}): Celular => ({
  id: "x1",
  marca: "Apple",
  modelo: "iPhone 13",
  almacenamiento: "128 GB",
  color: "Azul",
  estadoFisico: "muy_bueno",
  saludBateria: 87,
  imeiEnmascarado: "•••7518",
  defectos: null,
  accesorios: [],
  otrosAccesorios: null,
  precioVenta: 900000,
  estado: "vendido",
  estadosDisponibles: [],
  editable: false,
  fotos: [],
  creadoEn: "2026-11-29T12:00:00Z",
  costos: null,
  venta: v && { ...venta, ...v },
  ...mas,
});

type Respuesta = Response | Promise<Response>;

/** `ficha()`: lo que responde el GET en cada momento; `alDeshacer(n)`: lo que responde el intento n. */
function abrir(pantalla: ReactElement, ficha: () => unknown, alDeshacer: (n: number) => Respuesta, permisos = DESHACE, historial: unknown[] = []) {
  const envios: { ruta: string; cuerpo: Record<string, unknown> }[] = [];
  let lecturas = 0;
  vi.stubGlobal(
    "fetch",
    vi.fn(async (url: string, init?: RequestInit) => {
      if (url.includes("/api/v1/me")) {
        return json({ uid: "u", email: "a@b.com", emailVerificado: true, nombre: null, usuarioId: "id", rol: "Administrador", permisos });
      }
      if (url.endsWith("/deshacer")) {
        envios.push({ ruta: url.slice(url.indexOf("/api/v1")), cuerpo: JSON.parse(String(init!.body)) });
        return alDeshacer(envios.length);
      }
      if (url.includes("/historial")) return json({ items: historial, page: 1, pageSize: 50, totalCount: historial.length, totalPages: 1 });
      if (url.endsWith("/fotos")) return json([]);
      if (url.endsWith("/x1")) lecturas++;
      return json(ficha());
    }),
  );
  render(pantalla);
  return { envios, lecturas: () => lecturas };
}

const ORDEN = <OrdenDetalle id="x1" />;
const PEDIDO = <PedidoDetalle id="x1" />;
const CELULAR = <CelularDetalle id="x1" />;

async function abrirDialogo(que: "entrega" | "venta" = "entrega") {
  fireEvent.click(await screen.findByRole("button", { name: `Deshacer ${que}` }));
  return screen.getByRole("dialog", { name: `¿Deshacer la ${que}?` });
}

async function deshacer(que: "entrega" | "venta" = "entrega", motivo = MOTIVO) {
  const dialogo = await abrirDialogo(que);
  fireEvent.change(within(dialogo).getByLabelText("Motivo"), { target: { value: motivo } });
  fireEvent.click(within(dialogo).getByRole("button", { name: `Sí, deshacer la ${que}` }));
  return dialogo;
}

const lineas = (dialogo: HTMLElement) =>
  within(dialogo)
    .getAllByRole("listitem")
    .map((li) => li.textContent!.replace(/\s/g, " "));

beforeEach(() => mocks.getIdToken.mockResolvedValue("t"));
afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

describe("Deshacer la entrega de una reparación", () => {
  it("dice qué va a pasar, manda el motivo y lo que se veía, y muestra cómo quedó", async () => {
    let ficha: unknown = orden;
    const { envios } = abrir(ORDEN, () => ficha, () => {
      ficha = ordenDeshecha;
      return json(ordenDeshecha);
    });
    const dialogo = await abrirDialogo();
    expect(within(dialogo).getByLabelText("Motivo")).toHaveFocus();
    expect(lineas(dialogo)).toEqual([
      "Los $ 45.000,00 que cobraste (Efectivo) salen de la cuenta, con la fecha de hoy.",
      'La orden vuelve a "Listo para retirar", con 30 días nuevos para retirar el equipo.',
      "La garantía queda anulada.",
      "Los repuestos usados no vuelven al stock, y al cliente no se le avisa.",
    ]);
    fireEvent.click(within(dialogo).getByRole("button", { name: "Volver" }));
    expect(screen.getByRole("button", { name: "Deshacer entrega" })).toHaveFocus();

    await deshacer("entrega", `  ${MOTIVO} `);
    const aviso = await screen.findByText('Entrega deshecha: la orden quedó en "Listo para retirar".');
    expect(aviso).toHaveAttribute("role", "status");
    await waitFor(() => expect(aviso).toHaveFocus());
    expect(envios).toEqual([
      { ruta: "/api/v1/reparaciones/x1/entrega/deshacer", cuerpo: { motivo: MOTIVO, visto: ENTREGADO_EN, operacionId: expect.any(String) } },
    ]);
    expect(screen.queryByRole("button", { name: "Deshacer entrega" })).not.toBeInTheDocument();
    expect(screen.queryByRole("region", { name: "Entrega" })).not.toBeInTheDocument();
  });

  it("una devolución sin cobro ni garantía lo dice distinto", async () => {
    abrir(ORDEN, () => ({ ...orden, garantiaCodigo: null, garantiaVenceEn: null, montoCobrado: null, metodoPago: null }), () => json(orden));
    const texto = lineas(await abrirDialogo()).join(" ");
    expect(texto).toContain("No se había cobrado nada: la plata no cambia.");
    expect(texto).toContain('La orden vuelve a "Devolución sin reparar"');
    expect(texto).not.toContain("garantía");
  });

  it("el motivo es obligatorio, de 5 a 300: sin él no manda nada", async () => {
    const { envios } = abrir(ORDEN, () => orden, () => json(ordenDeshecha));
    const dialogo = await deshacer("entrega", "  no ");
    expect(within(dialogo).getByRole("alert")).toHaveTextContent("Escribí el motivo (entre 5 y 300 caracteres).");
    expect(within(dialogo).getByLabelText("Motivo")).toHaveAttribute("aria-invalid", "true");
    expect(within(dialogo).getByLabelText("Motivo")).toHaveAttribute("maxlength", "300");
    expect(envios).toEqual([]);
  });

  it("si se corta la red el diálogo queda abierto y el reintento lleva el mismo id", async () => {
    const { envios } = abrir(ORDEN, () => orden, (n) => (n === 1 ? Promise.reject(new TypeError("Failed to fetch")) : json(ordenDeshecha)));
    const dialogo = await deshacer();
    expect(await within(dialogo).findByRole("alert")).toHaveTextContent(MENSAJE_EN_DUDA);
    expect(within(dialogo).getByLabelText("Motivo")).toHaveValue(MOTIVO);
    fireEvent.click(within(dialogo).getByRole("button", { name: "Sí, deshacer la entrega" }));
    await screen.findByText(/^Entrega deshecha/);
    expect(envios).toHaveLength(2);
    expect(envios[1].cuerpo).toEqual(envios[0].cuerpo);
  });

  it("si otra persona ya la deshizo, lo dice aunque la ficha cambie", async () => {
    let ficha: unknown = orden;
    abrir(ORDEN, () => ficha, () => {
      ficha = ordenDeshecha;
      return problema("no_esta_entregado");
    });
    await deshacer();
    expect(await screen.findByText(/Ya no figura entregado/)).toHaveAttribute("role", "alert");
    await waitFor(() => expect(screen.queryByRole("region", { name: "Entrega" })).not.toBeInTheDocument());
    expect(screen.getByText(/Ya no figura entregado/)).toBeInTheDocument();
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
  });

  it("si es otra entrega, no deshace nada y vuelve a leer la ficha", async () => {
    let ficha: unknown = orden;
    const { envios, lecturas } = abrir(ORDEN, () => ficha, () => {
      ficha = { ...orden, entregadoEn: "2026-12-21T10:00:00Z" };
      return problema("entrega_cambio");
    });
    await deshacer();
    expect(await screen.findByRole("alert")).toHaveTextContent("no se deshizo nada");
    await waitFor(() => expect(lecturas()).toBe(2));
    // La próxima vez manda lo que se ve ahora.
    await waitFor(() => expect(screen.getByRole("region", { name: "Entrega" })).toHaveTextContent("21 dic 2026"));
    await deshacer();
    await waitFor(() => expect(envios).toHaveLength(2));
    expect(envios[1].cuerpo.visto).toBe("2026-12-21T10:00:00Z");
    expect(envios[1].cuerpo.operacionId).not.toBe(envios[0].cuerpo.operacionId);
  });

  it("un 403 se explica en el diálogo", async () => {
    abrir(ORDEN, () => orden, () => json({}, 403));
    const dialogo = await deshacer();
    expect(await within(dialogo).findByRole("alert")).toHaveTextContent("Tu rol no permite deshacer entregas ni ventas ya cobradas.");
  });

  it("sin entregas.anular (o con un servidor anterior, que no lo manda) no se ofrece", async () => {
    abrir(ORDEN, () => orden, () => json(ordenDeshecha), VER);
    await screen.findByRole("region", { name: "Entrega" });
    expect(screen.queryByRole("button", { name: "Deshacer entrega" })).not.toBeInTheDocument();
    expect(screen.getByText(/Entregado es un estado final/)).toBeInTheDocument();
  });

  it("sin entregar no se ofrece", async () => {
    abrir(ORDEN, () => ordenDeshecha, () => json(ordenDeshecha));
    await screen.findByRole("heading", { name: "Orden 25" });
    await screen.findByRole("region", { name: "Estado de la orden" });
    expect(screen.queryByRole("button", { name: "Deshacer entrega" })).not.toBeInTheDocument();
  });

  it("queda en el historial con el motivo, lo que volvió y cómo quedó", async () => {
    abrir(ORDEN, () => ordenDeshecha, () => json({}), DESHACE, [
      {
        id: "h1",
        accion: "entrega_deshecha",
        usuario: "Franco",
        fecha: "2026-12-21T12:00:00Z",
        cambios: [
          { campo: "estado", anterior: "entregado", nuevo: "listo_para_retirar" },
          { campo: "motivo", anterior: null, nuevo: MOTIVO },
          { campo: "monto_devuelto", anterior: null, nuevo: "45000.00" },
        ],
      },
    ]);
    const fila = (await screen.findByText(/Deshizo la entrega/)).closest("li")!;
    expect(fila.textContent!.replace(/\s/g, " ")).toContain(
      `Deshizo la entrega: Quedó en: Listo para retirar · Motivo: ${MOTIVO} · Monto devuelto: $ 45.000,00`,
    );
  });
});

describe("Deshacer la entrega de un pedido", () => {
  const preparado: PedidoPanel = { ...pedido, estado: "preparado", entregadoEn: null };

  it("vuelve a preparado; un pago confirmado antes sigue confirmado", async () => {
    const { envios } = abrir(PEDIDO, () => pedido, () => json(preparado));
    const dialogo = await abrirDialogo();
    expect(lineas(dialogo)).toEqual([
      "Lo que cobraste al entregar sale de la cuenta, con la fecha de hoy. El pago, que ya estaba confirmado, sigue confirmado.",
      'El pedido vuelve a "Preparado", con todo apartado otra vez.',
      "Al cliente no se le avisa.",
    ]);
    fireEvent.change(within(dialogo).getByLabelText("Motivo"), { target: { value: MOTIVO } });
    fireEvent.click(within(dialogo).getByRole("button", { name: "Sí, deshacer la entrega" }));
    await waitFor(() => expect(screen.getByText(/^Entrega deshecha: el pedido quedó preparado/)).toHaveFocus());
    expect(envios[0]).toEqual({
      ruta: "/api/v1/pedidos/x1/entrega/deshacer",
      cuerpo: { motivo: MOTIVO, visto: ENTREGADO_EN, operacionId: expect.any(String) },
    });
    expect(screen.queryByText("Entregado")).not.toBeInTheDocument();
  });

  it("si se pagó al entregar no promete nada del pago", async () => {
    abrir(PEDIDO, () => ({ ...pedido, pagadoEn: ENTREGADO_EN, medioDePago: "efectivo" }), () => json(preparado));
    expect(lineas(await abrirDialogo())[0]).toBe("Lo que cobraste al entregar sale de la cuenta, con la fecha de hoy.");
  });

  it.each([
    { codigo: "celular_recomprado", extras: { celulares: [{ celularId: "c9", nombre: "iPhone 13 128 GB" }] }, texto: /tiene otra ficha \(iPhone 13 128 GB\)/ },
    { codigo: "celular_no_vendido", extras: { celulares: [{ celularId: "c9", nombre: "iPhone 13 128 GB" }] }, texto: /ya no figura vendido por este pedido: iPhone 13 128 GB/ },
    { codigo: "stock_maximo", extras: { varianteId: "v1" }, texto: /Título de stock_maximo\. No cambió nada\./ },
    { codigo: "operacion_repetida", extras: {}, texto: /Ya había quedado deshecho/ },
  ])("un 409 $codigo se explica, cierra el diálogo y vuelve a leer", async ({ codigo, extras, texto }) => {
    const { lecturas } = abrir(PEDIDO, () => pedido, () => problema(codigo, extras));
    await deshacer();
    expect(await screen.findByText(texto)).toBeInTheDocument();
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    await waitFor(() => expect(lecturas()).toBe(2));
  });
});

describe("Deshacer la venta de un celular", () => {
  it("sin reserva queda oculto, para volver a publicar", async () => {
    let ficha = celular();
    const { envios } = abrir(CELULAR, () => ficha, () => {
      ficha = celular(null, { estado: "oculto", ventaCaida: true });
      return json(ficha);
    });
    const dialogo = await abrirDialogo("venta");
    expect(lineas(dialogo)).toEqual([
      "Los $ 880.000,00 que cobraste (Efectivo) salen de la cuenta, con la fecha de hoy.",
      "El celular queda oculto, fuera de la tienda, hasta que lo vuelvas a publicar.",
      "La garantía queda anulada.",
      "Al cliente no se le avisa.",
    ]);
    fireEvent.change(within(dialogo).getByLabelText("Motivo"), { target: { value: MOTIVO } });
    fireEvent.click(within(dialogo).getByRole("button", { name: "Sí, deshacer la venta" }));
    await waitFor(() => expect(screen.getByText("Venta deshecha: el celular quedó oculto, para volver a publicarlo.")).toHaveFocus());
    expect(envios[0]).toEqual({
      ruta: "/api/v1/celulares/x1/venta/deshacer",
      cuerpo: { motivo: MOTIVO, visto: ENTREGADO_EN, operacionId: expect.any(String) },
    });
  });

  it("con reserva vuelve a quedar reservado con su seña", async () => {
    abrir(CELULAR, () => celular({ senaAplicada: 200000, saldo: 0, metodoPagoSaldo: null, garantia: "sin_garantia" }), () => json(celular(null, { estado: "reservado" })));
    expect(lineas(await abrirDialogo("venta"))).toEqual([
      "Al vender no se había cobrado saldo: la plata no cambia.",
      "El celular vuelve a quedar reservado para Ana Pérez, con su seña de $ 200.000,00.",
      "Al cliente no se le avisa.",
    ]);
    fireEvent.click(screen.getByRole("button", { name: "Volver" }));
    await deshacer("venta");
    expect(await screen.findByText("Venta deshecha: el celular quedó reservado otra vez, con su seña.")).toBeInTheDocument();
  });

  it.each([
    { donde: "un pedido", v: { pedido: { id: "p1", numero: "PED-000012" } } },
    { donde: "el mostrador", v: { ventaMostradorId: "m1" } },
  ])("la de $donde no se deshace desde acá", async ({ v }) => {
    abrir(CELULAR, () => celular(v), () => json(celular()));
    await screen.findByLabelText("Venta");
    expect(screen.queryByRole("button", { name: "Deshacer venta" })).not.toBeInTheDocument();
  });

  it.each([
    {
      codigo: "venta_de_pedido",
      extras: { pedidoId: "p1", pedidoNumero: "PED-000012" },
      texto: /Se vendió con un pedido de la tienda/,
      enlace: { nombre: "Ir al pedido PED-000012", href: "/pedidos/p1" },
    },
    {
      codigo: "venta_de_mostrador",
      extras: { ventaMostradorId: "m1" },
      texto: /Se vendió en el mostrador/,
      enlace: { nombre: "Ir a la venta", href: "/mostrador?venta=m1" },
    },
    { codigo: "sin_venta", extras: {}, texto: /ya no figura vendido/, enlace: null },
  ])("un 409 $codigo se explica y, si es de otro lugar, lleva ahí", async ({ codigo, extras, texto, enlace }) => {
    const { lecturas } = abrir(CELULAR, () => celular(), () => problema(codigo, extras));
    await deshacer("venta");
    const aviso = await screen.findByText(texto);
    expect(aviso).toHaveAttribute("role", "alert");
    if (enlace) expect(within(aviso).getByRole("link", { name: enlace.nombre })).toHaveAttribute("href", enlace.href);
    else expect(within(aviso).queryByRole("link")).not.toBeInTheDocument();
    await waitFor(() => expect(lecturas()).toBe(2));
  });

  it("el historial de la venta anulada dice el motivo y lo que volvió, sin los datos internos", async () => {
    abrir(CELULAR, () => celular(null, { estado: "oculto" }), () => json({}), DESHACE, [
      {
        id: "h1",
        accion: "venta_anulada",
        usuario: "Franco",
        fecha: "2026-12-21T12:00:00Z",
        cambios: [
          { campo: "venta", anterior: null, nuevo: "0193-interno" },
          { campo: "motivo", anterior: null, nuevo: MOTIVO },
          { campo: "monto_devuelto", anterior: null, nuevo: "880000.00" },
        ],
      },
    ]);
    const fila = (await screen.findByText("Venta anulada")).closest("li")!;
    expect(fila.textContent!.replace(/\s/g, " ")).toContain(`Motivo: ${MOTIVO}Monto devuelto: $ 880.000,00`);
    expect(fila).not.toHaveTextContent("0193-interno");
  });
});
