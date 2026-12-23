"use client";

import Link from "next/link";
import type { ReactNode } from "react";
import { MiniaturaAccesorio } from "@/features/accesorios/miniatura-accesorio";
import { nombreDeEstadoFisico } from "@/features/celulares/api";
import { MiniaturaCelular } from "@/features/celulares/miniatura-celular";
import { formatearMonto } from "@/features/reparaciones/api";
import type { CelularParaVender, VarianteParaVender } from "./api";
import type { Catalogo as DatosDelCatalogo, Filtro, Lista } from "./use-catalogo";
import { nombreDeCelular, type VentaEnCurso } from "./venta-en-curso";

const FILTROS: { id: Filtro; texto: string }[] = [
  { id: "todo", texto: "Todo" },
  { id: "celulares", texto: "Celulares" },
  { id: "accesorios", texto: "Accesorios" },
];

/** "Batería 91 % · Excelente". */
const datoDeCelular = (c: CelularParaVender) =>
  [c.saludBateria === null ? null : `Batería ${c.saludBateria} %`, nombreDeEstadoFisico(c.estadoFisico)].filter(Boolean).join(" · ");

const quedan = (n: number) => (n <= 0 ? "Sin stock" : n === 1 ? "Queda 1" : `Quedan ${n}`);

const contar = (n: number, singular: string, plural: string) => `${n} ${n === 1 ? singular : plural}`;

/** Lo que hay para vender: los celulares primero y después los accesorios, cada grupo con su "Ver más". */
export function Catalogo({
  catalogo,
  q,
  venta,
  verCelulares,
  verAccesorios,
  onAgregarCelular,
  onAgregarAccesorio,
  onReintentar,
}: {
  catalogo: DatosDelCatalogo;
  /** El texto que se buscó. */
  q: string;
  venta: VentaEnCurso;
  /** Si el rol puede ver esas fichas: se muestra la foto y el nombre es un enlace. */
  verCelulares: boolean;
  verAccesorios: boolean;
  onAgregarCelular: (celular: CelularParaVender) => void;
  onAgregarAccesorio: (accesorio: VarianteParaVender) => void;
  onReintentar: () => void;
}) {
  const { filtro, filtrar, celulares, accesorios, verMas } = catalogo;
  const verLosCelulares = celulares && filtro !== "accesorios" ? celulares : null;
  const grupos = [verLosCelulares, accesorios].filter((g) => g !== null);
  const cargando = grupos.some((g) => g.resultado === null);
  const todosListos = grupos.every((g) => g.resultado?.kind === "listo");
  const nada = todosListos && grupos.every((g) => g.resultado?.kind === "listo" && g.resultado.total === 0);
  const lineas = new Map(venta.lineas.map((l) => [l.id, l]));
  // Una consulta a un servidor anterior: sin texto no muestra nada para elegir.
  const pideTexto = accesorios?.resultado?.kind === "noDisponible";

  const cuantos = grupos.some((g) => g.actualizando)
    ? ""
    : [
        verLosCelulares?.resultado?.kind === "listo" && contar(verLosCelulares.resultado.total, "celular", "celulares"),
        accesorios?.resultado?.kind === "listo" && contar(accesorios.resultado.total, "accesorio", "accesorios"),
      ]
        .filter(Boolean)
        .join(" y ");

  return (
    <>
      {celulares && (
        <fieldset className="chips vender-filtros">
          <legend className="sr-only">Qué mostrar</legend>
          {FILTROS.map(({ id, texto }) => (
            <label key={id} className="chip">
              <input type="radio" name="vender-filtro" checked={filtro === id} onChange={() => filtrar(id)} />
              <span>{texto}</span>
            </label>
          ))}
        </fieldset>
      )}

      {cargando ? (
        <p className="gate-message" role="status">
          Cargando productos…
        </p>
      ) : (
        <p className="sr-only" role="status">
          {nada ? "" : cuantos}
        </p>
      )}
      {nada && (
        <p className="list-count" role="status">
          {q ? `Nada coincide con "${q}".` : "Todavía no hay nada para vender."}
        </p>
      )}
      {pideTexto && <p className="list-count">Escribí el nombre, el modelo o el SKU de lo que se lleva el cliente.</p>}

      {verLosCelulares && (
        <Grupo
          titulo="Celulares"
          lista={verLosCelulares}
          onVerMas={() => verMas("celulares")}
          onReintentar={onReintentar}
          fila={(c, token) => (
            <Producto
              key={c.celularId}
              foto={
                verCelulares && c.portadaFotoId ? (
                  <MiniaturaCelular token={token} celularId={c.celularId} fotoId={c.portadaFotoId} alt="" />
                ) : null
              }
              nombre={nombreDeCelular(c)}
              detalle={c.color}
              dato={datoDeCelular(c)}
              precio={c.precio}
              ficha={verCelulares ? `/celulares/${c.celularId}` : null}
              accion={lineas.has(c.celularId) ? "agregado" : "agregar"}
              ocupado={venta.cobrando}
              onAgregar={() => onAgregarCelular(c)}
            />
          )}
        />
      )}
      {accesorios && !pideTexto && (
        <Grupo
          titulo="Accesorios"
          lista={accesorios}
          onVerMas={() => verMas("accesorios")}
          onReintentar={onReintentar}
          fila={(a, token) => {
            const linea = lineas.get(a.varianteId);
            const puestos = linea?.tipo === "accesorio" ? linea.cantidad : 0;
            return (
              <Producto
                key={a.varianteId}
                foto={
                  verAccesorios && a.portadaFotoId ? (
                    <MiniaturaAccesorio token={token} productoId={a.productoId} fotoId={a.portadaFotoId} alt="" />
                  ) : null
                }
                nombre={a.productoNombre}
                detalle={a.varianteNombre}
                dato={quedan(a.disponible)}
                precio={a.precio}
                ficha={verAccesorios ? `/accesorios/${a.productoId}` : null}
                accion={
                  a.disponible <= 0 && puestos === 0 ? "sin_stock" : puestos === 0 ? "agregar" : puestos < a.disponible ? "otro" : "agregado"
                }
                ocupado={venta.cobrando}
                onAgregar={() => onAgregarAccesorio(a)}
              />
            );
          }}
        />
      )}
    </>
  );
}

