import type { Metadata } from "next";
import { cacheLife } from "next/cache";
import { Suspense } from "react";
import { BackLink } from "@/components/back-link";
import { EncabezadoPublico } from "@/features/catalogo/encabezado-publico";
import { formatearPrecio } from "@/features/catalogo/equipo";
import { PiePublico } from "@/features/catalogo/pie-publico";
import { RUTA_TIENDA, urlDeFotoDeAccesorio, type AccesorioPublicoDetalle } from "@/features/tienda/api";
import { DetalleAccesorioPublico } from "@/features/tienda/detalle-accesorio-publico";
import { API_BASE_URL } from "@/lib/api/config";
import "@/features/catalogo/catalogo.css";
import "@/features/tienda/tienda.css";

/** Espera máxima por el backend al armar los metadatos: si no responde, la página sale con un título genérico. */
const ESPERA_METADATOS_MS = 2500;

const METADATOS_GENERICOS: Metadata = { title: "Accesorio — Punto iOS" };

/** Vida corta para un resultado fallido; mismos umbrales que /equipos/[id] (por debajo, vuelve el aviso de bloqueo). */
const VIDA_SIN_DATOS = { stale: 30, revalidate: 30, expire: 300 };

/** Lo justo para el título y la vista previa: datos planos, serializables, que se guardan en caché. */
type DatosParaMetadatos = { titulo: string; descripcion: string; portada: string | null };

/**
 * Datos del accesorio para los metadatos, cacheados por id (mismo esquema que /equipos/[id]: un fetch sin caché en
 * `generateMetadata` bloquea la ruta). Encontrado: perfil `minutes`; si el backend no responde o el accesorio no está
 * publicado, `null` con la vida mínima que permite el prerender. Nunca lanza.
 */
async function datosParaMetadatos(id: string): Promise<DatosParaMetadatos | null> {
  "use cache";
  try {
    const respuesta = await fetch(`${API_BASE_URL}${RUTA_TIENDA}/${encodeURIComponent(id)}`, {
      signal: AbortSignal.timeout(ESPERA_METADATOS_MS),
    });
    if (!respuesta.ok) {
      cacheLife(VIDA_SIN_DATOS);
      return null;
    }
    const accesorio = (await respuesta.json()) as AccesorioPublicoDetalle;

    const precio =
      accesorio.precioHasta > accesorio.precioDesde
        ? `Desde ${formatearPrecio(accesorio.precioDesde)}`
        : formatearPrecio(accesorio.precioDesde);
    const compatibles =
      accesorio.modelosCompatibles.length === 0
        ? "Universal"
        : `Para ${accesorio.modelosCompatibles.join(", ")}`;
    const partes = [accesorio.tipoNombre, accesorio.marca, compatibles, precio].filter(Boolean);
    const portada = accesorio.fotos[0];

    cacheLife("minutes");
    return {
      titulo: `${accesorio.nombre} — Punto iOS`,
      descripcion: `${partes.join(" · ")}. En nuestro local de San Justo.`,
      portada: portada ? urlDeFotoDeAccesorio(accesorio.id, portada.id) : null,
    };
  } catch {
    cacheLife(VIDA_SIN_DATOS);
    return null;
  }
}

/** Título y vista previa para compartir ("Funda de silicona MagSafe — Punto iOS", con la portada). Nunca falla. */
export async function generateMetadata({ params }: PageProps<"/tienda/[id]">): Promise<Metadata> {
  const { id } = await params;
  const datos = await datosParaMetadatos(id);
  if (!datos) return METADATOS_GENERICOS;
  return {
    title: datos.titulo,
    description: datos.descripcion,
    openGraph: {
      title: datos.titulo,
      description: datos.descripcion,
      type: "website",
      ...(datos.portada ? { images: [{ url: datos.portada }] } : {}),
    },
  };
}

async function Detalle({ params }: PageProps<"/tienda/[id]">) {
  const { id } = await params;
  return <DetalleAccesorioPublico id={id} />;
}

/** Ficha pública de un accesorio para compartir (S23.9). */
export default function AccesorioPage(props: PageProps<"/tienda/[id]">) {
  return (
    <div className="cat-pagina">
      <EncabezadoPublico />
      <main className="cat-principal">
        <BackLink href="/tienda">Volver a la tienda</BackLink>
        <Suspense
          fallback={
            <p className="cat-aviso" role="status">
              Cargando el accesorio…
            </p>
          }
        >
          <Detalle {...props} />
        </Suspense>
      </main>
      <PiePublico />
    </div>
  );
}
