import type { Celular } from "@/features/celulares/api";
import type { PedidoPanel } from "@/features/pedidos/api";
import type { Orden } from "@/features/reparaciones/api";
import { apiPost } from "@/lib/api/client";
import type { ConOperacion } from "@/lib/envio-unico";

/** Largo del motivo, igual que en el backend (`ReglasParaDeshacer`). */
export const MOTIVO_PARA_DESHACER = { min: 5, max: 300 } as const;

/** `visto`: el `entregadoEn` (o `venta.vendidaEn`) que se ve, tal cual vino: si ya es otra entrega, no se toca (409 `entrega_cambio`). */
export type DatosParaDeshacer = { motivo: string; visto: string } & ConOperacion;

/*
 * Piden `entregas.anular`. La plata vuelve con un movimiento contrario, de hoy. 400 `motivo_requerido` / `motivo_invalido`; 404 si ya
 * no existe; 409 `no_esta_entregado` (o `sin_venta`), `entrega_cambio` y los que dice cada una.
 */

/** Vuelve a "listo para retirar" (o a la devolución que era), sin garantía ni cobro y con 30 días nuevos. */
export const deshacerEntregaDeOrden = (token: string, id: string, datos: DatosParaDeshacer) =>
  apiPost<Orden>(`/api/v1/reparaciones/${encodeURIComponent(id)}/entrega/deshacer`, token, datos);

/** Vuelve a "preparado", con todo apartado. 409 `celular_no_vendido`, `celular_recomprado` o `stock_maximo`. */
export const deshacerEntregaDePedido = (token: string, id: string, datos: DatosParaDeshacer) =>
  apiPost<PedidoPanel>(`/api/v1/pedidos/${encodeURIComponent(id)}/entrega/deshacer`, token, datos).then(
    (pedido) => pedido && { ...pedido, celulares: pedido.celulares ?? [] },
  );

/** Uno vendido desde su ficha: queda oculto o, si venía de una reserva, reservado. 409 `venta_de_pedido`, `venta_de_mostrador` o `celular_recomprado`. */
export const deshacerVentaDeCelular = (token: string, id: string, datos: DatosParaDeshacer) =>
  apiPost<Celular>(`/api/v1/celulares/${encodeURIComponent(id)}/venta/deshacer`, token, datos);
