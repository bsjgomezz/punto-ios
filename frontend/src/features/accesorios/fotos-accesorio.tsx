"use client";

import { type PointerEvent as EventoDePuntero, useEffect, useRef, useState } from "react";
import { useAuth } from "@/features/auth/auth-provider";
import { casilleroMasCercano, moverElemento, superaUmbral } from "@/features/celulares/orden-de-fotos";
import { ApiError } from "@/lib/api/client";
import { MAXIMO_FOTOS, ordenarFotosDeAccesorio, quitarFotoDeAccesorio, subirFotoDeAccesorio, type FotoProducto } from "./api";
import { MiniaturaAccesorio } from "./miniatura-accesorio";
import { tituloSinConexion, usePuedeGuardar } from "@/features/pwa/use-puede-guardar";

/** Arrastre de una foto en curso: cuál, de qué posición salió y a cuál va (la que se ve mientras se arrastra). */
type Arrastre = { fotoId: string; desde: number; hasta: number };

/** Lo que hace falta durante un arrastre, fuera del estado de React (lo leen las escuchas de la ventana). */
type InicioDeArrastre = Arrastre & { x: number; y: number; pointerId: number; activo: boolean; fotos: FotoProducto[] };

function mensajeDeError(error: unknown, sinPermiso: string, porDefecto: string): string {
  if (error instanceof ApiError && error.status === 403) return sinPermiso;
  if (error instanceof ApiError && error.problem?.title) return error.problem.title;
  return porDefecto;
}

type Props = {
  productoId: string;
  fotos: FotoProducto[];
  token: string | null;
  /** Subir, quitar y ordenar: con `accesorios.gestionar` y el producto no archivado. */
  editable: boolean;
  /** Publicar exige al menos una foto (todos los tipos menos `repuesto`, que no se ve en la tienda). */
  exigeFoto?: boolean;
  /** Después de subir o quitar: la ficha se vuelve a pedir. */
  onCambio: () => void;
  /** Orden ya guardado (lo que devolvió el backend). */
  onOrdenadas: (fotos: FotoProducto[]) => void;
};

