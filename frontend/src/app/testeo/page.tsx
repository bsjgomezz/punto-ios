import type { Metadata } from "next";
import { TesteoPage } from "@/features/testeo/testeo-page";
import "@/features/testeo/testeo.css";

export const metadata: Metadata = {
  title: "Testeo del equipo · Punto iOS",
  robots: { index: false, follow: false },
  referrer: "no-referrer",
};

/** Se abre en el iPhone que se prueba, con el QR de la ficha: `/testeo#CODIGO`. Sin código, deja escribirlo. */
export default function Page() {
  return <TesteoPage />;
}
