"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { CampanaNotificaciones } from "@/features/notificaciones/campana-notificaciones";
import { EnlaceAjustes } from "@/features/panel/enlace-ajustes";
import { useAuth } from "./auth-provider";

/** Vidriera con toldo: acceso al catálogo público desde el sistema. Decorativo (el link lleva su texto). */
function IconoCatalogo() {
  return (
    <svg aria-hidden="true" viewBox="0 0 24 24" width="18" height="18" fill="none">
      <path
        d="M4 9.5 5.3 5h13.4L20 9.5a2.67 2.67 0 0 1-5.33 0 2.67 2.67 0 0 1-5.34 0A2.67 2.67 0 0 1 4 9.5Z"
        stroke="currentColor"
        strokeWidth="1.8"
        strokeLinejoin="round"
      />
      <path d="M5.5 12.5V19h13v-6.5M10 19v-3.8h4V19" stroke="currentColor" strokeWidth="1.8" strokeLinejoin="round" />
    </svg>
  );
}

/** Barra de sesión del sistema: email, notificaciones, ajustes, acceso al catálogo público ("/") y cerrar sesión. */
export function SessionBar() {
  const { user, signOut } = useAuth();
  const router = useRouter();

  async function onSignOut() {
    await signOut();
    router.replace("/ingresar");
  }

  return (
    <div className="session-bar">
      <span className="session-email">{user?.email}</span>
      <CampanaNotificaciones />
      <EnlaceAjustes />
      <Link href="/" className="btn btn-quiet session-catalogo">
        <IconoCatalogo />
        Ver catálogo
      </Link>
      <button type="button" className="btn btn-quiet" onClick={onSignOut}>
        Cerrar sesión
      </button>
    </div>
  );
}
