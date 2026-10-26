# ADR 0002 — Um só `.exe` decide ser servidor ou estação pelo `servidor.txt`

**Status:** Aceito · **Data:** setembro/2026; aba Configurações → Servidor em 23/10/2026

## Contexto
Numa planta há um PC central e estações (tablets, PCs de linha) que precisam da mesma tela. Distribuir dois instaladores diferentes e manter ambos é custo e fonte de erro.

## Decisão
`SmartLine.Desktop.exe` lê `servidor.txt` ao lado dele: **vazio** → sobe `SmartLine.API.exe` como processo filho em `http://0.0.0.0:5278` e abre a tela local; **com IP (ou IP:porta)** → não sobe backend e a WebView2 abre a tela do servidor. A escolha pode ser feita pela tela (Configurações → Servidor), que grava o arquivo **do computador local** pela ponte do WebView2 e reinicia o aplicativo; o mesmo botão libera o firewall (5278, 1883, ping) com uma elevação só.

## Alternativas consideradas
- Dois pacotes (servidor/estação) — descartado.
- Estações só pelo navegador — possível e suportado (`http://<ip>:5278`), mas o cliente quer o ícone na área de trabalho e a janela nativa (PDF direto, e-mail).

## Consequências
- Um pacote só; a diferença é um arquivo de texto.
- A configuração de servidor/estação **não pode** passar pela API (numa estação a tela vem do servidor; a chamada configuraria o servidor). Por isso existe a ponte `utils/desktop.ts` ↔ `Form1.WebView_WebMessageReceived`, e a aba só funciona dentro do `.exe`.
- Fechar a janela mata o processo filho (`Kill(entireProcessTree)`); republicar exige encerrar o pacote aberto (o script faz isso).
- Estações devem ter `MQTT_HABILITADO=false` se não recebem WISE.
