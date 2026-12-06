"use client";

import Link from "next/link";
import { useEffect, useMemo, useState } from "react";
import { obtenerCatalogo, type EquipoPublico } from "./api";
import { BotonWhatsApp } from "./boton-whatsapp";
import { linkDeWhatsAppGeneral, textoDeCantidad, titularDelCatalogo } from "./equipo";
import { filtrarEquipos, hayFiltros, opcionesDeFiltro, SIN_FILTROS, type Filtros } from "./filtros";
import { TarjetaEquipo, TarjetaEsqueleto } from "./tarjeta-equipo";

type Estado = { tipo: "cargando" } | { tipo: "error" } | { tipo: "listo"; equipos: EquipoPublico[] };

/** Cada tarjeta empieza a llenar su batería 40 ms después de la anterior (hasta 12 tarjetas; después, todas juntas). */
const ESCALON_DE_ANIMACION_MS = 40;
const TARJETAS_ESCALONADAS = 12;

/** Después de esto (animación + último escalón) las tarjetas que aparecen al filtrar ya no se animan. */
const FIN_DE_ANIMACION_MS = 700 + ESCALON_DE_ANIMACION_MS * TARJETAS_ESCALONADAS + 100;

/** Tarjetas vacías mientras carga: 12 llenan filas completas de 2, 3, 4 o 6 columnas (con 5, el CSS muestra 10). */
const LUGARES_AL_CARGAR = 12;

const TEXTO_ERROR = "No pudimos cargar el catálogo. Probá de nuevo en unos minutos.";

/** Catálogo público: titular con la cantidad disponible, filtros (modelo, almacenamiento, color) y la grilla de equipos. */
export function CatalogoPublico() {
  const [estado, setEstado] = useState<Estado>({ tipo: "cargando" });
  const [intento, setIntento] = useState(0);
  const [filtros, setFiltros] = useState<Filtros>(SIN_FILTROS);
  const [animar, setAnimar] = useState(true);

  useEffect(() => {
    const control = new AbortController();
    obtenerCatalogo(control.signal).then(
      (equipos) => {
        if (!control.signal.aborted) setEstado({ tipo: "listo", equipos });
      },
      () => {
        if (!control.signal.aborted) setEstado({ tipo: "error" });
      },
    );
    return () => control.abort();
  }, [intento]);

  const listo = estado.tipo === "listo";
  useEffect(() => {
    if (!listo) return;
    const temporizador = setTimeout(() => setAnimar(false), FIN_DE_ANIMACION_MS);
    return () => clearTimeout(temporizador);
  }, [listo]);

  const equipos = useMemo(() => (estado.tipo === "listo" ? estado.equipos : []), [estado]);
  const opciones = useMemo(() => opcionesDeFiltro(equipos), [equipos]);
  const visibles = useMemo(() => filtrarEquipos(equipos, filtros), [equipos, filtros]);

  function reintentar() {
    setEstado({ tipo: "cargando" });
    setIntento((n) => n + 1);
  }

  const titular = listo ? titularDelCatalogo(equipos) : null;

  return (
    <>
      <div className="cat-cabecera">
        <h1 className="cat-titular">
          {titular === null ? (
            "Equipos revisados, listos para llevar."
          ) : (
            <>
              {titular.numero !== null && <span className="cat-titular-numero">{titular.numero}</span>}
              {titular.texto}
            </>
          )}
        </h1>
        <p className="cat-bajada">Cada equipo pasa por nuestro taller en San Justo antes de publicarse.</p>
      </div>

      <div className="cat-reparar-cta">
        <p>¿Tenés un iPhone con un problema? Contanos qué le pasa y coordinamos cuándo lo traés.</p>
        <Link href="/reparar">Solicitá tu reparación →</Link>
      </div>

      <p className="cat-acceso-tienda">
        ¿Buscás un cargador, una funda o un vidrio templado? <Link href="/tienda">Ver accesorios</Link>
      </p>

      {estado.tipo === "cargando" && (
        <div className="cat-grilla" aria-busy="true">
          <p className="sr-only" role="status">
            Cargando equipos…
          </p>
          {Array.from({ length: LUGARES_AL_CARGAR }, (_, i) => (
            <TarjetaEsqueleto key={i} />
          ))}
        </div>
      )}

      {estado.tipo === "error" && (
        <div className="cat-aviso" role="alert">
          <p>{TEXTO_ERROR}</p>
          <button type="button" className="btn" onClick={reintentar}>
            Reintentar
          </button>
        </div>
      )}

      {listo && equipos.length === 0 && <CatalogoVacio />}

      {listo && equipos.length > 0 && (
        <>
          <BarraDeFiltros
            filtros={filtros}
            opciones={opciones}
            cantidad={visibles.length}
            onCambiar={setFiltros}
          />
          {visibles.length > 0 ? (
            <ul className="cat-grilla" aria-label="Equipos">
              {visibles.map((equipo, i) => (
                <li key={equipo.id}>
                  <TarjetaEquipo
                    equipo={equipo}
                    indice={i}
                    retrasoBateriaMs={animar ? Math.min(i, TARJETAS_ESCALONADAS) * ESCALON_DE_ANIMACION_MS : null}
                  />
                </li>
              ))}
            </ul>
          ) : (
            <div className="cat-aviso">
              <p>No hay equipos con esos filtros.</p>
              <button type="button" className="btn btn-quiet" onClick={() => setFiltros(SIN_FILTROS)}>
                Limpiar filtros
              </button>
            </div>
          )}
        </>
      )}
    </>
  );
}

