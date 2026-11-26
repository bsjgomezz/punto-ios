"use client";

import Link from "next/link";
import { enlaceSeguro, formatearHoraRelativa, type Notificacion } from "./api";

/** Una notificación como link a su destino. La usan la bandeja de la campanita y la página. */
export function ItemNotificacion({
  notificacion,
  onAbrir,
}: {
  notificacion: Notificacion;
  /** Se llama al tocarla, antes de navegar (no la bloquea). */
  onAbrir?: (notificacion: Notificacion) => void;
}) {
  const leida = notificacion.leidaEn !== null;

  return (
    <li className="notif-item" data-leida={leida ? "true" : "false"}>
      <Link href={enlaceSeguro(notificacion.enlace)} className="notif-enlace" onClick={() => onAbrir?.(notificacion)}>
        <span className="notif-titulo">
          {!leida && <span className="sr-only">Sin leer: </span>}
          {notificacion.titulo}
        </span>
        {notificacion.texto && <span className="notif-texto">{notificacion.texto}</span>}
        <time className="notif-hora" dateTime={notificacion.creadaEn}>
          {formatearHoraRelativa(notificacion.creadaEn)}
        </time>
      </Link>
    </li>
  );
}
