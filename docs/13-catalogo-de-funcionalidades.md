# 13. Catálogo de funcionalidades

> Parte da [documentação do Smart Line Scan](README.md). Este guia descreve, tela por tela e regra por regra, **o que o sistema faz hoje** — é o texto que ficava no README da raiz até 26/11 e agora vive aqui. O [README](../README.md) apresenta o sistema em resumo; o [manual do usuário](11-manual-do-usuario.md) explica como usar; o [frontend](04-frontend.md) e a [API](03-api-e-seguranca.md) dizem como está feito. Datas entre parênteses são o dia em que a regra entrou (ver o [histórico de versões](12-historico-de-versoes.md)).

## 13.1 Modos de medição

### Manual ✅ Completo
O auditor acompanha a linha presencialmente e registra as informações diretamente no sistema. Não requer nenhum hardware adicional.

- Configuração da medição antes de iniciar: forma de coleta, velocidade nominal, sobre velocidade (herdadas da configuração da linha, mas ajustáveis), produção até então, seleção de campos extras a coletar (com switches) e previsão de término
- Leituras de produção inseridas a cada hora pelo auditor, com campos extras dinâmicos por máquina, sem scroll lateral mesmo com muitos campos
- Registro de paradas com motivo (interna, externa ou planejada)
- Captura de foto da parada direto pela câmera do dispositivo (ou upload de arquivo), organizada automaticamente por Cliente/Linha/Máquina
- Cadastro de novos motivos de parada diretamente no modal
- Motivos de pausa planejada numa lista só da instalação (Configurações → Geral), igual para todas as máquinas; dá para acrescentar um na hora ao pausar
- "Total Parado" acumula o tempo de todas as paradas da sessão
- Contador regressivo de 5 minutos ao atingir a previsão de término, com opção de estender ou finalizar — funciona globalmente, em qualquer tela do sistema
- Leitura final obrigatória (produção + campos extras) ao encerrar a medição manualmente
- Estado da medição persistido — ao sair e retornar, a sessão continua de onde parou, incluindo o tempo da parada atual (recalculado pelo horário real de início, não um contador que zera)
- Modal de motivo de parada só é exibido na transição real de Parada → Rodando, nunca ao clicar Marcha com a máquina já rodando

### Semi Automático (IoT) ✅ Finalizado — validado na bancada com o WISE-4051 real
Cada máquina recebe um módulo **Advantech WISE-4051** que conta a produção e lê os sensores da linha. O WISE publica por **MQTT** num broker embutido no próprio SmartLine (porta 1883), e o sistema transforma essas mensagens em produção, paradas e motivos, sem operador. Testado de ponta a ponta com o simulador de WISE e, na bancada, com um WISE-4051 real: conexão, formato das mensagens, as oito entradas, zerar dos contadores pela rede e perda e retorno de comunicação. O modo está **fechado** — o que resta é o teste de campo com um segundo computador como estação.

