import { cleanup, render, screen, within } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";
import { ESTADOS, type OrdenResumen } from "./api";
import { ListaOrdenes } from "./lista-ordenes";

const ordenes: OrdenResumen[] = [
  {
    id: "o1",
    numero: 25,
    estado: "diagnosticando",
    clienteId: "c1",
    cliente: "Gomez, Leonardo",
    equipo: "Apple iPhone 14 Plus",
    tecnico: "Técnico 1",
    fechaEstimadaEntrega: null,
    creadoEn: "2026-11-07T12:00:00Z",
  },
  {
    id: "o2",
    numero: 26,
    estado: "recibido",
    clienteId: "c2",
    cliente: "Pérez, Ana",
    equipo: "Apple iPhone 13",
    tecnico: null,
    fechaEstimadaEntrega: null,
    creadoEn: "2026-11-08T12:00:00Z",
  },
];

afterEach(cleanup);

describe("ListaOrdenes", () => {
  it("cada fila entera es un solo enlace a la orden, con el número y el título adentro", () => {
    render(<ListaOrdenes ordenes={ordenes} />);

    const filas = screen.getAllByRole("listitem");
    expect(filas).toHaveLength(2);
    for (const fila of filas) {
      // Un solo elemento interactivo por fila (sin enlaces anidados).
      expect(within(fila).getAllByRole("link")).toHaveLength(1);
      expect(fila.querySelectorAll("a, button")).toHaveLength(1);
    }

    const enlace = screen.getByRole("link", { name: /^Orden 25 Apple iPhone 14 Plus · Gomez, Leonardo/ });
    expect(enlace).toHaveAttribute("href", "/reparaciones/o1");
    expect(within(enlace).getByText("25")).toBeInTheDocument();
    expect(within(enlace).getByText("Diagnosticando")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: /^Orden 26 Apple iPhone 13 · Pérez, Ana/ })).toHaveAttribute("href", "/reparaciones/o2");
  });

  it("en la ficha del cliente el título es solo el equipo", () => {
    render(<ListaOrdenes ordenes={ordenes} mostrarCliente={false} />);

    const enlace = screen.getByRole("link", { name: /^Orden 25 Apple iPhone 14 Plus/ });
    expect(enlace).not.toHaveTextContent("Gomez, Leonardo");
    expect(enlace).toHaveTextContent("Técnico 1");
  });

  it("muestra la insignia de cada uno de los nueve estados con su nombre y su código", () => {
    const todas = ESTADOS.map((e, i) => ({ ...ordenes[0], id: `o${i}`, numero: i + 1, estado: e.codigo }));
    render(<ListaOrdenes ordenes={todas} />);

    expect(ESTADOS.map((e) => e.nombre)).toEqual([
      "A la espera de recibir",
      "Recibido",
      "Diagnosticando",
      "Esperando aprobación",
      "Aprobado",
      "Listo para retirar",
      "Devolución sin reparar",
      "Entregado",
      "Cancelado",
    ]);
    for (const estado of ESTADOS) {
      expect(screen.getByText(estado.nombre, { selector: ".estado-chip" })).toHaveAttribute("data-estado", estado.codigo);
    }
  });

  it("marca 'Pedido web' y 'Plazo vencido' junto al estado cuando corresponde", () => {
    render(
      <ListaOrdenes
        ordenes={[
          { ...ordenes[0], esPedidoWeb: true, plazoVencido: true },
          { ...ordenes[1], esPedidoWeb: false, plazoVencido: false },
        ]}
      />,
    );

    const conAlertas = screen.getByRole("link", { name: /^Orden 25/ });
    const etiquetas = within(conAlertas).getAllByText(/Pedido web|Plazo vencido/);
    expect(etiquetas.map((e) => e.textContent)).toEqual(["Pedido web", "Plazo vencido"]);
    expect(within(conAlertas).getByText("Plazo vencido")).toHaveAttribute("data-alerta", "plazo-vencido");

    const sinAlertas = screen.getByRole("link", { name: /^Orden 26/ });
    expect(within(sinAlertas).queryByText("Pedido web")).not.toBeInTheDocument();
    expect(within(sinAlertas).queryByText("Plazo vencido")).not.toBeInTheDocument();
  });
});
