import { cleanup, render, screen, within } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";
import { accesorioDeEjemplo } from "./ejemplos.test-utils";
import { FOTOS_SIN_DEMORA, TarjetaAccesorio } from "./tarjeta-accesorio";

afterEach(cleanup);

const textoPlano = (el: HTMLElement) => el.textContent?.replace(/\s/g, " ");

describe("TarjetaAccesorio", () => {
  it("muestra foto, tipo, nombre con link a la ficha, precio y disponibilidad", () => {
    render(<TarjetaAccesorio accesorio={accesorioDeEjemplo()} indice={0} />);

    const tarjeta = screen.getByRole("article");
    expect(within(tarjeta).getByText("Funda")).toHaveClass("tie-tipo");
    expect(within(tarjeta).getByRole("link", { name: "Funda de silicona MagSafe" })).toHaveAttribute(
      "href",
      "/tienda/0195b000-0000-7000-8000-000000000001",
    );
    const foto = within(tarjeta).getByRole("img", { name: "Funda de silicona MagSafe, foto 1 de 2" });
    expect(foto).toHaveAttribute("loading", "eager");
    expect(foto.getAttribute("src")).toMatch(
      /\/api\/v1\/publico\/accesorios\/0195b000-0000-7000-8000-000000000001\/fotos\/0195b000-0000-7000-8000-0000000000f1$/,
    );
    expect(textoPlano(tarjeta)).toContain("$ 25.000");
    expect(textoPlano(tarjeta)).not.toContain("desde");
    expect(within(tarjeta).getByText("Disponible")).toHaveAttribute("data-disponibilidad", "disponible");
  });

  it("con precios distintos dice 'desde' y el más barato", () => {
    render(<TarjetaAccesorio accesorio={accesorioDeEjemplo({ precioDesde: 8000, precioHasta: 12000 })} indice={0} />);

    expect(textoPlano(screen.getByRole("article"))).toContain("desde $ 8.000");
    expect(textoPlano(screen.getByRole("article"))).not.toContain("12.000");
  });

  it.each([
    ["ultimas_unidades", "Últimas unidades"],
    ["sin_stock", "Sin stock"],
  ] as const)("disponibilidad %s → %s, con su color por atributo", (disponibilidad, texto) => {
    render(<TarjetaAccesorio accesorio={accesorioDeEjemplo({ disponibilidad })} indice={0} />);

    expect(screen.getByText(texto)).toHaveAttribute("data-disponibilidad", disponibilidad);
  });

  it("sin fotos lo dice; después de la primera fila, la foto se carga al acercarse", () => {
    const { rerender } = render(<TarjetaAccesorio accesorio={accesorioDeEjemplo({ fotos: [] })} indice={0} />);
    expect(screen.getByText("Sin foto")).toBeInTheDocument();

    rerender(<TarjetaAccesorio accesorio={accesorioDeEjemplo()} indice={FOTOS_SIN_DEMORA} />);
    expect(screen.getByRole("img")).toHaveAttribute("loading", "lazy");
  });
});
