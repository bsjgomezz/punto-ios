# Levanta Punto iOS en esta PC: Docker (PostgreSQL), revisa el tunel de Tailscale y arranca el backend.
# Uso: doble clic en iniciar.cmd (en la raiz del proyecto). Para apagar el backend: Ctrl+C en esta ventana.

# Continue: en Windows PowerShell 5.1, redirigir la salida de error de docker/tailscale con "Stop" corta el script.
$ErrorActionPreference = "Continue"
$raiz = Split-Path -Parent $PSScriptRoot
$puerto = 5080
$Host.UI.RawUI.WindowTitle = "Punto iOS - backend"

function Paso($texto) { Write-Host ""; Write-Host "==> $texto" -ForegroundColor Cyan }
function Ok($texto) { Write-Host "    $texto" -ForegroundColor Green }
function Aviso($texto) { Write-Host "    $texto" -ForegroundColor Yellow }
function Falla($texto) {
    Write-Host "    $texto" -ForegroundColor Red
    Read-Host "Apretá Enter para cerrar"
    exit 1
}

function DockerResponde {
    docker info *> $null
    return $LASTEXITCODE -eq 0
}

# 1. Docker Desktop
Paso "Docker"
if (-not (Get-Command docker -ErrorAction SilentlyContinue)) {
    Falla "No encuentro Docker. Instalá Docker Desktop."
}
if (-not (DockerResponde)) {
    $dockerDesktop = Join-Path $env:ProgramFiles "Docker\Docker\Docker Desktop.exe"
    if (-not (Test-Path $dockerDesktop)) { Falla "Docker no está abierto y no encuentro Docker Desktop. Abrilo a mano." }
    Aviso "Abriendo Docker Desktop (puede tardar un minuto)..."
    Start-Process $dockerDesktop
    $limite = (Get-Date).AddMinutes(3)
    while (-not (DockerResponde)) {
        if ((Get-Date) -gt $limite) { Falla "Docker no respondió en 3 minutos. Revisá Docker Desktop." }
        Start-Sleep -Seconds 3
    }
}
Ok "Docker funcionando."

# 2. PostgreSQL
Paso "Base de datos (PostgreSQL)"
Push-Location $raiz
try {
    docker compose up -d --wait postgres
    if ($LASTEXITCODE -ne 0) { Falla "No pude levantar PostgreSQL. Mirá el mensaje de arriba." }
} finally {
    Pop-Location
}
Ok "PostgreSQL listo."

# 3. Tunel de Tailscale (solo se revisa: activarlo pide permisos de Administrador)
Paso "Túnel de Tailscale"
if (Get-Command tailscale -ErrorAction SilentlyContinue) {
    $estado = (tailscale funnel status 2>$null) -join "`n"
    if ($estado -match "127\.0\.0\.1:$puerto" -and $estado -match "Funnel on") {
        Ok "El túnel está activo."
    } else {
        Aviso "El túnel no está activo. Abrí una PowerShell como Administrador y corré una sola vez:"
        Aviso "    tailscale funnel --bg $puerto"
        Aviso "Queda prendido aunque reinicies la PC. Sin el túnel, la app solo anda en esta PC."
    }
} else {
    Aviso "No encuentro Tailscale: la app va a andar solo en esta PC."
}

# 4. Backend
Paso "Backend"
$ocupado = Get-NetTCPConnection -LocalPort $puerto -State Listen -ErrorAction SilentlyContinue
if ($ocupado) {
    $proceso = Get-Process -Id ($ocupado | Select-Object -First 1).OwningProcess -ErrorAction SilentlyContinue
    Aviso "Ya hay algo escuchando en el puerto $puerto ($($proceso.ProcessName), id $($proceso.Id))."
    Aviso "Si es un backend viejo, cerralo con: Stop-Process -Id $($proceso.Id)  y volvé a ejecutar este archivo."
    Read-Host "Apretá Enter para cerrar"
    exit 0
}
Ok "Arrancando... cuando diga 'Now listening on: http://localhost:$puerto' ya está."
Ok "Comprobá en: https://punto-ios.vercel.app  (Estado del sistema en verde)"
Ok "Para apagarlo: Ctrl+C en esta ventana."
Write-Host ""
Set-Location (Join-Path $raiz "backend")
dotnet run --project src/PuntoIOS.Api
Read-Host "El backend se detuvo. Apretá Enter para cerrar"
