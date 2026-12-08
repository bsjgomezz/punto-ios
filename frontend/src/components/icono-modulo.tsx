/**
 * Íconos de los módulos del panel (R1 "Consola del taller"). Decorativos: el enlace ya lleva su nombre.
 * Trazo 1.75 en currentColor, grilla de 24.
 */
export type NombreModulo =
  | "clientes"
  | "reparaciones"
  | "celulares"
  | "accesorios"
  | "pedidos"
  | "notificaciones"
  | "usuarios"
  | "roles";

const trazos: Record<NombreModulo, React.ReactNode> = {
  clientes: (
    <>
      <circle cx="9" cy="8.5" r="3.25" />
      <path d="M3 19c.6-3.2 3-5 6-5s5.4 1.8 6 5" />
      <path d="M15.5 5.6a3 3 0 0 1 0 5.8M17.5 14.4c1.8.6 3 2.2 3.5 4.6" />
    </>
  ),
  reparaciones: (
    <path d="M14.7 6.3a1 1 0 0 0 0 1.4l1.6 1.6a1 1 0 0 0 1.4 0l3.77-3.77a6 6 0 0 1-7.94 7.94l-6.91 6.91a2.12 2.12 0 0 1-3-3l6.91-6.91a6 6 0 0 1 7.94-7.94l-3.76 3.76Z" />
  ),
  celulares: (
    <>
      <rect x="6.5" y="2.75" width="11" height="18.5" rx="2.75" />
      <path d="M10.5 5.5h3" />
      <path d="M11 18h2" />
    </>
  ),
  accesorios: (
    <>
      <path d="M9 3v4M15 3v4" />
      <path d="M6.5 7h11v3.5a5.5 5.5 0 0 1-11 0V7Z" />
      <path d="M12 16v5" />
    </>
  ),
  pedidos: (
    <>
      <path d="m3.5 7.5 8.5-4.25 8.5 4.25v9L12 20.75 3.5 16.5v-9Z" />
      <path d="m3.5 7.5 8.5 4.25 8.5-4.25M12 11.75v9" />
    </>
  ),
  notificaciones: (
    <>
      <path d="M6 16.5V11a6 6 0 1 1 12 0v5.5l1.5 1.5h-15L6 16.5Z" />
      <path d="M10 20.5a2 2 0 0 0 4 0" />
    </>
  ),
  usuarios: (
    <>
      <rect x="3.5" y="5" width="17" height="14" rx="2.5" />
      <circle cx="9" cy="11" r="2.25" />
      <path d="M5.75 16.25c.5-1.5 1.7-2.25 3.25-2.25s2.75.75 3.25 2.25M14.5 10h3.5M14.5 13.5h2.5" />
    </>
  ),
  roles: (
    <>
      <path d="M12 3 4.5 6v5.5c0 4.6 3.2 8.2 7.5 9.5 4.3-1.3 7.5-4.9 7.5-9.5V6L12 3Z" />
      <path d="m9 12 2.2 2.2L15.5 10" />
    </>
  ),
};

export function IconoModulo({ nombre }: { nombre: NombreModulo }) {
  return (
    <span className="panel-link-icono" aria-hidden="true">
      <svg
        viewBox="0 0 24 24"
        width="22"
        height="22"
        fill="none"
        stroke="currentColor"
        strokeWidth="1.75"
        strokeLinecap="round"
        strokeLinejoin="round"
      >
        {trazos[nombre]}
      </svg>
    </span>
  );
}
