import Link from "next/link";
import type { ComponentProps } from "react";
import "./enlace-en-texto.css";

/** Enlace dentro de un texto o de un dato del panel (a otra pantalla o afuera), para que se note que se puede tocar. */
export function EnlaceEnTexto(props: Omit<ComponentProps<typeof Link>, "className">) {
  return <Link {...props} className="enlace-en-texto" />;
}