**WISE e medição**
- Cadastro de WISE em Configurações → Dispositivos IoT: IP fixo e nome opcional, com **ping antes de adicionar** (se não responder, avisa e deixa adicionar mesmo assim)
- Ao iniciar a medição, o WISE é escolhido da lista (conectado / desconectado / em uso em outra medição); só inicia com ele conectado e livre. Fica associado à medição até ela ser finalizada
- **Um ou mais WISE por máquina (03/11)**: em Configurações → Máquinas → aba IoT, "Quantidade de WISE dedicados para a máquina" (1 a 4). Com mais de um, o Configurar medição mostra uma aba por WISE (aparelho e entradas de cada um), a produção é a soma dos contadores marcados em todos, e as regras de classificação são **por WISE** (abas WISE 1/WISE 2… com "Copiar as regras do WISE 1"): cada regra olha só os sensores do seu WISE e a prioridade vale entre todos. Um WISE calado já deixa a máquina sem comunicação; ela só volta quando todos falam
- O Configurar medição abre **como na última medição IoT daquela máquina** (entradas marcadas, multiplicadores e, se ainda estiver conectado e livre, o mesmo aparelho) — vale em qualquer computador, porque vem do servidor; na primeira vez, o padrão (S2, S3 e os quatro sensores)
- Mapa fixo das entradas: contadores de produção (S2, S5, S6) e de refugo (S3), cada um com multiplicador opcional (garrafas por pulso); sensores S1, S4, S7 e S8 liga/desliga. **Sem polaridade fixa**: sensor **ativo** = entrada em 1 e **normal** = em 0, em todos; se a falha é com o sensor ativo ou normal, quem diz é a regra de classificação da máquina
- "Produção até então" informada ao iniciar, como no Manual: a primeira leitura da sessão é o contador da máquina e o WISE soma a partir dele
- Ao iniciar, o SmartLine **zera os contadores do WISE** pela interface HTTP do aparelho (usuário e senha únicos da instalação), sem ninguém precisar abrir o WISE em campo — o mesmo comando da tela do WISE (`PATCH /di_value/slot_0` com `{"DIVal":[{"ClrCnt":1,"Ch":N}]}`, confirmado na bancada), conferindo depois se o contador caiu; se não conseguir, a medição começa mesmo assim e a tela avisa
- Diagnóstico por WISE: Validar entradas (valores ao vivo de cada canal), Ping ("WISE conectado" / "WISE desconectado") e, desde 11/11, a coluna **Sinal** em Dispositivos IoT: qualidade do Wi‑Fi entre o WISE e o roteador, lida do próprio aparelho por `GET /wlan_value` a cada minuto (`{"Rssi":4,…}` = nível de barrinhas 0–5: 4–5 Excelente, 3 Bom, 2 Fraco, 0–1 Ruim), mostrado como barras de sinal (as do celular): 4 ou 3 verdes, 2 laranja, 1 vermelha, e o nível e a hora da leitura no hover

**Coleta**
- Contínua: vira o dia à meia-noite (o novo dia continua de onde o contador parou) e só termina quando alguém finaliza. Várias máquinas em paralelo
- Produção gravada a cada 5 minutos, nos múltiplos do relógio
- Parada detectada quando a produção não anda por um tempo configurável por máquina (Z, padrão 60 s); o início é o instante do último incremento
- **Regras de classificação** por máquina (e personalizáveis por máquina da linha): cada condição diz se o sensor precisa estar **ativo (1)** ou **normal (0)** para a parada ganhar aquele motivo. No bloco da coleta, o chip do sensor fica amarelo quando ele está do lado da falha segundo as regras; o texto segue ativo/normal. **Regras e Z salvos valem na hora** também para as medições em andamento (a parada em curso ainda sem motivo é classificada de novo; uma já classificada mantém a primeira causa) Uma parada é um registro só, com a **primeira causa** identificada, até a máquina voltar a produzir; parada sem causa conta como Interna e pode ser classificada depois, com histórico
- Textos das entradas editáveis por máquina (ex.: S8 = "Falta de garrafas na entrada")
- Backend reiniciado: a coleta é retomada sozinha e o tempo fora do ar vira período sem comunicação

**Perda de comunicação**
- Depois de 90 s sem mensagem do WISE, a máquina fica **sem comunicação**
- O tempo sem comunicação fica **fora do OEE** (não conta como rodando nem como parado)
- Na volta, a diferença do contador (antes da queda × na volta) é a produção feita no período: aparece em **cinza** no gráfico por hora, dividida pelas horas que ficaram fora, e **não entra** em Eficiência nem Qualidade. A Produção total continua sendo o valor do contador
- Linha do tempo com trecho cinza "Sem comunicação" e card do Overview com borda amarela e "Sem comunicação há X min"

### Automático 🚧 Em desenvolvimento
Coleta direta do PLC da máquina, sem operador. A camada de leitura está pronta e testada; falta o serviço de coleta contínua e as telas. A parte comum de coleta automática (eventos, gravação de paradas e produção, virada do dia, períodos sem comunicação) já foi construída e validada no Semi Automático e será reaproveitada.

