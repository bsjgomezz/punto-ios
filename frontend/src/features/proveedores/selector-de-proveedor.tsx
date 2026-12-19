"use client";

import { useEffect, useId, useRef, useState, type KeyboardEvent } from "react";
import { MOTIVO_SIN_CONEXION, usePuedeGuardar } from "@/features/pwa/use-puede-guardar";
import { ApiError } from "@/lib/api/client";
import { buscarProveedores, crearProveedor, limpiarNombreDeProveedor, normalizarNombreDeProveedor, type Proveedor } from "./api";

/** Lo escrito en el campo y el proveedor elegido (null hasta que se elige uno de la lista o se agrega). */
export type ValorProveedor = { texto: string; proveedor: Proveedor | null };

export const PROVEEDOR_VACIO: ValorProveedor = { texto: "", proveedor: null };

/** Espera desde la última tecla antes de pedir sugerencias. */
export const ESPERA_SUGERENCIAS_MS = 250;

type Props = {
  valor: ValorProveedor;
  onCambio: (valor: ValorProveedor) => void;
  /** Token para la API; se pide recién al buscar o agregar (nada se carga con la página). */
  obtenerToken: () => Promise<string>;
  disabled?: boolean;
  invalido?: boolean;
  /** Id del mensaje que explica qué falta, para `aria-describedby`. */
  descripcionId?: string;
};

function mensajeDeErrorAlAgregar(error: unknown): string {
  if (error instanceof ApiError && error.status === 403) return "Tu rol no permite agregar proveedores.";
  if (error instanceof ApiError && error.problem?.title) return error.problem.title;
  return "No se pudo agregar el proveedor. Verificá la conexión e intentá de nuevo.";
}

/**
 * Campo de proveedor con sugerencias mientras se escribe (patrón combobox: flechas y Enter para elegir, clic para
 * elegir, Escape para cerrar). Escribir de nuevo borra la elección hasta que se elija otra sugerencia. El botón "+"
 * da de alta lo escrito cuando no coincide con ninguna sugerencia; si el backend avisa que ya existía, elige el existente.
 */
