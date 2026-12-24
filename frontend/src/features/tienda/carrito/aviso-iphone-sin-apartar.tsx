import { BotonWhatsApp } from "@/features/catalogo/boton-whatsapp";
import { linkDeWhatsApp } from "@/lib/whatsapp";
import type { PedidoResumenDto } from "./api";
import { conMayuscula, nombrarSinApartar, type IphonesSinApartar } from "./iphone-sin-apartar";
// El mismo bloque destacado que `CoordinarEntrega`.
import "@/features/catalogo/catalogo.css";
import "@/features/canjes/canje.css";

/**
 * Lo que se le dice al cliente cuando su iPhone dejó de estar apartado. Va dentro de un `cat-aviso`; mientras se ve, la
 * pantalla no ofrece otro WhatsApp ni volver a pagar.
 */
export function AvisoDeIphoneSinApartar({
  pedido,
  sinApartar,
}: {
  pedido: Pick<PedidoResumenDto, "numero" | "estado" | "celulares" | "estadoDePago">;
  sinApartar: IphonesSinApartar;
}) {
  const { siguenEnVenta, cuales } = sinApartar;
  const uno = cuales.length === 1;
  const quien = nombrarSinApartar(pedido, sinApartar, siguenEnVenta ? "el iPhone" : "ese iPhone");
  const whatsapp = linkDeWhatsApp(
    `Hola, te escribo por el pedido ${pedido.numero}: ${uno ? "el iPhone dejó de estar apartado" : "los iPhones dejaron de estar apartados"}.`,
  );
  const comoSigue = whatsapp ? "Escribinos por WhatsApp y lo resolvemos." : "Te escribimos para resolverlo.";

  return (
    <div className="cj-destino">
      <p className="cj-destino-titulo">
        {conMayuscula(quien)}{" "}
        {siguenEnVenta
          ? uno
            ? "dejó de estar apartado"
            : "dejaron de estar apartados"
          : `ya no ${uno ? "está disponible" : "están disponibles"}`}
      </p>
      {siguenEnVenta && <p>Estamos demorando en revisar tu comprobante. {comoSigue}</p>}
      {!siguenEnVenta && pedido.estadoDePago === "pagado" && (
        <p>Tu pago está confirmado: te vamos a escribir para ofrecerte otro equipo o devolverte la plata.</p>
      )}
      {!siguenEnVenta && pedido.estadoDePago === "informado" && (
        <p>Todavía estamos revisando tu comprobante. Si ya pagaste, te ofrecemos otro equipo o te devolvemos la plata.</p>
      )}
      {!siguenEnVenta && pedido.estadoDePago === "rechazado" && <p>No hagas otra transferencia por este pedido.</p>}
      {!siguenEnVenta && pedido.estadoDePago !== "pagado" && <p>{comoSigue}</p>}
      {!siguenEnVenta && pedido.estadoDePago === "pagado" && whatsapp && <p>Si querés, escribinos vos por WhatsApp.</p>}
      {whatsapp && (
        <div className="cj-acciones">
          <BotonWhatsApp
            href={whatsapp}
            texto="Escribinos por WhatsApp"
            etiqueta={`Escribinos por WhatsApp por el pedido ${pedido.numero}`}
            grande
          />
        </div>
      )}
    </div>
  );
}
