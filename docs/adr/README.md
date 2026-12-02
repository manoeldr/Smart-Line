# Registros de decisão arquitetural (ADR)

Cada arquivo registra **uma** decisão estrutural do Smart Line Scan: o contexto, o que foi decidido, as alternativas e as consequências. ADRs não são editados depois de aceitos — uma decisão que muda ganha um ADR novo que **substitui** o anterior (e o anterior recebe o status "Substituído por …").

Formato: `NNNN-titulo-curto.md`, com os campos **Status**, **Data**, **Contexto**, **Decisão**, **Alternativas consideradas**, **Consequências**.

| ADR | Decisão | Status |
|---|---|---|
| [0001](0001-sqlite-arquivo-local.md) | SQLite em arquivo local, sem servidor de banco | Aceito |
| [0002](0002-exe-unico-servidor-e-estacao.md) | Um só `.exe` decide ser servidor ou estação pelo `servidor.txt` | Aceito |
| [0003](0003-broker-mqtt-embutido.md) | Broker MQTT embutido no backend | Aceito |
| [0004](0004-mapa-fixo-de-entradas-wise.md) | Mapa fixo de entradas do WISE no código; sem polaridade fixa | Aceito |
| [0005](0005-sem-comunicacao-fora-do-oee.md) | Período sem comunicação fica fora do OEE | Aceito |
| [0006](0006-eventos-de-coleta-comuns.md) | Interpretação pura emitindo eventos; gravação comum a IoT e PLC | Aceito |
| [0007](0007-leitura-direta-s7-em-vez-de-ws-protocol.md) | Leitura direta do DB via S7 (PUT/GET) em vez de WS Protocol | Aceito |
| [0008](0008-licenca-hmac-mac.md) | Licença por HMAC-SHA256 do MAC, validada offline | Aceito |
| [0009](0009-senha-desenvolvedor-derivada.md) | Senha do Desenvolvedor derivada do segredo + MAC, fora do banco | Aceito (revisão em discussão) |
| [0010](0010-relatorio-uma-renderizacao.md) | Relatório com uma só renderização: tela React = PDF | Aceito |
| [0011](0011-fatias-de-tempo-oee.md) | Cinco fatias de tempo no OEE; externa desconta disponibilidade | Aceito (substitui a regra de 30/09/2026) |
| [0012](0012-tabelas-de-plc-configuraveis.md) | Tabelas de PLC configuráveis em vez de layout fixo do bloco | Proposto (revê parte do 0007) |

Para propor uma decisão nova: copie um ADR existente, numere em sequência, deixe o status "Proposto" e abra a discussão com o Manoel.