**Como os dados são lidos.** As máquinas da Sanmartin expõem um bloco de dados (DB) seguindo a nomenclatura do padrão **Weihenstephan** — contadores, estado, modo, programa e código de falha, cada um com o TagId do padrão embutido no nome da variável (`WS_Total_Pallet_50001`, `WS_Cur_State_00300`). O DB é populado por uma FC no próprio PLC.

Não há servidor WS Protocol no PLC: o bloco existe como vocabulário, não como serviço de rede. A coleta é feita por **leitura direta do DB via protocolo S7 (PUT/GET)**, trazendo os 88 bytes de uma vez — o que garante que estado, alarme e contador venham sempre do mesmo instante.

**O que já existe**
- Mapa completo do DB (22 pontos, offsets e tipos extraídos do projeto TIA Portal)
- Parser puro `byte[88]` → `LeituraPlc`, big-endian explícito, com validação de buffer e de timestamp UTC
- `EstadoWs` com os valores reais do PLC — são **flags** (potências de 2), não códigos sequenciais
- `IPlcDataSource`: contrato único que desacopla o coletor da forma de comunicação
- `S7DataSource`: implementação sobre S7netplus
- Dois simuladores (determinístico e contínuo) que permitem rodar e testar o sistema inteiro sem hardware

**O que falta**
- Classificação de estado → parada Interna/Externa (depende também do programa em execução)
- Processamento de leituras consecutivas em produção e paradas (emitindo os mesmos eventos do Semi Automático)
- Reconexão com backoff
- `BackgroundService` de coleta contínua
- Configuração por máquina, endpoints e telas

**Decisões tomadas**
- Sessão diária automática por máquina, fechada e reaberta à meia-noite — reutiliza a entidade `Sessao` para não duplicar o cálculo de OEE já validado
- Período sem comunicação **sai do tempo disponível**, em vez de virar parada Interna — falha de rede não pode derrubar a Disponibilidade
- Velocidade nominal: usa a do PLC quando vier maior que zero, senão cai para a cadastrada no sistema
- **Qualidade fica indisponível (`null`)** no Modo Automático: as máquinas da Sanmartin não contabilizam refugo. O OEE automático é de dois fatores e não deve ser comparado diretamente com o do Manual
- Configuração de conexão por máquina gravada como JSON, para suportar outros protocolos sem migration


---

## 13.2 Telas e recursos

### Overview (tempo real)
- Todas as linhas e máquinas do cliente com status ao vivo, na ordem configurada em Configurações (drag and drop)
- Cards sempre do mesmo tamanho, em todas as linhas, e sempre com os quatro números (produção, refugo, rodando, parado) da mesma sessão do OEE — zero quando a máquina nunca mediu; a página ocupa a altura toda e os gráficos crescem até sobrar só a margem
- Quando não há sessão ativa, mostra os dados da última sessão finalizada (com indicação visual diferenciada)
- Máquina em coleta Semi Automática: etiquetas **Crítica** e **IoT**, situação da coleta (rodando, parada com o motivo, sem comunicação, aguardando o WISE), "N paradas sem classificação" e botão de finalizar
- **Sem a máquina crítica em medição**, as meias-luas não ficam presas na de pior OEE: passam por uma máquina medindo de cada vez, a cada 30 s, dizendo qual é ("2 de 3"). O mesmo no painel de fábrica
- Abaixo das linhas, três gráficos lado a lado: **principal motivo de parada interna por máquina**, **produção por hora** da máquina de referência e o **V-Graph da linha** (26/11: velocidade nominal de cada máquina na ordem da linha, em azul claro, a crítica no azul da produção no fundo do "V", com o **ritmo real** das máquinas em medição por cima (ao vivo é a velocidade agora, `RitmoAgoraHora`: o último trecho gravado da coleta, zero se há mais de 10 min sem gravação (parada), nulo no Manual ou com sem-comunicação em aberto — aí entra a média da medição, produção ÷ tempo rodando, que é também o que o relatório e o filtro de data mostram) e um traço pontilhado vermelho sobre cada barra no **pico de produção** da sessão (`PicoProducaoHora`: a maior velocidade momentânea da medição — o maior ritmo entre dois apontamentos consecutivos, trechos de 5 min no IoT e de 20 min ou mais no Manual; vem no `MaquinaResumoLinhaDto` e no `SessaoDetalheDto`; regras em `SessaoDetalheService.RitmosPorTrecho`) — desenho em `components/graficos/GraficoVLinha.tsx`, pontos em `utils/vgraph.ts`, dados dos próprios cards; o rótulo de cada máquina é a **sigla** do catálogo (campo `Descricao` da máquina, obrigatório como o nome desde 26/11) e o nome completo fica na dica; com o filtro de data, o ritmo real sai da sessão daquele dia). O mesmo V-Graph sai no **Resumo geral** do relatório, com as máquinas escolhidas. A linha do tempo de cada máquina ficou no detalhe dela
- Botão **Paradas sem classificação**: lista das paradas das coletas automáticas ainda sem motivo, com filtros e classificação direto da lista
- Atualização automática e silenciosa a cada 30 segundos
- Filtro por data no topo, com **bolinha azul nos dias que tiveram sessão**

