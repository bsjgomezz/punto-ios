import { act, cleanup, screen, fireEvent } from "@testing-library/react";
import { useState } from "react";
import { afterEach, describe, expect, it } from "vitest";
import { conservarLoEscrito, errorSinTapar, useAlSalir, useAlSalirUnaVez, useEmpezarDeNuevo } from "./pantalla-conservada";
import { renderConservada } from "./pantalla-conservada.test-utils";

afterEach(cleanup);

describe("pantallas que Next conserva escondidas", () => {
  it("useAlSalir corre cada vez que se va de la pantalla, con lo último", () => {
    const vistos: number[] = [];
    function Pantalla() {
      const [n, setN] = useState(0);
      useAlSalir(() => vistos.push(n));
      return <button onClick={() => setN((x) => x + 1)}>sumar</button>;
    }
    const { irse, volver } = renderConservada(() => <Pantalla />);
    fireEvent.click(screen.getByRole("button"));
    expect(vistos).toEqual([]);
    irse();
    expect(vistos).toEqual([1]);
    volver();
    fireEvent.click(screen.getByRole("button"));
    irse();
    expect(vistos).toEqual([1, 2]);
  });

  it("useAlSalirUnaVez espera a que la pantalla no se vea y no se repite", () => {
    let corridas = 0;
    let pedir: (tarea: () => void) => void = () => undefined;
    function Pantalla() {
      pedir = useAlSalirUnaVez();
      return null;
    }
    const { irse, volver } = renderConservada(() => <Pantalla />);
    irse();
    volver();
    act(() => pedir(() => (corridas += 1)));
    expect(corridas).toBe(0);
    irse();
    expect(corridas).toBe(1);
    volver();
    irse();
    expect(corridas).toBe(1);
  });

  it("useEmpezarDeNuevo vuelve a empezar solo si se terminó", () => {
    function Campo({ onTerminar }: { onTerminar: () => void }) {
      const [texto, setTexto] = useState("");
      return (
        <>
          <input aria-label="texto" value={texto} onChange={(e) => setTexto(e.target.value)} />
          <button onClick={onTerminar}>terminar</button>
        </>
      );
    }
    function Pantalla() {
      const { vuelta, terminar } = useEmpezarDeNuevo();
      return <Campo key={vuelta} onTerminar={terminar} />;
    }
    const { irse, volver } = renderConservada(() => <Pantalla />);
    fireEvent.change(screen.getByLabelText("texto"), { target: { value: "a medio escribir" } });
    irse();
    volver();
    expect(screen.getByLabelText("texto")).toHaveValue("a medio escribir");
    fireEvent.click(screen.getByText("terminar"));
    expect(screen.getByLabelText("texto")).toHaveValue("a medio escribir");
    irse();
    volver();
    expect(screen.getByLabelText("texto")).toHaveValue("");
  });
});

describe("conservarLoEscrito", () => {
  const anterior = { diagnostico: "", notas: "vieja", partes: ["a"] };

  it("deja lo que cambió la persona y actualiza lo que no tocó", () => {
    const escrito = { diagnostico: "IC en corto", notas: "vieja", partes: ["a", "b"] };
    expect(conservarLoEscrito(escrito, anterior, { diagnostico: "otro", notas: "nueva", partes: ["c"] })).toEqual({
      diagnostico: "IC en corto",
      notas: "nueva",
      partes: ["a", "b"],
    });
  });

  it("la primera vez y sin cambios queda lo del servidor", () => {
    const nuevo = { diagnostico: "x", notas: "y", partes: [] as string[] };
    expect(conservarLoEscrito(null, null, nuevo)).toEqual(nuevo);
    expect(conservarLoEscrito({ ...anterior, partes: ["a"] }, anterior, nuevo)).toEqual(nuevo);
  });
});

describe("errorSinTapar", () => {
  it("solo muestra el error si no había una ficha a la vista", () => {
    const error = { kind: "error" };
    expect(errorSinTapar(error)(null)).toBe(error);
    expect(errorSinTapar(error)({ kind: "sinPermiso" })).toBe(error);
    const lista = { kind: "listo" };
    expect(errorSinTapar(error)(lista)).toBe(lista);
  });
});
