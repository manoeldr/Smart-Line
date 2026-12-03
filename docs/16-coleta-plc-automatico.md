# 16. Coleta por PLC (Modo Automático)

> Parte da [documentação do Smart Line Scan](README.md). **Em desenvolvimento** na branch `modo-automatico` (aberta em 02/12/2026). Este documento é o desenho combinado com o Manoel antes de qualquer código novo; cada seção diz o que já existe e o que falta. Código em `SmartLine.Core/Plc`, `SmartLine.Plc` e, na parte comum, `SmartLine.Core/Coleta` e `SmartLine.Infrastructure/Coleta`. Decisões: [ADR 0006](adr/0006-eventos-de-coleta-comuns.md), [ADR 0007](adr/0007-leitura-direta-s7-em-vez-de-ws-protocol.md), [ADR 0012](adr/0012-tabelas-de-plc-configuraveis.md).

## 16.1 Visão geral

No Modo Automático o sistema lê direto do **PLC da máquina**, por protocolo S7 (PUT/GET, porta 102), o status e os contadores, e transforma isso em produção, paradas e motivos, sem operador e sem hardware adicional. O que ler e onde está em cada PLC vem de uma **tabela de PLC** cadastrada em Configurações, porque o endereço muda de fabricante para fabricante (e, na própria Sanmartin, o DB das máquinas é diferente do DB dos transportes).

Da leitura para dentro, tudo é igual ao Semi Automático: a interpretação é **pura** e emite os eventos de `Core/Coleta/EventosColeta.cs`; quem grava, consolida a cada 5 min e vira o dia é o mesmo `RegistradorColeta`.

```mermaid
flowchart LR
    PLC[PLC S7] -- PUT/GET :102 --> S[FonteS7<br/>lê os endereços da tabela]
    SIM[Simulador de PLC] --> F
    S --> F[laço da máquina<br/>1 leitura por segundo]
    T[(Tabela de PLC<br/>dados + status)] --> S
    T --> E
    F --> E[EstadoMaquinaPlc<br/>puro]
    E -- eventos --> R[RegistradorColeta]
    R --> DB[(SQLite)]
```

**Fora do escopo por enquanto:** transportes (só máquinas); Modo e Programa do PLC (Networks 26 e 27 da FC ainda não levantadas); OPC UA.

## 16.2 Tabelas de PLC

> **Modelo revisto em 02–03/12/2026.** A primeira versão (etapas 2 a 6) tinha duas listas — seis "dados" fixos e os valores do status. Ao ver a tela, o Manoel pediu **uma tabela só, de linhas livres**, como as entradas do WISE. O que está abaixo é o modelo vigente, implementado nas etapas R1 a R6 (16.7).

Cadastro em Configurações → **Tabelas de PLC**. Não há número fixo de tabelas: cria-se do zero ou **copiando** uma existente. Valem para o sistema inteiro (como o catálogo de máquinas). Excluir é sempre permitido, com o modal de confirmação do sistema: a medição em andamento guarda a própria cópia. A tabela padrão é criada na subida só quando não existe nenhuma; depois é do usuário e não volta sozinha. Editam: Administrador e Desenvolvedor; o Auditor só escolhe uma ao iniciar a medição.

**Cabeçalho:** nome da tabela e **número do DB**. Ao iniciar a medição o DB vem preenchido com esse número, mas ajustável — a mesma tabela serve a várias máquinas.

**Linhas** (quantas forem precisas; a ordem muda arrastando):

| Coluna | O que é |
|---|---|
| Texto | o nome daquele dado, livre (até 28 caracteres: nas paradas vira o motivo) |
| Obrigatório | marcado = sempre coletado. Desmarcado = ao iniciar a medição escolhe-se se coleta. Serve sobretudo para os campos extras (água, soda, CO2…) |
| Tipo de dado | Bool, Int, DInt, Word, UDInt, Real |
| Endereço | o offset dentro do DB, `byte.bit`, igual à coluna Offset do TIA Portal: `52.0`, ou `20.3` num Bool (só o Bool usa bit diferente de 0) |
| Valor | só para sinal de situação lido de um número inteiro: o valor que a variável tem nessa situação |
| Usar como | o que o sistema faz com a linha (abaixo). Em branco = "a definir": a tabela pode ser salva, mas não inicia medição |

