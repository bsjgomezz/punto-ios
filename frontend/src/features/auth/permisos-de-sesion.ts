"use client";

import { createContext, useContext } from "react";

/**
 * Permisos de la sesión ya confirmada, que `RequirePersonal` les pasa a las pantallas del personal: se conocen desde el
 * primer dibujo, así las secciones, las pestañas y Ajustes no aparecen de a poco. null = todavía no se saben.
 */
export const PermisosDeSesionContext = createContext<readonly string[] | null>(null);

export const usePermisosDeSesion = () => useContext(PermisosDeSesionContext);
