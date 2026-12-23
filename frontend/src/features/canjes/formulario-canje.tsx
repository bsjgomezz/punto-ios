"use client";

import Link from "next/link";
import { useCallback, useEffect, useRef, useState, type ChangeEvent, type FormEvent } from "react";
import { obtenerCatalogo, type EquipoPublico } from "@/features/catalogo/api";
import { esDeApple, nombreCompleto } from "@/features/catalogo/equipo";
import { mensajeDeErrorDelPortal } from "@/features/portal/api";
import { tituloSinConexion, usePuedeGuardar } from "@/features/pwa/use-puede-guardar";
import { ApiError, rechazoDelEnvio } from "@/lib/api/client";
import { campoDelError, codigoDeError, crearSolicitudDeCanje, type Canje, type ModeloDeIphone } from "./api";
import { COMENTARIO_MAX, MAXIMO_FOTOS, TIPOS_DE_IMAGEN, imeiEsValido, validarImagen } from "./validaciones";

/** Aviso obligatorio, textual, siempre visible junto a las fotos. */
export const AVISO_FOTOS =
  'Si el dispositivo de las fotos no es el mismo al momento de la compra o se ocultan los "detalles" del mismo, el precio puede variar considerablemente';

/** Por qué no se puede pedir la cotización: el mismo aviso arriba del formulario o al enviarlo. */
export const BLOQUEOS = {
  perfil: {
    texto: "Para pedir la cotización necesitamos tu nombre y tu teléfono.",
    enlace: "Completar mis datos",
    href: "/mi-cuenta?pestana=datos",
  },
  demasiadas: {
    texto: "Ya tenés 3 solicitudes de canje abiertas. Esperá nuestra oferta o cancelá alguna.",
    enlace: "Ver mis canjes",
    href: "/mi-cuenta?pestana=canjes",
  },
} as const;

export type Bloqueo = keyof typeof BLOQUEOS;

type Campo = "interes" | "modelo" | "almacenamiento" | "bateria" | "imei" | "captura" | "fotos" | "comentario";
type Errores = Partial<Record<Campo, string>>;

/** Orden en pantalla: el foco va al primer campo con error. */
const ORDEN: Campo[] = ["interes", "modelo", "almacenamiento", "bateria", "imei", "captura", "fotos", "comentario"];

/** Mismos textos que el backend (`CanjesErrores`). */
const MENSAJES: Record<Campo, string> = {
  interes: 'Ese iPhone ya no está a la venta. Elegí otro o dejalo en "Todavía no elegí".',
  modelo: "Elegí el modelo de tu iPhone.",
  almacenamiento: "Elegí el almacenamiento de tu iPhone.",
  bateria: "Escribí el porcentaje de batería, de 0 a 100.",
  imei: "El IMEI tiene 15 números. Marcá *#06# o andá a Ajustes > General > Información > IMEI.",
  captura: 'Subí la captura del historial de piezas y servicios, o marcá "No me aparece esa sección".',
  fotos: `Podés subir hasta ${MAXIMO_FOTOS} fotos.`,
  comentario: `El comentario admite hasta ${COMENTARIO_MAX} caracteres.`,
};

const CAMPO_DEL_CODIGO: Record<string, Campo> = {
  celular_no_disponible: "interes",
  modelo_invalido: "modelo",
  almacenamiento_invalido: "almacenamiento",
  bateria_invalida: "bateria",
  imei_invalido: "imei",
  captura_requerida: "captura",
  demasiadas_fotos: "fotos",
  comentario_invalido: "comentario",
};

/** Errores de una imagen: el backend dice en `campo` si fue la captura o una foto. */
const MENSAJES_DE_IMAGEN: Record<string, string> = {
  imagen_muy_grande: "Cada imagen puede pesar hasta 10 MB.",
  formato_no_admitido: "Las imágenes tienen que ser JPG, PNG o WebP.",
};

const ERROR_GENERAL = "No pudimos enviar la solicitud. Verificá tu conexión e intentá de nuevo.";
const ACEPTA = TIPOS_DE_IMAGEN.join(",");