**Usar como:**

- **Rodando**, **Parada interna**, **Parada externa**, **Parada programada** — sinais de situação da máquina, sempre coletados. O sinal pode ser um **Bool** (ligado = bit em 1) ou um **número inteiro** que o PLC muda conforme a situação (ligado = igual ao Valor da linha); as duas formas convivem na mesma tabela. Com mais de um sinal ligado ao mesmo tempo vale o que está **mais acima** na tabela. Sem nenhum ligado (PLC recém-ligado), a situação anterior é mantida. O texto da linha de parada vira o **motivo de parada**: ao iniciar, o sistema cria na máquina os que faltam.
- **Produção**, **Refugo** — contadores acumulados (tipo inteiro), no máximo uma linha de cada. Sem refugo, a Qualidade segue a regra do Semi Automático sem S3.
- **Velocidade atual**, **Velocidade nominal** — no máximo uma de cada. Hoje as duas só aparecem no painel ao vivo: o cálculo usa a velocidade nominal informada ao iniciar a medição (usar a do PLC quando vier maior que zero está em aberto, 16.8).
- **Código de falha** — detalhe da parada; não classifica.
- **Só mostrar** — campo extra de coleta (receita, hectolitros, energia, água, soda, CO2…). Vira um campo de coleta da máquina (`CampoMaquina`, criado pelo texto se não existir), como os campos extras do Manual.

Toda tabela precisa de pelo menos uma linha **Rodando**.

### Tabela padrão: "Sanmartin – Weihenstephan" (DB 15000)

No bloco das máquinas da Sanmartin a situação é um número só — `WS_Cur_State_00300`, UDInt no offset 8.0 — que a FC muda conforme o estado. Cada estado é uma linha com o mesmo endereço e o seu valor, igual ao que se vê no TIA Portal:

| Texto | Tipo | Endereço | Valor | Usar como |
|---|---|---|---|---|
| Emergência | UDInt | 8.0 | 4096 | Parada interna |
| Falha do equipamento | UDInt | 8.0 | 1024 | Parada interna |
| Abortando | UDInt | 8.0 | 512 | Parada interna |
| Falha externa | UDInt | 8.0 | 2048 | Parada externa |
| Falta de produto | UDInt | 8.0 | 8 | Parada externa |
| Acúmulo na saída | UDInt | 8.0 | 16 | Parada externa |
| Falta na linha ramificada | UDInt | 8.0 | 32 | Parada externa |
| Acúmulo na linha ramificada | UDInt | 8.0 | 64 | Parada externa |
| Parada | UDInt | 8.0 | 1 | a definir |
| Preparada | UDInt | 8.0 | 4 | a definir |
| Ociosa | UDInt | 8.0 | 32768 | a definir |
| Partindo | UDInt | 8.0 | 2 | Rodando |
| Parando | UDInt | 8.0 | 256 | Rodando |
| Operando | UDInt | 8.0 | 128 | Rodando |
| Total de paletes | UDInt | 52.0 | | Produção |
| Velocidade atual | Real | 12.0 | | Velocidade atual |
| Velocidade de projeto | Real | 20.0 | | Velocidade nominal |
| Código da falha | UDInt | 28.0 | | Código de falha |

Parada, Preparada e Ociosa ficam "a definir": dependem de como a fábrica quer tratar máquina parada sem falha.

## 16.3 Iniciar a medição

Mesmo fluxo do Semi Automático: Medição → máquina → **Automático** → Configurar medição. Quem inicia é o dono da sessão (e o PC dele); política `Operacao`; finalização manual; sessão diária virando à meia-noite dentro do mesmo `Acompanhamento`.

Informa-se: **tabela de PLC**, **IP do PLC**, **número do DB** (vem da tabela, ajustável), **quais linhas não obrigatórias coletar**, rack/slot/CPU (padrão 0/1/S7-1500), **multiplicador** (garrafas por unidade contada — a produção é sempre gravada em garrafas), **detecção de parada (Z)**, velocidade nominal e produção até então. O **IP é de cada medição** e não fica na tabela. A tela abre como na última medição automática da máquina.

