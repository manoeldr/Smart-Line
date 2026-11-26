# 8. Build, publicação e instalação

> Parte da [documentação do Smart Line Scan](README.md). Script oficial: `backend/publicar-desktop.ps1`.

## 8.1 Visão geral do pacote

O pacote é a pasta `backend/publish-desktop/`:

```
publish-desktop/
├── SmartLineScan.exe       ← o programa (WinForms + WebView2, self-contained, arquivo único; projeto SmartLine.Desktop)
├── SmartLine.Desktop.exe   ← só com -ComExeAntigo: cópia com o nome antigo, para uma instalação parada na 1.1.3 ou anterior
├── navegador/              ← dados da tela deste PC (login, fila sem servidor); nunca vai no zip
├── SmartLine.API.exe       ← backend self-contained, arquivo único; sobe como processo filho
├── wwwroot/                ← frontend buildado (npm run build)
├── .env                    ← segredos e opções (JWT_SECRET, MQTT_*, WISE_HTTP_*)
├── servidor.txt            ← vazio = este PC é o servidor; IP[:porta] = estação
├── smartline.db (+ -wal, -shm)  ← criado na primeira subida; preservado ao republicar
└── ImagesStopReason/       ← fotos das paradas; preservadas ao republicar
```

Requisito no PC de destino: Windows x64 com **WebView2 Runtime**. Não precisa de .NET instalado.

## 8.2 Publicar

No PowerShell, na pasta `backend`:

```powershell
.\publicar-desktop.ps1                 # completo: frontend + API + Desktop + monta a pasta
.\publicar-desktop.ps1 -SemFrontend    # reaproveita o wwwroot já em SmartLine.API (só backend/desktop)
.\publicar-desktop.ps1 -Zip            # também gera ..\SmartLine-Pacote-SelfContained.zip (sem banco e sem fotos)
```

O que o script faz, na ordem:
1. **Encerra** `SmartLine.API`/`SmartLine.Desktop` abertos (o backend fica como processo filho mesmo com a janela fechada; senão a cópia falha).
2. `npm run build` em `frontend/` e copia `dist/` para `SmartLine.API/wwwroot` (pulado com `-SemFrontend`).
3. `dotnet publish SmartLine.API -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish`.
4. **Guarda** `.env`, `smartline.db*` e `ImagesStopReason` do pacote anterior, apaga `publish-desktop`, publica o Desktop com os mesmos parâmetros e **devolve** os dados. Sem isso, republicar pedia a licença de novo.
5. Copia `SmartLine.API.exe` e `wwwroot`, remove `.pdb` e XML do WebView2, cria `servidor.txt` vazio.
6. `.env`: o do pacote anterior; senão o de `SmartLine.Desktop/bin/Debug/net10.0-windows/.env` **sem** `RELATORIO_URL_BASE`, `NAVEGADOR_PDF` e `MQTT_LOG_BRUTO=true`. Se não achar nenhum, avisa: crie `publish-desktop\.env` com `JWT_SECRET=…` antes de distribuir.
7. Com `-Zip`: zip para o cliente **sem** `smartline.db*` e `ImagesStopReason` (o cliente ativa a própria licença e cadastra os dados dele).

O `.env` do pacote precisa ter, além do `JWT_SECRET`: `MQTT_PORTA`, `MQTT_LOG_BRUTO=false`, `WISE_HTTP_PORTA`, `WISE_HTTP_USUARIO`, `WISE_HTTP_SENHA` (lição de 22/10: sem as `WISE_*` o zerar falhava com 400).

