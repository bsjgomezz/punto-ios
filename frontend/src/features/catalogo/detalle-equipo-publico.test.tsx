import { act, cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

vi.mock("@/features/auth/use-sesion", () => ({
  useSesion: () => ({ estado: "sin-sesion", sesion: null, recargar: () => undefined }),
}));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: null }) }));

import { agregarLinea, CLAVE_CELULARES, reiniciarAlmacenLocal } from "@/features/tienda/carrito/almacen-local";
import { CarritoProvider } from "@/features/tienda/carrito/carrito-provider";
import type { EquipoPublico } from "./api";
import { DetalleEquipoPublico } from "./detalle-equipo-publico";
import { equipoDeEjemplo, json } from "./ejemplos.test-utils";

beforeEach(() => {
  localStorage.clear();
  reiniciarAlmacenLocal();
  vi.stubEnv("NEXT_PUBLIC_WHATSAPP_NUMERO", "5493498522613");
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.unstubAllEnvs();
});

const stubFetch = (respuesta: Response) => vi.stubGlobal("fetch", vi.fn(async () => respuesta));

describe("DetalleEquipoPublico", () => {
  it("muestra fotos, especificaciones, batería y el botón de WhatsApp", async () => {
    stubFetch(json(equipoDeEjemplo({ defectos: "Rayón leve en el marco" })));
    render(<DetalleEquipoPublico id="e1" />);

    expect(await screen.findByRole("heading", { level: 1, name: "iPhone 13" })).toBeInTheDocument();
    expect(screen.getByRole("img", { name: "iPhone 13 128 GB Azul, foto 1 de 2" })).toBeInTheDocument();
    expect(screen.getByRole("img", { name: "iPhone 13 128 GB Azul, foto 2 de 2" })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Ver foto 2 de 2" })).toBeInTheDocument();

    const specs = screen.getByRole("region", { name: "Especificaciones" });
    expect(specs).toHaveTextContent("Almacenamiento128 GB");
    expect(specs).toHaveTextContent("ColorAzul");
    expect(within(specs).getByRole("list", { name: "Escala de estado físico" })).toBeInTheDocument();

    const bateria = screen.getByRole("region", { name: "Condición de la batería" });
    expect(bateria).toHaveTextContent("Capacidad máxima92 %");
    expect(bateria).toHaveTextContent("Rinde como se espera para su uso diario.");
    expect(screen.getByRole("region", { name: "Detalles a tener en cuenta" })).toHaveTextContent("Rayón leve en el marco");

    const botones = screen.getAllByRole("link", { name: "Consultar por WhatsApp por iPhone 13 128 GB Azul" });
    expect(botones.length).toBeGreaterThan(0);
    for (const boton of botones) expect(boton.getAttribute("href")).toMatch(/^https:\/\/wa\.me\/5493498522613\?text=/);
  });

  it("sin defectos no muestra la sección de detalles", async () => {
    stubFetch(json(equipoDeEjemplo()));
    render(<DetalleEquipoPublico id="e1" />);

    await screen.findByRole("heading", { level: 1, name: "iPhone 13" });
    expect(screen.queryByRole("region", { name: "Detalles a tener en cuenta" })).not.toBeInTheDocument();
  });

  it("un reservado no tiene botón de contacto", async () => {
    stubFetch(json(equipoDeEjemplo({ estado: "reservado" })));
    render(<DetalleEquipoPublico id="e1" />);

    await screen.findByRole("heading", { level: 1, name: "iPhone 13" });
    expect(screen.getByText("Reservado")).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: /WhatsApp/ })).not.toBeInTheDocument();
  });

  it('un iPhone disponible ofrece "Entregá tu iPhone como parte de pago" con el equipo elegido', async () => {
    const equipo = equipoDeEjemplo();
    stubFetch(json(equipo));
    render(<DetalleEquipoPublico id={equipo.id} />);

    const canje = await screen.findByRole("link", { name: "Entregá tu iPhone como parte de pago" });
    expect(canje).toHaveAttribute("href", `/plan-canje?equipo=${equipo.id}`);
    expect(canje).toHaveClass("btn", "btn-quiet");
    expect(canje.closest(".cat-detalle-cta")).not.toBeNull();
  });

  it("el plan canje aparece aunque no haya número de WhatsApp", async () => {
    vi.stubEnv("NEXT_PUBLIC_WHATSAPP_NUMERO", "");
    stubFetch(json(equipoDeEjemplo()));
    render(<DetalleEquipoPublico id="e1" />);

    expect(await screen.findByRole("link", { name: "Entregá tu iPhone como parte de pago" })).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: /WhatsApp/ })).not.toBeInTheDocument();
  });

  it("un iPhone reservado o un equipo de otra marca no ofrecen el plan canje", async () => {
    stubFetch(json(equipoDeEjemplo({ estado: "reservado" })));
    const { unmount } = render(<DetalleEquipoPublico id="e1" />);
    await screen.findByRole("heading", { level: 1, name: "iPhone 13" });
    expect(screen.queryByRole("link", { name: "Entregá tu iPhone como parte de pago" })).not.toBeInTheDocument();
    unmount();

    stubFetch(json(equipoDeEjemplo({ marca: "Samsung", modelo: "Galaxy S23" })));
    render(<DetalleEquipoPublico id="e2" />);
    await screen.findByRole("heading", { level: 1, name: "Samsung Galaxy S23" });
    expect(screen.queryByRole("link", { name: "Entregá tu iPhone como parte de pago" })).not.toBeInTheDocument();
  });

  it("si el equipo ya no está a la venta lo dice y lleva al catálogo", async () => {
    stubFetch(json({ codigo: "equipo_no_disponible" }, 404));
    render(<DetalleEquipoPublico id="e1" />);

    expect(await screen.findByRole("heading", { name: "Este equipo ya no está disponible." })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Ver el catálogo" })).toHaveAttribute("href", "/");
  });
});

