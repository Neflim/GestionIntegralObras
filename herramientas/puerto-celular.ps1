# Prepara tu PC para probar la app del celular contra la web que corre en Visual Studio.
# Abre el puerto 5280 en el firewall de Windows, solo para redes PRIVADAS (tu casa o la oficina),
# y te muestra la dirección que hay que poner en la app. Pide permiso de administrador.
# Con -Cerrar borra esa regla del firewall.
param([switch]$Cerrar, [switch]$Admin)

$ErrorActionPreference = 'Stop'
$Puerto = 5280
$Regla = 'Gestion Obras - app del celular (puerto 5280)'

function Terminar($texto, $color) {
    Write-Host ''
    Write-Host $texto -ForegroundColor $color
    # La ventana de administrador queda abierta para que se lea el resultado.
    if ($Admin -and -not $env:CI) { Read-Host 'Tocá Enter para cerrar esta ventana' | Out-Null }
    exit 0
}

Write-Host ''
Write-Host '=== Gestión Obras: conexión del celular con esta PC ===' -ForegroundColor Green

if (-not $Admin) {
    # Primera vuelta, sin permisos: pide permiso de administrador y se vuelve a abrir.
    Write-Host ''
    Write-Host 'Windows te va a preguntar si dejás hacer cambios: tocá «Sí».' -ForegroundColor Cyan
    $argumentos = "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`" -Admin"
    if ($Cerrar) { $argumentos += ' -Cerrar' }
    try {
        Start-Process powershell -Verb RunAs -ArgumentList $argumentos -Wait
    } catch {
        Terminar 'No se dio el permiso de administrador, así que no cambié nada.' Yellow
    }
    exit 0
}

# ---------- Segunda vuelta, como administrador ----------

Get-NetFirewallRule -DisplayName $Regla -ErrorAction SilentlyContinue | Remove-NetFirewallRule

if ($Cerrar) {
    Terminar 'Listo: borré la regla del firewall. El celular ya no puede entrar a esta PC por el puerto 5280.' Green
}

New-NetFirewallRule -DisplayName $Regla -Direction Inbound -Action Allow -Protocol TCP `
    -LocalPort $Puerto -Profile Private | Out-Null
Write-Host ''
Write-Host "Firewall: abierto el puerto $Puerto, solo en redes privadas." -ForegroundColor Green

# La regla vale solo en redes privadas: si el Wi-Fi está como «Pública», el celular no llega.
$redes = @(Get-NetConnectionProfile)
$publicas = @($redes | Where-Object { $_.NetworkCategory -eq 'Public' })
foreach ($red in $publicas) {
    Write-Host ''
    Write-Host "La red «$($red.Name)» ($($red.InterfaceAlias)) está marcada como PÚBLICA." -ForegroundColor Yellow
    Write-Host 'Así el celular no puede entrar. Pasala a privada solo si es la red de tu casa u oficina.' -ForegroundColor Yellow
    $respuesta = Read-Host '¿La paso a privada? (S/N)'
    if ($respuesta -match '^[sS]') {
        Set-NetConnectionProfile -InterfaceIndex $red.InterfaceIndex -NetworkCategory Private
        Write-Host 'Hecho: ahora es privada.' -ForegroundColor Green
    }
}

# Direcciones de esta PC en la red (las que el celular puede usar)
$indices = $redes | ForEach-Object { $_.InterfaceIndex }
$ips = @(Get-NetIPAddress -AddressFamily IPv4 -ErrorAction SilentlyContinue |
    Where-Object { $indices -contains $_.InterfaceIndex -and $_.IPAddress -notlike '127.*' -and $_.IPAddress -notlike '169.254.*' })

Write-Host ''
if ($ips.Count -eq 0) {
    Write-Host 'No encontré una dirección de red. ¿La PC está conectada al Wi-Fi o al cable?' -ForegroundColor Yellow
} else {
    Write-Host 'En la app del celular, como dirección del servidor, poné:' -ForegroundColor Cyan
    foreach ($ip in $ips) { Write-Host "    http://$($ip.IPAddress):$Puerto      ($($ip.InterfaceAlias))" -ForegroundColor White }
}

$escuchando = Get-NetTCPConnection -LocalPort $Puerto -State Listen -ErrorAction SilentlyContinue
Write-Host ''
if ($escuchando) {
    Write-Host "La web ya está corriendo en el puerto $Puerto." -ForegroundColor Green
} else {
    Write-Host 'La web todavía no está corriendo. En Visual Studio elegí el perfil «Celular (Wi-Fi)»' -ForegroundColor Yellow
    Write-Host '(al lado del botón verde de iniciar) y tocá iniciar.' -ForegroundColor Yellow
}

Terminar 'Listo. El celular tiene que estar conectado al mismo Wi-Fi que esta PC.' Green
