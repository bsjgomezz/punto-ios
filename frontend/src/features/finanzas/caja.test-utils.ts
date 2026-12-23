import { mismoMonto } from "./conteo";
import type { Conteo, EfectivoDelLocal, MovimientoDeDinero } from "./api";

/*
 * Un servidor de mentira para las pruebas de Caja, con las reglas de
 * docs/superpowers/specs/2026-12-23-contar-la-plata-design.md: lleva el saldo, guarda las cuentas y rechaza la que se hizo
 * mirando un número viejo. Lo usan vitest y la prueba de Playwright.
 */

export type Respuesta = { status: number; cuerpo: unknown };

const suma = (montos: number[]) => montos.reduce((total, x) => total + Math.round(x * 100), 0) / 100;

export const movimiento = (
  id: string,
  fecha: string,
  /** Positivo si entró, negativo si salió. */
  efecto: number,
  descripcion: string,
  origen = efecto > 0 ? "reparacion" : "gasto",
  categoria = efecto > 0 ? "Reparación" : "Insumos",
): MovimientoDeDinero => ({
  id,
  fecha,
  cuentaId: "efectivo",
  cuentaNombre: "Efectivo",
  tipo: efecto > 0 ? "ingreso" : "egreso",
  categoria,
  monto: Math.abs(efecto),
  efectoSobreSaldo: efecto,
  origen,
  origenId: `o-${id}`,
  descripcion,
  usuarioId: "us1",
});

export const conteo = (cambios: Partial<Conteo> = {}): Conteo => ({
  id: "c1",
  // Lunes 21 de diciembre a las 20:10 en Argentina.
  fecha: "2026-12-21T23:10:00Z",
  esperado: 20000,
  contado: 20000,
  diferencia: 0,
  esInicial: false,
  nota: null,
  usuarioId: "us1",
  usuarioNombre: "Lucía Ferreyra",
  ...cambios,
});

/** El 22 a la mañana: entraron 45.000 y salieron 15.000. */
export const MOVIMIENTOS = [
  movimiento("m2", "2026-12-22T14:00:00Z", -15000, "Alcohol isopropílico"),
  movimiento("m1", "2026-12-22T13:30:00Z", 45000, "Reparación 1041"),
];

export class CajaDePrueba {
  /** La más nueva primero. */
  conteos: Conteo[];
  /** Los de después de la última cuenta, el más nuevo primero. */
  movimientos: MovimientoDeDinero[];
  /** Los cuerpos que llegaron para guardar, en orden. */
  readonly envios: { contado: number; esperado: number; nota: string | null }[] = [];

  /** De fábrica: se contaron 20.000 el lunes y tiene que haber 50.000. */
  constructor({ conteos = [conteo()], movimientos = MOVIMIENTOS }: { conteos?: Conteo[]; movimientos?: MovimientoDeDinero[] } = {}) {
    this.conteos = conteos;
    this.movimientos = movimientos;
  }

  efectivo(): EfectivoDelLocal {
    const efectos = this.movimientos.map((m) => m.efectoSobreSaldo);
    const ultimoConteo = this.conteos[0] ?? null;
    return {
      tieneQueHaber: suma([ultimoConteo?.contado ?? 0, ...efectos]),
      ultimoConteo,
      entro: suma(efectos.filter((x) => x > 0)),
      salio: suma(efectos.filter((x) => x < 0).map((x) => -x)),
      movimientos: this.movimientos.slice(0, 200),
      cantidadDeMovimientos: this.movimientos.length,
    };
  }

  /** Alguien cobra (o paga, si es negativo) en efectivo. */
  mover(efecto: number, descripcion: string, fecha = "2026-12-22T23:00:00Z") {
    this.movimientos = [movimiento(`x${this.movimientos.length}`, fecha, efecto, descripcion), ...this.movimientos];
  }

  guardar(envio: { contado: number; esperado: number; nota: string | null }): Respuesta {
    this.envios.push(envio);
    const { tieneQueHaber } = this.efectivo();
    if (!mismoMonto(envio.esperado, tieneQueHaber)) {
      return problema(409, "cambio_el_efectivo", "Cambió lo que tiene que haber.", { tieneQueHaber });
    }
    const nuevo = conteo({
      id: `c${this.conteos.length + 1}`,
      fecha: "2026-12-22T23:15:00Z",
      esperado: tieneQueHaber,
      contado: envio.contado,
      diferencia: suma([envio.contado, -tieneQueHaber]),
      esInicial: this.conteos.length === 0,
      nota: envio.nota,
    });
    this.conteos = [nuevo, ...this.conteos];
    this.movimientos = [];
    return { status: 201, cuerpo: nuevo };
  }

  pagina(page: number, pageSize: number): Respuesta {
    const totalCount = this.conteos.length;
    const items = this.conteos.slice((page - 1) * pageSize, page * pageSize);
    return { status: 200, cuerpo: { items, page, pageSize, totalCount, totalPages: Math.ceil(totalCount / pageSize) } };
  }

  /** Lo que contestaría el servidor; null si la ruta no es de Caja. */
  responder(metodo: string, url: URL, cuerpo?: string | null): Respuesta | null {
    if (url.pathname.endsWith("/finanzas/efectivo")) return { status: 200, cuerpo: this.efectivo() };
    if (!url.pathname.endsWith("/finanzas/efectivo/conteos")) return null;
    if (metodo === "POST") return this.guardar(JSON.parse(cuerpo ?? "{}"));
    return this.pagina(Number(url.searchParams.get("page")), Number(url.searchParams.get("pageSize")));
  }
}

export const problema = (status: number, codigo: string, title: string, extra: Record<string, unknown> = {}): Respuesta => ({
  status,
  cuerpo: { status, title, codigo, ...extra },
});
