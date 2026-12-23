"use client";

import { useState, type FormEvent, type ReactNode } from "react";
import { useAuth } from "@/features/auth/auth-provider";
import { MODELOS_SUGERIDOS } from "@/features/dispositivos/campos-equipo";
import { ApiError } from "@/lib/api/client";
import { LIMITES, TIPOS_SIN_REPUESTO, type DatosProducto, type Producto } from "./api";
import { tituloSinConexion, usePuedeGuardar } from "@/features/pwa/use-puede-guardar";

type Props = {
  titulo: string;
  etiquetaGuardar: string;
  /** Producto a editar; sin él es un alta (queda en borrador). */
  inicial?: Producto;
  guardar: (token: string, datos: DatosProducto) => Promise<Producto>;
  onGuardado: (producto: Producto) => void;
  onCancelar: () => void;
  /** Lo que va al lado de "Modelos compatibles" (en la ficha: las fotos). */
  junto?: ReactNode;
  /** "accesorio" o "repuesto", para los mensajes. */
  singular?: string;
  /** Tipo fijo (Repuestos): sin selector de tipo. */
  tipoFijo?: string;
};

function mensajeDeError(error: unknown, editando: boolean, singular: string): string {
  if (error instanceof ApiError && error.status === 403) {
    return editando ? `Tu rol no permite editar ${singular}s.` : `Tu rol no permite cargar ${singular}s.`;
  }
  if (error instanceof ApiError && error.status >= 400 && error.status < 500) return error.message;
  return `No se pudo guardar el ${singular}. Verificá la conexión e intentá de nuevo.`;
}

