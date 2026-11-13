import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => ({ push: vi.fn() }));

vi.mock("next/navigation", () => ({ useRouter: () => ({ push: mocks.push, replace: vi.fn() }) }));

import { IngresarCodigo } from "./ingresar-codigo";

afterEach(() => {
  cleanup();
  vi.clearAllMocks();
});

describe("IngresarCodigo", () => {
  it("navega al portal con el código ingresado (sin espacios)", () => {
    render(<IngresarCodigo />);

    fireEvent.change(screen.getByLabelText("Código de seguimiento"), { target: { value: "  ABCD-EFGH-1234 " } });
    fireEvent.click(screen.getByRole("button", { name: "Ver mis equipos" }));

    expect(mocks.push).toHaveBeenCalledWith("/seguimiento/ABCD-EFGH-1234");
  });

  it("vacío no navega y avisa", () => {
    render(<IngresarCodigo />);

    fireEvent.change(screen.getByLabelText("Código de seguimiento"), { target: { value: "   " } });
    fireEvent.click(screen.getByRole("button", { name: "Ver mis equipos" }));

    expect(mocks.push).not.toHaveBeenCalled();
    expect(screen.getByRole("alert")).toHaveTextContent("Ingresá el código que te enviamos.");
  });
});