**Testar leitura é obrigatório** (decisão de 03/12/2026): o botão Iniciar só habilita depois de um teste que deu certo com o que está na tela — é a prova de que o sistema enxerga o PLC. Mudar tabela, IP, DB ou a conexão pede novo teste. O teste mostra a situação atual e o valor de cada dado; PLC que não responde volta o motivo em cerca de 5 s.

O acompanhamento guarda **cópia** da tabela e da conexão usadas: editar a tabela depois não muda uma coleta em andamento.

No PLC é preciso: PUT/GET habilitado na CPU, DB com acesso otimizado desligado, porta 102 alcançável a partir do servidor.

## 16.4 Interpretação (`EstadoMaquinaPlc`, puro)

Recebe cada leitura (`AmostraPlc`) já com o instante e devolve eventos; `Verificar(agora)` avança o tempo quando não há leitura nova (inclusive quando a leitura falha). A configuração da medição (`ConfiguracaoColetaPlc`) recusa tabela com linha sem "usar como".

- **Produção**: diferença do contador × multiplicador → `ProducaoApurada`. A primeira leitura é só referência. Contador menor que o anterior → `ContadorReiniciado`, intervalo descartado.
- **Paradas**: quem manda é o **status**, não o contador (status "rodando" com contador parado não é parada; produção com a máquina parada é contada, mas não encerra a parada). O status precisa ficar fora de "rodando" por **Z** para virar parada, e ela é registrada com início no instante em que o status mudou; as mais curtas não viram registro (contam como tempo rodando). **Z no Automático: 10 s por padrão**, informado ao iniciar a medição com a explicação na tela; 0 registra toda parada (decisão de 02/12/2026). Mudança de status durante a espera ou com a máquina já parada mantém a **primeira causa** (como no IoT); volta a rodar: `ParadaEncerrada`.
- **Nenhum sinal de situação ligado** (PLC recém-ligado, ou estado que a tabela não tem ou ainda está "a definir"): situação mantida, aviso no painel (`SemSinalDeSituacao`).
- **Campos extras** (linhas "só mostrar"): ao iniciar, cada uma vira um campo de coleta da máquina (`CampoMaquina`, reaproveitado pelo nome ou criado no fim da lista) marcado na sessão; o valor lido é gravado como `LeituraExtra` na primeira leitura, a cada consolidação (5 min) e ao finalizar. PLC sem responder não repete o valor antigo. **São tratados como medidor acumulado** — o gráfico do detalhe mostra a diferença entre uma leitura e a anterior, como no Manual; valor instantâneo (temperatura, pressão) fica gravado, mas esse gráfico não o mostra de forma útil.
- **Sem comunicação**: 90 s sem leitura bem-sucedida → `ComunicacaoPerdida`; na volta, `ComunicacaoRestabelecida` e a produção do período gravada à parte, fora do OEE ([ADR 0005](adr/0005-sem-comunicacao-fora-do-oee.md)).

## 16.5 Serviço de coleta (`ColetaPlcService`)

`BackgroundService` em `SmartLine.Plc/Coleta`: um laço por acompanhamento em andamento, uma leitura por segundo, todos os dados da tabela numa requisição só (status e contador sempre do mesmo instante). Falha de leitura: tenta de novo com espera crescente (1 s → 30 s). Consolidação a cada 5 min, virada do dia e retomada depois de reinício reaproveitam o que o Semi Automático já usa; o que é só do PLC (posição do contador para retomar, campos extras) fica no `GravadorColetaPlc`, sem alterar o que o WISE usa.

**Nas telas**, a medição pelo PLC aparece com a etiqueta **PLC** e o modo Automático (Medições em andamento e Overview), a situação ao vivo vem do coletor do PLC, o detalhe da máquina tem o bloco "Coleta automática (PLC)" e a finalização vai por `coleta-plc/{id}/finalizar` — a rota do IoT fecharia a sessão sem gravar o que o coletor do PLC tem em memória. O Overview informa `tipoColetaSessao` para a tela distinguir WISE de PLC.

## 16.6 Simulador de PLC

