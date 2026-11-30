import type { Metadata } from "next";
import { MiCuenta } from "@/features/cuenta/mi-cuenta";
import "@/features/catalogo/catalogo.css";
import "@/features/cuenta/cuenta.css";

export const metadata: Metadata = {
  title: "Mi cuenta — Punto iOS",
  description: "Tus datos y accesos a Punto iOS.",
  robots: { index: false, follow: false },
};

export default function MiCuentaPage() {
  return <MiCuenta />;
}
