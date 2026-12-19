import type { Metadata, Viewport } from "next";
import { Bricolage_Grotesque, Figtree } from "next/font/google";
import { FondoCintas } from "@/components/fondo-cintas";
import { AuthProvider } from "@/features/auth/auth-provider";
import { COLOR_FONDO_APP, DESCRIPCION_APP, NOMBRE_APP } from "@/features/pwa/app";
import { ConexionProvider } from "@/features/pwa/conexion-provider";
import { InstalacionProvider } from "@/features/pwa/instalacion";
import { SCRIPT_INSTALACION } from "@/features/pwa/script-instalacion";
import { RegistrarSw } from "@/features/pwa/registrar-sw";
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
  title: NOMBRE_APP,
  description: DESCRIPCION_APP,
  /*
   * F12 (S35a): la pestaña usa el ícono B (app/favicon.ico y app/icon.svg) y el iPhone, el ícono A. icon.svg va
   * explícito porque, si `icons` está en la metadata, Next deja de agregar solo los íconos de archivo (salvo el .ico).
   */
  icons: {
    icon: [{ url: "/icon.svg", type: "image/svg+xml" }],
    apple: "/icons/apple-touch-icon.png",
  },
  appleWebApp: { capable: true, title: NOMBRE_APP, statusBarStyle: "black" },
};

export const viewport: Viewport = {
  themeColor: COLOR_FONDO_APP,
  colorScheme: "dark",
};

export default function RootLayout({ children }: LayoutProps<"/">) {
  return (
    // suppressHydrationWarning: el script del <head> pone data-animaciones antes de que React hidrate.
    <html lang="es" className={`${display.variable} ${body.variable}`} suppressHydrationWarning>
      <head>
        {/* Aplica la preferencia de animaciones antes de pintar (ver lib/animaciones.ts). */}
        <script dangerouslySetInnerHTML={{ __html: SCRIPT_ANIMACIONES }} />
        {/* Guarda el aviso de "se puede instalar" aunque llegue antes de hidratar (ver features/pwa/instalacion). */}
        <script dangerouslySetInnerHTML={{ __html: SCRIPT_INSTALACION }} />
      </head>
      <body>
        <FondoCintas />
        <InstalacionProvider>
          {/* Un solo sondeo de conexión para toda la app (F12, S35c). */}
          <ConexionProvider>
            <AuthProvider>{children}</AuthProvider>
          </ConexionProvider>
        </InstalacionProvider>
        <RegistrarSw />
      </body>
    </html>
  );
}
