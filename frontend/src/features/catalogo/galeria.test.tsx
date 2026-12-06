import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";
import { GaleriaDeFotos } from "./galeria";

afterEach(cleanup);

describe("GaleriaDeFotos", () => {
  it("arma cada foto con la URL y el texto alternativo que le pasan", () => {
    render(
      <GaleriaDeFotos
        fotoIds={["f1", "f2"]}
        urlDeFoto={(id) => `https://fotos.test/${id}`}
        textoAlternativo={(i, total) => `Cargador, foto ${i + 1} de ${total}`}
        sujeto="del accesorio"
      />,
    );

    expect(screen.getByRole("region", { name: "Fotos del accesorio. Deslizá para ver más." })).toBeInTheDocument();
    expect(screen.getByRole("img", { name: "Cargador, foto 2 de 2" })).toHaveAttribute("src", "https://fotos.test/f2");
    const segunda = screen.getByRole("button", { name: "Ver foto 2 de 2" });
    fireEvent.click(segunda);
    expect(segunda).toHaveAttribute("aria-current", "true");
  });

  it("con una sola foto no muestra miniaturas; sin fotos dice 'Sin foto'", () => {
    const { rerender } = render(
      <GaleriaDeFotos fotoIds={["f1"]} urlDeFoto={(id) => `/${id}`} textoAlternativo={() => "Foto"} />,
    );
    expect(screen.getByRole("region", { name: "Foto del equipo" })).toBeInTheDocument();
    expect(screen.queryByRole("list", { name: "Elegir foto" })).not.toBeInTheDocument();

    rerender(<GaleriaDeFotos fotoIds={[]} urlDeFoto={(id) => `/${id}`} textoAlternativo={() => "Foto"} />);
    expect(screen.getByText("Sin foto")).toBeInTheDocument();
  });
});
