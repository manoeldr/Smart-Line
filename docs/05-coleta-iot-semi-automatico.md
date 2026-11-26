# 5. Coleta IoT (Modo Semi Automático)

> Parte da [documentação do Smart Line Scan](README.md). Código em `SmartLine.Core/Iot`, `SmartLine.Core/Coleta`, `SmartLine.Iot` e `SmartLine.Infrastructure/Coleta`. Especificação de negócio original: documento "SmartLine — Especificação do Modo Semi Automático (IoT)" no claude.ai. Configuração do aparelho: [`Manual-Configuracao-WISE-4051.docx`](Manual-Configuracao-WISE-4051.docx) e a seção 5.3.1 abaixo.

## 5.1 Visão geral

Cada máquina recebe um **Advantech WISE-4051** (8 entradas digitais, Wi-Fi/Ethernet). O WISE conta pulsos dos sensores de produção e lê sensores de estado da linha, e publica por **MQTT** a cada 10 s num **broker embutido no backend** (porta 1883, [ADR 0003](adr/0003-broker-mqtt-embutido.md)). O sistema transforma essas mensagens em produção, paradas e motivos, sem operador. Tudo o que é interpretação é **puro** (`EstadoMaquinaIot`) e emite **eventos**; a gravação é separada e comum ao futuro Modo Automático ([ADR 0006](adr/0006-eventos-de-coleta-comuns.md)).

```mermaid
flowchart LR
    W[WISE-4051] -- MQTT :1883 --> B[BrokerMqttService<br/>CaixaDeEntradaMqtt]
    B --> P[ParserWise<br/>FormatoWise]
    P --> L[LocalizadorColetaIot<br/>IP → Acompanhamento]
    L --> F[fila da máquina]
    F --> E[EstadoMaquinaIot<br/>puro]
    E -- eventos --> R[RegistradorColeta]
    R --> DB[(SQLite)]
    T((relógio 1 s)) --> F
    Z[ZeradorContadoresWise] -- HTTP PATCH --> W
```

### Um ou mais WISE por máquina (03/11)

Uma máquina pode ter até **4 WISE dedicados** (`Maquina.QuantidadeWise`, campo "Quantidade de WISE dedicados para a máquina" na aba IoT do cadastro). Todos têm o **mesmo mapa fixo** de entradas; o que muda é o ponto da máquina em que cada um está ligado. Cada ponto lido é identificado por `EntradaWise(Wise, Canal)` ("W2.S2"), e `AmostraWise.Wise` diz de qual aparelho a mensagem veio (o `LocalizadorColetaIot` acha a medição e o número do WISE pelo IP, em `AcompanhamentoWises`).

- **Produção** = soma dos contadores marcados em todos os WISE (cada um com o seu multiplicador). **Refugo** idem.
- **Regras** são por WISE (`RegraClassificacao.NumeroWise`): uma regra só lê os sensores do próprio WISE. A prioridade continua sendo uma lista só (as do WISE 1 antes das do 2); a primeira que bate, em qualquer WISE, decide. Regras de um WISE que não está na medição são ignoradas (`ConfiguracaoColetaIot`).
- **Comunicação** é acompanhada por WISE (`EstadoMaquinaIot.WisesCalados`): **um** calado por 90 s já põe a máquina sem comunicação, e ela só volta quando **todos** voltam a falar. A produção que chega dos outros nesse meio-tempo é gravada como sem comunicação (fora do OEE), igual à recuperada na volta.
- **Iniciar** recebe `wises: [{numero, enderecoIp, canais}]` (máquina com um WISE só continua mandando `enderecoIpWise` + `canais`); cada WISE precisa estar cadastrado, conectado e livre, e dois WISE da mesma medição não podem ser o mesmo aparelho. O zerar dos contadores é feito aparelho por aparelho e o aviso diz qual falhou.
- **Telas**: Configurar medição com uma aba por WISE (mesmo seletor do Manual/IoT/Automático); regras com abas WISE 1/WISE 2… e "Copiar as regras do WISE 1" (`components/iot/RegrasPorWise.tsx`); painel da coleta com uma linha por WISE (`ColetaIotPainelDto.Wises`, cada um conectado/calado); sensores e contadores dizem o WISE (`SensorAoVivoDto.Wise`, `ContadorAoVivoDto`).
- **Banco**: `AcompanhamentoWises` (um registro por WISE da medição, índice único de IP em uso), `AcompanhamentoCanais.NumeroWise`, `RegrasClassificacao.NumeroWise`, `Maquinas.QuantidadeWise`. A migration `VariosWisePorMaquina` cria o WISE 1 das medições antigas a partir de `EnderecoIpWise`, que continua preenchido com o IP do WISE 1.
- Testes: `EstadoMaquinaIotVariosWiseTests`.

