"use client";

import { EnlaceEnTexto } from "@/components/enlace-en-texto";
import { useState, type FormEvent } from "react";
import { CampoMonto } from "@/components/campo-monto";
import { montoParaCampo, parsearEntero, parsearMonto } from "@/features/accesorios/monto";
import { useAuth } from "@/features/auth/auth-provider";
import { ALMACENAMIENTOS, MODELOS_SUGERIDOS } from "@/features/dispositivos/campos-equipo";
import { PrecioFijo } from "@/features/precios/precio-fijo";
import { guardarSinTocarElPrecio } from "@/features/precios/reglas";
import { ApiError } from "@/lib/api/client";
import {
  ACCESORIOS,
  ESTADOS_FISICOS,
  montoEnRango,
  nombreDeEstadoCelular,
  type Celular,
  type CelularDuplicado,
  type DatosCelular,
} from "./api";
import { tituloSinConexion, usePuedeGuardar } from "@/features/pwa/use-puede-guardar";

type Props = {
  titulo: string;
  etiquetaGuardar: string;
  /** Ficha a editar; sin ella es un alta (el IMEI es obligatorio). */
  inicial?: Celular;
  /** `precios.definir`: sin él el precio se lee y no se cambia, y uno nuevo queda sin precio. */
  puedeDefinirPrecio: boolean;
  /** `imei` vacío en una edición = dejar el IMEI como está. */
  guardar: (token: string, datos: DatosCelular, imei: string) => Promise<Celular>;
  onGuardado: (celular: Celular) => void;
  onCancelar: () => void;
};

type Aviso = { kind: "error"; mensaje: string } | { kind: "imei"; otro: CelularDuplicado | null };

function mensajeDeError(error: unknown, editando: boolean): Aviso {
  if (error instanceof ApiError && error.problem?.codigo === "imei_duplicado") {
    return { kind: "imei", otro: (error.problem.celular as CelularDuplicado | null) ?? null };
  }
  if (error instanceof ApiError && error.status === 403) {
    return { kind: "error", mensaje: editando ? "Tu rol no permite editar celulares." : "Tu rol no permite cargar celulares." };
  }
  if (error instanceof ApiError && error.status >= 400 && error.status < 500) return { kind: "error", mensaje: error.message };
  return { kind: "error", mensaje: "No se pudo guardar el celular. Verificá la conexión e intentá de nuevo." };
}