### Painel de fábrica (navegador da rede, sem login)
Digitar o endereço do servidor no navegador de qualquer computador da rede (ou numa TV) abre direto o **Painel de produção**, sem login — a tela para pendurar no corredor.

- **É o Overview**: os mesmos quatro blocos (indicadores da máquina crítica, cards das máquinas, principal motivo de parada e produção por hora), montados com os mesmos componentes — o que muda no Overview chega no painel sozinho
- Só as **linhas em medição**: linha parada não ocupa espaço, e com nada em andamento a tela diz "Nenhuma medição em andamento"
- Com mais de uma linha medindo, **alterna sozinha a cada 30 s**, com os nomes das linhas no topo (clicar fixa numa delas) — numa TV ninguém rola a página
- **Sem a máquina crítica em medição**, os indicadores passam por uma máquina medindo de cada vez, a cada 30 s — igual ao Overview
- Atualiza sozinho a cada 30 s e quando a tela volta a ficar visível
- **Só para olhar**: não leva a nenhuma outra tela. Quem tem usuário entra pelo link "Entrar", no canto
- Quem abre pelo programa instalado (servidor ou estação) continua caindo no login: o sistema distingue o aplicativo e o `localhost` de "alguém da rede olhando a produção"
- Atendido por um endpoint único, anônimo mas fechado por construção (`GET /api/painel`): só leitura, sem nenhum parâmetro (o dia é sempre hoje) e sem dado de cadastro — não há como pedir histórico por ali

### Dashboard
- Seleção de linha; o dia é o do **filtro de data do topo** (sem filtro = hoje, ao vivo), o mesmo do Overview e dos Relatórios
- **Só em medição**: mostra só as máquinas com sessão em andamento (lembrado no navegador; só aparece em hoje). Na visão Linha, os indicadores da linha continuam os da linha inteira; o filtro vale para a tabela e os gráficos por máquina
- Atualiza sozinho logo depois de cada gravação de produção (a cada 5 min), sem recarregar a tela
- **Visão Máquinas**: um card por máquina com os valores exatos de uma sessão — a em andamento ("ao vivo", com a situação agora) ou a última do período: OEE, Disponibilidade, Performance, Qualidade, Produção, Refugo, tempo rodando/parado
- **Visão Linha**: indicadores da linha inteira
  - OEE, Disponibilidade, Eficiência, Qualidade e Produção da **máquina crítica** (a de pior OEE, se houver mais de uma; sem crítica com sessão, a de pior OEE entre as que medem produção)
  - Refugo, tempo parado e número de paradas **somados de todas as máquinas**
  - Gráfico de produção por hora da máquina de referência
  - Paradas de todas as máquinas: por hora (linhas) e por motivo (barras lado a lado), uma cor por máquina; clicar no nome na legenda esconde/mostra a máquina
  - Tabela das máquinas da linha (clicar abre o detalhe)
- A visão escolhida, o gráfico e as máquinas escondidas ficam guardados no navegador