type Datos = {
  interes: string;
  modelo: string;
  almacenamiento: string;
  bateria: string;
  imei: string;
  sinHistorial: boolean;
  comentario: string;
};

type ImagenElegida = { id: number; archivo: File };

type Props = {
  modelos: ModeloDeIphone[];
  /** Celular de la tienda de la dirección (`?equipo=`): con el que se entró desde la ficha. Vale solo si sigue disponible. */
  equipoInicial: string | null;
  obtenerToken: () => Promise<string>;
  onCreada: (canje: Canje) => void;
};

/**
 * Formulario del Plan canje: el cliente describe su iPhone usado (modelo, almacenamiento, batería, IMEI, captura del
 * historial de piezas y fotos) para que el local lo cotice. Valida todo antes de enviar y nunca borra lo escrito.
 */
export function FormularioCanje({ modelos, equipoInicial, obtenerToken, onCreada }: Props) {
  const puedeGuardar = usePuedeGuardar();
  const [datos, setDatos] = useState<Datos>({
    interes: equipoInicial ?? "",
    modelo: "",
    almacenamiento: "",
    bateria: "",
    imei: "",
    sinHistorial: false,
    comentario: "",
  });
  const [captura, setCaptura] = useState<ImagenElegida | null>(null);
  const [fotos, setFotos] = useState<ImagenElegida[]>([]);
  const [errores, setErrores] = useState<Errores>({});
  const [errorGeneral, setErrorGeneral] = useState<string | null>(null);
  const [bloqueo, setBloqueo] = useState<Bloqueo | null>(null);
  const [enviando, setEnviando] = useState(false);
  const enviandoAhora = useRef(false);
  const [equipos, setEquipos] = useState<EquipoPublico[]>([]);
  const [versionCatalogo, setVersionCatalogo] = useState(0);
  const proximaImagen = useRef(0);
  // Next conserva el formulario: al entrar desde la ficha de otro iPhone queda elegido ese, sin perder lo demás.
  const [equipoDeLaDireccion, setEquipoDeLaDireccion] = useState(equipoInicial);
  if (equipoInicial !== equipoDeLaDireccion) {
    setEquipoDeLaDireccion(equipoInicial);
    if (equipoInicial) setDatos((actual) => ({ ...actual, interes: equipoInicial }));
  }

  // iPhones de la tienda que se pueden elegir: solo los disponibles. Si el catálogo falla, queda "Todavía no elegí".
  useEffect(() => {
    const control = new AbortController();
    obtenerCatalogo(control.signal).then(
      (lista) => {
        if (!control.signal.aborted) setEquipos(lista.filter((e) => e.estado === "disponible" && esDeApple(e.marca)));
      },
      () => {
        if (!control.signal.aborted) setEquipos([]);
      },
    );
    return () => control.abort();
  }, [versionCatalogo]);

  const interes = equipos.some((e) => e.id === datos.interes) ? datos.interes : "";
  const capacidades = modelos.find((m) => m.codigo === datos.modelo)?.capacidades ?? [];

  /** Cada control se llama `canje-{campo}`. */
  function enfocar(campo: Campo) {
    document.getElementById(`canje-${campo}`)?.focus();
  }

  function limpiarError(...campos: Campo[]) {
    setErrores((actual) => {
      if (!campos.some((c) => actual[c])) return actual;
      const siguiente = { ...actual };
      for (const c of campos) delete siguiente[c];
      return siguiente;
    });
  }

  function cambiar<K extends keyof Datos>(campo: K & Campo, valor: Datos[K]) {
    setDatos((actual) => ({ ...actual, [campo]: valor }));
    limpiarError(campo);
  }

  /** También en la dirección: así, al volver o recargar queda lo elegido, y otro enlace siempre se nota. */
  function cambiarInteres(id: string) {
    cambiar("interes", id);
    window.history.replaceState(null, "", id ? `/plan-canje?${new URLSearchParams({ equipo: id })}` : "/plan-canje");
  }

  function cambiarModelo(codigo: string) {
    const nuevas = modelos.find((m) => m.codigo === codigo)?.capacidades ?? [];
    const conserva = nuevas.includes(datos.almacenamiento);
    setDatos((actual) => ({ ...actual, modelo: codigo, almacenamiento: conserva ? actual.almacenamiento : "" }));
    limpiarError("modelo");
  }

  function crearImagen(archivo: File): ImagenElegida {
    proximaImagen.current += 1;
    return { id: proximaImagen.current, archivo };
  }

  function elegirCaptura(evento: ChangeEvent<HTMLInputElement>) {
    const archivo = evento.target.files?.[0] ?? null;
    // Se vacía para poder volver a elegir el mismo archivo.
    evento.target.value = "";
    if (!archivo) return;
    const problema = validarImagen(archivo);
    if (problema) {
      setErrores((actual) => ({ ...actual, captura: problema }));
      return;
    }
    setCaptura(crearImagen(archivo));
    limpiarError("captura");
  }

  function quitarCaptura() {
    setCaptura(null);
    enfocar("captura");
  }

  function elegirFotos(evento: ChangeEvent<HTMLInputElement>) {
    const nuevos = Array.from(evento.target.files ?? []);
    evento.target.value = "";
    if (nuevos.length === 0) return;
    let problema: string | null = null;
    let lugar = MAXIMO_FOTOS - fotos.length;
    const aceptadas: ImagenElegida[] = [];
    for (const archivo of nuevos) {
      const invalida = validarImagen(archivo);
      if (invalida) {
        problema ??= invalida;
      } else if (lugar <= 0) {
        problema ??= MENSAJES.fotos;
      } else {
        aceptadas.push(crearImagen(archivo));
        lugar -= 1;
      }
    }
    if (aceptadas.length > 0) setFotos([...fotos, ...aceptadas]);
    setErrores((actual) => ({ ...actual, fotos: problema ?? undefined }));
  }

  function quitarFoto(foto: ImagenElegida) {
    setFotos(fotos.filter((f) => f.id !== foto.id));
    limpiarError("fotos");
    enfocar("fotos");
  }

  function validar(): Errores {
    const nuevos: Errores = {};
    if (!modelos.some((m) => m.codigo === datos.modelo)) nuevos.modelo = MENSAJES.modelo;
    if (!capacidades.includes(datos.almacenamiento)) nuevos.almacenamiento = MENSAJES.almacenamiento;
    const bateria = datos.bateria.trim();
    if (!/^\d{1,3}$/.test(bateria) || Number(bateria) > 100) nuevos.bateria = MENSAJES.bateria;
    if (!imeiEsValido(datos.imei)) nuevos.imei = MENSAJES.imei;
    if (!captura && !datos.sinHistorial) nuevos.captura = MENSAJES.captura;
    if (fotos.length > MAXIMO_FOTOS) nuevos.fotos = MENSAJES.fotos;
    if (datos.comentario.length > COMENTARIO_MAX) nuevos.comentario = MENSAJES.comentario;
    return nuevos;
  }

  function mostrarErrores(nuevos: Errores) {
    setErrores(nuevos);
    const primero = ORDEN.find((campo) => nuevos[campo]);
    if (primero) enfocar(primero);
  }

  async function enviar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    if (enviandoAhora.current || !puedeGuardar) return;

    setErrorGeneral(null);
    setBloqueo(null);
    const nuevos = validar();
    mostrarErrores(nuevos);
    if (Object.values(nuevos).some(Boolean)) return;

    enviandoAhora.current = true;
    setEnviando(true);
    try {
      const token = await obtenerToken();
      const canje = await crearSolicitudDeCanje(token, {
        celularInteresId: interes || null,
        modelo: datos.modelo,
        almacenamiento: datos.almacenamiento,
        porcentajeBateria: Number(datos.bateria.trim()),
        imei: datos.imei,
        sinHistorialDePiezas: datos.sinHistorial,
        comentario: datos.comentario.trim() || null,
        captura: captura?.archivo ?? null,
        fotos: fotos.map((f) => f.archivo),
      });
      onCreada(canje);
    } catch (error: unknown) {
      manejarError(error);
    } finally {
      enviandoAhora.current = false;
      setEnviando(false);
    }
  }

  function manejarError(error: unknown) {
    const codigo = codigoDeError(error);
    if (codigo === "perfil_incompleto") return setBloqueo("perfil");
    if (codigo === "demasiadas_solicitudes") return setBloqueo("demasiadas");
    // El tope por día lo explica el servidor: contado en minutos no se entiende.
    if (codigo === "demasiadas_solicitudes_hoy" && error instanceof ApiError && error.problem?.title) {
      return setErrorGeneral(error.problem.title);
    }
    if (error instanceof ApiError && error.status === 429) return setErrorGeneral(mensajeDeErrorDelPortal(error));

    if (codigo && MENSAJES_DE_IMAGEN[codigo]) {
      const campo: Campo = campoDelError(error) === "captura" ? "captura" : "fotos";
      return mostrarErrores({ [campo]: MENSAJES_DE_IMAGEN[codigo] });
    }
    const campo = codigo ? CAMPO_DEL_CODIGO[codigo] : undefined;
    if (campo) {
      if (campo === "interes") {
        // Ese iPhone se vendió o se reservó mientras tanto: se suelta y se vuelve a pedir la lista.
        setDatos((actual) => ({ ...actual, interes: "" }));
        setVersionCatalogo((n) => n + 1);
      }
      return mostrarErrores({ [campo]: MENSAJES[campo] });
    }
    setErrorGeneral(rechazoDelEnvio(error) ?? ERROR_GENERAL);
  }

  const idError = (campo: Campo) => `canje-${campo}-error`;
  const describir = (campo: Campo, ...ayudas: string[]) =>
    [...ayudas, errores[campo] ? idError(campo) : null].filter(Boolean).join(" ") || undefined;
  const invalido = (campo: Campo) => (errores[campo] ? true : undefined);
  const error = (campo: Campo) =>
    errores[campo] ? (
      <span className="cat-campo-error" id={idError(campo)} role="alert">
        {errores[campo]}
      </span>
    ) : null;

  return (
    <form className="cat-formulario" onSubmit={(evento) => void enviar(evento)} noValidate>
      <div className="cat-campos">
        <div className="cat-campo cat-campo-ancho">
          <label htmlFor="canje-interes">iPhone que te interesa (opcional)</label>
          <select
            id="canje-interes"
            value={interes}
            aria-invalid={invalido("interes")}
            aria-describedby={describir("interes")}
            onChange={(e) => cambiarInteres(e.target.value)}
          >
            <option value="">Todavía no elegí</option>
            {equipos.map((equipo) => (
              <option key={equipo.id} value={equipo.id}>
                {nombreCompleto(equipo)}
              </option>
            ))}
          </select>
          {error("interes")}
        </div>

        <div className="cat-campo">
          <label htmlFor="canje-modelo">Modelo de tu iPhone</label>
          <select
            id="canje-modelo"
            value={datos.modelo}
            aria-invalid={invalido("modelo")}
            aria-describedby={describir("modelo")}
            onChange={(e) => cambiarModelo(e.target.value)}
          >
            <option value="">Elegí el modelo</option>
            {modelos.map((modelo) => (
              <option key={modelo.codigo} value={modelo.codigo}>
                {modelo.nombre}
              </option>
            ))}
          </select>
          {error("modelo")}
        </div>

        <div className="cat-campo">
          <label htmlFor="canje-almacenamiento">Almacenamiento</label>
          <select
            id="canje-almacenamiento"
            value={datos.almacenamiento}
            disabled={capacidades.length === 0}
            aria-invalid={invalido("almacenamiento")}
            aria-describedby={describir("almacenamiento")}
            onChange={(e) => cambiar("almacenamiento", e.target.value)}
          >
            <option value="">Elegí el almacenamiento</option>
            {capacidades.map((capacidad) => (
              <option key={capacidad} value={capacidad}>
                {capacidad}
              </option>
            ))}
          </select>
          {error("almacenamiento")}
        </div>

        <div className="cat-campo">
          <label htmlFor="canje-bateria">Condición de la batería (%)</label>
          <input
            id="canje-bateria"
            type="number"
            inputMode="numeric"
            min={0}
            max={100}
            step={1}
            value={datos.bateria}
            aria-invalid={invalido("bateria")}
            aria-describedby={describir("bateria", "canje-bateria-hint")}
            onChange={(e) => cambiar("bateria", e.target.value)}
          />
          <Camino id="canje-bateria-hint" pasos={["Ajustes", "Batería", "Estado y carga", "Capacidad máxima"]} />
          {error("bateria")}
        </div>

        <div className="cat-campo">
          <label htmlFor="canje-imei">IMEI</label>
          <input
            id="canje-imei"
            inputMode="numeric"
            autoComplete="off"
            spellCheck={false}
            maxLength={20}
            value={datos.imei}
            aria-invalid={invalido("imei")}
            aria-describedby={describir("imei", "canje-imei-hint")}
            onChange={(e) => cambiar("imei", e.target.value)}
          />
          <div className="cj-instruccion" id="canje-imei-hint">
            <p>
              Son 15 números. Marcá <strong className="cj-codigo">*#06#</strong> o andá a:
            </p>
            <Camino pasos={["Ajustes", "General", "Información", "IMEI"]} />
          </div>
          {error("imei")}
        </div>

        <div className="cat-campo cat-campo-ancho">
          <label htmlFor="canje-captura">
            {datos.sinHistorial
              ? "Captura del historial de piezas y servicios (opcional)"
              : "Captura del historial de piezas y servicios"}
          </label>
          <SelectorDeArchivo
            id="canje-captura"
            texto={captura ? "Cambiar captura" : "Elegir captura"}
            invalido={invalido("captura")}
            describedBy={describir("captura", "canje-captura-hint")}
            onChange={elegirCaptura}
          />
          {captura && (
            <ul className="cj-miniaturas">
              <Miniatura
                key={captura.id}
                imagen={captura}
                alt="Captura del historial de piezas y servicios elegida"
                quitar="Quitar la captura"
                onQuitar={quitarCaptura}
              />
            </ul>
          )}
          <details className="cj-como-llegar" id="canje-captura-hint">
            <summary>Cómo llegar</summary>
            <div className="cj-instruccion">
              <Camino pasos={["Ajustes", "General", "Información", "Historial de piezas y servicios"]} />
              <p>Sacale una captura de pantalla y subila acá.</p>
            </div>
          </details>
          <label className="cj-casilla">
            <input
              type="checkbox"
              checked={datos.sinHistorial}
              onChange={(e) => {
                setDatos((actual) => ({ ...actual, sinHistorial: e.target.checked }));
                limpiarError("captura");
              }}
            />
            No me aparece esa sección
          </label>
          {error("captura")}
        </div>

        <div className="cat-campo cat-campo-ancho">
          <label htmlFor="canje-fotos">Fotos del equipo (opcional)</label>
          <p className="cj-aviso" role="note" id="canje-fotos-aviso">
            {AVISO_FOTOS}
          </p>
          <SelectorDeArchivo
            id="canje-fotos"
            texto="Agregar fotos"
            multiple
            disabled={fotos.length >= MAXIMO_FOTOS}
            invalido={invalido("fotos")}
            describedBy={describir("fotos", "canje-fotos-aviso", "canje-fotos-hint")}
            onChange={elegirFotos}
          />
          <span className="cat-campo-hint" id="canje-fotos-hint">
            Hasta {MAXIMO_FOTOS} fotos.
          </span>
          {fotos.length > 0 && (
            <ul className="cj-miniaturas">
              {fotos.map((foto, indice) => (
                <Miniatura
                  key={foto.id}
                  imagen={foto}
                  alt={`Foto ${indice + 1} del equipo`}
                  quitar={`Quitar foto ${indice + 1}`}
                  onQuitar={() => quitarFoto(foto)}
                />
              ))}
            </ul>
          )}
          {error("fotos")}
        </div>

        <div className="cat-campo cat-campo-ancho">
          <label htmlFor="canje-comentario">Comentario (opcional)</label>
          <textarea
            id="canje-comentario"
            rows={3}
            maxLength={COMENTARIO_MAX}
            value={datos.comentario}
            aria-invalid={invalido("comentario")}
            aria-describedby={describir("comentario", "canje-comentario-contador")}
            onChange={(e) => cambiar("comentario", e.target.value)}
          />
          {error("comentario")}
          <span className="cat-contador" id="canje-comentario-contador" aria-live="polite">
            {datos.comentario.length}/{COMENTARIO_MAX}
          </span>
        </div>
      </div>

      {bloqueo && (
        <div className="cat-error-general cj-bloqueo" role="alert">
          <p>{BLOQUEOS[bloqueo].texto}</p>
          <Link href={BLOQUEOS[bloqueo].href} className="btn cj-boton">
            {BLOQUEOS[bloqueo].enlace}
          </Link>
        </div>
      )}
      {errorGeneral && (
        <p className="cat-campo-error cat-error-general" role="alert">
          {errorGeneral}
        </p>
      )}

      <div className="cat-form-acciones">
        <button
          type="submit"
          className="cat-boton"
          disabled={enviando || !puedeGuardar}
          title={tituloSinConexion(puedeGuardar)}
        >
          {enviando ? "Enviando…" : "Pedir cotización"}
        </button>
        <span className="cat-campo-hint">Si las fotos son pesadas puede tardar un poco.</span>
      </div>
    </form>
  );
}