/** Fotos de un accesorio: misma mecánica que las de celulares (hasta 6, la primera es la portada, se ordenan arrastrando). */
export function FotosAccesorio({ productoId, fotos, token, editable, exigeFoto = true, onCambio, onOrdenadas }: Props) {
  const { user } = useAuth();
  const puedeGuardar = usePuedeGuardar();
  const sinConexion = tituloSinConexion(puedeGuardar);
  const [subiendo, setSubiendo] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [confirmandoQuitar, setConfirmandoQuitar] = useState<string | null>(null);
  const [quitando, setQuitando] = useState(false);
  // Orden que se muestra mientras se guarda uno nuevo (optimista); null = el que vino del backend.
  const [ordenOptimista, setOrdenOptimista] = useState<FotoProducto[] | null>(null);
  const [ordenando, setOrdenando] = useState(false);
  const [arrastre, setArrastre] = useState<Arrastre | null>(null);
  const inicioArrastre = useRef<InicioDeArrastre | null>(null);
  const casilleros = useRef<(HTMLDivElement | null)[]>([]);
  const suprimirClic = useRef(false);
  const quitarEscuchas = useRef<(() => void) | null>(null);

  // Si la ficha se desmonta en medio de un arrastre, se sueltan las escuchas de la ventana.
  useEffect(() => () => quitarEscuchas.current?.(), []);

  async function subirFotos(archivos: File[]) {
    if (archivos.length === 0 || !user) return;
    setError(null);
    setSubiendo(true);
    try {
      const t = await user.getIdToken();
      for (const archivo of archivos) {
        await subirFotoDeAccesorio(t, productoId, archivo);
      }
    } catch (e) {
      setError(mensajeDeError(e, "Tu rol no permite cargar fotos.", "No se pudo subir alguna foto. Probá de nuevo."));
    } finally {
      setSubiendo(false);
      onCambio();
    }
  }

  async function quitarFoto(fotoId: string) {
    if (!user) return;
    setError(null);
    setQuitando(true);
    try {
      await quitarFotoDeAccesorio(await user.getIdToken(), productoId, fotoId);
      setConfirmandoQuitar(null);
      onCambio();
    } catch (e) {
      setError(mensajeDeError(e, "Tu rol no permite quitar fotos.", "No se pudo quitar la foto. Intentá de nuevo."));
    } finally {
      setQuitando(false);
    }
  }

  /** Muestra el orden nuevo enseguida, lo guarda y, si el backend lo rechaza, vuelve al anterior con el error. */
  async function guardarOrden(nuevas: FotoProducto[]) {
    // Sin conexión no se guarda el orden (incluido el de arrastrar): la foto vuelve a su lugar.
    if (!user || !puedeGuardar) return;
    setError(null);
    setConfirmandoQuitar(null);
    setOrdenOptimista(nuevas);
    setOrdenando(true);
    try {
      const guardadas = await ordenarFotosDeAccesorio(
        await user.getIdToken(),
        productoId,
        nuevas.map((f) => f.id),
      );
      onOrdenadas(Array.isArray(guardadas) ? guardadas : nuevas);
    } catch (e) {
      setError(mensajeDeError(e, "Tu rol no permite ordenar las fotos.", "No se pudo guardar el orden de las fotos. Intentá de nuevo."));
    } finally {
      setOrdenOptimista(null);
      setOrdenando(false);
    }
  }

  /** Arrastre con Pointer Events, igual que en la ficha de celulares. */
  function alApoyarFoto(e: EventoDePuntero<HTMLDivElement>, lista: FotoProducto[], indice: number) {
    if (ordenando) return;
    if (e.pointerType === "mouse" && e.button !== 0) return;
    if (e.target instanceof Element && e.target.closest("button")) return;
    quitarEscuchas.current?.();
    inicioArrastre.current = {
      fotoId: lista[indice].id,
      desde: indice,
      hasta: indice,
      x: e.clientX,
      y: e.clientY,
      pointerId: e.pointerId,
      activo: false,
      fotos: lista,
    };

    const mover = (ev: PointerEvent) => {
      const inicio = inicioArrastre.current;
      if (!inicio || ev.pointerId !== inicio.pointerId) return;
      if (!inicio.activo) {
        if (!superaUmbral(inicio.x, inicio.y, ev.clientX, ev.clientY)) return;
        inicio.activo = true;
        setArrastre({ fotoId: inicio.fotoId, desde: inicio.desde, hasta: inicio.hasta });
      }
      ev.preventDefault();
      const rectangulos = casilleros.current.slice(0, inicio.fotos.length).map((el) => el?.getBoundingClientRect() ?? null);
      const hasta = casilleroMasCercano(ev.clientX, ev.clientY, rectangulos);
      if (hasta >= 0 && hasta !== inicio.hasta) {
        inicio.hasta = hasta;
        setArrastre({ fotoId: inicio.fotoId, desde: inicio.desde, hasta });
      }
    };
    const terminar = (ev: PointerEvent, guardar: boolean) => {
      const inicio = inicioArrastre.current;
      if (!inicio || ev.pointerId !== inicio.pointerId) return;
      quitarEscuchas.current?.();
      inicioArrastre.current = null;
      setArrastre(null);
      if (!inicio.activo) return;
      // El clic que llega después de soltar no tiene que abrir la foto.
      suprimirClic.current = true;
      window.setTimeout(() => {
        suprimirClic.current = false;
      }, 0);
      if (guardar && inicio.hasta !== inicio.desde) void guardarOrden(moverElemento(inicio.fotos, inicio.desde, inicio.hasta));
    };
    const soltar = (ev: PointerEvent) => terminar(ev, true);
    const cancelar = (ev: PointerEvent) => terminar(ev, false);

    window.addEventListener("pointermove", mover);
    window.addEventListener("pointerup", soltar);
    window.addEventListener("pointercancel", cancelar);
    quitarEscuchas.current = () => {
      window.removeEventListener("pointermove", mover);
      window.removeEventListener("pointerup", soltar);
      window.removeEventListener("pointercancel", cancelar);
      quitarEscuchas.current = null;
    };
  }

  const cantidad = fotos.length;
  const fotosVisibles = ordenOptimista ?? fotos;
  const fotosMostradas = arrastre ? moverElemento(fotosVisibles, arrastre.desde, arrastre.hasta) : fotosVisibles;
  const puedeArrastrar = editable && cantidad > 1 && !ordenando;

  return (
    <section aria-label="Fotos del accesorio" className="field ficha-fotos">
      <h3 className="ficha-subtitulo">Fotos</h3>
      <p className="list-count">
        {cantidad} de {MAXIMO_FOTOS} fotos{cantidad === 0 && editable && exigeFoto ? " · hace falta al menos una para publicarlo" : ""}
        {editable && cantidad > 1
          ? " · arrastrá para ordenarlas; la primera es la foto principal"
          : cantidad > 0
            ? " · la primera es la foto principal"
            : ""}
      </p>
      {cantidad > 0 && token && (
        <div className="fotos-galeria">
          {fotosMostradas.map((foto, indice) => (
            <div
              key={foto.id}
              ref={(el) => {
                casilleros.current[indice] = el;
              }}
              className={[
                "foto-casillero",
                indice === 0 ? "foto-casillero-principal" : "",
                arrastre?.fotoId === foto.id ? "foto-arrastrada" : "",
              ]
                .filter(Boolean)
                .join(" ")}
              data-ordenable={puedeArrastrar || undefined}
              onPointerDown={puedeArrastrar ? (e) => alApoyarFoto(e, fotosVisibles, fotosVisibles.indexOf(foto)) : undefined}
              onDragStart={puedeArrastrar ? (e) => e.preventDefault() : undefined}
              onClickCapture={(e) => {
                if (!suprimirClic.current) return;
                suprimirClic.current = false;
                e.preventDefault();
                e.stopPropagation();
              }}
            >
              {indice === 0 && <span className="foto-principal-badge">Foto principal</span>}
              <MiniaturaAccesorio
                token={token}
                productoId={productoId}
                fotoId={foto.id}
                alt={indice === 0 ? "Portada del accesorio" : `Foto ${indice + 1} del accesorio`}
                ampliable
              />
              {editable && indice > 0 && (
                <button
                  type="button"
                  className="btn btn-quiet btn-small"
                  disabled={ordenando || arrastre !== null || !puedeGuardar}
                  title={sinConexion}
                  onClick={() => void guardarOrden(moverElemento(fotosVisibles, fotosVisibles.indexOf(foto), 0))}
                  aria-label={`Hacer principal la foto ${indice + 1}`}
                >
                  Hacer principal
                </button>
              )}
              {editable &&
                (confirmandoQuitar === foto.id ? (
                  <>
                    <button
                      type="button"
                      className="btn btn-quiet btn-small"
                      disabled={quitando || !puedeGuardar}
                      title={sinConexion}
                      onClick={() => void quitarFoto(foto.id)}
                    >
                      Sí, quitar
                    </button>
                    <button type="button" className="btn btn-quiet btn-small" onClick={() => setConfirmandoQuitar(null)}>
                      No
                    </button>
                  </>
                ) : (
                  <button
                    type="button"
                    className="btn btn-quiet btn-small"
                    onClick={() => setConfirmandoQuitar(foto.id)}
                    aria-label={`Quitar la foto ${indice + 1}`}
                  >
                    Quitar
                  </button>
                ))}
            </div>
          ))}
        </div>
      )}
      {editable && cantidad < MAXIMO_FOTOS && (
        <label className="btn btn-quiet fotos-boton" title={sinConexion} aria-disabled={puedeGuardar ? undefined : true}>
          {subiendo ? "Subiendo…" : "Agregar fotos"}
          <input
            type="file"
            accept="image/jpeg,image/png,image/webp"
            multiple
            disabled={subiendo || !puedeGuardar}
            onChange={(e) => {
              // Se copian antes de vaciar el input: la FileList se vacía junto con él.
              void subirFotos(Array.from(e.target.files ?? []));
              e.target.value = "";
            }}
            style={{ display: "none" }}
          />
        </label>
      )}
      {error && (
        <p className="form-error" role="alert">
          {error}
        </p>
      )}
    </section>
  );
}
