import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { comentarioDeEjemplo, paginaDe } from "@/features/comentarios/ejemplos.test-utils";

vi.mock("next/navigation", () => ({ useRouter: () => ({ push: vi.fn(), replace: vi.fn() }), usePathname: () => "/", useSearchParams: () => new URLSearchParams() }));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ status: "signedOut", user: null, signOut: vi.fn() }) }));

import CatalogoPage from "./page";

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

describe("página de inicio", () => {
  it("los comentarios van después del catálogo, fuera del bloque donde queda fija la barra de filtros, y antes del pie", async () => {
    const json = (cuerpo: unknown) => new Response(JSON.stringify(cuerpo));
    vi.stubGlobal("matchMedia", () => ({ matches: false, addEventListener: vi.fn(), removeEventListener: vi.fn() }));
    vi.stubGlobal("fetch", vi.fn(async (url: string) => json(url.includes("/publico/comentarios") ? paginaDe([comentarioDeEjemplo()]) : [])));
    render(<CatalogoPage />);

    const comentarios = await screen.findByRole("region", { name: "Lo que dicen nuestros clientes" });
    const titular = screen.getByRole("heading", { level: 1 });
    const bloqueDelCatalogo = titular.closest(".cat-cabecera")!.parentElement!;
    expect(bloqueDelCatalogo).not.toContainElement(comentarios);
    expect(titular.compareDocumentPosition(comentarios) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(comentarios.compareDocumentPosition(screen.getByRole("contentinfo")) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });
});