/** Datos de un accesorio (producto), para el alta y la edición. Las variantes, el stock y las fotos van aparte. */
export function AccesorioForm({
  titulo,
  etiquetaGuardar,
  inicial,
  guardar,
  onGuardado,
  onCancelar,
  junto,
  singular = "accesorio",
  tipoFijo,
}: Props) {
  const { user } = useAuth();
  const puedeGuardar = usePuedeGuardar();
  const editando = inicial !== undefined;
  const [modelos, setModelos] = useState<string[]>(inicial?.modelosCompatibles ?? []);
  const [nuevoModelo, setNuevoModelo] = useState("");
  const [enviando, setEnviando] = useState(false);
  const [error, setError] = useState<string | null>(null);

  /** Suma el modelo escrito (sin repetir, sin distinguir mayúsculas). Devuelve la lista resultante o un error. */
  function sumarModelo(lista: string[], texto: string): string[] | string {
    const modelo = texto.trim();
    if (!modelo) return lista;
    if (modelo.length < LIMITES.modeloMin || modelo.length > LIMITES.modeloMax) {
      return `Cada modelo compatible tiene que tener entre ${LIMITES.modeloMin} y ${LIMITES.modeloMax} caracteres.`;
    }
    if (lista.some((m) => m.toLowerCase() === modelo.toLowerCase())) return lista;
    if (lista.length >= LIMITES.modelosMax) return `Se pueden cargar hasta ${LIMITES.modelosMax} modelos compatibles.`;
    return [...lista, modelo];
  }

  function agregarModelo() {
    const resultado = sumarModelo(modelos, nuevoModelo);
    if (typeof resultado === "string") return setError(resultado);
    setError(null);
    setModelos(resultado);
    setNuevoModelo("");
  }

  async function onSubmit(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    if (!user) return;
    const datos = new FormData(evento.currentTarget);
    const texto = (campo: string) => String(datos.get(campo) ?? "").trim();

    const tipo = tipoFijo ?? texto("tipo");
    const nombre = texto("nombre");
    // Lo que quedó escrito en el campo de modelos también cuenta.
    const lista = sumarModelo(modelos, nuevoModelo);

    if (!tipo) return setError("Elegí el tipo de accesorio.");
    if (nombre.length < LIMITES.nombreMin || nombre.length > LIMITES.nombreMax) {
      return setError(`El nombre tiene que tener entre ${LIMITES.nombreMin} y ${LIMITES.nombreMax} caracteres.`);
    }
    if (typeof lista === "string") return setError(lista);

    setEnviando(true);
    setError(null);
    try {
      const producto = await guardar(await user.getIdToken(), {
        tipo,
        nombre,
        marca: texto("marca") || undefined,
        descripcion: texto("descripcion") || undefined,
        modelosCompatibles: lista,
      });
      // El formulario se cierra o se va a la ficha: el botón queda apagado hasta entonces, para no guardar dos veces.
      onGuardado(producto);
    } catch (e) {
      setError(mensajeDeError(e, editando, singular));
      setEnviando(false);
    }
  }

  return (
    <form className="client-form" onSubmit={(e) => void onSubmit(e)} aria-label={titulo}>
      <h2 className="client-form-title">{titulo}</h2>

      <div className="form-grid">
        {!tipoFijo && (
          <div className="field">
            <label htmlFor="accesorio-tipo">Tipo</label>
            <select id="accesorio-tipo" name="tipo" required defaultValue={inicial?.tipo ?? ""}>
              <option value="">Elegí el tipo</option>
              {TIPOS_SIN_REPUESTO.map((t) => (
                <option key={t.codigo} value={t.codigo}>
                  {t.nombre}
                </option>
              ))}
            </select>
          </div>
        )}
        <div className="field">
          <label htmlFor="accesorio-nombre">Nombre</label>
          <input
            id="accesorio-nombre"
            name="nombre"
            required
            minLength={LIMITES.nombreMin}
            maxLength={LIMITES.nombreMax}
            defaultValue={inicial?.nombre}
            placeholder="Funda de silicona MagSafe"
          />
        </div>
        <div className="field">
          <label htmlFor="accesorio-marca">Marca (opcional)</label>
          <input id="accesorio-marca" name="marca" maxLength={LIMITES.marcaMax} defaultValue={inicial?.marca ?? ""} />
        </div>
        <div className="field field-wide">
          <label htmlFor="accesorio-descripcion">Descripción (opcional)</label>
          <textarea
            id="accesorio-descripcion"
            name="descripcion"
            rows={3}
            maxLength={LIMITES.descripcionMax}
            defaultValue={inicial?.descripcion ?? ""}
          />
        </div>
        <div className={junto ? "field-wide ficha-par" : "field-wide ficha-par ficha-par-sola"}>
          <div className="field">
            <label htmlFor="accesorio-modelo">Modelos compatibles</label>
            {modelos.length > 0 ? (
              <div className="chips" role="list" aria-label="Modelos compatibles">
                {modelos.map((modelo) => (
                  <span key={modelo} className="chip" role="listitem">
                    <span>
                      {modelo}{" "}
                      <button
                        type="button"
                        className="chip-quitar"
                        aria-label={`Quitar ${modelo}`}
                        disabled={enviando}
                        onClick={() => setModelos((actual) => actual.filter((m) => m !== modelo))}
                      >
                        ×
                      </button>
                    </span>
                  </span>
                ))}
              </div>
            ) : (
              <p className="client-meta">Sin modelos: sirve para cualquier iPhone (universal).</p>
            )}
            <div className="form-actions">
              <input
                id="accesorio-modelo"
                value={nuevoModelo}
                maxLength={LIMITES.modeloMax}
                list="accesorio-modelos"
                disabled={enviando}
                placeholder="Ej.: iPhone 13"
                onChange={(e) => setNuevoModelo(e.target.value)}
                onKeyDown={(e) => {
                  if (e.key === "Enter") {
                    e.preventDefault();
                    agregarModelo();
                  }
                }}
              />
              <button type="button" className="btn btn-quiet" disabled={!nuevoModelo.trim() || enviando} onClick={agregarModelo}>
                Agregar modelo
              </button>
            </div>
          </div>
          {junto}
        </div>
      </div>

      {error && (
        <p className="form-error" role="alert">
          {error}
        </p>
      )}

      <div className="form-actions">
        <button type="submit" className="btn" disabled={enviando || !puedeGuardar} title={tituloSinConexion(puedeGuardar)}>
          {enviando ? "Guardando…" : etiquetaGuardar}
        </button>
        <button type="button" className="btn btn-quiet" onClick={onCancelar}>
          Cancelar
        </button>
      </div>

      <datalist id="accesorio-modelos">
        {MODELOS_SUGERIDOS.map((m) => (
          <option key={m} value={m} />
        ))}
      </datalist>
    </form>
  );
}