Para validar tudo antes do PLC físico, em dois níveis:

1. **Simulador interno** (Área do Desenvolvedor → Simulador de PLC; `PlcSimulado`, em memória). Cada PLC simulado tem um **nome**, que faz as vezes do IP, e guarda DBs como blocos de bytes, montados a partir de uma tabela de PLC (`CodificadorPlc` escreve os valores como o PLC faria). A medição marcada como simulada (`FonteSimulada`) lê esses bytes pela mesma tabela e pela mesma conversão da leitura real: valida tabela, endereços, Z, paradas, produção, consolidação, sem comunicação e retomada — tudo menos o protocolo S7.
   - **Vários PLCs ao mesmo tempo**, cada um com o seu liga/desliga: várias máquinas medindo juntas, e dá para derrubar a comunicação de uma só.
   - Por DB: **situação** (um botão por sinal da tabela, inclusive os ainda "a definir"), **ritmo** do contador (sobe só enquanto rodando), valor de cada dado e **modo automático** — alterna sozinho entre rodando e parada, sorteando a causa entre os sinais de parada da tabela, com tempo médio rodando e parada mínima/máxima.
   - No Configurar medição, "Usar o simulador de PLC" (só Desenvolvedor) troca o IP pela lista dos PLCs simulados.
   - O estado vive em memória: reiniciar o backend esvazia o simulador, e a medição que o usava fica sem comunicação até o DB ser montado de novo.
2. **Protocolo S7 de verdade, sem máquina**: a `FonteS7` só é provada contra algo que fale S7. Na etapa de bancada: PLCSIM Advanced (aceita conexão externa) com o próprio projeto da máquina, e depois o PLC real.

## 16.7 O que existe e o que falta

O código de setembro/2026 (bloco fixo de 88 bytes: `LeituraPlc`, `IPlcDataSource`, `EstadoWs`, `WsDataBlockLayout`/`WsDataBlockParser`, `S7Options`/`S7DataSource`, `SimuladorRoteiro`, `SimuladorContinuo`) serviu de origem para a tabela padrão e foi **removido em 03/12/2026**, depois que o simulador novo entrou. Ficaram `PlcIndisponivelException` e o que nasceu com as tabelas.

**Etapas (um commit cada):**

1. ~~Este documento + ADR 0012~~ (feito)
2. ~~Modelo puro da tabela + classificador, com testes por tabela~~ (feito: `TabelaPlc`, `ClassificadorStatusPlc`, `TabelaPlcPadrao`, `TabelaPlcTests`)
3. ~~`EstadoMaquinaPlc`, com testes~~ (feito: `AmostraPlc`, `ConfiguracaoColetaPlc`, `EstadoMaquinaPlc`, `EstadoMaquinaPlcTests` com leituras montadas à mão)
4. Banco, em duas partes:
   - ~~4a. Cadastro das tabelas~~ (feito: entidades `TabelaPlcCadastro`/`TabelaPlcDado`/`TabelaPlcStatus` em `TabelasPlc*`, migration `TabelasPlc`, `MapeadorTabelaPlc`, `ITabelasPlcService`/`TabelasPlcService` com salvar, copiar, excluir e a tabela padrão criada na subida quando não há nenhuma; `TabelasPlcServiceTests`)
   - ~~4b. Banco do acompanhamento automático~~ (feito: `Acompanhamento.TipoColeta` com padrão Semi Automático, `ConfiguracaoPlc` em JSON — `ConfiguracaoPlcGravada`: conexão, multiplicador e cópia da tabela com o motivo de cada status —, `UltimoContadorProducaoPlc`/`UltimoContadorRefugoPlc`; migration `AcompanhamentoAutomatico`; o Z usa `TempoDeteccaoParadaSegundos`. **No IoT mudaram só filtros** — `RetomadaColetaService.RetomarAsync`, `AcompanhamentoService.ListarEmAndamentoAsync` e (na 5b-2) `LocalizadorColetaIot.EmAndamento` passaram a pegar apenas acompanhamentos de WISE —, travados por `IotIgnoraColetaAutomaticaTests`)
   - ~~4c. Iniciar e carregar a medição automática~~ (feito, sem alterar arquivo do IoT: `IAcompanhamentoPlcService`/`AcompanhamentoPlcService` — `IniciarAsync` valida, cria os motivos que faltam a partir dos textos da tabela (interno/externo na máquina do catálogo, programado na instalação), grava `Acompanhamento` e `Sessao` como Automático; `CarregarAsync`, `ListarEmAndamentoAsync`, `UltimaConfiguracaoAsync`. **Finalizar** usa `IAcompanhamentoService.FinalizarAsync` como está. `AcompanhamentoPlcServiceTests`)