## 5.2 Mapa fixo das entradas (`CanalWise`, `MapaWise`)

O mapa é constante no código, não cadastro ([ADR 0004](adr/0004-mapa-fixo-de-entradas-wise.md)). `Sn` = entrada física `DI(n−1)` = `ch_(n−1)` na interface HTTP do WISE.

| Canal | Tipo | Função | Modo no WISE |
|---|---|---|---|
| S1 | Estado | Acúmulo mínimo na entrada | DI, filtro ~10 s, Change of State |
| **S2** | Contador | **Produção** | Counter, filtro curto |
| S3 | Contador | **Refugo** | Counter |
| S4 | Estado | Acúmulo na saída (caixas/pallets) | DI |
| S5 | Contador | Produção (alternativo) | Counter |
| S6 | Contador | Produção (alternativo) | Counter |
| S7 | Estado | Acúmulo na saída de garrafas | DI |
| S8 | Estado | Falta de garrafas na entrada | DI |

**Polaridade (desde 19/10/2026):** não há polaridade fixa por canal. Sensor **ativo** = entrada em 1, **normal** = em 0, em todos. Se a falha acontece com o sensor ativo ou normal, quem diz é a **regra de classificação** da máquina (`SensorEmAlarme` / `SensorForaDeAlarme`). `DefinicaoCanal.NivelAlarme` é `true` em todos; `EstaEmAlarme` significa apenas "está ativo" (nome histórico). No WISE: **sem Invert Signal**.

Cada contador marcado na medição tem um **multiplicador** (garrafas por pulso; uma encaixotadora que conta caixas de 84 usa 84). A produção é a soma dos contadores de produção marcados, já multiplicada.

## 5.3 Formato das mensagens (`FormatoWise`, `ParserWise`)

Tópicos: `Advantech/<MAC>/Device_Status` (connect/disconnect) e `Advantech/<MAC>/data` com `{"s","t","q","c","di1".."di8"}`. Contadores vêm como número, sensores como `true/false`; `t` é o relógio do WISE sem acerto (ignorado — o instante usado é o da chegada no broker). O IP de origem da conexão MQTT identifica o aparelho e liga a mensagem ao `Acompanhamento` iniciado com aquele IP.

Configuração do WISE validada na bancada (13/10): Cloud = **iSensing MQTT** (não "Private Server"), host = IP do PC, porta 1883, sem SSL/WebSocket/usuário, QoS 0; Data Logger → Push Notification → I/O Log ligado; **By Period = 100** (0,1 s → 10 s); Log Enabled nos 8 canais; Change of State só nos sensores; Reset Counter desligado. A entrada DI do WISE precisa do **DCOM0/DCOM1 no 0 V** da mesma fonte da saída do CLP (jumper do −Vs serve).

### 5.3.1 Configuração do WISE-4051 (validada na bancada)

Pela tela web do WISE (`http://<ip-do-wise>`, usuário `root`). Os nomes dos canais são só etiqueta (máximo 21 caracteres); o sistema identifica pelo número: **DI0 = S1 … DI7 = S8**.

