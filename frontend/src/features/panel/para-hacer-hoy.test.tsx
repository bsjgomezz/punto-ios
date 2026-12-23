import { act, cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn(async () => "token-1");
  return { getIdToken, user: { getIdToken } };
});
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user }) }));

import { ParaHacerHoy } from "./para-hacer-hoy";

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });
const pendientes = (...lista: [string, number][]) => json({ pendientes: lista.map(([codigo, cantidad]) => ({ codigo, cantidad })) });

function stubApi(...respuestas: (() => Response | Promise<Response>)[]) {
  let i = 0;
  const fetchMock = vi.fn<(url: string, init?: RequestInit) => Promise<Response>>(async () => respuestas[Math.min(i++, respuestas.length - 1)]());
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.clearAllMocks();
});

describe("ParaHacerHoy", () => {
  it("muestra un renglón por pendiente, que abre la pantalla ya filtrada", async () => {
    const fetchMock = stubApi(() => pendientes(["comprobantes_por_revisar", 3], ["pedidos_por_entregar", 1]));
    render(<ParaHacerHoy />);

    const region = screen.getByRole("region", { name: "Para hacer hoy" });
    await within(region).findByRole("link", { name: "3 comprobantes para revisar" });
    expect(within(region).getAllByRole("link").map((a) => [a.textContent, a.getAttribute("href")])).toEqual([
      ["3 comprobantes para revisar", "/pedidos?pago=informado"],
      ["1 pedido pagado para entregar", "/pedidos?pendiente=entregar"],
    ]);
    expect(fetchMock.mock.calls[0][0]).toMatch(/\/api\/v1\/panel\/pendientes$/);
    expect(fetchMock.mock.calls[0][1]?.headers).toMatchObject({ Authorization: "Bearer token-1" });
    expect(within(region).queryByText("Todo al día.")).not.toBeInTheDocument();
  });

  it("sin nada pendiente dice que está todo al día, pero no antes de saberlo", async () => {
    stubApi(() => pendientes());
    render(<ParaHacerHoy />);
    expect(screen.queryByText("Todo al día.")).not.toBeInTheDocument();
    expect(await screen.findByText("Todo al día.")).toBeInTheDocument();
  });

  it("con un servidor anterior que avisa de la caja sin cerrar, ese aviso no aparece y el resto sigue igual", async () => {
    stubApi(() => pendientes(["caja_sin_cerrar", 1]), () => pendientes(["caja_sin_cerrar", 1], ["canjes_por_cotizar", 2]));
    render(<ParaHacerHoy />);
    expect(await screen.findByText("Todo al día.")).toBeInTheDocument();
    act(() => void document.dispatchEvent(new Event("visibilitychange")));
    await screen.findByRole("link", { name: "2 canjes para cotizar" });
    expect(screen.getAllByRole("link")).toHaveLength(1);
  });

  it("si falla ofrece reintentar", async () => {
    stubApi(() => json({ title: "Error" }, 400), () => pendientes(["canjes_por_cotizar", 2]));
    render(<ParaHacerHoy />);
    expect(await screen.findByRole("alert")).toHaveTextContent("No pudimos ver qué hay pendiente.");
    expect(screen.queryByText("Todo al día.")).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Reintentar" }));
    expect(await screen.findByRole("link", { name: "2 canjes para cotizar" })).toBeInTheDocument();
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
  });

  it("con un servidor viejo que no tiene la consulta (404) no aparece", async () => {
    stubApi(() => json({}, 404));
    const { container } = render(<ParaHacerHoy />);
    await waitFor(() => expect(container).toBeEmptyDOMElement());
  });

  it("si lo único pendiente es algo que esta versión no conoce, no dice que está todo al día", async () => {
    stubApi(() => pendientes(["algo_nuevo", 2]));
    const { container } = render(<ParaHacerHoy />);
    await waitFor(() => expect(container).toBeEmptyDOMElement());
  });

  it("se actualiza al volver a la aplicación", async () => {
    stubApi(() => pendientes(["canjes_por_cotizar", 2]), () => pendientes(["canjes_por_cotizar", 1]));
    render(<ParaHacerHoy />);
    await screen.findByRole("link", { name: "2 canjes para cotizar" });
    act(() => void document.dispatchEvent(new Event("visibilitychange")));
    expect(await screen.findByRole("link", { name: "1 canje para cotizar" })).toBeInTheDocument();
  });
});