5. Leitura e serviço, em duas partes:
   - ~~5a. Ler o PLC pela tabela~~ (feito, só arquivos novos: `IFontePlc` devolve `AmostraPlc`; `DecodificadorPlc` — `Faixa` = trecho do DB que cobre os endereços, `Decodificar` por tipo em big-endian; `FonteS7` lê o trecho numa requisição, reconecta na leitura seguinte a uma falha, limite de 5 s; `FonteRoteiro` para testes. O código de setembro — `IPlcDataSource`, `LeituraPlc`, `WsDataBlockParser`, `EstadoWs`, `S7DataSource`, simuladores — fica no lugar, sem uso, até o simulador novo da etapa 8; a limpeza é um commit próprio)
   - ~~5b-1. A coleta de uma máquina~~ (feito, sem alterar arquivo do IoT: `IGravadorColetaPlc`/`GravadorColetaPlc` usam o `RegistradorColeta` como está e guardam no acompanhamento a posição do contador **na mesma gravação da produção** e o instante da última leitura — coluna `UltimaMensagemWiseEm`, mesmo sentido nos dois modos; `SmartLine.Plc/Coleta/ColetaPlcMaquina` — `CicloAsync` lê, vira o dia se passou da meia-noite, interpreta, grava eventos, consolida a cada 5 min em múltiplos do relógio e guarda a última leitura uma vez por minuto; `FecharContasAsync` grava o pendente na hora; `Espera(falhas)` = 1, 2, 4, 8, 16, 30 s. `ColetaPlcMaquinaTests`)
   - ~~5b-2. O coletor em segundo plano e a retomada~~ (feito: `IRetomadaColetaPlcService`/`RetomadaColetaPlcService` — última evidência, fecha a parada e marca sem comunicação nesse instante, faz as viradas de dia perdidas; `SmartLine.Plc/Coleta/ColetaPlcService` — retoma na subida, confere o banco a cada 5 s para ligar medição iniciada e largar finalizada, um laço e uma trava por medição, `FinalizarAsync`, `Situacoes()`/`SituacaoDaMaquina()` com o retrato `SituacaoColetaPlc`; `IFabricaFontePlc`/`FabricaFontePlc` (S7; medição simulada fica sem comunicação até a etapa 8); a primeira leitura boa já guarda a posição do contador; API referencia `SmartLine.Plc` e sobe o coletor. `ColetaPlcServiceTests`. **Terceiro filtro no IoT**, achado pelo log da subida: `LocalizadorColetaIot.EmAndamento` — o relógio do coletor de WISE listava todo acompanhamento em andamento e trataria a medição automática como WISE calado)
6. Endpoints, em duas partes:
   - ~~6a. Tabelas de PLC~~ (feito: `TabelasPlcController`, `api/configuracao/tabelas-plc` — `GET`, `GET /{id}`, `POST`, `PUT /{id}`, `POST /{id}/copiar`, `DELETE /{id}`; ler = `Operacao`, alterar = Administrador/Desenvolvedor; inválida ou nome repetido = 400 `{ mensagem }`. Conferido chamando as rotas no backend de desenvolvimento em 02/12)
   - ~~6b. Coleta pelo PLC~~ (feito: `ColetaPlcController`, `api/coleta-plc` — `POST testar-leitura` (lê uma vez; PLC sem resposta = 200 com `sucesso: false` e o motivo), `POST iniciar` (computador de origem + avisa o coletor), `POST {id}/finalizar`, `GET maquina/{id}` (retrato ao vivo, 204 se não está em coleta), `GET maquina/{id}/ultima-configuracao`, `GET` (todas). Conferido em 02/12 no backend de desenvolvimento, com IP sem PLC: teste falha em 5 s com mensagem, medição liga, fica aguardando com falhas e finaliza)
   - **Para as telas:** medição automática finaliza por `coleta-plc/{id}/finalizar`, não pela rota do IoT (que fecharia a sessão sem gravar o que o coletor do PLC tem em memória)
