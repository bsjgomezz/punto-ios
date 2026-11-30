"use client";

import { useEffect } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { EncabezadoPublico } from "@/features/catalogo/encabezado-publico";
import { PiePublico } from "@/features/catalogo/pie-publico";
import { useAuth } from "@/features/auth/auth-provider";
import { SesionNoVerificada } from "@/features/auth/sesion-no-verificada";
import { useSesion } from "@/features/auth/use-sesion";

/** Pantalla de la cuenta del cliente: mismo estilo del catálogo, sin menú ni datos del panel. */
export function MiCuenta() {
  const { estado, sesion, recargar } = useSesion();
  const { user, signOut } = useAuth();
  const router = useRouter();

  useEffect(() => {
    if (estado === "sin-sesion") router.replace("/ingresar?volver=%2Fmi-cuenta");
  }, [estado, router]);

  if (estado === "error") {
    return <SesionNoVerificada onReintentar={recargar} />;
  }

  if (estado !== "personal" && estado !== "cliente") {
    return (
      <p className="gate-message" role="status">
        Cargando tu cuenta…
      </p>
    );
  }

  const esPersonal = estado === "personal";
  const email = sesion?.tipo === "cliente" ? sesion.email : (user?.email ?? null);
  const nombre = sesion?.nombre ?? user?.displayName ?? null;

  async function cerrarSesion() {
    await signOut();
    router.replace("/");
  }

  return (
    <div className="cat-pagina">
      <EncabezadoPublico />
      <main className="cat-principal cuenta-principal">
        <p className="cuenta-etiqueta">Mi cuenta</p>
        <h1 className="cuenta-titulo">Hola{nombre ? `, ${nombre}` : ""}</h1>

        <section className="cuenta-datos" aria-labelledby="cuenta-datos-titulo">
          <h2 id="cuenta-datos-titulo">Tus datos</h2>
          <dl>
            <div>
              <dt>Email</dt>
              <dd>{email ?? "—"}</dd>
            </div>
            <div>
              <dt>Nombre</dt>
              <dd>{nombre ?? "—"}</dd>
            </div>
          </dl>
        </section>

        {esPersonal ? (
          <p className="cuenta-panel">
            <Link href="/panel" className="btn">
              Ir al panel
            </Link>
          </p>
        ) : (
          <section className="cuenta-destacado" aria-labelledby="cuenta-cliente-titulo">
            <h2 id="cuenta-cliente-titulo">Cuenta de cliente</h2>
            <p>Con tu cuenta vas a poder seguir tus reparaciones y ver tus compras.</p>
          </section>
        )}

        <nav className="cuenta-accesos" aria-label="Accesos de tu cuenta">
          <Link href="/" className="cuenta-acceso">
            Ver celulares en venta
          </Link>
          <Link href="/seguimiento" className="cuenta-acceso">
            Seguir una reparación
          </Link>
        </nav>

        <button type="button" className="btn btn-quiet" onClick={cerrarSesion}>
          Cerrar sesión
        </button>
      </main>
      <PiePublico />
    </div>
  );
}
