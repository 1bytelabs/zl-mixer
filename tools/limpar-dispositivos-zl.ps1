<#
  Limpa do Windows os dispositivos virtuais do ZL Mixer: os "fantasmas" de instalações e partidas
  anteriores ("2- ZL Mixer - Jogo", "3- ZL Mixer - Chat", ...) e as cópias duplicadas.
  Remove SÓ o que é do ZL Mixer:
    - dispositivos USB virtuais com VID 1209 e PID 5A41..5A46 (os 6 canais);
    - endpoints de áudio cujo nome é "ZL Mixer - ..." (com ou sem o prefixo numerado).
  Não toca em nenhum outro dispositivo.

  Como usar: feche o ZL Mixer e rode (ele pede permissão de administrador sozinho):
    powershell -ExecutionPolicy Bypass -File .\limpar-dispositivos-zl.ps1
  Para só listar, sem remover nada:  ... -File .\limpar-dispositivos-zl.ps1 -SoListar
  Na próxima vez que o ZL Mixer abrir, ele recria os 6 dispositivos limpos.
#>
param([switch]$SoListar)

$ErrorActionPreference = 'Stop'

# Pede administrador, se ainda não estiver.
$admin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $admin -and -not $SoListar) {
    $argLista = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$PSCommandPath`"")
    Start-Process powershell -Verb RunAs -ArgumentList $argLista
    return
}

# 1) O mixer precisa estar fechado.
if (Get-Process -Name ZLMixer -ErrorAction SilentlyContinue) {
    Write-Host 'O ZL Mixer está aberto. Feche-o e rode o script de novo.' -ForegroundColor Yellow
    if (-not $SoListar) { Read-Host 'Enter para sair' | Out-Null }
    return
}

# 2) Desconecta o que ainda estiver conectado pelo cliente USB/IP (só os canais do mixer).
$usbip = Join-Path $env:ProgramFiles 'USBip\usbip.exe'
if ((Test-Path $usbip) -and -not $SoListar) {
    $linhas = & $usbip port 2>$null
    $porta = $null
    foreach ($l in $linhas) {
        if ($l -match '^\s*Port\s+(\d+):') { $porta = [int]$Matches[1] }
        elseif ($porta -ne $null -and $l -match 'usbip://127\.0\.0\.1:3240/1-[1-6]') {
            & $usbip detach -p $porta 2>$null | Out-Null
            $porta = $null
        }
    }
    Start-Sleep -Seconds 2
}
# Servidor de canais parado, se sobrou algum.
if (-not $SoListar) { Get-Process -Name 'usbip-prototipo' -ErrorAction SilentlyContinue | Stop-Process -Force }

# 3) Monta a lista do que é do ZL Mixer.
$todos = Get-PnpDevice -ErrorAction SilentlyContinue
$usb = $todos | Where-Object { $_.InstanceId -match '^USB\\VID_1209&PID_5A4[1-6]&' }
$endpoints = $todos | Where-Object {
    $_.Class -eq 'AudioEndpoint' -and $_.FriendlyName -match '(\d+-\s*)?ZL Mixer - '
}
$alvo = @($usb) + @($endpoints) | Where-Object { $_ }

if (-not $alvo) {
    Write-Host 'Nada do ZL Mixer para limpar.' -ForegroundColor Green
    if (-not $SoListar) { Read-Host 'Enter para sair' | Out-Null }
    return
}

Write-Host ''
Write-Host ("Dispositivos do ZL Mixer encontrados: {0}" -f $alvo.Count) -ForegroundColor Cyan
$alvo | Sort-Object Class, FriendlyName | ForEach-Object {
    Write-Host ("  [{0,-7}] {1,-45} {2}" -f $_.Status, $_.FriendlyName, $_.Class)
}

if ($SoListar) { return }

Write-Host ''
$r = Read-Host 'Remover todos? (S/N)'
if ($r -notmatch '^[sSyY]') { Write-Host 'Cancelado, nada foi removido.'; return }

# 4) Remove: primeiro os dispositivos USB (os endpoints de áudio vão junto), depois o que sobrar.
$ok = 0; $falha = 0
foreach ($grupo in @($usb, $endpoints)) {
    foreach ($d in $grupo) {
        if (-not $d) { continue }
        $saida = & pnputil.exe /remove-device "$($d.InstanceId)" 2>&1 | Out-String
        if ($LASTEXITCODE -eq 0) { $ok++ } else { $falha++; Write-Host ("  não removeu: {0} -> {1}" -f $d.FriendlyName, $saida.Trim()) -ForegroundColor DarkYellow }
    }
}

# 5) Confere.
$sobrou = Get-PnpDevice -ErrorAction SilentlyContinue | Where-Object {
    $_.InstanceId -match '^USB\\VID_1209&PID_5A4[1-6]&' -or
    ($_.Class -eq 'AudioEndpoint' -and $_.FriendlyName -match '(\d+-\s*)?ZL Mixer - ')
}
Write-Host ''
Write-Host ("Removidos: {0}   Falhas: {1}   Restaram: {2}" -f $ok, $falha, @($sobrou).Count) -ForegroundColor Cyan
if ($sobrou) { $sobrou | ForEach-Object { Write-Host ("  restou: {0}" -f $_.FriendlyName) } }
Write-Host 'Pronto. Abra o ZL Mixer: ele recria os 6 dispositivos limpos.' -ForegroundColor Green
Read-Host 'Enter para sair' | Out-Null