### Publicação manual (sem o script)
Resumo: `npm run build` → copiar `dist` para `wwwroot` → `dotnet publish` da API → copiar `SmartLine.API.exe`, `wwwroot` e `.env` para a pasta de build do Desktop (`bin\Debug\net10.0-windows\` ou `bin\Release\...`). O `SmartLineScan.exe` sobe o backend como processo filho (porta 5278 fixa via `ASPNETCORE_URLS`), espera ele responder e abre a interface numa janela WebView2; fechar a janela encerra o backend.

#### 1. Builda o frontend e copia pro backend

```bash
cd frontend
npm run build
```

```powershell
# Windows PowerShell
Remove-Item "backend\SmartLine.API\wwwroot" -Recurse -Force -ErrorAction SilentlyContinue
Copy-Item "frontend\dist" "backend\SmartLine.API\wwwroot" -Recurse
```

#### 2. Publica o backend como self-contained

```powershell
cd backend
dotnet publish SmartLine.API/SmartLine.API.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
```

## 8.3 Instalar no cliente

### PC servidor (um por planta)
1. Descompactar o zip numa pasta fixa (ex.: `C:\SmartLineScan`). Abrir `SmartLineScan.exe`; o atalho na área de trabalho se cria em Configurações → Geral → **Criar atalho**.
2. Abrir. Na primeira vez aparece a **tela de ativação** com o MAC: gerar a chave com `dotnet run --project SmartLine.LicenseGenerator -- <MAC>` ou pela aba Licença de outra instalação (Desenvolvedor), e ativar.
3. Entrar como **`admin` / `admin123`** — o backend cria esse Administrador na primeira subida de qualquer instalação (só quando não existe nenhum) — e **trocar a senha** em Configurações → Usuários, onde também se cadastram os usuários do cliente. Enquanto a senha de fábrica continuar, o log avisa a cada início. O `desenvolvedor` (senha gerada junto com a chave) também já existe, para o suporte.
4. Configurações → Servidor → "Utilizar esse PC como servidor" e **Liberar agora** (firewall: 5278 API, 1883 MQTT, ping — uma confirmação do Windows). A aba mostra o endereço na rede que as estações vão usar.
5. Fixar o **IP** do servidor (reserva DHCP no roteador ou IP estático). Faixa usada na Sanmartin: `192.168.10.x` (bancada: PC `192.168.10.171`, WISE `192.168.10.100`).
6. **Rede**: de preferência o servidor deve ficar conectado ao roteador **por cabo**. Em campo (27/10), estações e navegador não alcançavam o servidor mesmo com a porta 5278 aberta (`Test-NetConnection` respondendo `True`) — a causa era a instabilidade dos clientes para se conectar ao Wi‑Fi, não o sistema. Para conferir a rede antes de culpar o programa: no servidor, `http://localhost:5278` abre o painel; noutro PC, `Test-NetConnection <ip-do-servidor> -Port 5278`.
7. Cadastrar clientes, linhas, máquinas; em IoT, cadastrar os WISE (Configurações → Dispositivos IoT) e configurar cada aparelho conforme o [manual do WISE](Manual-Configuracao-WISE-4051.docx).

### Estações
1. Mesma pasta do pacote (ativada com a chave daquele PC — toda abertura começa no modo local, com backend e banco próprios). Abrir e, em Configurações → Servidor, "Conectar-se a um servidor" com o endereço (ou editar `servidor.txt` com `192.168.10.171` / `192.168.10.171:5278`). Salvar conecta na hora, sem fechar o programa.
2. **A conexão vale até fechar o programa**: na próxima abertura ele volta ao modo local e o endereço fica sugerido na aba (`ultimo-servidor.txt`). É de propósito (27/10): fora da rede do servidor o programa abre do mesmo jeito, em vez de ficar numa tela branca. Se o servidor não responder na abertura pedida, o programa avisa e abre no modo local.
3. Enquanto é estação, o backend local não sobe. Qualquer PC/tablet também pode usar só o navegador: `http://<ip-do-servidor>:5278`.

### Firewall na mão (se o botão não puder ser usado)
```powershell
New-NetFirewallRule -DisplayName "Smart Line Scan - MQTT" -Direction Inbound -Protocol TCP -LocalPort 1883 -Action Allow
New-NetFirewallRule -DisplayName "Smart Line Scan - API"  -Direction Inbound -Protocol TCP -LocalPort 5278 -Action Allow
New-NetFirewallRule -DisplayName "Smart Line Scan - Ping" -Direction Inbound -Protocol ICMPv4 -IcmpType 8 -Action Allow
```

## 8.4 Atualizar uma instalação existente

### Pelo sistema (GitHub Releases)

1. Suba a versão em `backend/Directory.Build.props` (`<Version>1.2.0</Version>`) e publique com `.\publicar-desktop.ps1 -Zip`: sai `SmartLine-v1.2.0.zip` na raiz.
2. Em `https://github.com/manoeldr/smartline-atualizacoes/releases/new`: tag `v1.2.0`, anexe o zip, escreva o que mudou (é o texto que aparece no aviso).
3. Nas instalações com internet, Administrador/Desenvolvedor veem **Atualizar** na barra do topo em até 3 h (ou ao reabrir). Cada computador atualiza a si mesmo — o servidor primeiro, depois as estações, se quiser mantê-las na mesma versão.
4. A troca: `%TEMP%\SmartLineScan\atualizacao\atualizar.ps1` espera o programa fechar, guarda a versão anterior em `versao-anterior\`, copia a nova e reabre. `.env`, `servidor.txt`, `smartline.db*` e `ImagesStopReason/` não são tocados. Se falhar, restaura e deixa `atualizacao-falhou.txt` (o programa avisa ao abrir) e `atualizacao.log`.

Sem internet, ou com `ATUALIZACAO_HABILITADA=false`, o aviso nunca aparece e vale o caminho manual abaixo.

### Na mão

1. Fechar o Smart Line Scan no servidor (o script faz isso quando publica no próprio PC; num cliente, feche a janela e confira no Gerenciador de Tarefas se `SmartLine.API` saiu).
2. **Backup** do banco e das fotos ([9. Operação](09-operacao-e-manutencao.md#92-backup-e-restauração)).
3. Substituir `SmartLineScan.exe`, `SmartLine.API.exe` e `wwwroot/`. **Não** sobrescrever `.env`, `servidor.txt`, `smartline.db*` nem `ImagesStopReason/` (o zip do `-Zip` já não os traz).
4. Abrir: as migrations pendentes rodam sozinhas na subida. Conferir em Desenvolvedor → Logs se há erro.
5. Estações recebem só o `.exe` do Desktop (a tela vem do servidor), mas manter a mesma versão evita confusão.

## 8.5 Versões e compatibilidade

- A versão é a de `backend/Directory.Build.props`, carimbada nos `.exe` (`Assembly.GetEntryAssembly().GetName().Version`) e comparada com a tag da release (`vX.Y.Z`, só três partes). Começou em 1.1.0 porque as instalações anteriores, sem versão, carregam 1.0.0.
- Estação e servidor de versões diferentes funcionam enquanto o frontend vem do servidor; o `.exe` da estação só importa para as mensagens da ponte (`exportarPdf`, `salvarServidor`…).
- Banco: migrations só andam para frente; voltar de versão exige restaurar o backup do banco.

## 8.6 Distribuição de configuração entre PCs

Para um PC central e estações "espelho" (ou para levar o cadastro para outra planta): Configurações → Exportar/Importar gera um `.zip` por categoria; a importação faz upsert por Id (não duplica). Motivos e regras padrão têm Ids determinísticos para encaixar em qualquer computador.

## 8.7 Pacotes legados na raiz

`SmartLine-Pacote.zip` (18/09) e `SmartLine-Pacote-SelfContained.zip` (22/10) estão na raiz da pasta local e no `.gitignore` (`*.zip`). São gerados sob demanda; não fazem parte do código-fonte.
