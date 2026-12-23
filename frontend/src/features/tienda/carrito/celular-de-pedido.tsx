"use client";

import { useCallback } from "react";
import { ImagenPrivada } from "@/features/canjes/imagen-privada";
import { detalleCorto, nombreCompleto, nombreDelEquipo } from "@/features/catalogo/equipo";
import type { CelularDePedidoDto } from "./api";

type Props = {
  celular: CelularDePedidoDto;
  /** Descarga la foto con el token. Estable (`useCallback`): si cambia, la foto se vuelve a pedir. */
  cargarFoto: (celularId: string, signal: AbortSignal) => Promise<Blob>;
  /** La foto se abre en grande con un enlace: no usar dentro de un botón o de otro enlace. */
  ampliable?: boolean;
  /** Solo si el pedido trae otro igual: se muestra " (1)" al lado del nombre para distinguirlos. */
  numero?: number;
};

/** Un iPhone de un pedido: foto, nombre y "128 GB · Azul". Solo lleva `span`, así puede ir dentro de un botón. */
export function CelularDePedido({ celular, cargarFoto, ampliable = false, numero }: Props) {
  const { celularId, tieneFoto } = celular;
  const cargar = useCallback((signal: AbortSignal) => cargarFoto(celularId, signal), [cargarFoto, celularId]);

  return (
    <span style={{ display: "flex", alignItems: "center", gap: "0.75rem", minWidth: 0 }}>
      <span style={{ flex: "none", width: "2.75rem" }}>
        {tieneFoto ? (
          // Sin ampliar es decorativa: el nombre está al lado.
          <ImagenPrivada
            cargar={cargar}
            alt={ampliable ? `Foto de ${nombreCompleto(celular)}` : ""}
            ampliable={ampliable}
          />
        ) : (
          <span className="foto-miniatura" aria-hidden="true" />
        )}
      </span>
      <span className="cuenta-compra-item-nombre" style={{ minWidth: 0 }}>
        {nombreDelEquipo(celular)}
        {numero !== undefined && ` (${numero})`}{" "}
        <span className="cuenta-compra-item-variante">{detalleCorto(celular)}</span>
      </span>
    </span>
  );
}