function CatalogoVacio() {
  const whatsapp = linkDeWhatsAppGeneral("Hola, quería saber cuándo entran equipos nuevos al catálogo");
  return (
    <div className="cat-aviso">
      <p>Ahora no tenemos equipos publicados. Escribinos por WhatsApp y te avisamos cuando entre el que buscás.</p>
      {whatsapp && <BotonWhatsApp href={whatsapp} texto="Escribinos por WhatsApp" />}
    </div>
  );
}

function BarraDeFiltros({
  filtros,
  opciones,
  cantidad,
  onCambiar,
}: {
  filtros: Filtros;
  opciones: ReturnType<typeof opcionesDeFiltro>;
  cantidad: number;
  onCambiar: (filtros: Filtros) => void;
}) {
  return (
    <div className="cat-filtros">
      <div className="cat-chips" role="group" aria-label="Modelo">
        <button
          type="button"
          className="cat-chip"
          aria-pressed={filtros.modelo === null}
          onClick={() => onCambiar({ ...filtros, modelo: null })}
        >
          Todos
        </button>
        {opciones.modelos.map(({ modelo, cantidad: deEseModelo }) => (
          <button
            key={modelo}
            type="button"
            className="cat-chip"
            aria-pressed={filtros.modelo === modelo}
            onClick={() => onCambiar({ ...filtros, modelo: filtros.modelo === modelo ? null : modelo })}
          >
            {`${modelo} `}
            <span className="cat-chip-cantidad">
              <span className="sr-only">(</span>
              {deEseModelo}
              <span className="sr-only">)</span>
            </span>
          </button>
        ))}
      </div>

      <div className="cat-filtros-fila">
        <div className="cat-select">
          <label htmlFor="cat-filtro-almacenamiento">Almacenamiento</label>
          <select
            id="cat-filtro-almacenamiento"
            value={filtros.almacenamiento ?? ""}
            onChange={(e) => onCambiar({ ...filtros, almacenamiento: e.target.value || null })}
          >
            <option value="">Todos</option>
            {opciones.almacenamientos.map((a) => (
              <option key={a} value={a}>
                {a}
              </option>
            ))}
          </select>
        </div>
        {opciones.colores.length > 0 && (
          <div className="cat-select">
            <label htmlFor="cat-filtro-color">Color</label>
            <select
              id="cat-filtro-color"
              value={filtros.color ?? ""}
              onChange={(e) => onCambiar({ ...filtros, color: e.target.value || null })}
            >
              <option value="">Todos</option>
              {opciones.colores.map((c) => (
                <option key={c} value={c}>
                  {c}
                </option>
              ))}
            </select>
          </div>
        )}
        <p className="cat-cantidad" aria-live="polite">
          {textoDeCantidad(cantidad)}
        </p>
        {hayFiltros(filtros) && cantidad > 0 && (
          <button type="button" className="cat-limpiar" onClick={() => onCambiar(SIN_FILTROS)}>
            Limpiar filtros
          </button>
        )}
      </div>
    </div>
  );
}
