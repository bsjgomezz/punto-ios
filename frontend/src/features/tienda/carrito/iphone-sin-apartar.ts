import { nombreCompleto } from "@/features/catalogo/equipo";
import type { CelularDePedidoDto, PedidoResumenDto } from "./api";

type Pedido = Pick<PedidoResumenDto, "estado" | "celulares">;

/** Lo que dejó de estar apartado porque nadie revisó el comprobante. */
export type IphonesSinApartar = {
  /** Todos siguen en la tienda: al revisar el comprobante se apartan de nuevo. Si no, alguno ya no está. */
  siguenEnVenta: boolean;
  /** De los que hay que hablar: los que ya no están o, si siguen todos, los que volvieron a la venta. */
  cuales: CelularDePedidoDto[];
};

/** null = todos los iPhones del pedido están apartados (o ya terminó, o el servidor es anterior y no lo dice). */
export function iphonesSinApartar(pedido: Pedido): IphonesSinApartar | null {
  if (pedido.estado !== "pendiente" && pedido.estado !== "preparado") return null;
  const celulares = pedido.celulares ?? [];
  const noEstan = celulares.filter((c) => c.situacion === "no_disponible");
  if (noEstan.length > 0) return { siguenEnVenta: false, cuales: noEstan };
  const enVenta = celulares.filter((c) => c.situacion === "en_venta");
  return enVenta.length > 0 ? { siguenEnVenta: true, cuales: enVenta } : null;
}

/** `siEsElUnico` ("el iPhone", "ese iPhone") o, si el pedido lleva más de uno, cuál o cuáles: "el iPhone 13 128 GB Azul". */
export function nombrarSinApartar(pedido: Pedido, { cuales }: IphonesSinApartar, siEsElUnico: string): string {
  if ((pedido.celulares ?? []).length === 1) return siEsElUnico;
  return `${cuales.length === 1 ? "el" : "los"} ${cuales.map(nombreCompleto).join(" y ")}`;
}

/** Para empezar una frase con `nombrarSinApartar`. */
export const conMayuscula = (texto: string) => texto.charAt(0).toUpperCase() + texto.slice(1);
