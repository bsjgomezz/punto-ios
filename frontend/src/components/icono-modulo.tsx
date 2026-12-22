/**
 * Íconos de los módulos del panel (R1 "Consola del taller"). Decorativos: el enlace ya lleva su nombre.
 * Trazo 1.75 en currentColor, grilla de 24.
 */
export type NombreModulo =
  | "clientes"
  | "reparaciones"
  | "celulares"
  | "accesorios"
  | "repuestos"
  | "compras"
  | "mostrador"
  | "proveedores"
  | "control"
  | "pedidos"
  | "caja"
  | "gastos"
  | "finanzas"
  | "ventas"
  | "notificaciones"
  | "usuarios"
  | "roles"
  | "ajustes";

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
  repuestos: (
    <>
      <rect x="7" y="7" width="10" height="10" rx="1.5" />
      <path d="M10 3.5V7M14 3.5V7M10 17v3.5M14 17v3.5M3.5 10H7M3.5 14H7M17 10h3.5M17 14h3.5" />
    </>
  ),
  compras: (
    <>
      <path d="M6 2.75h12v18.5l-2-1.25-2 1.25-2-1.25-2 1.25-2-1.25-2 1.25V2.75Z" />
      <path d="M9 7h6M9 10.5h4" />
      <path d="M9 15h6" strokeWidth="2.25" />
    </>
  ),
  mostrador: (
    <>
      <path d="M4 10.5h16l-1.2 9.25a1.5 1.5 0 0 1-1.5 1.25H6.7a1.5 1.5 0 0 1-1.5-1.25L4 10.5Z" />
      <rect x="8" y="3" width="8" height="5" rx="1" />
      <path d="M12 8v2.5M8.5 14.5h7M8.5 17.5h4" />
    </>
  ),
  proveedores: (
    <>
      <rect x="2.75" y="5.5" width="10.5" height="10" rx="1" />
      <path d="M13.25 9h3.9l3.1 3.4v3.1h-7" />
      <circle cx="7" cy="17.25" r="1.75" />
      <circle cx="17" cy="17.25" r="1.75" />
    </>
  ),
  control: (
    <>
      <rect x="3.5" y="3.5" width="7" height="7" rx="1.25" />
      <rect x="13.5" y="3.5" width="7" height="4.5" rx="1.25" />
      <rect x="13.5" y="11" width="7" height="9.5" rx="1.25" />
      <rect x="3.5" y="13.5" width="7" height="7" rx="1.25" />
    </>
  ),
  pedidos: (
    <>
      <path d="m3.5 7.5 8.5-4.25 8.5 4.25v9L12 20.75 3.5 16.5v-9Z" />
      <path d="m3.5 7.5 8.5 4.25 8.5-4.25M12 11.75v9" />
    </>
  ),
  caja: (
    <>
      <rect x="2.75" y="6" width="18.5" height="12" rx="2" />
      <circle cx="12" cy="12" r="2.75" />
      <path d="M6.25 9.5v5M17.75 9.5v5" />
    </>
  ),
  gastos: (
    <>
      <path d="M19.5 8V6.5A1.5 1.5 0 0 0 18 5H5.5a2 2 0 0 0 0 4h14a1.5 1.5 0 0 1 1.5 1.5v7A1.5 1.5 0 0 1 19.5 19h-14a2 2 0 0 1-2-2V7" />
      <path d="M17.5 14h-3" />
    </>
  ),
  finanzas: (
    <>
      <path d="M3.5 3.5v17h17" />
      <path d="m7 15 3.5-4 3 2.5L19.5 7" />
      <path d="M15.5 7h4v4" />
    </>
  ),
  ventas: (
    <>
      <path d="M12.7 3.5H19A1.5 1.5 0 0 1 20.5 5v6.3a2 2 0 0 1-.6 1.4l-7.2 7.2a2 2 0 0 1-2.8 0l-5.8-5.8a2 2 0 0 1 0-2.8l7.2-7.2a2 2 0 0 1 1.4-.6Z" />
      <circle cx="16" cy="8" r="1.25" />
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
  ajustes: (
    <>
      <path d="M12.22 2h-.44a2 2 0 0 0-2 2v.18a2 2 0 0 1-1 1.73l-.43.25a2 2 0 0 1-2 0l-.15-.08a2 2 0 0 0-2.73.73l-.22.38a2 2 0 0 0 .73 2.73l.15.1a2 2 0 0 1 1 1.72v.51a2 2 0 0 1-1 1.74l-.15.09a2 2 0 0 0-.73 2.73l.22.38a2 2 0 0 0 2.73.73l.15-.08a2 2 0 0 1 2 0l.43.25a2 2 0 0 1 1 1.73V20a2 2 0 0 0 2 2h.44a2 2 0 0 0 2-2v-.18a2 2 0 0 1 1-1.73l.43-.25a2 2 0 0 1 2 0l.15.08a2 2 0 0 0 2.73-.73l.22-.39a2 2 0 0 0-.73-2.73l-.15-.08a2 2 0 0 1-1-1.74v-.5a2 2 0 0 1 1-1.74l.15-.09a2 2 0 0 0 .73-2.73l-.22-.38a2 2 0 0 0-2.73-.73l-.15.08a2 2 0 0 1-2 0l-.43-.25a2 2 0 0 1-1-1.73V4a2 2 0 0 0-2-2Z" />
      <circle cx="12" cy="12" r="3" />
    </>
  ),
};

/** Solo el dibujo, sin el recuadro de las tarjetas del panel. */
export function TrazoModulo({ nombre, tamano }: { nombre: NombreModulo; tamano: number }) {
  return (
    <svg
      aria-hidden="true"
      viewBox="0 0 24 24"
      width={tamano}
      height={tamano}
      fill="none"
      stroke="currentColor"
      strokeWidth="1.75"
      strokeLinecap="round"
      strokeLinejoin="round"
    >
      {trazos[nombre]}
    </svg>
  );
}

export function IconoModulo({ nombre }: { nombre: NombreModulo }) {
  return (
    <span className="panel-link-icono" aria-hidden="true">
      <TrazoModulo nombre={nombre} tamano={22} />
    </span>
  );
}