### Detalhe da máquina
- O modal ocupa a área principal — tudo menos o menu lateral e a barra do topo, que seguem visíveis — e acompanha o menu quando ele é recolhido ou expandido
- Na aba **Linha do tempo**, a barra da medição inteira fica fixa no alto enquanto a lista de eventos rola
- Métricas da sessão (ativa ou finalizada): OEE, Eficiência, Disponibilidade, Qualidade, tempos, Produção, Refugo, MTTR e MTBF — atualizam a cada 5 min
- Bloco da coleta Semi Automática ao vivo (retrátil): situação, WISE, sensores, contadores e finalizar
- Gráfico com seletor **Produção** (por hora, com campos extras; no Semi a hora em andamento aparece tracejada e a produção sem comunicação em cinza), **Paradas por hora** (empilhadas por tipo) e **Paradas por motivo** (Pareto)
- Linha do tempo de Marcha, Parada e Sem comunicação, com data, início, fim e duração (ou "até agora"), editar motivo, histórico de classificação e foto da parada

### Relatórios (PDF para o cliente)
- Tela **Relatórios**: escolhe o recorte (uma linha, um dia — o dia vem do filtro de data do topo), preenche Produto e Responsável do Cliente, confere a folha A4 na tela e exporta
- Página 1: Dados da medição, Resumo geral e Indicadores gerais da linha; depois **uma seção por máquina** (indicadores, produção por hora, produção acumulada × esperada, paradas por motivo e por hora, linha do tempo em barra e em tabela)
- Campo **Conteúdo** liga/desliga blocos (padrão: tudo menos a tabela da linha do tempo); a escolha fica no navegador
- Campo **Máquinas** (05/11): quais máquinas da linha entram, entre as que têm **medição finalizada** no dia (todas por padrão). Medição em andamento não entra no relatório — a tela avisa quais ainda estão medindo; a capa (referência) e as páginas saem só das escolhidas
- **Folha timbrada** opcional (Configurações → Relatório): imagem de fundo e margens do conteúdo
- **Exportar PDF**: o servidor abre a própria tela num navegador sem janela (Edge/Chrome) e imprime — no desktop grava o arquivo direto, sem a caixa de impressão; também dá para **enviar por e-mail** com o PDF anexado (Outlook)
- Listas de Produto, Responsável e e-mail ficam no navegador, de propósito (não vão para o banco)

### Cálculo de OEE
- Disponibilidade, Performance e Qualidade calculados no backend, num lugar só (`OeeService`); telas, dashboard e relatório mostram esses números
- **Fatias de tempo:** tempo total = fim − início = **rodando + parada interna + parada externa + programadas + sem comunicação**. Disponível = total − sem comunicação − programadas. **Tempo rodando = disponível − internas − externas** — é o único "tempo rodando" do sistema
- Disponibilidade = rodando ÷ disponível (paradas internas e externas descontam); Performance (Eficiência) = produção real ÷ (rodando × velocidade nominal), limitada a 100 %
- Produção Total exibida na tela é sempre a última leitura (o contador); internamente, Performance usa a produção real do turno (última leitura menos a leitura inicial)
- Tempo e produção sem comunicação (IoT) ficam fora do OEE, mas o tempo aparece como fatia no relatório
- **OEE indisponível ("—") em vez de 0 %:** máquina sem contador de produção, sem sessão no período, ou sessão que ainda não tem a **segunda leitura** (os primeiros minutos de uma medição, quando só existe a "produção até então"). Sem intervalo medido não há Performance nem OEE; Disponibilidade, Qualidade e a Produção exibida continuam valendo. Na visão Linha, uma máquina sem OEE nunca é a referência — antes uma medição recém-iniciada zerava o indicador da linha inteira
- **Confiabilidade:** "falha" é parada interna. MTTR = tempo parado interno ÷ nº de paradas internas; MTBF = tempo rodando ÷ nº de paradas internas. As externas têm estatística própria: intervalo médio entre paradas externas = tempo rodando ÷ nº de paradas externas
- Fórmulas validadas contra o sistema legado (Python), migrando dados históricos reais e conferindo OEE/MTBF com precisão

