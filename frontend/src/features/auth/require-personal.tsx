"use client";

import { useEffect, type ReactNode } from "react";
import { usePathname, useRouter } from "next/navigation";
import { SesionNoVerificada } from "./sesion-no-verificada";
import { useSesion } from "./use-sesion";

/**
 * Protege TODAS las pantallas internas. Mientras se averigua el tipo de sesión no se muestra nada del panel:
 * ni el menú, ni los datos, ni un marco. La seguridad real la aplica el backend con el token.
 */
export function RequirePersonal({ children }: { children: ReactNode }) {
  const router = useRouter();
  const pathname = usePathname();
  const { estado, recargar } = useSesion();

  useEffect(() => {
    if (estado === "sin-sesion") {
      router.replace(`/ingresar?volver=${encodeURIComponent(pathname || "/panel")}`);
    } else if (estado === "cliente") {
      router.replace("/mi-cuenta");
    }
  }, [estado, pathname, router]);

  if (estado === "error") {
    return <SesionNoVerificada onReintentar={recargar} />;
  }

  if (estado !== "personal") {
    return (
      <p className="gate-message" role="status">
        Verificando tu sesión…
      </p>
    );
  }

  return <>{children}</>;
}
