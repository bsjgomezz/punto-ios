# Usar Punto iOS desde internet con el backend en la PC

El frontend está publicado en Vercel (https://punto-ios.vercel.app). El backend y PostgreSQL corren en la PC y se
exponen a internet con Tailscale Funnel solo mientras están encendidos.

## Dirección del backend

`https://laptop-4gg6ukgv.tail29705e.ts.net` (fija; cargada en Vercel como `NEXT_PUBLIC_API_BASE_URL`).

## Cada vez que se quiera usar

1. Abrir Docker Desktop (PostgreSQL).
2. Backend, en `backend`:
   ```
   dotnet run --project src/PuntoIOS.Api
   ```
3. Túnel, en una PowerShell como Administrador:
   ```
   tailscale funnel 5080
   ```
4. Entrar a https://punto-ios.vercel.app. El "Estado del sistema" debe quedar todo en verde.

Para apagar: Ctrl+C en las dos ventanas. Con la PC apagada no funciona nada, tampoco el portal de seguimiento.

## Configuración que esto requiere

- **CORS:** `Cors__AllowedOrigins` debe incluir `https://punto-ios.vercel.app`. En Development el backend carga el `.env`
  de la raíz del repositorio y ese valor **pisa** a `appsettings.Development.json`, así que hay que cambiarlo en los dos.
- **Vercel (Production):** `NEXT_PUBLIC_API_BASE_URL`, `NEXT_PUBLIC_FIREBASE_API_KEY`, `NEXT_PUBLIC_FIREBASE_AUTH_DOMAIN`,
  `NEXT_PUBLIC_FIREBASE_PROJECT_ID`, `NEXT_PUBLIC_PORTAL_URL=https://punto-ios.vercel.app`,
  `NEXT_PUBLIC_WHATSAPP_NUMERO=5493498522613` (catálogo público). Se graban al publicar:
  si cambian, hacer Redeploy sin la caché de compilación.
- **Firebase:** `punto-ios.vercel.app` en Authentication → Settings → Dominios autorizados.

## Problemas conocidos

- En la propia laptop con Tailscale activo, la dirección `.ts.net` resuelve a una IP privada de Tailscale; algunos
  navegadores bloquean que una página pública la llame. Desde otros dispositivos funciona normal.
- El portal limita intentos por IP. Detrás del túnel las consultas llegan desde 127.0.0.1, pero en Development se lee la IP
  real que manda Tailscale (`Proxy:ConfiarEnEncabezadosReenviados`): cada cliente tiene su propio límite.
- El catálogo público (`/`) también limita por IP (60 consultas y 300 fotos por minuto, sección `CatalogoPublico`): si el
  catálogo empieza a responder 429, revisar que `Proxy:ConfiarEnEncabezadosReenviados` siga prendido o subir los valores
  (`CatalogoPublico__ConsultasPorMinutoPorIp`, `CatalogoPublico__FotosPorMinutoPorIp`).
- PostgreSQL solo escucha en la propia PC (`127.0.0.1`). La próxima vez que corra `iniciar.cmd` Docker recrea el contenedor con
  ese cambio; los datos quedan en su volumen. Si la API tarda en conectar, usar `Host=127.0.0.1` en lugar de `localhost`.
- Plan a futuro (Fase 13): backend y base en un servidor (Azure o Railway) para que funcione con la PC apagada.
