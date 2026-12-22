import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { comprobanteDeEjemplo } from "./ejemplos-carrito.test-utils";
import { VistaDeComprobante } from "./vista-de-comprobante";

beforeEach(() => {
  vi.spyOn(URL, "createObjectURL").mockReturnValue("blob:comprobante");
  vi.spyOn(URL, "revokeObjectURL").mockImplementation(() => undefined);
});

afterEach(() => {
  cleanup();
  vi.restoreAllMocks();
});

const cargar = () => Promise.resolve(new Blob(["x"]));

describe("VistaDeComprobante", () => {
  it('un PDF se ofrece como "Ver comprobante (PDF)"', async () => {
    render(<VistaDeComprobante comprobante={comprobanteDeEjemplo({ tipoContenido: "application/pdf" })} cargar={cargar} />);

    const enlace = await screen.findByRole("link", { name: "Ver comprobante (PDF)" });
    expect(enlace).toHaveAttribute("href", "blob:comprobante");
    expect(screen.queryByRole("img")).not.toBeInTheDocument();
  });

  it("una imagen se muestra como miniatura, y la URL se revoca al desmontar", async () => {
    const { unmount } = render(<VistaDeComprobante comprobante={comprobanteDeEjemplo()} cargar={cargar} />);

    const imagen = await screen.findByRole("img", { name: "Ver comprobante" });
    expect(imagen).toHaveClass("foto-miniatura");
    expect(imagen.closest("a")).toHaveAttribute("href", "blob:comprobante");
    unmount();
    expect(URL.revokeObjectURL).toHaveBeenCalledWith("blob:comprobante");
  });

  it("si no se puede cargar lo dice", async () => {
    render(<VistaDeComprobante comprobante={comprobanteDeEjemplo()} cargar={() => Promise.reject(new Error("red"))} />);
    expect(await screen.findByText("No pudimos cargar el comprobante.")).toBeInTheDocument();
  });

  it("al desmontar cancela la descarga", () => {
    let senal: AbortSignal | undefined;
    const { unmount } = render(
      <VistaDeComprobante
        comprobante={comprobanteDeEjemplo()}
        cargar={(signal) => {
          senal = signal;
          return new Promise(() => undefined);
        }}
      />,
    );
    unmount();
    expect(senal?.aborted).toBe(true);
    expect(URL.createObjectURL).not.toHaveBeenCalled();
  });
});