describe("DetalleEquipoPublico dentro del carrito", () => {
  const AGREGAR = "Agregar al carrito: iPhone 13 128 GB Azul";
  const VER = "Ver carrito: iPhone 13 128 GB Azul ya está agregado";
  const CANJE = "Entregá tu iPhone como parte de pago";
  const WHATSAPP = "Consultar por WhatsApp por iPhone 13 128 GB Azul";

  const cta = () => document.querySelector<HTMLElement>(".cat-detalle-cta")!;
  const barra = () => document.querySelector<HTMLElement>(".cat-barra-movil")!;

  async function abrir(equipo: EquipoPublico) {
    vi.stubGlobal(
      "fetch",
      vi.fn(async (url: string) =>
        url.endsWith("/carrito") ? json({ items: [], total: 0, hayProblemas: false, celulares: [] }) : json(equipo),
      ),
    );
    render(
      <CarritoProvider>
        <DetalleEquipoPublico id={equipo.id} />
      </CarritoProvider>,
    );
    await screen.findByRole("heading", { level: 1 });
  }

  it("agregar es lo principal, y siguen el canje y WhatsApp", async () => {
    await abrir(equipoDeEjemplo());

    expect(cta()).toHaveClass("tie-cta");
    expect(within(cta()).getByRole("button", { name: AGREGAR })).toHaveAttribute("data-grande", "true");
    expect(within(cta()).getByRole("link", { name: WHATSAPP })).toHaveTextContent("Consultar por WhatsApp");
    expect(within(cta()).getByRole("link", { name: CANJE })).toBeInTheDocument();
    const enOrden = [...cta().children].map((el) => el.textContent);
    expect(enOrden).toEqual(["Agregar al carrito", "Consultar por WhatsApp", CANJE]);

    // Barra del celular: precio, agregar y WhatsApp solo con el ícono.
    expect(barra().textContent?.replace(/\s/g, " ")).toContain("$ 850.000");
    expect(within(barra()).getByRole("button", { name: AGREGAR })).toBeEnabled();
    const icono = within(barra()).getByRole("link", { name: WHATSAPP });
    expect(icono).toHaveTextContent("");
    expect(icono.closest(".tie-barra-acciones .tie-barra-whatsapp")).not.toBeNull();
  });

  it("los dos botones comparten el estado: tocar el de la barra agrega uno y avisa una vez", async () => {
    const equipo = equipoDeEjemplo();
    await abrir(equipo);
    fireEvent.click(within(barra()).getByRole("button", { name: AGREGAR }));

    expect(await screen.findByText("Agregado al carrito.")).toBeInTheDocument();
    expect(screen.getAllByRole("link", { name: VER })).toHaveLength(2);
    // El foco va al enlace que reemplazó al botón tocado, no al de escritorio (oculto en el celular).
    await waitFor(() => expect(within(barra()).getByRole("link", { name: VER })).toHaveFocus());
    expect(JSON.parse(localStorage.getItem(CLAVE_CELULARES)!)).toEqual([equipo.id]);
  });

  it("si no se pudo agregar, el error también está en la barra del celular, cada uno en su región", async () => {
    const equipo = equipoDeEjemplo();
    await abrir(equipo);
    // Montada desde antes, para que el lector de pantalla anuncie lo que aparece.
    const enLaBarra = within(barra()).getByRole("status");
    expect(enLaBarra).toBeEmptyDOMElement();

    act(() => {
      for (let i = 0; i < 20; i++) agregarLinea(`v${i}`, 1);
    });
    fireEvent.click(within(barra()).getByRole("button", { name: AGREGAR }));

    await waitFor(() => expect(enLaBarra.querySelector(".form-error")).not.toBeNull());
    const enLaPagina = document.querySelector(".cat-detalle-info .form-error")!;
    expect(enLaPagina).toHaveTextContent(enLaBarra.textContent!);
    // La de la página se oculta en el celular (tienda.css) y la barra, en escritorio: siempre se ve y se anuncia una sola.
    expect(enLaPagina).toHaveClass("tie-error-en-pagina");
    expect(enLaBarra).toHaveClass("tie-barra-error");
    expect(enLaBarra.querySelector(".tie-error-en-pagina")).toBeNull();
  });

  it("lo agregado no se repite en la región de errores de la barra", async () => {
    await abrir(equipoDeEjemplo());
    fireEvent.click(within(barra()).getByRole("button", { name: AGREGAR }));

    await screen.findByText("Agregado al carrito.");
    expect(within(barra()).getByRole("status")).toBeEmptyDOMElement();
  });

  it("al abrir la ficha de uno ya agregado lo dice", async () => {
    const equipo = equipoDeEjemplo();
    localStorage.setItem(CLAVE_CELULARES, JSON.stringify([equipo.id]));
    await abrir(equipo);

    expect(screen.getByText("Ya está en tu carrito.")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: AGREGAR })).not.toBeInTheDocument();
  });

  it("sin número de WhatsApp la barra del celular igual deja agregar", async () => {
    vi.stubEnv("NEXT_PUBLIC_WHATSAPP_NUMERO", "");
    await abrir(equipoDeEjemplo());

    expect(within(barra()).getByRole("button", { name: AGREGAR })).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: /WhatsApp/ })).not.toBeInTheDocument();
  });

  it("sin precio queda como antes: WhatsApp con texto y sin agregar", async () => {
    await abrir(equipoDeEjemplo({ precioVenta: null }));

    expect(screen.queryByRole("button", { name: /carrito/i })).not.toBeInTheDocument();
    expect(cta()).not.toHaveClass("tie-cta");
    expect(within(barra()).getByRole("link", { name: WHATSAPP })).toHaveTextContent("Consultar por WhatsApp");
    expect(within(cta()).getByRole("link", { name: CANJE })).toBeInTheDocument();
  });

  it("reservado no tiene botones ni barra", async () => {
    await abrir(equipoDeEjemplo({ estado: "reservado" }));

    expect(screen.queryByRole("button", { name: /carrito/i })).not.toBeInTheDocument();
    expect(cta()).toBeNull();
    expect(barra()).toBeNull();
  });
});
