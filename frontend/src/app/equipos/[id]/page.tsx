import type { Metadata } from "next";
import { cacheLife } from "next/cache";
import { Suspense } from "react";
import { BackLink } from "@/components/back-link";
import { RUTA_CATALOGO, urlDeFoto, type EquipoPublico } from "@/features/catalogo/api";
import { DetalleEquipoPublico } from "@/features/catalogo/detalle-equipo-publico";
import { EncabezadoPublico } from "@/features/catalogo/encabezado-publico";
import { formatearPrecio, nombreCompleto, textoDeBateria } from "@/features/catalogo/equipo";
import { PiePublico } from "@/features/catalogo/pie-publico";
import { CarritoProvider } from "@/features/tienda/carrito/carrito-provider";
import { API_BASE_URL } from "@/lib/api/config";
import "@/features/catalogo/catalogo.css";

/** Espera máxima por el backend al armar los metadatos: si no responde, la página sale con un título genérico. */
const ESPERA_METADATOS_MS = 2500;

const METADATOS_GENERICOS: Metadata = { title: "Equipo — Punto iOS" };

/**
 * Vida corta para un resultado fallido. No baja de los umbrales de prerender (stale ≥ 30 s, expire ≥ 5 min): por
 * debajo, la caché queda como "hueco dinámico" y vuelve el aviso de metadatos bloqueantes.
 */
const VIDA_SIN_DATOS = { stale: 30, revalidate: 30, expire: 300 };

/** Lo justo para el título y la vista previa: datos planos, serializables, que se guardan en caché. */
type DatosParaMetadatos = { titulo: string; descripcion: string; portada: string | null };

/**
 * Datos del equipo para los metadatos, cacheados por id (Cache Components: un fetch sin caché en `generateMetadata`
 * bloquea la ruta). Un equipo encontrado se revalida al minuto (perfil `minutes`); si el backend no responde o el
 * equipo ya no está, se guarda `null` lo mínimo que permite meterlo en el prerender (revalida a los 30 s, vence a
 * los 5 min) para no fijar el título genérico. Nunca lanza.
 */
async function datosParaMetadatos(id: string): Promise<DatosParaMetadatos | null> {
  "use cache";
  try {
    const respuesta = await fetch(`${API_BASE_URL}${RUTA_CATALOGO}/${encodeURIComponent(id)}`, {
      signal: AbortSignal.timeout(ESPERA_METADATOS_MS),
    });
    if (!respuesta.ok) {
      cacheLife(VIDA_SIN_DATOS);
      return null;
    }
    const equipo = (await respuesta.json()) as EquipoPublico;

    const partes = [
      `Estado: ${equipo.estadoFisico.nombre}`,
      equipo.saludBateria === null ? null : `Batería ${textoDeBateria(equipo.saludBateria)}`,
      equipo.precioVenta === null ? null : formatearPrecio(equipo.precioVenta),
    ].filter(Boolean);
    const portada = equipo.fotoIds[0];

    cacheLife("minutes");
    return {
      titulo: `${nombreCompleto(equipo)} — Punto iOS`,
      descripcion: `${partes.join(" · ")}. Revisado en nuestro taller de San Justo.`,
      portada: portada ? urlDeFoto(equipo.id, portada) : null,
    };
  } catch {
    cacheLife(VIDA_SIN_DATOS);
    return null;
  }
}

/** Título y vista previa para compartir ("iPhone 13 128 GB Azul — Punto iOS", con la portada). Nunca falla. */
export async function generateMetadata({ params }: PageProps<"/equipos/[id]">): Promise<Metadata> {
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

async function Detalle({ params }: PageProps<"/equipos/[id]">) {
  const { id } = await params;
  return <DetalleEquipoPublico id={id} />;
}

/** Ficha pública de un equipo para compartir (S23). Se agrega al carrito de la tienda. */
export default function EquipoPage(props: PageProps<"/equipos/[id]">) {
  return (
    <CarritoProvider>
      <div className="cat-pagina">
        <EncabezadoPublico />
        <main className="cat-principal">
          <BackLink href="/">Volver al catálogo</BackLink>
          <Suspense
            fallback={
              <p className="cat-aviso" role="status">
                Cargando el equipo…
              </p>
            }
          >
            <Detalle {...props} />
          </Suspense>
        </main>
        <PiePublico />
      </div>
    </CarritoProvider>
  );
}