| Onde | O quê |
|---|---|
| Configuration → Network | IP fixo na mesma rede do PC; a senha de acesso é a que vai em `WISE_HTTP_SENHA` |
| I/O Status / Configuration → DI | DI1, DI2, DI4, DI5 (S2, S3, S5, S6) em modo **Counter**; DI0, DI3, DI6, DI7 (S1, S4, S7, S8) em modo **DI**. **Sem Invert Signal**: o sistema lê 1 = ativo, 0 = normal, e a regra da máquina diz se a falha é com o sensor ativo ou normal. Filtro curto nos contadores, ~10 s nos sensores |
| Configuration → Cloud | Select Service: **iSensing MQTT**. Host: IP do PC. Porta `1883`. SSL e WebSocket: Disable. Usuário e senha: em branco (o broker não autentica). QoS 0, Retain: Disable |
| Advanced → Data Logger → Logger Configuration | **Push Notification → I/O Log** ligado (Memory Storage pode ficar desligado) |
| Advanced → Data Logger → Data Configuration → I/O | **By Period** = `100` (a unidade é 0,1 s → 10 s; o sistema considera sem comunicação aos 90 s). Em **Log Data → DI**: **Log Enabled** nos 8 canais; **Change of State** só nos sensores (S1, S4, S7, S8); **Reset Counter desligado** em todos |

Conferência: em Configurações → Dispositivos IoT o WISE aparece **conectado**; na Área do Desenvolvedor → Logs, com `MQTT_LOG_BRUTO=true`, chega uma linha `Advantech/<MAC>/data` a cada 10 s com `{"s":…,"di1":false,"di2":0,…}` (contadores como número, sensores como true/false); **Validar entradas** mostra os 8 canais; ao iniciar uma medição o log diz "Contadores do WISE … zerados" e o `Val` em `http://<ip>/di_value/slot_0/ch_1` volta a 0.

> **Nota (Windows):** se o `global.json` exigir uma versão específica do SDK que você não tem instalada, ajuste o campo `version` para a versão disponível e adicione `"rollForward": "latestMinor"`.

## 5.4 Ciclo de vida de uma coleta

1. **Iniciar** (`POST /api/coleta-iot/iniciar`, tela Configurar medição IoT): usuário escolhe o WISE da lista (precisa estar conectado e livre), informa a **produção até então**, marca os canais com multiplicador e os sensores ligados. Cria-se um `Acompanhamento` (com Z, IP do WISE e canais) e a primeira `Sessao` do dia, cuja primeira `Producao` é a produção até então.
2. **Zerar contadores** (`ZeradorContadoresWise`): o sistema lê os valores, manda `PATCH http://<ip>/di_value/slot_0` com `{"DIVal":[{"ClrCnt":1,"Ch":N}]}` (um item por contador; `Ch` = número da entrada, S2 = 1) e lê de novo — só é sucesso se caiu. O `PUT` com `Val: 0` responde 200 e **não zera**. Usa `HttpClientHandler { UseProxy = false }` (o .NET seguia um proxy invisível do Windows). Credenciais do `.env` (`WISE_HTTP_PORTA/USUARIO/SENHA`). Se falhar, a medição começa assim mesmo e a tela avisa em amarelo. Não é indispensável: a produção é sempre a *diferença* entre mensagens — zerar serve para quem está em campo ver o número da máquina igual ao do sistema. WISE simulado é zerado por dentro (`ZeradorComSimulador`), sem HTTP.
3. **Primeira mensagem** é só referência (`UltimoValorBruto`); dali em diante a produção é a diferença entre mensagens × multiplicador, somada em memória.
4. **Parada**: a soma dos contadores de produção não anda há **Z** segundos (`TempoDeteccaoParadaSegundos`, padrão 60). O início é o instante do **último incremento**, não o da confirmação. Só uma amostra confirma parada — WISE silencioso vira "sem comunicação", nunca parada fantasma. O fim é a amostra que mostra produção de novo.
5. **Classificação** (`MotorRegras`): uma parada é **um registro só com a primeira causa**. Enquanto está sem motivo, as regras são reavaliadas a cada amostra e a cada verificação; quando uma bate, sai `ParadaReclassificada` e a causa fica até a máquina voltar a produzir. Classificação manual não é trocada pelo sensor. Sem causa = Interna (`Parada.TipoEfetivo`), aparece como "parada sem classificação" para alguém classificar depois (com histórico).
6. **Consolidação**: a cada 5 min, alinhada ao relógio (11:00, 11:05…), a produção acumulada vira uma `Producao` (valor de contador, não incremento). O Dashboard atualiza logo depois.
7. **Virada do dia**: à meia-noite de `America/Sao_Paulo` (`CalendarioColeta.ProximaMeiaNoiteUtc`) a sessão é fechada com `MotivoFechamento = ViradaDoDia` e outra abre **de onde o contador parou** (produção e refugo). Também conferida antes de cada mensagem, para uma amostra de depois da meia-noite nunca cair no dia anterior.
8. **Finalizar** (`POST …/finalizar`): grava a produção pendente e encerra sessão e acompanhamento. Admin/Desenvolvedor/Auditor podem finalizar; o WISE fica livre.

