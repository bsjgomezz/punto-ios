# Prompt para OpenCode — continuar R1 (rediseño visual)

Pegá todo lo que está dentro del bloque en OpenCode, abierto en `C:\Desarrollos\D personales\Punto iOS`.

```
## Contexto (no cambiar)
- Proyecto: Punto iOS, PWA de un local de reparación y venta de iPhone. Frontend en `frontend/`:
  Next.js 16 (cacheComponents) + React 19 + Tailwind 4, estilos propios en `frontend/src/app/globals.css`
  y `frontend/src/features/catalogo/catalogo.css`. Backend ASP.NET en `backend/`: NO se toca.
- Idioma de la interfaz: español rioplatense. Código y nombres en español.
- Plan completo y reglas: `docs/planes/R1-rediseno-visual.md`. Leelo entero antes de empezar.
  Avance: la primera etapa sin ✅ es donde seguís.

## Tarea
Continuá el rediseño visual "Consola del taller" etapa por etapa, siguiendo el plan. Es solo estética:
CSS, markup de presentación e íconos SVG en línea. Al terminar cada etapa, marcala con ✅ en el plan y
agregá una línea en `docs/planes/PROGRESO-OPENCODE.md` con qué archivos tocaste.

## Restricciones
- NUNCA cambies lógica, llamadas a la API, permisos, rutas ni textos que usan los tests.
- NUNCA edites `.env`, `.env.local`, nada en `backend/`, ni hagas commits o push.
- No agregues dependencias nuevas. Íconos: SVG en línea, trazo 1.75, `currentColor`, `aria-hidden="true"`.
- Toda transición o animación nueva debe apagarse con `html[data-animaciones="off"]` y con
  `@media (prefers-reduced-motion: reduce)`.
- Mantené Bricolage Grotesque (títulos) y Figtree (texto). Sin mayúsculas sostenidas en etiquetas,
  sin "→" en botones, sin acentuar una sola palabra de un título con otro color.
- Contraste AA y foco visible en todos los controles.

## Verificación (obligatoria al final de cada etapa, desde `frontend/`)
npx vitest run
npm run lint
npx tsc --noEmit
npm run build
Si algo falla, arreglalo antes de pasar a la etapa siguiente. No digas que pasa sin haberlo corrido.

## Pará y preguntame antes de
- borrar un archivo, renombrar un componente exportado o mover carpetas;
- cambiar la estructura de una página de forma que un test tenga que reescribirse;
- tocar cualquier cosa fuera de `frontend/src/` y `docs/planes/`.

## Al terminar
Resumen corto: etapas hechas, archivos tocados, resultado de las cuatro verificaciones, y lo que quedó pendiente.
```

Si OpenCode corre un modelo chico, pedile una etapa por vez: "Hacé solo la etapa N del plan".