export function SelectorDeProveedor({ valor, onCambio, obtenerToken, disabled = false, invalido = false, descripcionId }: Props) {
  const idListado = useId();
  const puedeGuardar = usePuedeGuardar();
  const [abierto, setAbierto] = useState(false);
  const [sugerencias, setSugerencias] = useState<Proveedor[]>([]);
  // Texto normalizado al que corresponden las sugerencias: mientras se escribe, las viejas no se muestran.
  const [sugerenciasPara, setSugerenciasPara] = useState<string | null>(null);
  const [activo, setActivo] = useState(-1);
  const [agregando, setAgregando] = useState(false);
  const [error, setError] = useState<string | null>(null);
  // El token se pide con la función más reciente sin que cambiarla dispare otra búsqueda.
  const obtenerTokenRef = useRef(obtenerToken);
  useEffect(() => {
    obtenerTokenRef.current = obtenerToken;
  });

  const textoNormalizado = normalizarNombreDeProveedor(valor.texto);

  useEffect(() => {
    if (!abierto) return;
    const controller = new AbortController();
    const temporizador = setTimeout(() => {
      obtenerTokenRef
        .current()
        .then((t) => buscarProveedores(t, valor.texto, controller.signal))
        .then((lista) => {
          setSugerencias(lista);
          setSugerenciasPara(normalizarNombreDeProveedor(valor.texto));
          setActivo(-1);
        })
        .catch(() => {
          if (controller.signal.aborted) return;
          setSugerencias([]);
          setSugerenciasPara(null);
        });
    }, ESPERA_SUGERENCIAS_MS);
    return () => {
      clearTimeout(temporizador);
      controller.abort();
    };
  }, [abierto, valor.texto]);

  const vigentes = sugerenciasPara === textoNormalizado ? sugerencias : [];
  const listaVisible = abierto && !disabled && vigentes.length > 0;
  const hayCoincidenciaExacta = vigentes.some((p) => normalizarNombreDeProveedor(p.nombre) === textoNormalizado);
  const puedeAgregar = !disabled && !agregando && valor.proveedor === null && textoNormalizado !== "" && !hayCoincidenciaExacta;
  const idOpcion = (i: number) => `${idListado}-opcion-${i}`;

  function elegir(proveedor: Proveedor) {
    onCambio({ texto: proveedor.nombre, proveedor });
    setAbierto(false);
    setActivo(-1);
    setError(null);
  }

  function alTeclear(e: KeyboardEvent<HTMLInputElement>) {
    if (e.key === "ArrowDown" || e.key === "ArrowUp") {
      e.preventDefault();
      if (!abierto) {
        setAbierto(true);
        return;
      }
      if (vigentes.length === 0) return;
      const paso = e.key === "ArrowDown" ? 1 : -1;
      setActivo((actual) => (actual + paso + vigentes.length) % vigentes.length);
    } else if (e.key === "Enter" && listaVisible && activo >= 0 && activo < vigentes.length) {
      e.preventDefault();
      elegir(vigentes[activo]);
    } else if (e.key === "Escape" && abierto) {
      e.preventDefault();
      setAbierto(false);
      setActivo(-1);
    }
  }

  async function agregar() {
    const nombre = limpiarNombreDeProveedor(valor.texto);
    if (nombre === "") return;
    setAgregando(true);
    setError(null);
    try {
      const { proveedor } = await crearProveedor(await obtenerTokenRef.current(), nombre);
      elegir(proveedor);
    } catch (e) {
      setError(mensajeDeErrorAlAgregar(e));
    } finally {
      setAgregando(false);
    }
  }

  return (
    <span className="proveedor-campo">
      <span className="proveedor-combo">
        <input
          role="combobox"
          aria-label="Proveedor"
          aria-autocomplete="list"
          aria-expanded={listaVisible}
          aria-controls={idListado}
          aria-activedescendant={listaVisible && activo >= 0 ? idOpcion(activo) : undefined}
          aria-invalid={invalido || undefined}
          aria-describedby={descripcionId}
          autoComplete="off"
          placeholder="Buscá o agregá"
          value={valor.texto}
          disabled={disabled}
          onFocus={() => setAbierto(true)}
          onBlur={() => {
            setAbierto(false);
            setActivo(-1);
          }}
          onChange={(e) => {
            // Escribir de nuevo borra la elección: hay que volver a elegir de la lista (o agregarlo).
            onCambio({ texto: e.target.value, proveedor: null });
            setAbierto(true);
            setActivo(-1);
            setError(null);
          }}
          onKeyDown={alTeclear}
        />
        {listaVisible && (
          <ul id={idListado} role="listbox" aria-label="Proveedores sugeridos" className="proveedor-sugerencias">
            {vigentes.map((p, i) => (
              <li
                key={p.id}
                id={idOpcion(i)}
                role="option"
                aria-selected={i === activo}
                // Sin esto el campo pierde el foco (y la lista se cierra) antes del clic.
                onMouseDown={(e) => e.preventDefault()}
                onClick={() => elegir(p)}
              >
                {p.nombre}
              </li>
            ))}
          </ul>
        )}
        <button
          type="button"
          className="boton-agregar-proveedor"
          aria-label="Agregar proveedor"
          title={puedeGuardar ? "Agregar proveedor" : MOTIVO_SIN_CONEXION}
          disabled={!puedeAgregar || !puedeGuardar}
          onClick={() => void agregar()}
        >
          <svg aria-hidden="true" viewBox="0 0 20 20" width="16" height="16" fill="none">
            <path d="M10 4v12M4 10h12" stroke="currentColor" strokeWidth="2" strokeLinecap="round" />
          </svg>
        </button>
      </span>
      {error && (
        <span className="form-error proveedor-error" role="alert">
          {error}
        </span>
      )}
    </span>
  );
}
