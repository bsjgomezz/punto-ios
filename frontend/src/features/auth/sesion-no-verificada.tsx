"use client";

import { useRouter } from "next/navigation";
import { useAuth } from "./auth-provider";

/**
 * Se muestra cuando Firebase tiene la sesión pero el servidor no pudo confirmar qué tipo de cuenta es.
 * No redirige a ningún lado: ofrece reintentar o cerrar la sesión.
 */
export function SesionNoVerificada({ onReintentar }: { onReintentar: () => void }) {
  const { signOut } = useAuth();
  const router = useRouter();

  async function cerrarSesion() {
    await signOut();
    router.replace("/");
  }

  return (
    <div className="gate-message" role="alert">
      <p>No pudimos verificar tu cuenta con el servidor. Probá de nuevo en unos minutos.</p>
      <p className="gate-acciones">
        <button type="button" className="btn" onClick={onReintentar}>
          Reintentar
        </button>
        <button type="button" className="btn btn-quiet" onClick={cerrarSesion}>
          Cerrar sesión
        </button>
      </p>
    </div>
  );
}