### Configurações
- CRUD completo de Clientes, Usuários e Máquinas
- Gestão de Linhas dentro do modal de edição do Cliente — cadastro de linhas com nome e máquinas associadas
- Reordenação de máquinas dentro de uma linha via drag and drop, refletida em Overview, Dashboard e na seleção de máquina da tela de Medição
- Padrão de "alterações pendentes": todas as ações dentro de um modal só são persistidas ao clicar em Salvar
- Confirmações de exclusão usam modal próprio do sistema (não o `confirm()` nativo do navegador)
- Velocidade nominal e sobre velocidade configuradas pelo Administrador por máquina/linha
- Gestão de campos de coleta e motivos de parada por máquina
- Semi Automático por máquina (aba "Semi Automático") e por máquina da linha ("Semi Auto"): textos das entradas, tempo de detecção de parada (Z) e regras de classificação
- Dispositivos IoT: WISE cadastrados e WISE conectados sem cadastro (aviso se o computador não estiver recebendo os WISE)
- Relatório: folha timbrada usada no relatório do cliente
- **Geral**: o que é deste computador e não cabe nas outras abas — atalho na área de trabalho e a versão instalada — e os cadastros da instalação inteira: **motivos de paradas planejadas** (acrescentar, trocar o texto, tirar da lista; as paradas já registradas não mudam)
- **Servidor**: o papel deste computador na rede — "Utilizar esse PC como servidor" ou "Conectar-se a um servidor" (com o endereço e um teste de conexão), o endereço deste servidor para informar às estações, e a liberação do firewall (portas do sistema e dos WISE) num clique, com uma confirmação do Windows
- Controle de acesso por nível: Administrador, Auditor, Cliente e Desenvolvedor

### Área do Desenvolvedor
Só o nível Desenvolvedor vê o item "Desenvolvedor" no menu, em qualquer instalação:
- **Logs**: as últimas 2.000 linhas do log do backend desde que ele subiu, dentro do sistema, sem terminal — filtro por nível (tudo, avisos e erros, só erros) e por texto, atualização sozinha a cada 2 s, exceções abertas ao clicar. Somem ao reiniciar o backend.
- **Coleta**: situação do broker MQTT (porta, WISE conectados, mensagens processadas, descartadas e perdidas) e cada coleta Semi Automática em andamento como o motor a vê: WISE e conexão, situação, parada aberta, última mensagem, sessão, sensores e contadores brutos. Embaixo, todo WISE que publicou no broker desde que o backend subiu (cadastrado ou não, conectado ou não, identificação, tópico, mensagens, última) — se o IP está aqui, rede e MQTT estão certos.
- **Licença**: gera a chave de licença e a **senha do Desenvolvedor** de um MAC, como o `SmartLine.LicenseGenerator`, e mostra as placas de rede deste computador. Vale também no pacote instalado, para o suporte ativar outra máquina do cliente ali mesmo — quem protege é o nível Desenvolvedor, cuja senha deriva do segredo da licença e do MAC daquele computador. Na mesma aba, o **caderninho de instalações**: uma lista dos computadores atendidos (identificação, MAC, observações) com a chave e a senha de cada um à mão, para copiar. **Só o MAC é guardado** — chave e senha são derivadas dele a cada listagem, então não há senha no banco e perder esse banco não perde senha nenhuma.
- **Simulador de WISE**: os mesmos WISE simulados do console, ligados por dentro do backend — formulário com máquinas, pulsos por minuto (um pulso por unidade; o multiplicador é o da medição), paradas e quedas automáticas; cada máquina com os comandos como botões (rodando, falta, mínimo, saída, caixas, sem causa, sem energia, sem rede, reiniciar, automático/manual). Os IPs simulados (`127.0.0.21`…) aparecem em Dispositivos IoT como aparelhos reais.