/** Camino de Ajustes como pasos numerados ("1 Ajustes › 2 Batería › …"). */
function Camino({ pasos, id }: { pasos: string[]; id?: string }) {
  return (
    <ol className="cj-camino" id={id} aria-label="Cómo llegar">
      {pasos.map((paso) => (
        <li key={paso}>{paso}</li>
      ))}
    </ol>
  );
}

/**
 * Botón para elegir imágenes: el `input type="file"` real queda encima del botón visible (transparente), así se enfoca
 * con el teclado, toma el nombre de la etiqueta del campo y el área táctil es la del botón.
 */
function SelectorDeArchivo({
  id,
  texto,
  multiple = false,
  disabled = false,
  invalido,
  describedBy,
  onChange,
}: {
  id: string;
  texto: string;
  multiple?: boolean;
  disabled?: boolean;
  invalido: true | undefined;
  describedBy: string | undefined;
  onChange: (evento: ChangeEvent<HTMLInputElement>) => void;
}) {
  return (
    <div className="cj-archivo">
      <span className="btn btn-quiet" aria-hidden="true">
        <IconoImagen />
        {texto}
      </span>
      <input
        id={id}
        className="cj-archivo-input"
        type="file"
        accept={ACEPTA}
        multiple={multiple}
        disabled={disabled}
        aria-invalid={invalido}
        aria-describedby={describedBy}
        onChange={onChange}
      />
    </div>
  );
}

