# Gera o pacote do SmartLine Desktop (.exe self-contained) em backend\publish-desktop.
# Rode no PowerShell, na pasta backend:   .\publicar-desktop.ps1          (ou com -Zip)
# Passos: build do frontend -> wwwroot -> publish da API -> publish do Desktop -> monta a pasta.
param(
    [switch]$Zip,            # também gera ..\SmartLine-v<versão>.zip
    [switch]$SemFrontend,    # pula o npm run build (usa o wwwroot que já está na API)
    [switch]$SemExeAntigo    # não inclui a cópia SmartLine.Desktop.exe (ver passo 4)
)
$ErrorActionPreference = 'Stop'
$raiz = Split-Path -Parent $PSScriptRoot        # D:\Smart Line

# Versão do pacote: sai do backend\Directory.Build.props, o único lugar onde ela é definida.
# É a mesma que vai carimbada nos .exe e que o sistema compara com a última release do GitHub.
$versao = ([xml](Get-Content (Join-Path $PSScriptRoot 'Directory.Build.props'))).Project.PropertyGroup.Version
if (-not $versao) { throw 'Não achei <Version> em backend\Directory.Build.props' }
$versao = $versao.Trim()
$backend = $PSScriptRoot
$frontend = Join-Path $raiz 'frontend'
$wwwroot = Join-Path $backend 'SmartLine.API\wwwroot'
$publishApi = Join-Path $backend 'publish'
$destino = Join-Path $backend 'publish-desktop'

# O pacote anterior não pode estar rodando (o backend fica aberto como processo filho mesmo
# depois de fechar a janela): senão a cópia do .exe e do banco falha.
$rodando = Get-Process -Name 'SmartLine.API', 'SmartLineScan', 'SmartLine.Desktop' -ErrorAction SilentlyContinue
if ($rodando) {
    Write-Host 'Encerrando o Smart Line Scan que está aberto...' -ForegroundColor Yellow
    $rodando | Stop-Process -Force
    Start-Sleep -Seconds 2
}

# 1. Frontend
if (-not $SemFrontend) {
    Write-Host '== 1/4 Frontend (npm run build)' -ForegroundColor Cyan
    Push-Location $frontend
    npm run build
    if ($LASTEXITCODE -ne 0) { throw 'npm run build falhou' }
    Pop-Location
    Remove-Item $wwwroot -Recurse -Force -ErrorAction SilentlyContinue
    Copy-Item (Join-Path $frontend 'dist') $wwwroot -Recurse
}

# 2. API self-contained, arquivo único
Write-Host '== 2/4 Publish da API' -ForegroundColor Cyan
Remove-Item $publishApi -Recurse -Force -ErrorAction SilentlyContinue
dotnet publish (Join-Path $backend 'SmartLine.API\SmartLine.API.csproj') -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o $publishApi
if ($LASTEXITCODE -ne 0) { throw 'publish da API falhou' }

# 3. Desktop self-contained, arquivo único. Antes de apagar a pasta, guarda o que é DADO do
#    pacote e não pode se perder: .env, o banco (smartline.db + -wal/-shm: licença, clientes,
#    medições, usuários), e as fotos das paradas (ImagesStopReason). Sem isso,
#    republicar pedia a licença de novo.
Write-Host '== 3/4 Publish do Desktop' -ForegroundColor Cyan
$envAnterior = $null
if (Test-Path (Join-Path $destino '.env')) { $envAnterior = Get-Content (Join-Path $destino '.env') -Raw }
$guardados = Join-Path $backend 'publish-desktop.dados-anteriores'
Remove-Item $guardados -Recurse -Force -ErrorAction SilentlyContinue
New-Item $guardados -ItemType Directory | Out-Null
foreach ($nome in @('smartline.db', 'smartline.db-wal', 'smartline.db-shm', 'ImagesStopReason', 'navegador', 'SmartLine.Desktop.exe.WebView2', 'ultimo-servidor.txt', 'preferencias.json')) {
    $origem = Join-Path $destino $nome
    if (Test-Path $origem) { Copy-Item $origem (Join-Path $guardados $nome) -Recurse -Force }
}
Remove-Item $destino -Recurse -Force -ErrorAction SilentlyContinue
dotnet publish (Join-Path $backend 'SmartLine.Desktop\SmartLine.Desktop.csproj') -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o $destino
if ($LASTEXITCODE -ne 0) { throw 'publish do Desktop falhou' }