/** Formulario de la ficha de un celular en venta, para el alta y la edición. */
export function CelularForm({ titulo, etiquetaGuardar, inicial, puedeDefinirPrecio, guardar, onGuardado, onCancelar }: Props) {
  const { user } = useAuth();
  const puedeGuardar = usePuedeGuardar();
  const editando = inicial !== undefined;
  const [enviando, setEnviando] = useState(false);
  const [aviso, setAviso] = useState<Aviso | null>(null);
  const [precioTexto, setPrecioTexto] = useState(() => montoParaCampo(inicial?.precioVenta));

  async function onSubmit(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    if (!user) return;
    const datos = new FormData(evento.currentTarget);
    const texto = (campo: string) => String(datos.get(campo) ?? "").trim();

    const imei = texto("imei");
    const estadoFisico = texto("estadoFisico");
    const bateria = texto("saludBateria");
    const saludBateria = bateria === "" ? undefined : parsearEntero(bateria);
    const precioVenta = puedeDefinirPrecio ? parsearMonto(precioTexto) : (inicial?.precioVenta ?? undefined);

    // Los mismos controles que hace el backend, para avisar antes de enviar.
    if (!editando && !imei) return setAviso({ kind: "error", mensaje: "El IMEI es obligatorio." });
    if (!estadoFisico) return setAviso({ kind: "error", mensaje: "Elegí el estado físico del equipo." });
    if (saludBateria !== undefined && (!Number.isInteger(saludBateria) || saludBateria < 0 || saludBateria > 100)) {
      return setAviso({ kind: "error", mensaje: "La salud de la batería va de 0 a 100 %." });
    }
    if (precioVenta !== undefined && (!(precioVenta > 0) || !montoEnRango(precioVenta))) {
      return setAviso({
        kind: "error",
        mensaje: 'El precio de venta tiene que ser mayor a cero, escrito como "40.000" o "1.500,50", y no puede superar 99.999.999,99.',
      });
    }

    setEnviando(true);
    setAviso(null);
    try {
      const token = await user.getIdToken();
      const ficha: DatosCelular = {
        marca: texto("marca"),
        modelo: texto("modelo"),
        almacenamiento: texto("almacenamiento"),
        color: texto("color") || undefined,
        estadoFisico,
        saludBateria,
        defectos: texto("defectos") || undefined,
        accesorios: datos.getAll("accesorios").map(String),
        otrosAccesorios: texto("otrosAccesorios") || undefined,
        precioVenta,
      };
      const celular = puedeDefinirPrecio
        ? await guardar(token, ficha, imei)
        : await guardarSinTocarElPrecio(
            () => guardar(token, ficha, imei),
            () => guardar(token, { ...ficha, precioVenta: undefined }, imei),
          );
      // El formulario se cierra o se va a la ficha: el botón queda apagado hasta entonces, para no guardar dos veces.
      onGuardado(celular);
    } catch (error) {
      setAviso(mensajeDeError(error, editando));
      setEnviando(false);
    }
  }

  return (
    <form className="client-form" onSubmit={(e) => void onSubmit(e)} aria-label={titulo}>
      <h2 className="client-form-title">{titulo}</h2>

      <div className="form-grid">
        <div className="field">
          <label htmlFor="celular-marca">Marca</label>
          <input id="celular-marca" name="marca" required maxLength={50} defaultValue={inicial?.marca ?? "Apple"} />
        </div>
        <div className="field">
          <label htmlFor="celular-modelo">Modelo</label>
          <input
            id="celular-modelo"
            name="modelo"
            required
            maxLength={100}
            list="celular-modelos"
            defaultValue={inicial?.modelo}
            placeholder="iPhone 13 Pro"
          />
        </div>
        <div className="field">
          <label htmlFor="celular-almacenamiento">Almacenamiento</label>
          <input
            id="celular-almacenamiento"
            name="almacenamiento"
            required
            maxLength={30}
            list="celular-almacenamientos"
            defaultValue={inicial?.almacenamiento}
            placeholder="128 GB"
          />
        </div>
        <div className="field">
          <label htmlFor="celular-color">Color (opcional)</label>
          <input id="celular-color" name="color" maxLength={50} defaultValue={inicial?.color ?? ""} />
        </div>
        <div className="field">
          <label htmlFor="celular-estado-fisico">Estado físico</label>
          <select id="celular-estado-fisico" name="estadoFisico" required defaultValue={inicial?.estadoFisico ?? ""}>
            <option value="">Elegí el estado físico</option>
            {ESTADOS_FISICOS.map((e) => (
              <option key={e.codigo} value={e.codigo}>
                {e.nombre}
              </option>
            ))}
          </select>
        </div>
        <div className="field">
          <label htmlFor="celular-bateria">Salud de batería en % (opcional)</label>
          <input
            id="celular-bateria"
            name="saludBateria"
            type="number"
            inputMode="numeric"
            min={0}
            max={100}
            step={1}
            defaultValue={inicial?.saludBateria ?? ""}
          />
        </div>
        {puedeDefinirPrecio ? (
          <CampoMonto id="celular-precio" etiqueta="Precio de venta" valor={precioTexto} onCambio={setPrecioTexto} />
        ) : (
          <PrecioFijo
            etiqueta="Precio de venta"
            monto={inicial?.precioVenta ?? null}
            nota={editando ? undefined : "Lo pone Gestión. Hasta entonces no se puede publicar ni vender."}
          />
        )}
        <div className="field field-wide">
          <label htmlFor="celular-imei">{editando ? "IMEI nuevo (opcional)" : "IMEI"}</label>
          <input
            id="celular-imei"
            name="imei"
            required={!editando}
            maxLength={40}
            autoComplete="off"
            spellCheck={false}
            placeholder={
              editando ? `Sin cambios (termina en ${inicial.imeiEnmascarado.slice(-4)})` : "Marcá *#06# en el equipo para verlo"
            }
          />
        </div>
        <div className="field field-wide">
          <label htmlFor="celular-defectos">Defectos (opcional)</label>
          <textarea id="celular-defectos" name="defectos" rows={2} maxLength={1000} defaultValue={inicial?.defectos ?? ""} />
        </div>
      </div>

      <fieldset className="equipo-fieldset">
        <legend>Accesorios que incluye</legend>
        <div className="chips">
          {ACCESORIOS.map((a) => (
            <label key={a.codigo} className="chip">
              <input
                type="checkbox"
                name="accesorios"
                value={a.codigo}
                defaultChecked={inicial?.accesorios.includes(a.codigo) ?? false}
              />
              <span>{a.nombre}</span>
            </label>
          ))}
        </div>
        <div className="field field-wide">
          <label htmlFor="celular-otros-accesorios">Otros accesorios (opcional)</label>
          <input
            id="celular-otros-accesorios"
            name="otrosAccesorios"
            maxLength={200}
            defaultValue={inicial?.otrosAccesorios ?? ""}
          />
        </div>
      </fieldset>

      {aviso?.kind === "imei" && (
        <div className="dup-warning" role="alert">
          <p>
            Ese IMEI ya está cargado en otro celular en venta
            {aviso.otro ? (
              <>
                :{" "}
                <EnlaceEnTexto href={`/celulares/${aviso.otro.id}`}>
                  {aviso.otro.marca} {aviso.otro.modelo} {aviso.otro.almacenamiento}
                </EnlaceEnTexto>{" "}
                ({nombreDeEstadoCelular(aviso.otro.estado)})
              </>
            ) : null}
            . Revisá el número: no se puede repetir mientras el otro no esté archivado.
          </p>
        </div>
      )}

      {aviso?.kind === "error" && (
        <p className="form-error" role="alert">
          {aviso.mensaje}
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

      <datalist id="celular-modelos">
        {MODELOS_SUGERIDOS.map((m) => (
          <option key={m} value={m} />
        ))}
      </datalist>
      <datalist id="celular-almacenamientos">
        {ALMACENAMIENTOS.map((a) => (
          <option key={a} value={a} />
        ))}
      </datalist>
    </form>
  );
}
