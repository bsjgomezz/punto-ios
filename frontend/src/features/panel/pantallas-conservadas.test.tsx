import { cleanup, fireEvent, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { renderConservada } from "@/lib/pantalla-conservada.test-utils";

/*
 * Next conserva las pantallas escondidas (cacheComponents): al volver con Atrás después de guardar, el formulario no puede
 * seguir abierto ni trabado, porque otro toque crea un duplicado.
 */
const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  return { getIdToken, push: vi.fn(), ruta: "/", user: { uid: "u", email: "a@b.com", getIdToken } };
});
vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: vi.fn(), push: mocks.push }),
  usePathname: () => mocks.ruta,
  useSearchParams: () => new URLSearchParams(),
}));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user, signOut: vi.fn() }) }));

import { AccesoriosPage } from "@/features/accesorios/accesorios-page";
import { CelularesPage } from "@/features/celulares/celulares-page";
import { ClientesPage } from "@/features/clientes/clientes-page";
import { NuevaCompraPage } from "@/features/compras/nueva-compra-page";
import { OrdenesCliente } from "@/features/reparaciones/ordenes-cliente";
import { ReparacionesPage } from "@/features/reparaciones/reparaciones-page";

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });
const pagina = (items: unknown[]) => ({ items, page: 1, pageSize: 20, totalCount: items.length, totalPages: 1 });

const PERMISOS = [
  "compras.gestionar",
  "repuestos.ver_costos",
  "reparaciones.ver",
  "reparaciones.crear",
  "accesorios.gestionar",
  "celulares.gestionar",
  "clientes.crear",
  "clientes.editar",
];

const ANA = { id: "c1", nombre: "Ana", apellido: "Pérez", telefono: "3498 111111", email: null };
const EQUIPO = { id: "d1", clienteId: "c1", marca: "Apple", modelo: "iPhone 13", almacenamiento: null, color: null, imeiSerieEnmascarado: null, observaciones: null };
const CUENTA_WEB = { id: "w1", email: "ana@mail.com", nombre: "Ana", apellido: "Pérez", telefono: "3498111111", localidad: null, creadaEn: "2026-12-01T12:00:00Z" };
const PANTALLA = {
  id: "r1", tipo: "repuesto", tipoNombre: "Repuesto", nombre: "Pantalla iPhone 13", marca: null, descripcion: null, modelosCompatibles: [],
  estado: "publicado", fotos: [], creadoEn: "2026-12-01T12:00:00Z",
  variantes: [{ id: "v1", nombre: "Incell", sku: "REP-1", precio: 1, costo: 10000, stockActual: 4, stockReservado: 0, disponible: 4, stockMinimo: 0, activa: true, stockBajo: false }],
};

let creados: string[];

beforeEach(() => {
  creados = [];
  mocks.getIdToken.mockResolvedValue("t");
  vi.stubGlobal(
    "fetch",
    vi.fn(async (direccion: string, init?: RequestInit) => {
      const ruta = new URL(direccion, "http://x").pathname;
      if (init?.method === "POST") {
        creados.push(ruta);
        return json({ id: "nuevo", items: [], ...(ruta.endsWith("/clientes") ? ANA : {}) }, 201);
      }
      if (ruta.endsWith("/me")) {
        return json({ uid: "u", email: "a@b.com", emailVerificado: true, nombre: null, usuarioId: "id", rol: "Gestión", permisos: PERMISOS });
      }
      if (ruta.endsWith("/proveedores/listado")) {
        return json(pagina([{ id: "prov1", nombre: "Repuestos Rosario", telefono: null, nota: null, activo: true }]));
      }
      if (ruta.endsWith("/repuestos/r1")) return json(PANTALLA);
      if (ruta.endsWith("/repuestos")) return json(pagina([{ id: "r1", tipo: "repuesto", nombre: PANTALLA.nombre }]));
      if (ruta.endsWith("/clientes/cuentas-web/w1") || ruta.endsWith("/cuentas-web/w1")) return json(CUENTA_WEB);
      if (ruta.endsWith("/cuentas-web")) return json(pagina([CUENTA_WEB]));
      if (ruta.endsWith("/clientes")) return json(pagina([ANA]));
      if (ruta.endsWith("/dispositivos")) return json([EQUIPO]);
      if (ruta.endsWith("/tecnicos")) return json([]);
      if (ruta.endsWith("/no-leidas")) return json({ cantidad: 0 });
      return json(pagina([]));
    }),
  );
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.clearAllMocks();
});

const boton = (nombre: string | RegExp) => screen.findByRole("button", { name: nombre });
const escribir = (etiqueta: string | RegExp, valor: string) => fireEvent.change(screen.getByLabelText(etiqueta), { target: { value: valor } });