### Sem comunicação (`OpcoesColetaIot.TempoSemComunicacao` = 90 s)

- Sem mensagem por 90 s → `ComunicacaoPerdida` no instante da **última mensagem**; a parada em curso é fechada nesse instante. Abre um `PeriodoSemComunicacao` da `MaquinaLinha`.
- O tempo fica **fora do OEE**: nem rodando nem parado ([ADR 0005](adr/0005-sem-comunicacao-fora-do-oee.md)).
- Na volta (`ComunicacaoRestabelecida`), a diferença do contador antes × depois é gravada numa `Producao` com `SemComunicacao = true`: aparece em **cinza** no gráfico por hora (dividida pelas horas do período) e **não entra** em Performance nem Qualidade. A Produção total continua sendo o contador.
- Se um contador voltou do zero durante a queda (WISE reiniciado), `ProducaoNaoRecuperada = true` no período, sem mensagem na tela (a queda pode ser só o Wi-Fi).
- Contador de 32 bits: estouro ou reinício vira `ContadorReiniciado` (descarta um intervalo, novo valor é a referência).
- Backend fora do ar também conta como sem comunicação: a **retomada** (`RetomadaColetaService`) reabre as coletas em andamento com os últimos contadores e abre o período desde `UltimaMensagemWiseEm`.
- Overview: card com borda amarela e "Sem comunicação há X min"; linha do tempo com trecho cinza "Sem comunicação" e "Fora do OEE".

### Regras e Z valem na hora
Salvar regras (catálogo ou máquina da linha, inclusive restaurar padrão/remover personalização) ou a máquina da linha (Z) chama `ColetaIotService.RecarregarConfiguracoesAsync()`: cada fila recarrega e aplica `EstadoMaquinaIot.AtualizarConfiguracao(nova, agora)` preservando contadores, sensores e a parada em curso; parada sem motivo é reclassificada, parada classificada mantém a primeira causa. Testes: `EstadoMaquinaIotRecargaTests`.

## 5.5 Regras de classificação

- Um `ConjuntoRegras` por máquina do catálogo (padrão) e, opcionalmente, um por `MaquinaLinha` (personalizado, que substitui o do catálogo naquela linha).
- Regras avaliadas por `Prioridade`, entre todos os WISE da máquina; a primeira cujas condições **todas** valem decide o `MotivoParada`. Cada regra pertence a um WISE (`NumeroWise`) e as condições leem os sensores dele. Condições: `SensorEmAlarme` (ativo/1) ou `SensorForaDeAlarme` (normal/0) sobre um canal de estado, e `TempoParadaMinimo` (a parada já dura N segundos — reavaliada pelo relógio).
- **Regras padrão** (`RegrasPadraoIot`), criadas para toda máquina na subida e todas **Externas**: 1 S8 "Falta de garrafas na entrada"; 2 S1 "Abaixo do acúmulo mínimo"; 3 S7 "Acúmulo na saída de garrafas"; 4 S4 "Acúmulo na saída (caixas/pallets)". Condição padrão: "Sensor ativo". Na instalação, quem tem sensor que acusa em 0 troca para "Sensor normal". Ids determinísticos para a importação não duplicar.
- Textos das entradas (`TextoEntradaWise`) são só rótulo por máquina; não mudam a lógica.
- Edição pela tela: Configurações → Máquinas → aba IoT (catálogo) e Configurações → Clientes → máquina da linha → IoT (personalizado). Editor em `components/iot/EditorRegras.tsx`.

