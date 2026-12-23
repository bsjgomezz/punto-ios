import type { Metadata } from "next";
import { PantallaDeAviso } from "@/features/sistema/pantalla-de-aviso";

export const metadata: Metadata = { title: "No encontramos esa página · Punto iOS" };

export default function NoEncontrada() {
  return (
    <PantallaDeAviso
      titulo="No encontramos esa página"
      texto="Puede que el enlace esté mal escrito o que la página ya no exista."
    />
  );
}