### Medição presa ao computador
- A medição em andamento pertence ao usuário **e ao computador** em que foi iniciada: o mesmo login aberto em outra estação **vê** a medição (Overview, Dashboard, lista de medições em andamento), mas não lança leitura, não registra parada e não finaliza — evita duas pessoas apontando a mesma linha
- O **computador servidor** é exceção e opera qualquer medição: é dele que a supervisão resolve o que ficou aberto. Vale também para um navegador aberto no próprio servidor e para o ambiente de desenvolvimento
- Quem identifica a estação é o aplicativo instalado, pelo nome do computador no Windows, mandado em toda chamada (`X-SmartLine-Computador`). A lista de medições em andamento mostra a coluna **Computador**
- Sessão iniciada antes desta regra (sem computador gravado) segue operável de qualquer lugar; na virada da meia-noite o dia novo herda o computador do anterior

### Estação sem servidor (gravações guardadas)
- Toda gravação da medição Manual — iniciar, leitura, campo extra, abrir/fechar parada, foto, pausa, estender, finalizar — tenta ir ao servidor; se falhar **por rede** (servidor fora, cabo solto), entra numa **fila no próprio computador** (`localStorage` do aplicativo) e a tela segue como se tivesse gravado. Recusa de verdade do servidor (400, 403 de outro computador…) não entra na fila: aparece como erro, como sempre
- Toda gravação já leva o próprio horário (inclusive o início e o fim da medição), então chegar mais tarde não muda a medição. A fila é enviada **na ordem** e para na primeira falha; medição iniciada e parada aberta sem servidor nascem com id local, e o que as cita (caminho ou corpo) é reescrito com o id de verdade no reenvio
- Um **pulso a cada 10 s** (`GET /api/licenca/status`) alimenta o status na barra do topo e, quando o servidor volta, dispara o reenvio — inclusive de uma fila que sobrou de uma sessão anterior
- Na **barra do topo**: estação mostra o tempo inteiro "Servidor conectado" / "Sem conexão com o servidor há X"; em qualquer modo, "N registros aguardando" quando há fila. Clicar abre a lista; um item que o servidor recusou fica marcado ali, com **Tentar de novo** e **Descartar** (a fila não envia nada fora de ordem). Numa estação, o mesmo balão tem **Desconectar do servidor e seguir no modo local** (o programa reinicia com os dados deste PC; a medição em andamento continua no servidor e a fila vai quando ela se conectar a ele de novo)
- **Estação que já abriu sem servidor** (não só perdeu no meio): toda chamada tem tempo limite de 15 s e, quando o pulso já sabe que o servidor caiu, falha na hora em vez de deixar a tela "carregando". As leituras que a medição Manual precisa — clientes, linhas do cliente, motivos de parada e campos extras — ficam guardadas no computador (`smartline.leitura.<caminho>`) e são devolvidas quando a chamada falha por rede: dá para **iniciar e apontar** uma medição Manual sem servidor; o resto fica vazio ou com o que carregou por último, e uma faixa no alto explica e aponta para o "Desconectar-se do servidor"
- A **foto da parada** fica no IndexedDB do aplicativo (`fotosLocais.ts`) e vai como item próprio da fila, em multipart, depois que a parada existir no servidor. **Iniciar uma medição** sem servidor também entra na fila: a sessão nasce com id local e a hora real do início (`Inicio` no `POST /api/sessoes`, nunca no futuro), e ao reabrir a tela de Medição ela volta do que está guardado no computador até chegar ao servidor. A tela da estação vem do servidor: sem ele, a tela já aberta continua, mas não dá para recarregar

### Usabilidade
- O F5 mantém o que estava aberto: modais, abas, item em edição (pela URL), tema escuro e posição da rolagem
- Gráficos sem área de seleção nem moldura de foco ao clicar
- Textos das telas sem termos técnicos para o usuário administrador
- **Ligações do WISE**: botão "?" no Configurar medição (IoT) e na aba Semi Automático da máquina abre um desenho esquemático do WISE-4051 (`components/iot/MapaWiseModal.tsx`, SVG) com a régua de bornes na ordem do aparelho e uma linha de cada entrada DI até o nome do sensor daquela máquina
- Abrir o sistema **começa sem cliente escolhido** (o seletor já abre para escolher; quem tem cliente fixo usa o dele) — o cliente vale enquanto o programa está aberto (`sessionStorage`), para ninguém apontar no cliente errado sem perceber. Pelo mesmo motivo, os blocos do relatório voltam **todos marcados** a cada abertura
- Escolher o cliente pela caixa do seletor já o seleciona; o programa se chama `SmartLineScan.exe` e cria o próprio atalho na área de trabalho (Configurações → Geral)

