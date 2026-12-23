"use client";

import { useEffect, useRef, useState } from "react";
import type { User } from "firebase/auth";
import { ApiError } from "@/lib/api/client";
import { FormularioDeAnulacion, useAnulacion } from "./anulacion";
import { obtenerVenta, type VentaDeMostrador } from "./api";
import { Comprobante, mostrarComprobante } from "./comprobante";

type Lectura =
  | { kind: "cargando" }
  /** `anuladaAca`: se acaba de anular desde este comprobante. */
  | { kind: "listo"; venta: VentaDeMostrador; anuladaAca: boolean }
  | { kind: "noExiste" }
  | { kind: "error" };

export const ES_ID = /^[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i;

/** La venta de `/mostrador?venta={id}`, sea del día que sea. Usar con `key={id}`. */
export function VentaEnlazada({
  user,
  id,
  puedeAnular,
  onNueva,
  onAnulada,
}: {
  user: User | null;
  id: string;
  puedeAnular: boolean;
  onNueva: () => void;
  onAnulada: () => void;
}) {
  const [lectura, setLectura] = useState<Lectura>(ES_ID.test(id) ? { kind: "cargando" } : { kind: "noExiste" });
  const [intento, setIntento] = useState(0);
  const titulo = useRef<HTMLHeadingElement>(null);
  const anulacion = useAnulacion((venta) => {
    setLectura({ kind: "listo", venta, anuladaAca: true });
    onAnulada();
  });

  useEffect(() => {
    if (!user || !ES_ID.test(id)) return;
    const control = new AbortController();
    user
      .getIdToken()
      .then((token) => obtenerVenta(token, id, control.signal))
      .then((venta) => {
        if (!control.signal.aborted) setLectura({ kind: "listo", venta, anuladaAca: false });
      })
      .catch((error: unknown) => {
        if (control.signal.aborted) return;
        setLectura({ kind: error instanceof ApiError && error.status === 404 ? "noExiste" : "error" });
      });
    return () => control.abort();
  }, [user, id, intento]);

  // El botón de anular está debajo del comprobante y desaparece: en el celular "Anulada" quedaría arriba, fuera de la vista.
  useEffect(() => {
    if (lectura.kind === "listo" && lectura.anuladaAca) mostrarComprobante(titulo.current);
  }, [lectura]);

  if (lectura.kind === "cargando") {
    return (
      <p className="gate-message no-imprimir" role="status">
        Cargando la venta…
      </p>
    );
  }
  if (lectura.kind === "noExiste") {
    return (
      <p className="form-error no-imprimir" role="alert">
        No encontramos esa venta.
      </p>
    );
  }
  if (lectura.kind === "error") {
    return (
      <p className="form-error no-imprimir" role="alert">
        No se pudo cargar la venta.{" "}
        <button
          type="button"
          className="btn btn-quiet"
          onClick={() => {
            setLectura({ kind: "cargando" });
            setIntento((n) => n + 1);
          }}
        >
          Reintentar
        </button>
      </p>
    );
  }

  const { venta } = lectura;
  return (
    <Comprobante
      venta={venta}
      tituloRef={titulo}
      cerrar={{ texto: "Nueva venta", onCerrar: onNueva }}
      onAnular={puedeAnular && venta.estado !== "anulada" && anulacion.id === null ? () => anulacion.abrir(venta.id) : undefined}
    >
      <FormularioDeAnulacion venta={venta} anulacion={anulacion} />
    </Comprobante>
  );
}
