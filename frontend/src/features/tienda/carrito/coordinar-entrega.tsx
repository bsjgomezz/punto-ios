import { BotonWhatsApp } from "@/features/catalogo/boton-whatsapp";
import { linkDeWhatsApp } from "@/lib/whatsapp";
import type { PedidoResumenDto } from "./api";
import { iphonesSinApartar } from "./iphone-sin-apartar";
// El bloque destacado (cj-destino) es el de la solicitud de canje; canje.css va después de catalogo.css, en el que se apoya.
import "@/features/catalogo/catalogo.css";
import "@/features/canjes/canje.css";

/** El pago está confirmado y falta entregarlo: lo que sigue es coordinar el retiro o el envío. Si falta un iPhone, no. */
export function debeCoordinarEntrega(pedido: Pick<PedidoResumenDto, "estado" | "estadoDePago" | "celulares">): boolean {
  return (
    pedido.estadoDePago === "pagado" &&
    (pedido.estado === "pendiente" || pedido.estado === "preparado") &&
    iphonesSinApartar(pedido) === null
  );
}

export function mensajeDeEntrega(pedido: Pick<PedidoResumenDto, "numero" | "entrega">): string {
  const entrega = pedido.entrega === "envio" ? "el envío" : "el retiro";
  return `Hola, ya está confirmado el pago de mi pedido ${pedido.numero}. Quiero coordinar ${entrega}.`;
}

/**
 * Pago confirmado: lo que más se tiene que ver es cómo recibir el pedido, porque muchos clientes no leen el texto. Va
 * dentro de un `cat-aviso`, solo si `debeCoordinarEntrega`; mientras se ve, la pantalla no ofrece otro WhatsApp.
 */
export function CoordinarEntrega({ pedido }: { pedido: Pick<PedidoResumenDto, "numero" | "entrega"> }) {
  const whatsapp = linkDeWhatsApp(mensajeDeEntrega(pedido));
  return (
    <div className="cj-destino">
      <p className="cj-destino-titulo">Tu pago está confirmado</p>
      <p>{whatsapp ? "Escribinos para coordinar la entrega." : "Te escribimos para coordinar la entrega."}</p>
      {whatsapp && (
        <div className="cj-acciones">
          <BotonWhatsApp
            href={whatsapp}
            texto="Coordinar la entrega por WhatsApp"
            etiqueta={`Coordinar la entrega por WhatsApp del pedido ${pedido.numero}`}
            grande
          />
        </div>
      )}
    </div>
  );
}