function Grupo<T>({
  titulo,
  lista: { resultado, actualizando },
  fila,
  onVerMas,
  onReintentar,
}: {
  titulo: string;
  lista: Lista<T>;
  fila: (item: T, token: string) => ReactNode;
  onVerMas: () => void;
  onReintentar: () => void;
}) {
  if (resultado?.kind === "error") {
    return (
      <section className="vender-grupo" aria-label={titulo}>
        <h2 className="vender-grupo-titulo">{titulo}</h2>
        <div className="form-error" role="alert">
          <p>{resultado.mensaje}</p>
          <button type="button" className="btn btn-quiet" disabled={actualizando} onClick={onReintentar}>
            Reintentar
          </button>
        </div>
      </section>
    );
  }
  if (resultado?.kind !== "listo" || resultado.items.length === 0) return null;
  const { items, total, token } = resultado;

  return (
    <section className="vender-grupo" aria-label={titulo}>
      <h2 className="vender-grupo-titulo">
        {titulo} <span className="client-meta">{total}</span>
      </h2>
      <ul className="client-list" aria-label={`${titulo} para vender`} aria-busy={actualizando}>
        {items.map((item) => fila(item, token))}
      </ul>
      {items.length < total && (
        <button type="button" className="btn btn-quiet vender-ver-mas" disabled={actualizando} onClick={onVerMas}>
          Ver más {titulo.toLowerCase()}
        </button>
      )}
    </section>
  );
}

const TEXTO_DE_ACCION = { agregar: "Agregar", otro: "+1", agregado: "Agregado", sin_stock: "Agregar" };

function Producto({
  foto,
  nombre,
  detalle,
  dato,
  precio,
  ficha,
  accion,
  ocupado,
  onAgregar,
}: {
  foto: ReactNode;
  nombre: string;
  /** El color del celular o la variante del accesorio. */
  detalle: string | null;
  dato: string;
  precio: number;
  /** Dirección de la ficha; null si el rol no la puede abrir. */
  ficha: string | null;
  /** `otro`: ya está y queda más. `agregado`: ya está todo lo que hay. */
  accion: keyof typeof TEXTO_DE_ACCION;
  ocupado: boolean;
  onAgregar: () => void;
}) {
  const completo = detalle ? `${nombre} · ${detalle}` : nombre;
  const contenido = (
    <>
      {nombre}
      {detalle && (
        <>
          {" "}
          <span className="client-meta">
            <span className="vender-punto">·</span> {detalle}
          </span>
        </>
      )}
    </>
  );
  const agregado = accion === "agregado";
  return (
    <li className="vender-producto">
      {foto ?? <span className="foto-miniatura" aria-hidden="true" />}
      <div className="vender-producto-datos">
        {ficha ? (
          <Link href={ficha} className="client-name vender-producto-nombre">
            {contenido}
          </Link>
        ) : (
          <span className="client-name">{contenido}</span>
        )}
        <span className="client-meta" data-sin-stock={accion === "sin_stock" || undefined}>
          {dato}
        </span>
        <strong className="num">{formatearMonto(precio)}</strong>
      </div>
      {/* "Agregado" va con aria-disabled y no con disabled: así el foco del teclado no se pierde al tocarlo. */}
      <button
        type="button"
        className="btn btn-quiet vender-agregar"
        aria-label={`${TEXTO_DE_ACCION[accion]} ${completo}`}
        aria-disabled={agregado || undefined}
        disabled={accion === "sin_stock" || ocupado}
        onClick={() => {
          if (!agregado) onAgregar();
        }}
      >
        {TEXTO_DE_ACCION[accion]}
      </button>
    </li>
  );
}
