import type { ReactNode } from "react";
import { CarritoProvider } from "@/features/tienda/carrito/carrito-provider";

/**
 * Todas las páginas de la tienda comparten el carrito (S23.10): la ficha agrega, el encabezado muestra cuántas unidades
 * hay y /tienda/carrito arma el pedido. El proveedor solo corre en el navegador (localStorage o la cuenta del cliente).
 */
export default function TiendaLayout({ children }: { children: ReactNode }) {
  return <CarritoProvider>{children}</CarritoProvider>;
}
