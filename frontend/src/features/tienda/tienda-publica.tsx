"use client";

import { useRouter, useSearchParams } from "next/navigation";
import { useEffect, useMemo, useState, useSyncExternalStore } from "react";
import { BotonWhatsApp } from "@/features/catalogo/boton-whatsapp";
import { linkDeWhatsApp } from "@/lib/whatsapp";
import { obtenerAccesorios, obtenerModelos, type AccesorioPublico } from "./api";
import { mismoModelo, textoDeCantidad, tiposPresentes, type OpcionDeTipo } from "./accesorio";
import { leerModeloRecordado, recordarModelo, suscribirModeloRecordado } from "./modelo-recordado";
import { TarjetaAccesorio, TarjetaAccesorioEsqueleto } from "./tarjeta-accesorio";

/** Tarjetas vacías mientras carga: 10 llenan filas completas de 2 y 5 columnas (con 3 o 4, el CSS muestra 9 u 8). */
export const LUGARES_AL_CARGAR = 10;

const TEXTO_ERROR = "No pudimos cargar los accesorios. Probá de nuevo en unos minutos.";

type Resultado = { clave: string; tipo: "listo"; accesorios: AccesorioPublico[] } | { clave: string; tipo: "error" };

/** Sin `window` (prerender) todavía no se sabe qué modelo recuerda el navegador. */
const sinRecuerdoEnServidor = () => undefined;

/** Título y bajada de la tienda; también van en el esqueleto que se ve antes de leer `?modelo=`. */
export function CabeceraTienda() {
  return (
    <div className="cat-cabecera">
      <h1 className="cat-titular tie-titular">Accesorios para tu iPhone.</h1>
      <p className="cat-bajada">Cargadores, cables, fundas, vidrios templados y más, en nuestro local de San Justo.</p>
    </div>
  );
}

/** Grilla de esqueletos: mientras carga la lista, y como fallback del Suspense de la página. */
export function GrillaCargando() {
  return (
    <div className="tie-grilla" aria-busy="true">
      <p className="sr-only" role="status">
        Cargando accesorios…
      </p>
      {Array.from({ length: LUGARES_AL_CARGAR }, (_, i) => (
        <TarjetaAccesorioEsqueleto key={i} />
      ))}
    </div>
  );
}

/**
 * Tienda pública de accesorios. Lo memorable es la elección del iPhone: una fila de chips grandes (de `/modelos`) +
 * "Todos", fija arriba al hacer scroll. El modelo elegido vive en `?modelo=` (se puede compartir) y se recuerda en el
 * navegador; con un modelo, el backend devuelve lo compatible con él y lo universal. Debajo, pestañas de tipo (las que
 * hay en la lista) y la grilla.
 */
export function TiendaPublica() {
  const router = useRouter();
  const parametros = useSearchParams();
  const modeloEnUrl = parametros.get("modelo")?.trim() || null;
  const recordado = useSyncExternalStore(suscribirModeloRecordado, leerModeloRecordado, sinRecuerdoEnServidor);

  /** El de la URL manda; si no hay, el recordado. undefined = todavía no se sabe (prerender / hidratación). */
  const modelo: string | null | undefined = modeloEnUrl ?? recordado;

  const [modelos, setModelos] = useState<string[]>([]);
  const [resultado, setResultado] = useState<Resultado | null>(null);
  const [intento, setIntento] = useState(0);
  const [tipo, setTipo] = useState<string | null>(null);

  // Un modelo que llega por la URL (link compartido) se recuerda. Solo cuando cambia la URL: al tocar "Todos" el recuerdo
  // se borra antes de que la URL se actualice, y no hay que volver a escribirlo.
  useEffect(() => {
    if (modeloEnUrl && !mismoModelo(modeloEnUrl, leerModeloRecordado())) recordarModelo(modeloEnUrl);
  }, [modeloEnUrl]);

  // Uno recordado se pasa a la URL, para que lo que se ve se pueda compartir.
  useEffect(() => {
    if (!modeloEnUrl && recordado) {
      router.replace(`/tienda?${new URLSearchParams({ modelo: recordado })}`, { scroll: false });
    }
  }, [modeloEnUrl, recordado, router]);

  useEffect(() => {
    const control = new AbortController();
    obtenerModelos(control.signal).then(
      (lista) => {
        if (!control.signal.aborted && Array.isArray(lista)) setModelos(lista);
      },
      () => undefined, // Sin modelos no hay chips; la grilla anda igual.
    );
    return () => control.abort();
  }, []);

  const clave = modelo === undefined ? null : `${modelo ?? ""}\u0000${intento}`;

  useEffect(() => {
    if (clave === null || modelo === undefined) return;
    const control = new AbortController();
    obtenerAccesorios(modelo, control.signal).then(
      (accesorios) => {
        if (!control.signal.aborted) setResultado({ clave, tipo: "listo", accesorios });
      },
      () => {
        if (!control.signal.aborted) setResultado({ clave, tipo: "error" });
      },
    );
    return () => control.abort();
  }, [clave, modelo]);

  const vigente = resultado !== null && resultado.clave === clave ? resultado : null;
  const accesorios = useMemo(() => (vigente?.tipo === "listo" ? vigente.accesorios : []), [vigente]);
  const tipos = useMemo(() => tiposPresentes(accesorios), [accesorios]);
  const tipoElegido = tipo !== null && tipos.some((t) => t.codigo === tipo) ? tipo : null;
  const visibles = useMemo(
    () => (tipoElegido === null ? accesorios : accesorios.filter((a) => a.tipo === tipoElegido)),
    [accesorios, tipoElegido],
  );

  /** Chips: los modelos de `/modelos`; si el elegido (de un link o recordado) no está, se suma para poder verlo y soltarlo. */
  const chips = useMemo(() => {
    if (!modelo || modelos.some((m) => mismoModelo(m, modelo))) return modelos;
    return [modelo, ...modelos];
  }, [modelos, modelo]);

  function elegirModelo(nuevo: string | null) {
    recordarModelo(nuevo);
    const destino = nuevo ? `/tienda?${new URLSearchParams({ modelo: nuevo })}` : "/tienda";
    router.replace(destino, { scroll: false });
  }

  function reintentar() {
    setIntento((n) => n + 1);
  }

  return (
    <>
      <CabeceraTienda />

      {chips.length > 0 && <ElegirModelo modelos={chips} elegido={modelo ?? null} onElegir={elegirModelo} />}

      {vigente === null && <GrillaCargando />}

      {vigente?.tipo === "error" && (
        <div className="cat-aviso" role="alert">
          <p>{TEXTO_ERROR}</p>
          <button type="button" className="btn" onClick={reintentar}>
            Reintentar
          </button>
        </div>
      )}

      {vigente?.tipo === "listo" &&
        (accesorios.length === 0 ? (
          <TiendaVacia modelo={modelo ?? null} onVerTodos={() => elegirModelo(null)} />
        ) : (
          <>
            <div className="tie-tipos-fila">
              {tipos.length > 1 && <PestanasDeTipo tipos={tipos} elegido={tipoElegido} onElegir={setTipo} />}
              <p className="cat-cantidad" aria-live="polite">
                {textoDeCantidad(visibles.length)}
              </p>
            </div>
            <ul className="tie-grilla" aria-label="Accesorios">
              {visibles.map((accesorio, i) => (
                <li key={accesorio.id}>
                  <TarjetaAccesorio accesorio={accesorio} indice={i} />
                </li>
              ))}
            </ul>
          </>
        ))}
    </>
  );
}