function Miniatura({
  imagen,
  alt,
  quitar,
  onQuitar,
}: {
  imagen: ImagenElegida;
  alt: string;
  quitar: string;
  onQuitar: () => void;
}) {
  const { archivo } = imagen;
  // La vista previa (blob: URL) vive lo que la imagen está a la vista: se libera al quitarla o al irse, y si Next vuelve a
  // mostrar la pantalla se crea otra.
  const vistaPrevia = useCallback(
    (img: HTMLImageElement) => {
      const url = URL.createObjectURL(archivo);
      img.src = url;
      return () => URL.revokeObjectURL(url);
    },
    [archivo],
  );
  return (
    <li className="cj-miniatura">
      {/* eslint-disable-next-line @next/next/no-img-element -- vista previa local (blob: URL), next/image no aplica */}
      <img ref={vistaPrevia} alt={alt} />
      <button type="button" className="btn btn-quiet" aria-label={quitar} onClick={onQuitar}>
        Quitar
      </button>
    </li>
  );
}

function IconoImagen() {
  return (
    <svg
      viewBox="0 0 20 20"
      width="18"
      height="18"
      fill="none"
      stroke="currentColor"
      strokeWidth="1.6"
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
      focusable="false"
    >
      <rect x="2.75" y="3.75" width="14.5" height="12.5" rx="2.5" />
      <circle cx="7.25" cy="8" r="1.5" />
      <path d="m17.25 13-4-4-7.5 7.25" />
    </svg>
  );
}