describe("al volver con Atrás después de guardar", () => {
  it("Registrar compra: empieza otra, no queda en «Registrando…»", async () => {
    const { irse, volver } = renderConservada(() => <NuevaCompraPage />);
    await screen.findByRole("option", { name: "Repuestos Rosario" });
    escribir("Proveedor", "prov1");
    escribir("Buscar repuestos y accesorios", "pantalla");
    fireEvent.click(await boton("Buscar"));
    fireEvent.click(await boton(/^Agregar Pantalla/));
    escribir("Costo unitario", "40.000");
    fireEvent.click(await boton("Registrar compra"));
    await waitFor(() => expect(mocks.push).toHaveBeenCalledWith("/compras/nuevo"));
    // Hasta que se va, el botón sigue apagado: un segundo toque no registra otra.
    expect(await boton("Registrando…")).toBeDisabled();

    irse();
    volver();
    expect(await boton("Registrar compra")).toBeDisabled();
    expect(await screen.findByLabelText("Proveedor")).toHaveValue("");
    expect(screen.queryByLabelText("Costo unitario")).not.toBeInTheDocument();
  });

  it("Registrar compra: a medio cargar, lo cargado sigue", async () => {
    const { irse, volver } = renderConservada(() => <NuevaCompraPage />);
    await screen.findByRole("option", { name: "Repuestos Rosario" });
    escribir("Proveedor", "prov1");
    escribir("Nota (opcional)", "llega el lunes");
    irse();
    volver();
    expect(screen.getByLabelText("Proveedor")).toHaveValue("prov1");
    expect(screen.getByLabelText("Nota (opcional)")).toHaveValue("llega el lunes");
  });

  async function recibir() {
    const form = await screen.findByRole("form", { name: "Recibir equipo" });
    await within(form).findByText(/iPhone 13/);
    fireEvent.change(within(form).getByLabelText("Problema que cuenta el cliente"), { target: { value: "No carga" } });
    fireEvent.click(within(form).getByRole("checkbox", { name: "Pantalla" }));
    fireEvent.click(within(form).getByRole("button", { name: "Recibir equipo" }));
    await waitFor(() => expect(mocks.push).toHaveBeenCalledWith("/reparaciones/nuevo"));
    // Mientras se va a la orden, otro toque no crea otra.
    const enviar = within(form).getByRole("button", { name: /Recibir equipo|Guardando/ });
    expect(enviar).toBeDisabled();
    expect(creados).toHaveLength(1);
  }

  it("Recibir equipo desde la ficha del cliente: el formulario queda cerrado", async () => {
    const { irse, volver } = renderConservada(() => <OrdenesCliente cliente={ANA} puedeRecibir />);
    fireEvent.click(await boton("Recibir equipo"));
    await recibir();
    irse();
    volver();
    expect(screen.queryByRole("form", { name: "Recibir equipo" })).not.toBeInTheDocument();
    expect(await boton("Recibir equipo")).toBeEnabled();
  });

  it("Recibir equipo desde Reparaciones: el formulario queda cerrado y sin cliente", async () => {
    mocks.ruta = "/reparaciones";
    const { irse, volver } = renderConservada(() => <ReparacionesPage />);
    fireEvent.click(await boton("Recibir equipo"));
    escribir("Buscar cliente", "ana");
    fireEvent.click(await boton("Buscar"));
    fireEvent.click(await boton("Pérez, Ana"));
    await recibir();
    irse();
    volver();
    expect(screen.queryByRole("form", { name: "Recibir equipo" })).not.toBeInTheDocument();
    fireEvent.click(await boton("Recibir equipo"));
    expect(screen.getByLabelText("Buscar cliente")).toHaveValue("");
  });

  it("Nuevo accesorio: el formulario queda cerrado", async () => {
    mocks.ruta = "/accesorios";
    const { irse, volver } = renderConservada(() => <AccesoriosPage />);
    fireEvent.click(await boton("Nuevo accesorio"));
    const form = screen.getByRole("form", { name: "Nuevo accesorio" });
    fireEvent.change(within(form).getByLabelText("Tipo"), { target: { value: "funda" } });
    fireEvent.change(within(form).getByLabelText("Nombre"), { target: { value: "Funda MagSafe" } });
    fireEvent.click(within(form).getByRole("button", { name: "Guardar accesorio" }));
    await waitFor(() => expect(mocks.push).toHaveBeenCalledWith("/accesorios/nuevo"));
    expect(within(form).getByRole("button", { name: /Guardar accesorio|Guardando/ })).toBeDisabled();
    irse();
    volver();
    expect(screen.queryByRole("form", { name: "Nuevo accesorio" })).not.toBeInTheDocument();
  });

  it("Cargar celular: el formulario queda cerrado", async () => {
    mocks.ruta = "/celulares";
    const { irse, volver } = renderConservada(() => <CelularesPage />);
    fireEvent.click(await boton("Cargar celular"));
    const form = screen.getByRole("form", { name: "Cargar celular" });
    fireEvent.change(within(form).getByLabelText("Modelo"), { target: { value: "iPhone 13" } });
    fireEvent.change(within(form).getByLabelText("Almacenamiento"), { target: { value: "128 GB" } });
    fireEvent.change(within(form).getByLabelText("Estado físico"), { target: { value: "bueno" } });
    fireEvent.change(within(form).getByLabelText("IMEI"), { target: { value: "356938035643809" } });
    fireEvent.click(within(form).getByRole("button", { name: "Guardar celular" }));
    await waitFor(() => expect(mocks.push).toHaveBeenCalledWith("/celulares/nuevo"));
    expect(within(form).getByRole("button", { name: /Guardar celular|Guardando/ })).toBeDisabled();
    irse();
    volver();
    expect(screen.queryByRole("form", { name: "Cargar celular" })).not.toBeInTheDocument();
  });

  it("Crear la ficha de una cuenta web: el formulario queda cerrado", async () => {
    mocks.ruta = "/clientes";
    const { irse, volver } = renderConservada(() => <ClientesPage />);
    fireEvent.click(await boton("Crear ficha"));
    const form = await screen.findByRole("form", { name: "Nuevo cliente" });
    fireEvent.click(within(form).getByRole("button", { name: "Guardar cliente" }));
    await waitFor(() => expect(mocks.push).toHaveBeenCalledWith("/clientes/c1"));
    irse();
    volver();
    expect(screen.queryByRole("form", { name: "Nuevo cliente" })).not.toBeInTheDocument();
  });
});
