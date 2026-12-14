# Prompt para OpenCode — terminar la Fase 10

Pegá el bloque en OpenCode abierto en `C:\Desarrollos\D personales\Punto iOS`. Si el modelo es chico, pedile
**un slice por vez** ("Hacé solo S30a backend") y revisá entre uno y otro.

```
## Contexto (no cambiar)
- Punto iOS: PWA de un local de reparación y venta de iPhone. Backend ASP.NET Core 10 + EF Core + Npgsql
  (backend/, Hexagonal + Vertical Slice + Modular Monolith: Domain / Application/Features / Infrastructure / Api).
  Frontend Next.js 16 (cacheComponents) + React 19 (frontend/). PostgreSQL en Docker (contenedor puntoios-postgres).
- Leé AGENTS.md completo y seguí sus reglas (decimal/NUMERIC para dinero, ProblemDetails con `codigo`, permisos
  validados en backend, paginación, nunca exponer costos ni IMEI en DTOs públicos, no borrar movimientos de stock).
- El plan y el contrato están en docs/planes/F10-repuestos-compras-mostrador.md. Leelo entero. S29a y S29b ya
  están hechos: usalos como modelo (backend/src/**/Compras, Features/Accesorios/AccesoPorTipo.cs,
  RepuestosController, frontend/src/features/compras y features/accesorios/seccion.ts).
- Estilo visual del panel: clases de frontend/src/app/globals.css y frontend/src/app/consola.css ("Consola del
  taller"). Íconos de módulos en frontend/src/components/icono-modulo.tsx.

## Tarea, en este orden (un slice cerrado antes de empezar el siguiente)
1. S30a + S30a-bis BACKEND: ítems de presupuesto del stock (VarianteId, Cantidad, CostoUnitario), ajustes de
   precio por local (multiplicador 2.00, mano de obra 20000, bloqueo) con permisos presupuestos.ajustes y
   presupuestos.ajustes_bloquear, reservas de repuestos (aprobar reserva aunque falte + notificación
   repuesto_faltante; nueva versión libera; terminar consume con movimiento consumo_reparacion o 409
   repuesto_sin_stock; rechazar/no realizar/cancelar liberan). Todo con variantes FOR UPDATE ordenadas por id.
2. S30a + S30a-bis FRONTEND: editor de presupuesto con "Del stock / A comprar", costo y "Precio al cliente"
   (candado si está bloqueado), mano de obra automática, bloque "Repuestos reservados" en la orden con LED por
   estado, pantalla de ajustes de precio.
3. S30b BACKEND y FRONTEND: venta de mostrador (/mostrador), pensada para el celular.
4. S30c BACKEND y FRONTEND: Control del taller (/control): tablero por técnico, uso de repuestos por técnico,
   historial de stock.

## Reglas
- NUNCA edites .env / .env.local, NUNCA hagas commit ni push (el dueño commitea), NUNCA borres archivos sin preguntar.
- No agregues dependencias nuevas sin preguntar.
- Cada slice con migración EF propia:
  cd backend
  dotnet tool restore
  dotnet ef migrations add <Nombre> -p src/PuntoIOS.Infrastructure -s src/PuntoIOS.Api -o Persistence/Migrations
  Revisá el SQL generado. No modifiques migraciones ya existentes.
- Pruebas desde el primer cambio: unitarias de dominio, integración con Testcontainers (incluye concurrencia:
  dos operaciones simultáneas sobre la misma variante; invariante StockActual = suma de movimientos y
  StockReservado <= StockActual), y tests del frontend con vitest + Testing Library.
- Al cerrar cada slice: marcá ✅ en el plan F10, agregá un párrafo corto en docs/SDD.md y una línea en
  docs/planes/PROGRESO-OPENCODE.md con archivos tocados y resultados.

## Verificación obligatoria por slice (y no digas que pasa sin correrlo)
cd backend
dotnet build
dotnet test tests/PuntoIOS.UnitTests
dotnet test tests/PuntoIOS.ArchitectureTests
dotnet test tests/PuntoIOS.IntegrationTests
cd ../frontend
npx vitest run
npm run lint
npx tsc --noEmit
npm run build

## Pará y preguntame antes de
- cambiar una regla de negocio del plan o inventar una que no está;
- tocar migraciones ya aplicadas, datos existentes o borrar algo;
- un cambio que obligue a reescribir tests existentes que no son del slice.

## Al terminar cada slice
Resumen corto: qué hiciste, archivos, comandos con sus resultados reales y lo pendiente.
```
