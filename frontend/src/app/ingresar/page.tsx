import { Suspense } from "react";
import { BackLink } from "@/components/back-link";
import { LoginForm } from "@/features/auth/login-form";

type Parametros = Promise<{ volver?: string }>;

/**
 * Lee `volver` de la URL. Es un dato de cada solicitud, así que va dentro de un Suspense:
 * el resto de la página (marca, título, enlace) se sigue prerenderizando.
 */
async function FormularioIngreso({ searchParams }: { searchParams: Parametros }) {
  const { volver } = await searchParams;
  return <LoginForm volver={volver} />;
}

export default function IngresarPage({ searchParams }: { searchParams: Parametros }) {
  return (
    <main className="shell shell-narrow">
      <p className="brand">
        <span className="brand-mark" aria-hidden="true" />
        Punto iOS
      </p>
      <h1 className="page-title">Ingresar</h1>
      <p className="hero-lead">Ingresá o creá tu cuenta para seguir tus reparaciones y ver tus compras.</p>

      <Suspense
        fallback={
          <p className="gate-message" role="status">
            Cargando…
          </p>
        }
      >
        <FormularioIngreso searchParams={searchParams} />
      </Suspense>

      <BackLink href="/">Volver al inicio</BackLink>
    </main>
  );
}
