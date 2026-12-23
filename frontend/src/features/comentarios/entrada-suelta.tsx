"use client";

import { Comentar } from "./comentar";
import type { ComentariosDelCliente, Entrada } from "./use-mis-comentarios";

const formatoFecha = new Intl.DateTimeFormat("es-AR", { dateStyle: "medium" });

/** Una compra o reparación que no tiene su propia fila en la pantalla: qué fue, cuándo y su comentario. */
export function EntradaSuelta({ entrada, mis }: { entrada: Entrada; mis: ComentariosDelCliente }) {
  return (
    <li className="com-suelta">
      <p className="com-suelta-titulo">
        <strong>{entrada.titulo}</strong>
        {entrada.fecha && <time dateTime={entrada.fecha}>{formatoFecha.format(new Date(entrada.fecha))}</time>}
      </p>
      <Comentar entrada={entrada} mis={mis} />
    </li>
  );
}
