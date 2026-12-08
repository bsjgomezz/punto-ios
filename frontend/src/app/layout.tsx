import type { Metadata, Viewport } from "next";
import { Bricolage_Grotesque, Figtree } from "next/font/google";
import { FondoDigital } from "@/components/fondo-digital";
import { AuthProvider } from "@/features/auth/auth-provider";
import { SCRIPT_ANIMACIONES } from "@/lib/animaciones";
import "./globals.css";
import "./consola.css";

const display = Bricolage_Grotesque({
  variable: "--font-bricolage",
  subsets: ["latin"],
});

const body = Figtree({
  variable: "--font-figtree",
  subsets: ["latin"],
});

export const metadata: Metadata = {
  title: "Punto iOS",
  description: "Reparaciones, ventas, stock y caja del local de iPhone.",
};

export const viewport: Viewport = {
  themeColor: "#15121c",
  colorScheme: "dark",
};

export default function RootLayout({ children }: LayoutProps<"/">) {
  return (
    // suppressHydrationWarning: el script del <head> pone data-animaciones antes de que React hidrate.
    <html lang="es" className={`${display.variable} ${body.variable}`} suppressHydrationWarning>
      <head>
        {/* Aplica la preferencia de animaciones antes de pintar (ver lib/animaciones.ts). */}
        <script dangerouslySetInnerHTML={{ __html: SCRIPT_ANIMACIONES }} />
      </head>
      <body>
        <FondoDigital />
        <AuthProvider>{children}</AuthProvider>
      </body>
    </html>
  );
}