7. ~~Telas~~ (feito em 03/12):
   - ~~7a. Tabelas de PLC~~ (ver R6 abaixo)
   - ~~7b. Configurar medição → Automático~~ (`ConfigurarAutomatico`, `coletaPlcService`; em `SelecaoMaquina` só o botão habilitado e o encaixe do componente)
   - ~~7c. Medição em andamento~~ (backend: `tipoColetaSessao` no Overview, situação ao vivo do coletor do WISE ou do PLC em `ClienteController`/`DashboardController`, e `SessaoDetalheService.ColetaContinua` — "não é Manual" — nos três pontos que perguntavam "é Semi Automático?", idêntico para Manual e IoT; telas: etiqueta PLC, finalizar pela rota do PLC, `PainelColetaPlc`)
8. ~~Simulador de PLC~~ (feito em 03/12: `PlcSimulado`, `CodificadorPlc`, `FonteSimulada`, `SimuladorPlcController` em `api/dev/simulador-plc`, `AbaSimuladorPlc`; ver 16.6)

**Revisão do modelo da tabela (03/12/2026)** — refaz só o que depende da forma da tabela; o coletor, a retomada, a virada do dia, a leitura S7 e os filtros do IoT ficam como estão:

- R1. Este documento e o ADR 0012 com a tabela única
- ~~R1. Este documento e o ADR 0012 com a tabela única~~ (feito)
- ~~R2 a R5. Modelo puro, interpretação, banco e rotas~~ (feito em 03/12, num passo só porque a tabela é usada por todas as camadas: `LinhaPlc`/`UsoPlc`/`TabelaPlc(nome, numeroDb, linhas)` com `ParaMedicao`, `AmostraPlc.Situacao`/`Valores`, `ConfiguracaoPlcGravada` com `LinhaPlcGravada` e motivos pelo texto da linha, entidade `TabelaPlcLinha`, migration `TabelasPlcLinhas` — que apaga as tabelas do modelo antigo —, `numeroDb` e `camposOpcionais` no pedido de iniciar, "testar leitura" devolvendo o valor de cada linha. O `ClassificadorStatusPlc` saiu. Regras de Z, primeira causa, produção e sem comunicação inalteradas; nenhum arquivo do IoT tocado)
- ~~Coluna Valor~~ (feito em 03/12: sinal de situação lido de um número inteiro; a tabela padrão passou a usar o UDInt do byte 8 com os valores da FC, no lugar de endereços de bit calculados)
- ~~R6. Tela~~ (feito em 03/12: `AbaTabelasPlc`, `TabelaPlcModal` de uma lista só, `BalaoAjuda` — "?" que abre no hover com uma frase curta por campo; endereço digitado como offset `byte.bit`)
- ~~R7. Campos extras ("Só mostrar") gravados como leituras extras, a cada 5 min~~ (feito em 03/12; ver 16.4)

9. Bancada com PLC real

## 16.8 Em aberto

- Modo e Programa do PLC (Networks 26 e 27): quando levantados, podem virar uma coluna a mais na linha da tabela ("vale no programa …").
- Transportes.
- Velocidade nominal do PLC no cálculo: a ideia original era usar a do PLC quando viesse maior que zero; hoje vale sempre a informada ao iniciar.
- Campos extras de valor instantâneo (temperatura, pressão): hoje todo campo extra é tratado como medidor acumulado; se forem necessários, a linha ganha a marcação "acumulado ou instantâneo".
- Quedas de comunicação automáticas no simulador (hoje só pelo liga/desliga de cada PLC).
- No bloco "Coleta automática (PLC)", o botão Finalizar aparece para qualquer Auditor (o backend recusa quem não iniciou); para esconder como no IoT, o retrato ao vivo precisa trazer quem iniciou.
- Tradução de código de falha em texto.