# 4. Monta a pasta: API + wwwroot + .env + servidor.txt vazio (modo servidor)
Write-Host '== 4/4 Montando a pasta' -ForegroundColor Cyan
Copy-Item (Join-Path $publishApi 'SmartLine.API.exe') $destino
Copy-Item $wwwroot (Join-Path $destino 'wwwroot') -Recurse
Get-ChildItem $destino -Filter '*.pdb' | Remove-Item -Force
Get-ChildItem $destino -Filter 'Microsoft.Web.WebView2.*.xml' | Remove-Item -Force
Set-Content (Join-Path $destino 'servidor.txt') '' -NoNewline

# O .exe passou a se chamar SmartLineScan.exe (28/10). Quem faz a troca numa atualização é o
# programa ANTIGO, que exige e abre SmartLine.Desktop.exe: enquanto houver instalação até a
# 1.1.3 para atualizar, o pacote leva uma cópia com o nome antigo (o programa novo apaga o que
# sobrou dela quando o pacote parar de trazê-la). Com todas atualizadas, publique com -SemExeAntigo.
if (-not $SemExeAntigo) {
    Copy-Item (Join-Path $destino 'SmartLineScan.exe') (Join-Path $destino 'SmartLine.Desktop.exe')
    Write-Host 'Cópia SmartLine.Desktop.exe incluída para as instalações antigas atualizarem (-SemExeAntigo para não incluir).' -ForegroundColor Yellow
}

# Devolve os dados do pacote anterior (banco e fotos das paradas)
if (Test-Path $guardados) {
    Get-ChildItem $guardados -Force | ForEach-Object { Copy-Item $_.FullName (Join-Path $destino $_.Name) -Recurse -Force }
    Remove-Item $guardados -Recurse -Force
    if (Test-Path (Join-Path $destino 'smartline.db')) { Write-Host 'Banco do pacote anterior preservado (licença, clientes, medições).' -ForegroundColor Green }
}

# .env de produção: o do pacote anterior, senão o de desenvolvimento sem as linhas só de dev
if (-not $envAnterior) {
    $envDev = Join-Path $backend 'SmartLine.Desktop\bin\Debug\net10.0-windows\.env'
    if (Test-Path $envDev) {
        $envAnterior = (Get-Content $envDev | Where-Object { $_ -notmatch '^(RELATORIO_URL_BASE|NAVEGADOR_PDF)=' -and $_ -notmatch '^MQTT_LOG_BRUTO=true' }) -join "`r`n"
    }
}
if ($envAnterior) { Set-Content (Join-Path $destino '.env') $envAnterior -NoNewline }
else { Write-Warning 'Sem .env: crie backend\publish-desktop\.env com JWT_SECRET=... antes de distribuir' }

if ($Zip) {
    # O zip é o pacote para o cliente: vai SEM o banco e sem as fotos desta instalação (o cliente
    # ativa a licença e cadastra o dele; o .env vai, mas a senha do WISE é ajustada lá).
    # O nome leva a versão: é esse arquivo que vira o anexo da release no GitHub, e é por ele
    # que as instalações em campo se atualizam sozinhas.
    $arquivoZip = Join-Path $raiz "SmartLine-v$versao.zip"
    Remove-Item $arquivoZip -Force -ErrorAction SilentlyContinue
    # Fora do pacote: banco e fotos (são desta instalação) e os arquivos de atualização.
    $itens = Get-ChildItem $destino -Force | Where-Object {
        $_.Name -notlike 'smartline.db*' -and $_.Name -ne 'ImagesStopReason' -and
        $_.Name -ne 'versao-anterior' -and $_.Name -ne 'atualizacao.log' -and $_.Name -ne 'atualizacao-falhou.txt' -and
        $_.Name -ne 'ultimo-servidor.txt' -and $_.Name -ne 'preferencias.json' -and
        # Dados da tela deste PC (login, fila sem servidor): nunca vão para outro computador
        $_.Name -ne 'navegador' -and $_.Name -notlike '*.WebView2'
    }
    Compress-Archive -Path $itens.FullName -DestinationPath $arquivoZip
    Write-Host "Zip: $arquivoZip (sem banco e sem fotos)" -ForegroundColor Green
    Write-Host ''
    Write-Host 'Para as instalacoes em campo se atualizarem, publique este zip como release:' -ForegroundColor Cyan
    Write-Host "  https://github.com/manoeldr/smartline-atualizacoes/releases/new" -ForegroundColor Cyan
    Write-Host "  tag v$versao  ·  anexe o $([IO.Path]::GetFileName($arquivoZip))  ·  descreva o que mudou" -ForegroundColor Cyan
}
Write-Host "Pacote pronto em $destino (versao $versao)" -ForegroundColor Green
Write-Host 'Programa: SmartLineScan.exe (precisa do WebView2 Runtime no PC). O atalho na área de trabalho se cria em Configurações → Geral.'
