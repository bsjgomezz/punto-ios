"use client";

import { EnlaceEnTexto } from "@/components/enlace-en-texto";
import { useEffect, useRef, useState } from "react";
import { usePermisosDeSesion } from "@/features/auth/permisos-de-sesion";
import { DialogoConfirmacion } from "@/features/cuenta/dialogo-confirmacion";
import { tituloSinConexion, usePuedeGuardar } from "@/features/pwa/use-puede-guardar";
import type { ComentarioDelLocal, TipoDeCompra } from "./api";
import { Estrellas } from "./estrellas";
import { textoDeMotivo, textoParaMostrar } from "./textos";

const formatoFecha = new Intl.DateTimeFormat("es-AR", { dateStyle: "medium" });

/** Dónde se ve cada compra y con qué permiso. */
const COMPRAS: Record<TipoDeCompra, { nombre: string; permiso: string; ruta: string }> = {
  reparacion: { nombre: "Orden", permiso: "reparaciones.ver", ruta: "/reparaciones/" },
  pedido: { nombre: "Pedido", permiso: "pedidos.ver", ruta: "/pedidos/" },
  venta: { nombre: "Venta", permiso: "ventas_mostrador.registrar", ruta: "/mostrador?venta=" },
  celular: { nombre: "Venta de celular", permiso: "celulares.ver", ruta: "/celulares/" },
};

/** "Orden 1042", con enlace si el usuario puede ver esa pantalla. */
function Compra({ tipo, id, numero }: ComentarioDelLocal["referencia"]) {
  const permisos = usePermisosDeSesion();
  const { nombre, permiso, ruta } = COMPRAS[tipo];
  const texto = numero === null ? nombre : `${nombre} ${numero}`;
  return permisos?.includes(permiso) ? <EnlaceEnTexto href={`${ruta}${encodeURIComponent(id)}`}>{texto}</EnlaceEnTexto> : texto;
}

/** Un comentario en Ajustes: Borrar (con confirmación) si está publicado, Volver a mostrar si está borrado. */
export function FilaDeComentario({
  comentario,
  onBorrar,
  onMostrar,
}: {
  comentario: ComentarioDelLocal;
  /** Las dos rechazan si no se pudo. */
  onBorrar: (comentario: ComentarioDelLocal) => Promise<void>;
  onMostrar: (comentario: ComentarioDelLocal) => Promise<void>;
}) {
  const { nombre, estrellas, texto, fecha, referencia, estado, borradoEn, borradoPor } = comentario;
  const puedeGuardar = usePuedeGuardar();
  const [confirmando, setConfirmando] = useState(false);
  const [ocupado, setOcupado] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const enCurso = useRef(false);

  // Al cerrar la confirmación, el foco vuelve al botón que la abrió.
  const boton = useRef<HTMLButtonElement>(null);
  const enfocar = useRef(false);
  useEffect(() => {
    if (!enfocar.current || !boton.current) return;
    enfocar.current = false;
    boton.current.focus();
  });

  async function correr(accion: (comentario: ComentarioDelLocal) => Promise<void>, siFalla: string) {
    if (enCurso.current) return;
    enCurso.current = true;
    setOcupado(true);
    setError(null);
    try {
      await accion(comentario);
    } catch {
      enfocar.current = true;
      setError(siFalla);
    } finally {
      enCurso.current = false;
      setOcupado(false);
      setConfirmando(false);
    }
  }

  const borrado = estado === "borrado";
  return (
    <li className="com-fila">
      <p className="com-fila-cabeza">
        <strong className="client-name">{nombre}</strong>
        <Estrellas cantidad={estrellas} />
      </p>
      <p className="com-texto">{textoParaMostrar(texto)}</p>
      <p className="client-meta">
        {textoDeMotivo(comentario)} · <Compra {...referencia} /> · <time dateTime={fecha}>{formatoFecha.format(new Date(fecha))}</time>
      </p>
      {borrado && borradoEn && (
        <p className="client-meta">
          {borradoPor ? `Lo borró ${borradoPor}` : "Borrado"} el {formatoFecha.format(new Date(borradoEn))}
        </p>
      )}
      {error && (
        <p className="form-error" role="alert">
          {error}
        </p>
      )}
      {confirmando ? (
        <DialogoConfirmacion
          titulo={`¿Borrar el comentario de ${nombre}?`}
          textoConfirmar="Sí, borrar"
          ocupado={ocupado}
          textoOcupado="Borrando…"
          onConfirmar={() => void correr(onBorrar, "No se pudo borrar: se sigue viendo en la página. Probá de nuevo.")}
          onVolver={() => {
            enfocar.current = true;
            setConfirmando(false);
          }}
        >
          <p>Se quita de la página ahora. Si te arrepentís, lo volvés a mostrar desde Borrados.</p>
        </DialogoConfirmacion>
      ) : (
        <div className="form-actions">
          <button
            ref={boton}
            type="button"
            className="btn btn-quiet com-fila-boton"
            disabled={ocupado || !puedeGuardar}
            title={tituloSinConexion(puedeGuardar)}
            onClick={() => {
              setError(null);
              if (borrado) void correr(onMostrar, "No se pudo volver a mostrar. Probá de nuevo.");
              else setConfirmando(true);
            }}
          >
            {borrado ? "Volver a mostrar" : "Borrar"} <span className="sr-only">el comentario de {nombre}</span>
          </button>
        </div>
      )}
    </li>
  );
}