/** Fila de chips grandes, fija arriba. Con un modelo elegido, dice para cuál se está mostrando. */
function ElegirModelo({
  modelos,
  elegido,
  onElegir,
}: {
  modelos: string[];
  elegido: string | null;
  onElegir: (modelo: string | null) => void;
}) {
  return (
    <div className="cat-filtros tie-modelos">
      <p className="tie-modelos-pregunta" id="tie-modelos-pregunta">
        ¿Qué iPhone tenés?
      </p>
      <div className="cat-chips tie-chips" role="group" aria-labelledby="tie-modelos-pregunta">
        <button type="button" className="cat-chip tie-chip" aria-pressed={elegido === null} onClick={() => onElegir(null)}>
          Todos
        </button>
        {modelos.map((modelo) => {
          const activo = mismoModelo(modelo, elegido);
          return (
            <button
              key={modelo}
              type="button"
              className="cat-chip tie-chip"
              aria-pressed={activo}
              onClick={() => onElegir(activo ? null : modelo)}
            >
              {modelo}
            </button>
          );
        })}
      </div>
      {elegido && (
        <p className="tie-mostrando" aria-live="polite">
          Mostrando accesorios para <strong>{elegido}</strong>
        </p>
      )}
    </div>
  );
}

/** Filtros de tipo como pestañas de texto (botones de alternar: filtran la misma grilla). */
function PestanasDeTipo({
  tipos,
  elegido,
  onElegir,
}: {
  tipos: OpcionDeTipo[];
  elegido: string | null;
  onElegir: (tipo: string | null) => void;
}) {
  return (
    <div className="tie-tipos" role="group" aria-label="Tipo de accesorio">
      <button type="button" className="tie-tipo-pestana" aria-pressed={elegido === null} onClick={() => onElegir(null)}>
        Todos
      </button>
      {tipos.map((t) => (
        <button
          key={t.codigo}
          type="button"
          className="tie-tipo-pestana"
          aria-pressed={elegido === t.codigo}
          onClick={() => onElegir(t.codigo)}
        >
          {t.nombre}
        </button>
      ))}
    </div>
  );
}

function TiendaVacia({ modelo, onVerTodos }: { modelo: string | null; onVerTodos: () => void }) {
  if (modelo) {
    const whatsapp = linkDeWhatsApp(`Hola, quería consultar por accesorios para ${modelo}.`);
    return (
      <div className="cat-aviso">
        <p>{`Por ahora no tenemos accesorios para ${modelo}. Escribinos y te avisamos cuando entren.`}</p>
        <div className="tie-aviso-acciones">
          <button type="button" className="btn btn-quiet" onClick={onVerTodos}>
            Ver todos los accesorios
          </button>
          {whatsapp && <BotonWhatsApp href={whatsapp} texto="Escribinos por WhatsApp" />}
        </div>
      </div>
    );
  }
  const whatsapp = linkDeWhatsApp("Hola, quería consultar por accesorios.");
  return (
    <div className="cat-aviso">
      <p>Ahora no tenemos accesorios publicados. Escribinos por WhatsApp y te contamos qué hay en el local.</p>
      {whatsapp && <BotonWhatsApp href={whatsapp} texto="Escribinos por WhatsApp" />}
    </div>
  );
}