### Atualização automática (GitHub Releases)
- O backend consulta a **última release** de um repositório público só de pacotes (`ATUALIZACAO_REPOSITORIO`, padrão `manoeldr/smartline-atualizacoes`) — sem código-fonte, então o download não precisa de senha. Cache de 3 h; sem internet, simplesmente não avisa
- **Administrador e Desenvolvedor** veem um botão **Atualizar** na barra do topo quando há versão mais nova que a **deste computador**; o modal mostra as notas da release e, no servidor, **quantas máquinas estão medindo** (a coleta para por alguns segundos durante o reinício e esse tempo entra como sem comunicação)
- Quem baixa e troca os arquivos é o **aplicativo do computador em que a pessoa está** (ponte do WebView2) — numa estação, pela API atualizaríamos o servidor em vez dela. O script espera o programa fechar, guarda a versão anterior em `versao-anterior\`, copia a nova e reabre; **não toca** em `.env`, `servidor.txt`, banco nem fotos. Se falhar, volta a anterior e avisa na próxima abertura (`atualizacao.log`)
- A versão vive num lugar só, `backend/Directory.Build.props`: carimba os `.exe`, nomeia o zip (`SmartLine-vX.Y.Z.zip`) e é o que se compara com a tag da release (`vX.Y.Z`)

### Licenciamento
- Cada instalação é ativada por uma chave amarrada ao MAC address da máquina
- Detecção de MAC estável — prioriza Ethernet físico, ignora adaptadores virtuais (VMware, Hyper-V, VirtualBox, VPN) por prefixo de fabricante (OUI)
- Validação offline — não depende de internet
- Sistema totalmente bloqueado (inclusive login) até a ativação
- Ferramenta separada (`SmartLine.LicenseGenerator`) para gerar chaves a partir do MAC address do cliente
- **Senha esquecida sem internet (05/11)**: "Esqueci minha senha" na tela de login mostra o MAC do computador; o suporte gera o **código de recuperação do dia** (Desenvolvedor → Licença ou `LicenseGenerator <MAC> <login>`), derivado do segredo da licença + MAC + login + data; o usuário digita o código e a senha nova. Não serve para o Desenvolvedor (a senha dele já é derivada) e vale hoje e até a virada de amanhã

### Exportação e Importação de dados
- Gera um pacote `.zip` (dados.json + fotos) com as categorias selecionadas: Clientes+Linhas (máquinas da linha com Z e regras personalizadas, cadastro de WISE), Máquinas (campos, motivos, textos das entradas e regras do catálogo), Sessões/Medições (produção, paradas com histórico, leituras, trechos sem comunicação) e Usuários
- Importação com prévia — mostra a contagem de registros de cada categoria antes de confirmar
- Upsert por ID: dados existentes são atualizados, novos são criados, nada é duplicado (regras espelham a origem: a que sumiu lá sai aqui; textos de entrada casam por máquina + entrada e WISE pelo IP)
- Pensado para um fluxo de PC central + estações satélite: a configuração é definida uma vez e distribuída, garantindo nomes consistentes entre todos os computadores
- Ferramenta dedicada (`ImportLegacy`) para migrar dados do sistema legado (Python/SQLite) — clientes, linhas, máquinas, motivos de parada e sessões completas com paradas e leituras reconstruídas

### Fotos de parada
- Botão "Tirar foto" na tela de Medição, disponível enquanto a máquina está parada
- Armazenamento organizado em `ImagesStopReason/{Cliente}_{Estado}_{Linha}/{Cliente}_{Estado}_{Linha}_{Máquina}_{DataHora}.jpg`
- Banco guarda apenas o caminho relativo (`FotoPath`), nunca o binário da imagem
