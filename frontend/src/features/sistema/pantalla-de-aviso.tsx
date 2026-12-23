"use client";

import Link from "next/link";
import { useSyncExternalStore, type ReactNode } from "react";
import { Marca } from "@/components/marca";
import { esRutaDelPanel } from "@/features/auth/use-sesion";
import { EncabezadoPublico } from "@/features/catalogo/encabezado-publico";
import { PiePublico } from "@/features/catalogo/pie-publico";
import "@/features/catalogo/catalogo.css";

const sinSuscripcion = () => () => {};

/** El 404 se arma sin saber la dirección que se pidió: hasta que el navegador la dice, se ve como la tienda. */
const useEsDelPanel = () => useSyncExternalStore(sinSuscripcion, () => esRutaDelPanel(window.location.pathname), () => false);

/**
 * Pantalla completa para cuando no hay nada más que mostrar (una falla o una dirección que no existe), con la estética del
 * lado en el que se está: el panel o la tienda. `accion` va antes del botón para volver.
 */
export function PantallaDeAviso({ titulo, texto, accion }: { titulo: string; texto: string; accion?: ReactNode }) {
  const delPanel = useEsDelPanel();
  const acciones = (
    <div className="form-actions">
      {accion}
      <Link className={accion ? "btn btn-quiet" : "btn"} href={delPanel ? "/panel" : "/"}>
        {delPanel ? "Volver al panel" : "Volver al inicio"}
      </Link>
    </div>
  );

  if (delPanel) {
    return (
      <main className="shell shell-narrow">
        <Marca />
        <h1 className="page-title">{titulo}</h1>
        <p className="hero-lead">{texto}</p>
        <div className="hero-actions">{acciones}</div>
      </main>
    );
  }
  return (
    <div className="cat-pagina">
      <EncabezadoPublico />
      <main className="cat-principal cat-principal-angosto">
        {/* En su recuadro, como los otros avisos de la tienda: sobre las cintas del fondo no se lee. */}
        <div className="cat-aviso">
          <h1 className="cat-aviso-titulo">{titulo}</h1>
          <p>{texto}</p>
          {acciones}
        </div>
      </main>
      <PiePublico />
    </div>
  );
}