## 5.6 Serviço de coleta (`ColetaIotService`)

- `BackgroundService` singleton, sobe depois do broker. Na subida faz a **retomada**.
- **Uma fila por máquina**: mensagens, ticks do relógio, finalização e desligamento entram na mesma fila e são tratados um por vez (a máquina de estados não é thread-safe e a ordem importa). Uma gravação lenta numa máquina não atrasa as outras. Fila acima de um limite = gravação travada (aparece no log).
- Relógio a cada `IntervaloVerificacao` (1 s): comunicação, reclassificação por tempo, consolidação (5 min), virada do dia. `Timeout.InfiniteTimeSpan` desliga o relógio (testes chamam na mão com `FakeTimeProvider`).
- `UltimaMensagemWiseEm` anotada no banco no máximo a cada 1 min (evidência para a retomada e para a tela de dispositivos).
- Ao desligar, grava a produção pendente de todas as máquinas. Nenhum erro derruba o serviço: vai para o log e o próximo comando segue.
- Situação ao vivo exposta por `SituacaoColetaIot` (`GET /api/coleta-iot/maquina/{id}`), inclusive `SensoresEmFalha` (chip amarelo quando o sensor está do lado da falha segundo as regras).

## 5.7 Diagnóstico

- **Configurações → Dispositivos IoT**: WISE cadastrados e os conectados sem cadastro; **Validar entradas** (valores ao vivo dos 8 canais via `EntradasAoVivo`), **Ping** (`TestePing`: "WISE conectado/desconectado") e coluna **Sinal** (`MonitorSinalWise`, a cada 60 s, `LeitorSinalWise` → `GET /wlan_value` com as credenciais do `.env`; resposta `{"Rssi":4,"IWId":"<MAC>","AMac":"","ISSID":"<rede>"}`, em que `Rssi` é o **nível** 0–5 das barrinhas da página do WISE, não dBm; o leitor aceita também campo parecido em qualquer nível e dBm negativo convertido para nível; formato não reconhecido vai inteiro para o log uma vez por IP; simulado = nível 4). Aviso se o PC não estiver recebendo os WISE.
- **Desenvolvedor → Coleta**: situação do broker (porta, conectados, processadas, descartadas, perdidas), cada coleta como o motor a vê (WISE, situação, parada aberta, última mensagem, sessão, sensores com o lado da regra, contadores brutos) e todo WISE visto pelo broker desde a subida (`GET /api/dev/wises`) — se o IP está aqui, rede e MQTT estão certos.
- **`MQTT_LOG_BRUTO=true`** no `.env`: cada mensagem recebida vai para o log (aba Logs). Só em bancada; voltar para `false`.
- **Simulador de WISE** (`SmartLine.Iot.Simulacao.SimuladorWise`): até 50 WISE em `127.0.0.21…`, com paradas e quedas automáticas, garrafas/pulso por máquina, interface HTTP para o zerar funcionar de ponta a ponta, comandos (`rodando`, `falta`, `minimo`, `saida`, `caixas`, `parada`, `desligar`, `semrede`, `reiniciar`, `auto`, `manual`). Ligado pela tela (Desenvolvedor → Simulador) ou pelo console `SmartLine.SimuladorWise`. Os simulados entram no cadastro ("Simulado N") ao ligar e saem ao desligar e na subida. Cenário de bloqueio liga S4/S7.

## 5.8 Testes

`SmartLine.Tests/Iot/*`: motor de estados (`EstadoMaquinaIotTests`, `…InicioColetaTests`, `…RecargaTests`), regras (`MotorRegrasTests`, `MapaWiseTests`), parser, broker real em memória (`BrokerMqttServiceTests`), serviço com relógio controlado (`ColetaIotServiceTests`, `ColetaIotRelogioTests`), zerar (`ZeradorContadoresWiseTests`), simulador. `SmartLine.Tests/Infra/*`: gravação, retomada, virada, sem comunicação, dashboard e detalhe com coleta, localizador. Filtro: `--filter "FullyQualifiedName~Iot"`.
