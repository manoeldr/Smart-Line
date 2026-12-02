# 14. Requisitos e casos de uso

> Parte da [documentação do Smart Line Scan](README.md). Estado em 27/11/2026 (versão 1.2.3). Este guia é a visão de **engenharia de requisitos**: quem usa o sistema, o que cada um faz nele (casos de uso), o que o sistema precisa cumprir (requisitos funcionais, regras de negócio e requisitos não funcionais) e onde cada item está no código e nos testes. A modelagem (classes, estados, sequência, atividades, componentes e implantação) está em [15. Modelagem UML](15-modelagem-uml.md). O detalhe de cada tela continua no [catálogo de funcionalidades](13-catalogo-de-funcionalidades.md); aqui ele é organizado e numerado.

## 14.1 Como ler

| Prefixo | O que é | Exemplo |
|---|---|---|
| `UC` | Caso de uso: um objetivo de um ator, do começo ao fim | UC11 — Iniciar coleta Semi Automática |
| `RF` | Requisito funcional: algo que o sistema faz | RF19 — Detectar parada por falta de produção |
| `RN` | Regra de negócio: uma condição ou fórmula que vale em qualquer tela | RN09 — Início da parada é o último incremento |
| `RNF` | Requisito não funcional: qualidade, restrição ou limite | RNF04 — Estação segue medindo sem servidor |

Os números são identidade, não ordem de importância: **não se reaproveita** um número aposentado. Os diagramas são Mermaid (o GitHub desenha sozinho). Como o Mermaid não tem um tipo "caso de uso", os diagramas de 14.3 usam fluxograma com a notação UML: **círculo** = ator, **elipse** = caso de uso, **caixa** = fronteira do sistema, linha cheia = associação, seta tracejada = `«include»` / `«extend»`.

## 14.2 Atores

| Ator | Tipo | Quem é | Como chega ao sistema |
|---|---|---|---|
| **Visitante da rede** | Pessoa, sem login | Qualquer um na rede da planta; a TV do corredor | Navegador em `http://<servidor>:5278` → Painel de fábrica |
| **Cliente** | Pessoa, nível `Cliente` | Representante do cliente final | Navegador ou aplicativo, com login |
| **Auditor** | Pessoa, nível `Auditor` | Quem mede a linha em campo | Aplicativo no servidor ou numa estação |
| **Administrador** | Pessoa, nível `Administrador` | Responsável pela instalação no cliente | Aplicativo, em geral no servidor |
| **Desenvolvedor** | Pessoa, nível `Desenvolvedor` | Suporte técnico da Sanmartin; perfil reservado, com senha derivada | Aplicativo, em qualquer instalação |
| **WISE-4051** | Sistema externo | Módulo IoT da máquina: publica contadores e sensores | MQTT na porta 1883; o sistema zera contadores e lê o sinal por HTTP |
| **Relógio** | Tempo | Verificação a cada 1 s, gravação a cada 5 min, meia-noite | `ColetaIotService` |
| **PLC** | Sistema externo (planejado) | PLC Siemens da máquina | S7 PUT/GET, porta 102 — Modo Automático |
| **Outlook** | Sistema externo | Cliente de e-mail do computador | Aberto pelo aplicativo com o PDF anexado |
| **GitHub Releases** | Sistema externo | Repositório público de pacotes | Consulta da última versão e download |

Os níveis de pessoa são cumulativos: cada um faz tudo o que o anterior faz, mais o que é dele. É assim nas políticas do backend (`Operacao`, `AdministradorOuDesenvolvedor`, `Desenvolvedor` — ver [3.2](03-api-e-seguranca.md#32-autenticação-e-autorização)).

```mermaid
classDiagram
    direction LR
    class Visitante {
        <<ator>>
        sem login
        só o painel de fábrica
    }
    class Cliente {
        <<ator>>
        consulta e relatório
    }
    class Auditor {
        <<ator>>
        mede e classifica
        configura linhas e máquinas
    }
    class Administrador {
        <<ator>>
        instalação, WISE, dados
        servidor e atualização
    }
    class Desenvolvedor {
        <<ator>>
        usuários, licença
        diagnóstico e simulador
    }
    Cliente <|-- Auditor
    Auditor <|-- Administrador
    Administrador <|-- Desenvolvedor
```

Nos diagramas a seguir, cada caso de uso aparece ligado ao **nível mínimo** que o executa; os níveis acima herdam.

## 14.3 Diagramas de casos de uso

### Acesso e suporte

```mermaid
flowchart LR
    CLI(("Cliente"))
    ADM(("Administrador"))
    DEV(("Desenvolvedor"))
    subgraph SLS["Smart Line Scan — acesso e suporte"]
        UC01(["UC01 Ativar licença"])
        UC02(["UC02 Autenticar-se"])
        UC03(["UC03 Recuperar senha"])
        UC04(["UC04 Escolher cliente, linha e dia"])
        UC32(["UC32 Manter usuários"])
        UC33(["UC33 Gerar licença, senha e código"])
        UC34(["UC34 Diagnosticar a instalação"])
        UC35(["UC35 Simular WISE"])
    end
    CLI --- UC02
    CLI --- UC03
    CLI --- UC04
    ADM --- UC01
    DEV --- UC32
    DEV --- UC33
    DEV --- UC34
    DEV --- UC35
    UC01 -. "«include» chave gerada em" .-> UC33
    UC03 -. "«include» código do dia de" .-> UC33
```

### Medição Manual

```mermaid
flowchart LR
    AUD(("Auditor"))
    subgraph SLS["Smart Line Scan — medição Manual"]
        UC05(["UC05 Iniciar medição Manual"])
        UC06(["UC06 Registrar leitura de produção"])
        UC07(["UC07 Registrar parada"])
        UC08(["UC08 Pausar (parada planejada)"])
        UC09(["UC09 Finalizar medição Manual"])
        UC10(["UC10 Operar sem servidor"])
        FOTO(["Tirar foto da parada"])
        MOT(["Cadastrar motivo na hora"])
        EST(["Estender a previsão de término"])
    end
    AUD --- UC05
    AUD --- UC06
    AUD --- UC07
    AUD --- UC08
    AUD --- UC09
    UC09 -. "«include»" .-> UC06
    FOTO -. "«extend»" .-> UC07
    MOT -. "«extend»" .-> UC07
    EST -. "«extend»" .-> UC09
    UC10 -. "«extend»" .-> UC05
    UC10 -. "«extend»" .-> UC06
    UC10 -. "«extend»" .-> UC07
```

### Medição Semi Automática (IoT)

```mermaid
flowchart LR
    AUD(("Auditor"))
    WISE(("WISE-4051"))
    REL(("Relógio"))
    subgraph SLS["Smart Line Scan — medição Semi Automática"]
        UC11(["UC11 Iniciar coleta Semi Automática"])
        UC13(["UC13 Finalizar coleta"])
        UC14(["UC14 Classificar parada"])
        ZERAR(["Zerar contadores do WISE"])
        UC12(["UC12 Coletar produção e paradas"])
        UC15(["UC15 Virar o dia"])
        REGRAS(["Classificar pelas regras da máquina"])
        SEMCOM(["Registrar período sem comunicação"])
    end
    AUD --- UC11
    AUD --- UC13
    AUD --- UC14
    UC11 -. "«include»" .-> ZERAR
    ZERAR --- WISE
    UC12 --- WISE
    UC12 --- REL
    UC15 --- REL
    UC12 -. "«include»" .-> REGRAS
    SEMCOM -. "«extend»" .-> UC12
    UC15 -. "«extend»" .-> UC12
```

### Monitoramento e relatórios

```mermaid
flowchart LR
    VIS(("Visitante<br/>da rede"))
    CLI(("Cliente"))
    OUT(("Outlook"))
    subgraph SLS["Smart Line Scan — monitoramento e relatórios"]
        UC16(["UC16 Acompanhar o Overview"])
        UC17(["UC17 Analisar o Dashboard"])
        UC18(["UC18 Consultar o detalhe da máquina"])
        UC19(["UC19 Gerar relatório"])
        UC20(["UC20 Ver o painel de fábrica"])
        MAIL(["Enviar o relatório por e-mail"])
        OEE(["Calcular OEE da sessão"])
    end
    VIS --- UC20
    CLI --- UC16
    CLI --- UC17
    CLI --- UC18
    CLI --- UC19
    MAIL --- OUT
    MAIL -. "«extend»" .-> UC19
    UC16 -. "«include»" .-> OEE
    UC17 -. "«include»" .-> OEE
    UC18 -. "«include»" .-> OEE
    UC19 -. "«include»" .-> OEE
    UC20 -. "«include»" .-> OEE
```

### Configuração

```mermaid
flowchart LR
    AUD(("Auditor"))
    ADM(("Administrador"))
    WISE(("WISE-4051"))
    GH(("GitHub<br/>Releases"))
    subgraph SLS["Smart Line Scan — configuração"]
        UC21(["UC21 Manter linhas e máquinas da linha"])
        UC22(["UC22 Manter o catálogo de máquinas"])
        UC23(["UC23 Configurar o Semi Automático"])
        UC24(["UC24 Manter clientes"])
        UC25(["UC25 Manter dispositivos IoT"])
        UC26(["UC26 Manter motivos de paradas planejadas"])
        UC27(["UC27 Configurar a folha timbrada"])
        UC28(["UC28 Exportar e importar dados"])
        UC29(["UC29 Definir o papel do computador"])
        UC30(["UC30 Atualizar o sistema"])
        UC31(["UC31 Editar a própria conta"])
    end
    AUD --- UC21
    AUD --- UC22
    AUD --- UC23
    ADM --- UC24
    ADM --- UC25
    ADM --- UC26
    ADM --- UC27
    ADM --- UC28
    ADM --- UC29
    ADM --- UC30
    ADM --- UC31
    UC25 --- WISE
    UC30 --- GH
```

## 14.4 Catálogo de casos de uso

Situação: ✅ entregue · 🚧 planejado. "Nível mínimo" é o do backend quando ele restringe; onde a restrição é só da tela, está indicado.

| UC | Caso de uso | Nível mínimo | Resumo | Tela |
|---|---|---|---|---|
| UC01 | Ativar licença ✅ | — (antes do login) | Informar a chave amarrada ao MAC do computador; sem ela nada abre, nem o login | Ativação |
| UC02 | Autenticar-se ✅ | — | Login e senha → sessão de 8 h com o nível do usuário | Login |
| UC03 | Recuperar senha ✅ | — | Trocar a senha com o código de recuperação do dia, pedido ao suporte | Login → Esqueci minha senha |
| UC04 | Escolher cliente, linha e dia ✅ | Cliente (trocar de cliente: Administrador) | Define o recorte de Overview, Medição, Dashboard e Relatórios | Barra do topo |
| UC05 | Iniciar medição Manual ✅ | Auditor (tela) | Configurar velocidade, produção até então, campos extras e previsão de término | Medição |
| UC06 | Registrar leitura de produção ✅ | Auditor (tela) | Contador, refugo e campos extras, a cada hora | Medição |
| UC07 | Registrar parada ✅ | Auditor (tela) | Marcha/Parada com motivo na volta; foto e cadastro de motivo na hora | Medição |
| UC08 | Pausar (parada planejada) ✅ | Auditor (tela) | Parada programada com motivo da lista da instalação | Medição |
| UC09 | Finalizar medição Manual ✅ | Dono, Administrador ou Desenvolvedor | Leitura final obrigatória; ou estender a previsão | Medição, Overview |
| UC10 | Operar sem servidor ✅ | Auditor | A estação guarda as gravações e reenvia na ordem quando o servidor volta | Medição, barra do topo |
| UC11 | Iniciar coleta Semi Automática ✅ | Auditor (`Operacao`) | Escolher WISE, entradas, multiplicadores e produção até então | Medição |
| UC12 | Coletar produção e paradas ✅ | WISE-4051, Relógio | Transformar mensagens em produção, paradas, motivos e períodos sem comunicação | — (serviço) |
| UC13 | Finalizar coleta ✅ | Quem iniciou (`Operacao`), Administrador ou Desenvolvedor | Gravar o que está pendente, encerrar e liberar o WISE | Overview, detalhe |
| UC14 | Classificar parada ✅ | Auditor (`Operacao`) | Dar ou trocar o motivo de uma parada da coleta, com histórico | Overview → Paradas sem classificação, detalhe |
| UC15 | Virar o dia ✅ | Relógio | À meia-noite fecha a sessão e abre outra de onde o contador parou | — (serviço) |
| UC16 | Acompanhar o Overview ✅ | Cliente | Linhas e máquinas ao vivo, indicadores da máquina crítica, V-Graph | Overview |
| UC17 | Analisar o Dashboard ✅ | Cliente | Visão Máquinas e visão Linha de um dia | Dashboard |
| UC18 | Consultar o detalhe da máquina ✅ | Cliente | Métricas, gráficos, linha do tempo, fotos | Detalhe da máquina |
| UC19 | Gerar relatório ✅ | Cliente | PDF de uma linha num dia, só com medições finalizadas; opcionalmente por e-mail | Relatórios |
| UC20 | Ver o painel de fábrica ✅ | Visitante | O Overview das linhas em medição, sem login, alternando sozinho | `/painel` |
| UC21 | Manter linhas e máquinas da linha ✅ | Auditor (tela) | Linhas do cliente, máquinas, ordem, velocidade, crítica, Z | Configurações → Clientes |
| UC22 | Manter o catálogo de máquinas ✅ | Auditor (tela) | Máquina, sigla, campos extras, motivos de parada, quantidade de WISE | Configurações → Máquinas |
| UC23 | Configurar o Semi Automático ✅ | Auditor (`Operacao`) | Textos das entradas, Z e regras de classificação (catálogo ou máquina da linha) | Configurações → Máquinas / Clientes |
| UC24 | Manter clientes ✅ | Administrador (tela) | Clientes da instalação | Configurações → Clientes |
| UC25 | Manter dispositivos IoT ✅ | Administrador | Cadastro de WISE com ping, validar entradas, sinal | Configurações → Dispositivos IoT |
| UC26 | Manter motivos de paradas planejadas ✅ | Administrador | Lista única da instalação | Configurações → Geral |
| UC27 | Configurar a folha timbrada ✅ | Administrador | Imagem de fundo e margens do relatório | Configurações → Relatório |
| UC28 | Exportar e importar dados ✅ | Administrador | Pacote `.zip` por categoria, com prévia e upsert por id | Configurações → Exportar/Importar |
| UC29 | Definir o papel do computador ✅ | Administrador (tela) | Servidor ou estação, teste de conexão, liberar firewall | Configurações → Servidor |
| UC30 | Atualizar o sistema ✅ | Administrador | Baixar a última release e trocar os arquivos deste computador | Barra do topo → Atualizar |
| UC31 | Editar a própria conta ✅ | Administrador | Nome, login, e-mail e senha da própria conta | Configurações → Usuários |
| UC32 | Manter usuários ✅ | Desenvolvedor | Criar, editar, mudar nível/cliente, desativar | Configurações → Usuários |
| UC33 | Gerar licença, senha e código ✅ | Desenvolvedor | Chave de licença, senha do Desenvolvedor e código de recuperação de um MAC; caderninho de instalações | Desenvolvedor → Licença |
| UC34 | Diagnosticar a instalação ✅ | Desenvolvedor | Logs do backend, situação do broker e das coletas | Desenvolvedor → Logs / Coleta |
| UC35 | Simular WISE ✅ | Desenvolvedor | WISE simulados dentro do backend, com comandos por máquina | Desenvolvedor → Simulador |
| UC36 | Coletar do PLC (Modo Automático) 🚧 | PLC, Relógio | Ler o DB Weihenstephan por S7 e gerar os mesmos eventos da coleta IoT | — (serviço) |

## 14.5 Especificações dos casos de uso principais

### UC05 — Iniciar medição Manual

| | |
|---|---|
| **Ator** | Auditor |
| **Objetivo** | Começar a medir uma máquina com a referência certa de contador e velocidade |
| **Pré-condições** | Licença ativa; usuário autenticado; cliente e linha escolhidos; a máquina da linha não tem sessão em andamento |
| **Pós-condições** | Existe uma `Sessao` em andamento, do usuário e do computador, com a primeira `Producao` igual à produção até então |
| **Requisitos** | RF05, RF12, RF13 · RN01, RN07, RN08, RN16 |

**Fluxo principal**
1. O Auditor abre **Medição** e escolhe a máquina da linha.
2. O sistema mostra o Configurar medição com a velocidade nominal e a sobre velocidade da máquina da linha.
3. O Auditor ajusta as velocidades, informa a **produção até então**, marca os campos extras que vai anotar e a previsão de término.
4. O Auditor confirma. O sistema cria a sessão (`POST /api/sessoes`), copiando as velocidades e gravando o nome do computador, e abre a tela de medição com o cronômetro.

**Fluxos alternativos e exceções**
- **A1 — Já existe medição do usuário.** Ao abrir Medição, o sistema recupera a sessão em andamento (`GET /api/sessoes/ativa-do-usuario`) e mostra a medição em vez da seleção, inclusive com o tempo da parada atual.
- **A2 — Sem servidor (estação).** Estende para UC10: a sessão nasce com id local e a hora real do início.
- **E1 — Máquina já em medição.** O sistema recusa e informa que há medição em andamento naquela máquina.

### UC07 — Registrar parada

| | |
|---|---|
| **Ator** | Auditor |
| **Objetivo** | Registrar que a máquina parou, por quanto tempo e por quê |
| **Pré-condições** | Sessão Manual em andamento, operada do computador em que foi iniciada (ou do servidor) |
| **Pós-condições** | `Parada` com início, fim e motivo; o tempo entra na fatia Interna ou Externa do OEE |
| **Requisitos** | RF07, RF09 · RN06, RN07, RN08, RN23 |

**Fluxo principal**
1. O Auditor clica em **Parada**. O sistema abre a parada com o instante do clique (`POST /api/paradas`) e passa a contar o tempo parado.
2. Quando a máquina volta, o Auditor clica em **Marcha**.
3. O sistema pede o **motivo** — só nessa transição real de Parada para Marcha.
4. O Auditor escolhe um motivo interno ou externo da máquina. O sistema fecha a parada (`PATCH /api/paradas/{id}/fechar`).

**Fluxos alternativos e exceções**
- **A1 — Motivo novo.** No passo 4 o Auditor cadastra um motivo ali mesmo (até 28 caracteres) e o sistema já o usa.
- **A2 — Foto.** Enquanto a máquina está parada, o Auditor tira uma foto pela câmera ou envia um arquivo; o sistema grava em `ImagesStopReason/…` e guarda só o caminho.
- **A3 — Saiu da tela.** Ao voltar, o tempo da parada é recalculado pelo horário real de início.
- **E1 — Outro computador.** Se a medição foi iniciada em outra estação, o sistema recusa a gravação (403) e informa em qual computador ela está.

### UC09 — Finalizar medição Manual

| | |
|---|---|
| **Ator** | Auditor que iniciou a medição; Administrador ou Desenvolvedor para a medição de outro usuário |
| **Objetivo** | Encerrar a medição com o contador final, para que o OEE da sessão fique fechado |
| **Pré-condições** | Sessão Manual em andamento |
| **Pós-condições** | `Sessao` com `Status = Finalizada` e `Fim` preenchido; passa a poder entrar no relatório |
| **Requisitos** | RF10, RF11 · RN01, RN17, RN24, RN25 |

**Fluxo principal**
1. O Auditor clica em **Finalizar medição**.
2. O sistema exige a **leitura final**: produção e campos extras (inclui UC06).
3. O Auditor informa e confirma. O sistema grava a leitura com o horário do encerramento e finaliza a sessão (`PATCH /api/sessoes/{id}/finalizar`).

**Fluxos alternativos e exceções**
- **A1 — Previsão de término.** Cinco minutos antes da previsão, em qualquer tela, o sistema mostra a contagem regressiva com **Estender** (nova previsão, `PATCH …/estender`) ou **Finalizar** (segue do passo 2).
- **A2 — Finalizar a medição de outro.** O Administrador finaliza pelo card do Overview, de qualquer computador.
- **E1 — Sem permissão.** Quem não é o dono nem Administrador/Desenvolvedor não finaliza.

### UC10 — Operar sem servidor

| | |
|---|---|
| **Ator** | Auditor numa estação |
| **Objetivo** | Não perder apontamento quando o servidor ou a rede caem |
| **Pré-condições** | Estação com a tela já carregada; a gravação falhou **por rede** (sem resposta, tempo limite, 502/503/504) |
| **Pós-condições** | Todas as gravações chegam ao servidor na ordem em que foram feitas, com o horário em que foram registradas |
| **Requisitos** | RF14 · RN22 · RNF04 |

**Fluxo principal**
1. O Auditor registra algo (início, leitura, parada, foto, pausa, estender, finalizar).
2. A chamada falha por rede. O sistema guarda o item na fila deste computador e segue a tela como se tivesse gravado.
3. A barra do topo mostra "Sem conexão com o servidor há X" e "N registros aguardando".
4. O pulso de 10 s percebe o servidor de volta. O sistema reenvia a fila **na ordem**, trocando os ids locais pelos de verdade.
5. A fila esvazia e o aviso some.

**Fluxos alternativos e exceções**
- **A1 — Estação que abre sem servidor.** As leituras que a medição Manual precisa (clientes, linhas, motivos, campos) vêm do que ficou guardado; dá para iniciar e apontar, as outras telas ficam vazias.
- **A2 — Desconectar de vez.** O Auditor escolhe "Desconectar do servidor e seguir no modo local"; o programa reinicia com os dados deste computador e a fila fica para quando reconectar.
- **E1 — Recusa do servidor no reenvio.** O item fica marcado na lista com o motivo; o envio para ali (nada vai fora de ordem) até o Auditor escolher **Tentar de novo** ou **Descartar**.
- **E2 — Recusa de verdade na hora** (400, 403). Não entra na fila: aparece como erro, como sempre.

### UC11 — Iniciar coleta Semi Automática

| | |
|---|---|
| **Atores** | Auditor; WISE-4051 |
| **Objetivo** | Pôr uma máquina para medir sozinha |
| **Pré-condições** | Máquina da linha com forma de coleta Semi Automática; WISE cadastrado, **conectado** e **livre**; nenhuma coleta em andamento na máquina |
| **Pós-condições** | `Acompanhamento` em andamento com seus WISE e canais; primeira `Sessao` do dia com a produção até então; fila da máquina criada no `ColetaIotService` |
| **Requisitos** | RF16, RF17, RF25 · RN14, RN15, RN16 |

**Fluxo principal**
1. O Auditor escolhe a máquina com etiqueta IoT em **Medição**.
2. O sistema abre o Configurar medição **como na última medição IoT daquela máquina** (entradas, multiplicadores e, se ainda conectado e livre, o mesmo aparelho).
3. O Auditor escolhe o WISE, confere contadores (S2, S5, S6 produção; S3 refugo) com multiplicador e os sensores (S1, S4, S7, S8), e informa a produção até então.
4. O Auditor confirma. O sistema valida WISE conectado e livre, cria o acompanhamento e a sessão (`POST /api/coleta-iot/iniciar`).
5. O sistema **zera os contadores do WISE** pela interface HTTP do aparelho e confere se caíram.
6. Em até um segundo o motor de coleta assume a medição e passa a processar as mensagens daquele WISE (UC12); a primeira mensagem é só a referência dos contadores.

**Fluxos alternativos e exceções**
- **A1 — Mais de um WISE.** Com `QuantidadeWise` de 2 a 4, há uma aba por WISE; só inicia com todos escolhidos, conectados e livres.
- **A2 — Não conseguiu zerar.** A medição começa mesmo assim e a tela avisa em amarelo; a produção é sempre diferença entre mensagens.
- **E1 — WISE desconectado ou em uso.** O sistema não inicia e diz qual é a situação do aparelho.

### UC12 — Coletar produção e paradas

| | |
|---|---|
| **Atores** | WISE-4051 (principal); Relógio |
| **Objetivo** | Transformar o que o WISE publica em produção, paradas, motivos e períodos sem comunicação, sem operador |
| **Pré-condições** | Coleta em andamento (UC11) |
| **Pós-condições** | `Producao` a cada 5 min; `Parada` com início, fim e primeira causa; `PeriodoSemComunicacao` quando o aparelho silencia |
| **Requisitos** | RF18 a RF24 · RN09 a RN13, RN15 |

**Fluxo principal**
1. O WISE publica uma mensagem com contadores e estados das oito entradas.
2. O broker embutido recebe; o serviço identifica o WISE pelo IP e a coleta em andamento, e põe a amostra na **fila da máquina**.
3. O motor (`EstadoMaquinaIot`) calcula o incremento de cada contador marcado × multiplicador e soma produção e refugo.
4. Se a soma dos contadores de produção não anda há **Z** segundos, o motor abre uma parada com início no **último incremento** e a classifica pelas regras da máquina.
5. Quando uma amostra mostra produção de novo, o motor encerra a parada.
6. A cada 5 min, nos múltiplos do relógio, o sistema grava a produção acumulada como leitura de contador.

**Fluxos alternativos e exceções**
- **A1 — Parada sem causa.** Nenhuma regra bate: a parada fica "sem classificação" (conta como Interna) e é reavaliada a cada amostra e a cada segundo; quando uma regra bater, ganha o motivo e **não troca mais** até a máquina voltar a produzir.
- **A2 — Sem comunicação.** 90 s sem mensagem: a máquina fica sem comunicação desde a **última mensagem**, a parada em curso é fechada nesse instante e abre-se um período sem comunicação. Na volta, a diferença dos contadores é gravada como produção sem comunicação.
- **A3 — Virada do dia.** Estende para UC15.
- **A4 — Regras ou Z alterados.** Valem na hora: a parada em curso sem motivo é classificada de novo; a já classificada mantém a primeira causa.
- **E1 — Contador voltou.** Estouro ou reinício do WISE: descarta-se um intervalo e o novo valor vira a referência (`ContadorReiniciado`).
- **E2 — Mensagem fora de ordem ou de WISE que não é desta medição.** Ignorada.
- **E3 — Backend reiniciado.** A coleta é retomada sozinha com os últimos contadores; o tempo fora do ar vira período sem comunicação.

### UC14 — Classificar parada

| | |
|---|---|
| **Ator** | Auditor |
| **Objetivo** | Dar o motivo certo a uma parada que a coleta não soube explicar, ou corrigir um motivo |
| **Pré-condições** | Parada de coleta automática registrada |
| **Pós-condições** | `Parada.MotivoId` atualizado e uma linha em `HistoricoClassificacaoParada` (motivo anterior, novo, quem, quando); o OEE da sessão reflete o tipo do novo motivo |
| **Requisitos** | RF21 · RN06, RN10 |

**Fluxo principal**
1. O Auditor abre **Paradas sem classificação** no Overview (ou a linha do tempo no detalhe da máquina).
2. O sistema lista as paradas sem motivo, com filtros por máquina, linha e período.
3. O Auditor escolhe a parada e o motivo. O sistema grava (`PUT /api/coleta-iot/paradas/{id}/motivo`) e registra o histórico.

**Fluxos alternativos**
- **A1 — Reclassificar.** Uma parada já classificada (pela regra ou por alguém) pode ter o motivo trocado; a classificação manual não é desfeita pelo sensor.
- **A2 — Ver o histórico.** O sistema mostra quem classificou, quando, e de qual motivo para qual.

### UC19 — Gerar relatório

| | |
|---|---|
| **Atores** | Cliente (ou níveis acima); Outlook |
| **Objetivo** | Entregar ao cliente o resultado de uma linha num dia, em PDF |
| **Pré-condições** | Linha e dia escolhidos; ao menos uma máquina com **medição finalizada** no dia |
| **Pós-condições** | PDF gravado no computador, ou e-mail aberto com o PDF anexado |
| **Requisitos** | RF32, RF33, RF34 · RN17, RN18 |

**Fluxo principal**
1. O usuário abre **Relatórios**; o dia vem do filtro de data do topo.
2. O sistema monta a folha A4 na tela com as máquinas que têm medição finalizada e avisa quais ainda estão medindo.
3. O usuário preenche Produto e Responsável do Cliente, escolhe as **Máquinas** e os blocos de **Conteúdo**.
4. O usuário clica em **Exportar PDF**. No aplicativo, a própria tela é impressa em PDF direto no arquivo escolhido; no navegador, o servidor abre a mesma tela num navegador sem janela e devolve o PDF.

**Fluxos alternativos e exceções**
- **A1 — Enviar por e-mail.** O aplicativo grava o PDF e abre o Outlook com o arquivo anexado, destinatário, assunto e mensagem.
- **A2 — Folha timbrada.** Se cadastrada (UC27), sai de fundo em todas as páginas, com as margens configuradas.
- **E1 — Nenhuma medição finalizada.** Não há o que exportar; a tela informa.

### UC30 — Atualizar o sistema

| | |
|---|---|
| **Atores** | Administrador; GitHub Releases |
| **Objetivo** | Pôr a última versão publicada neste computador sem perder dados |
| **Pré-condições** | Computador com internet; versão publicada mais nova que a deste computador |
| **Pós-condições** | Programa na versão nova; `.env`, `servidor.txt`, banco e fotos intactos; versão anterior guardada em `versao-anterior\` |
| **Requisitos** | RF42 · RNF14 |

**Fluxo principal**
1. O backend consulta a última release (cache de 3 h). Havendo versão mais nova, a barra do topo mostra **Atualizar**.
2. O Administrador abre o aviso: notas da versão e, no servidor, quantas máquinas estão medindo.
3. O Administrador confirma. O **aplicativo deste computador** baixa o pacote, fecha, troca os arquivos e reabre.
4. No servidor, as coletas IoT são retomadas; os segundos fora do ar entram como sem comunicação.

**Fluxos alternativos e exceções**
- **A1 — Sem internet.** O sistema simplesmente não avisa.
- **E1 — A troca falhou.** O script volta a versão anterior e avisa na próxima abertura (`atualizacao.log`).

## 14.6 Requisitos funcionais

Situação: ✅ entregue · 🚧 planejado.

| RF | Requisito | UC | Situação |
|---|---|---|---|
| **Acesso** | | | |
| RF01 | Ativar a instalação por chave amarrada ao MAC, validada sem internet; sem ativação, toda a API responde 403 | UC01 | ✅ |
| RF02 | Autenticar por login e senha e aplicar o nível (Cliente, Auditor, Administrador, Desenvolvedor) no backend | UC02 | ✅ |
| RF03 | Trocar a senha com o código de recuperação do dia | UC03 | ✅ |
| RF04 | Manter cliente, linha e dia escolhidos como recorte global das telas, com marca nos dias que tiveram sessão | UC04 | ✅ |
| **Medição Manual** | | | |
| RF05 | Configurar e iniciar a medição: velocidades, produção até então, campos extras, previsão de término | UC05 | ✅ |
| RF06 | Registrar leituras de produção, refugo e campos extras | UC06 | ✅ |
| RF07 | Registrar paradas com motivo interno ou externo, com cadastro de motivo na hora | UC07 | ✅ |
| RF08 | Registrar pausa planejada com motivo da lista da instalação | UC08 | ✅ |
| RF09 | Guardar foto da parada (câmera ou arquivo), organizada por cliente, linha e máquina | UC07 | ✅ |
| RF10 | Avisar 5 min antes da previsão de término, em qualquer tela, com estender ou finalizar | UC09 | ✅ |
| RF11 | Exigir a leitura final ao finalizar | UC09 | ✅ |
| RF12 | Reconstruir a medição em andamento ao reabrir a tela, inclusive o tempo da parada atual | UC05 | ✅ |
| RF13 | Prender a medição em andamento ao computador que a iniciou; o servidor opera qualquer uma | UC05–UC09 | ✅ |
| RF14 | Guardar na estação as gravações que falharem por rede e reenviar na ordem | UC10 | ✅ |
| **Semi Automático (IoT)** | | | |
| RF15 | Cadastrar WISE por IP, com ping antes de adicionar | UC25 | ✅ |
| RF16 | Iniciar a coleta escolhendo WISE conectado e livre, entradas e multiplicadores, abrindo como na última medição da máquina | UC11 | ✅ |
| RF17 | Zerar os contadores do WISE ao iniciar e conferir | UC11 | ✅ |
| RF18 | Apurar produção e refugo pela diferença dos contadores e gravar a cada 5 min | UC12 | ✅ |
| RF19 | Detectar parada quando a produção não anda por Z segundos | UC12 | ✅ |
| RF20 | Classificar a parada pelas regras da máquina (sensores e tempo), por prioridade | UC12, UC23 | ✅ |
| RF21 | Classificar ou reclassificar à mão, com histórico | UC14 | ✅ |
| RF22 | Registrar períodos sem comunicação e a produção feita neles | UC12 | ✅ |
| RF23 | Virar o dia à meia-noite sem interromper a coleta | UC15 | ✅ |
| RF24 | Retomar as coletas em andamento quando o backend sobe | UC12 | ✅ |
| RF25 | Medir uma máquina com 1 a 4 WISE, somando contadores e com regras por WISE | UC11, UC12 | ✅ |
| RF26 | Diagnosticar o WISE: valores ao vivo das entradas, ping e qualidade do sinal | UC25 | ✅ |
| **Monitoramento e relatórios** | | | |
| RF27 | Overview ao vivo com situação, números da sessão, indicadores da máquina crítica, motivos, produção por hora e V-Graph | UC16 | ✅ |
| RF28 | Painel de fábrica sem login, só leitura e só de hoje | UC20 | ✅ |
| RF29 | Dashboard com visão Máquinas e visão Linha | UC17 | ✅ |
| RF30 | Detalhe da máquina com métricas, gráficos, linha do tempo e fotos | UC18 | ✅ |
| RF31 | Calcular OEE, Disponibilidade, Performance, Qualidade, MTTR e MTBF num lugar só | UC16–UC20 | ✅ |
| RF32 | Gerar o relatório em PDF de uma linha num dia, com escolha de máquinas e blocos | UC19 | ✅ |
| RF33 | Enviar o relatório por e-mail com o PDF anexado | UC19 | ✅ |
| RF34 | Aplicar folha timbrada e margens ao relatório | UC27 | ✅ |
| **Configuração** | | | |
| RF35 | Manter clientes, linhas, máquinas do catálogo, máquinas da linha e a ordem delas | UC21, UC22, UC24 | ✅ |
| RF36 | Manter campos extras e motivos de parada por máquina | UC22 | ✅ |
| RF37 | Manter a lista de motivos de paradas planejadas da instalação | UC26 | ✅ |
| RF38 | Manter textos das entradas, Z e regras de classificação, no catálogo e por máquina da linha | UC23 | ✅ |
| RF39 | Manter usuários (Desenvolvedor) e a própria conta (Administrador) | UC31, UC32 | ✅ |
| RF40 | Exportar e importar dados por categoria, com prévia e sem duplicar | UC28 | ✅ |
| RF41 | Definir este computador como servidor ou estação, testar a conexão e liberar o firewall | UC29 | ✅ |
| RF42 | Avisar de versão nova e atualizar o computador em uso, com volta automática se falhar | UC30 | ✅ |
| **Suporte** | | | |
| RF43 | Mostrar os logs do backend e a situação do broker e das coletas | UC34 | ✅ |
| RF44 | Gerar chave de licença, senha do Desenvolvedor e código de recuperação de um MAC; manter o caderninho de instalações | UC33 | ✅ |
| RF45 | Simular WISE dentro do backend, com comandos por máquina | UC35 | ✅ |
| **Planejado** | | | |
| RF46 | Coletar do PLC por S7 (Modo Automático): serviço contínuo, classificação de estado, configuração e telas | UC36 | 🚧 leitura pronta |
| RF47 | Relatório por período e por planta | UC19 | 🚧 se o cliente pedir |

## 14.7 Regras de negócio

| RN | Regra | Onde está |
|---|---|---|
| **Produção e OEE** | | |
| RN01 | `Producao` é **leitura de contador**. Produção do turno = última leitura − primeira (menos as marcadas sem comunicação). Nunca se soma `Quantidade` | `OeeService`, [6](06-calculo-de-oee.md) |
| RN02 | Tempo total = rodando + interna + externa + programadas + sem comunicação. Disponível = total − sem comunicação − programadas. **Rodando = disponível − internas − externas** | `OeeService`, [ADR 0011](adr/0011-fatias-de-tempo-oee.md) |
| RN03 | Disponibilidade = rodando ÷ disponível. Performance = produção real ÷ (rodando × velocidade nominal), limitada a 100 %. Qualidade = (produção real − refugo real) ÷ produção real. OEE = produto dos três | `OeeService` |
| RN04 | OEE e Performance são **indisponíveis ("—")**, nunca 0 %, quando a máquina não mede produção, não houve sessão ou a sessão ainda não tem a segunda leitura | `OeeService` |
| RN05 | "Falha" é parada interna: MTTR = tempo parado interno ÷ nº de paradas internas; MTBF = tempo rodando ÷ nº de paradas internas | `ParadaService`, `SessaoDetalheService` |
| RN06 | Parada sem motivo conta como **Interna** | `Parada.TipoEfetivo()` |
| RN18 | Os indicadores da linha são os da **máquina crítica** com OEE calculável (a de pior OEE se houver mais de uma; sem crítica com sessão, a de pior OEE entre as que medem produção). Refugo, tempo parado e nº de paradas são somados de todas | `DashboardService` |
| **Sessão e medição** | | |
| RN07 | Uma sessão em andamento por máquina da linha; uma parada aberta por sessão | `SessaoService`, `ParadaRegistroService` |
| RN08 | A medição em andamento só é operada do computador em que foi iniciada; o servidor (e o `localhost` dele) opera qualquer uma; sessão sem computador gravado é livre | `GuardaDeMedicao` |
| RN16 | Velocidade nominal, sobre velocidade e Z são **copiados** para a sessão/acompanhamento no início. Exceção: regras e Z do IoT valem na hora para a coleta em andamento | `SessaoService`, `ColetaIotService.RecarregarConfiguracoesAsync` |
| RN23 | Nome de motivo de parada com até 28 caracteres; motivos planejados são uma lista única da instalação | `MaquinaService`, `ConfiguracaoService` |
| RN24 | Só finaliza uma medição (Manual ou IoT) quem a iniciou, um Administrador ou um Desenvolvedor | `SessaoController`, `AcompanhamentoService.FinalizarAsync` |
| RN25 | Finalizar a medição Manual exige a leitura final | `SessaoService.FinalizarComLeituraAsync` |
| RN17 | O relatório só inclui medições **finalizadas** | `pages/relatorios` |
| **Coleta IoT** | | |
| RN09 | Parada = soma dos contadores de produção sem incremento há Z segundos (padrão 60). O **início é o instante do último incremento**. Só amostra confirma parada | `EstadoMaquinaIot` |
| RN10 | Uma parada é um registro só com a **primeira causa**: sem motivo, é reavaliada; classificada, não troca até a máquina voltar a produzir. As regras são avaliadas por prioridade e a primeira com todas as condições verdadeiras decide | `EstadoMaquinaIot`, `MotorRegras` |
| RN11 | 90 s sem mensagem = sem comunicação, contada desde a última mensagem; o tempo fica **fora do OEE**; a produção da volta aparece em cinza e não entra em Performance nem Qualidade | `EstadoMaquinaIot`, [ADR 0005](adr/0005-sem-comunicacao-fora-do-oee.md) |
| RN12 | À meia-noite de `America/Sao_Paulo` a sessão fecha (`ViradaDoDia`) e outra abre de onde o contador parou, herdando o computador | `CalendarioColeta`, `RegistradorColeta.VirarDiaAsync` |
| RN13 | A produção é gravada a cada 5 min, alinhada ao relógio, como valor de contador | `RegistradorColeta.ConsolidarProducaoAsync` |
| RN14 | Cada WISE participa de **uma medição só**; só inicia conectado e livre; WISE em uso não é removido nem muda de IP | `AcompanhamentoService`, `WiseService` |
| RN15 | Com vários WISE: produção = soma dos contadores marcados em todos; regras por WISE, prioridade entre todos; um WISE calado deixa a máquina sem comunicação e ela só volta quando todos falam | `EstadoMaquinaIot` |
| RN28 | No Modo Automático a Qualidade será indisponível (as máquinas não contam refugo): OEE de dois fatores | [10.2](10-roadmap-e-decisoes-em-aberto.md) |
| **Acesso e instalação** | | |
| RN19 | Sem licença ativa nada funciona, nem o login. A chave vale para qualquer placa física do computador; adaptadores virtuais são ignorados | `LicencaMiddleware`, `MacAddress` |
| RN20 | O nível Desenvolvedor é reservado: o Administrador não o vê, edita nem atribui. A senha dele é derivada do segredo da licença e do MAC, nunca gravada | `ConfiguracaoService`, [ADR 0009](adr/0009-senha-desenvolvedor-derivada.md) |
| RN21 | O código de recuperação deriva de segredo + MAC + login + data; vale hoje e até a virada de amanhã; não serve para o Desenvolvedor | `LicencaService.GerarCodigoRecuperacao` |
| RN22 | Fila da estação: só falha de rede entra; cada item leva o próprio horário; envio na ordem, parando na primeira recusa | `services/fila.ts` |
| RN26 | Toda data é gravada em UTC; o "dia" da fábrica é calculado em `America/Sao_Paulo` | `SmartLineDbContext`, `CalendarioColeta` |
| RN27 | O painel de fábrica é anônimo, só leitura, sem parâmetros (sempre hoje) e sem dado de cadastro | `PainelController` |

## 14.8 Requisitos não funcionais

| RNF | Categoria | Requisito | Como se verifica |
|---|---|---|---|
| RNF01 | Disponibilidade | Funcionar **sem internet**: tudo roda num computador da planta e a licença valida offline | Instalação num PC sem rede externa |
| RNF02 | Implantação | Um único `.exe` para servidor e estação, sem servidor de banco (SQLite em arquivo) | [8](08-build-publicacao-e-instalacao.md), ADR 0001 e 0002 |
| RNF03 | Confiabilidade | Não perder medição: estado reconstruído do banco, coleta retomada após reinício, produção pendente gravada no desligamento | `RetomadaColetaServiceTests`, `ConsolidacaoEViradaTests` |
| RNF04 | Confiabilidade | Estação segue medindo sem servidor: fila local, pulso a cada 10 s, tempo limite de 15 s por chamada | Teste de campo com cabo solto; [4.6-A](04-frontend.md) |
| RNF05 | Desempenho | Telas ao vivo atualizam sozinhas: Overview e painel a cada 30 s; Dashboard logo após cada gravação de produção | Observação em bancada |
| RNF06 | Desempenho | Coleta com várias máquinas em paralelo, uma fila por máquina; verificação a cada 1 s; gravação a cada 5 min | `ColetaIotServiceTests`, `ColetaIotRelogioTests` |
| RNF07 | Segurança | JWT HS256 com validade de 8 h; senhas em BCrypt; autorização por política **no backend**; licença por HMAC-SHA256 do MAC | `PerfilDesenvolvedorTests`, `SenhaDesenvolvedorTests`, [3.4](03-api-e-seguranca.md) |
| RNF08 | Segurança (limite assumido) | Rede industrial fechada: HTTP sem TLS, broker MQTT sem autenticação, sem bloqueio por tentativas. Exposição fora da LAN exige proxy com TLS | Decisão registrada em [3.4](03-api-e-seguranca.md) |
| RNF09 | Testabilidade | Toda regra de negócio testável **sem hardware**: motor de coleta puro, relógio injetável, broker em memória, simuladores de WISE e de PLC | `dotnet test` — mais de 480 casos |
| RNF10 | Manutenibilidade | Dependências num sentido só (Core não conhece ninguém); um cálculo de OEE; decisões em ADR; migrations aplicadas na subida | [1.5](01-visao-geral-e-arquitetura.md), [15.2](15-modelagem-uml.md) |
| RNF11 | Usabilidade | Telas sem jargão técnico; o F5 mantém o que estava aberto; tema claro e escuro; "—" em vez de 0 % enganoso | [4.4](04-frontend.md) |
| RNF12 | Portabilidade | Aplicativo para Windows (WinForms + WebView2); telas também por navegador da rede; backend, frontend e testes rodam em qualquer sistema | [7](07-ambiente-de-desenvolvimento.md) |
| RNF13 | Compatibilidade de dados | Enums gravados como inteiro, valores novos sempre no fim; ids determinísticos para o que o sistema cria sozinho | `RegrasPadraoServiceTests`, `ExportImportRegrasTests` |
| RNF14 | Implantação | Atualização que não toca em `.env`, `servidor.txt`, banco nem fotos, e volta sozinha à versão anterior se falhar | Checklist de release em [9](09-operacao-e-manutencao.md) |
| RNF15 | Observabilidade | Diagnóstico dentro do sistema, sem terminal: últimas 2.000 linhas de log, situação do broker e de cada coleta | Desenvolvedor → Logs / Coleta |
| RNF16 | Integridade | Todo instante em UTC ponta a ponta (banco, API, tela); cada gravação leva o próprio horário | `SessaoHoraInformadaTests`, `CalendarioColetaTests` |
| RNF17 | Privacidade | O acesso anônimo não alcança histórico, cadastro nem escrita; o caderninho de instalações guarda só o MAC | `PainelServiceTests`, `InstalacoesRegistradasServiceTests` |

## 14.9 Rastreabilidade

Do caso de uso ao código e ao teste. Caminhos do backend relativos a `backend/`, do frontend a `frontend/src/`. Testes em `SmartLine.Tests/`.

| UC | RF | Backend | Frontend | Testes |
|---|---|---|---|---|
| UC01 | RF01 | `LicencaController`, `LicencaService`, `LicencaMiddleware`, `Core/Licenciamento/MacAddress` | `pages/ativacao` | — |
| UC02, UC03 | RF02, RF03 | `AuthController`, `AuthService`, `Autorizacao/Politicas` | `pages/login`, `contexts/AuthContext` | `Infra/SenhaDesenvolvedorTests`, `Infra/PerfilDesenvolvedorTests` |
| UC05–UC09 | RF05–RF13 | `SessaoController`, `ProducaoController`, `ParadaController`, `LeituraExtraController`; `SessaoService`, `ParadaRegistroService`, `GuardaDeMedicao` | `pages/medicao` (`TelaMedicao`, `MedicoesEmAndamento`), `modals/MotivoParadaModal`, `PausarMedicaoModal`, `LeituraFinalModal`, `components/SessaoGlobal/Watcher` | `Infra/GuardaDeMedicaoTests`, `Infra/SessaoHoraInformadaTests`, `Infra/MotivosPlanejadosTests`, `ParadaServiceTests` |
| UC10 | RF14 | — (o servidor só recebe) | `services/fila.ts`, `services/conexaoServidor.ts`, `components/layout/StatusServidor` | — (frontend sem testes automatizados) |
| UC11, UC13 | RF16, RF17, RF25 | `ColetaIotController`, `AcompanhamentoService`, `Iot/Rede/ZeradorContadoresWise` | `pages/medicao/ConfigurarSemiAuto`, `components/iot` | `Infra/AcompanhamentoServiceTests`, `Iot/ZeradorContadoresWiseTests`, `Infra/LocalizadorColetaIotTests` |
| UC12, UC15 | RF18–RF24 | `Iot/Broker/BrokerMqttService`, `Iot/Wise/ParserWise`, `Iot/Coleta/ColetaIotService`, `Core/Iot/EstadoMaquinaIot`, `Core/Iot/MotorRegras`, `Infrastructure/Coleta/RegistradorColeta`, `RetomadaColetaService` | — | `Iot/EstadoMaquinaIot*Tests`, `Iot/MotorRegrasTests`, `Iot/ParserWiseTests`, `Iot/BrokerMqttServiceTests`, `Iot/ColetaIot*Tests`, `Infra/RegistradorColetaTests`, `Infra/ConsolidacaoEViradaTests`, `Infra/SemComunicacaoTests`, `Infra/RetomadaColetaServiceTests` |
| UC14 | RF21 | `ParadaColetaController`, `ClassificacaoParadaService` | `modals/ParadasSemMotivoModal`, `EditarMotivoParadaModal`, `HistoricoParadaModal` | `Infra/ClassificacaoParadaServiceTests` |
| UC16–UC18, UC20 | RF27–RF31 | `ClienteController`, `DashboardController`, `SessaoDetalheController`, `PainelController`; `DashboardService`, `SessaoDetalheService`, `PainelService`, `Core/Services/OeeService` | `pages/overview`, `pages/dashboard`, `pages/painel`, `modals/MaquinaDetalheModal` | `OeeServiceTests`, `Infra/DashboardColetaTests`, `Infra/SessaoDetalheColetaTests`, `Infra/MaquinaLinhaEOverviewTests`, `Infra/PainelServiceTests`, `Infra/GraficosParadasTests` |
| UC19, UC27 | RF32–RF34 | `RelatorioController`, `Infrastructure/Relatorios`, `ModeloRelatorioController`; `Desktop/Form1` (PDF), `Desktop/EmailMapi` | `pages/relatorios`, `modals/EnviarRelatorioEmailModal` | — |
| UC21–UC24, UC26 | RF35–RF38 | `ConfiguracaoController`, `LinhaMaquinaController`, `MaquinaController`, `EntradasWiseController`, `RegrasClassificacaoController` | `pages/configuracao`, `components/iot/EditorRegras` | `Infra/RegrasClassificacaoServiceTests`, `Infra/RegrasPadraoServiceTests`, `Infra/EntradasWiseServiceTests`, `Infra/MotivosPlanejadosTests` |
| UC25 | RF15, RF26 | `DispositivoIotController`, `WiseService`, `Iot/Rede/TestePing`, `Iot/Rede/LeitorSinalWise`, `Iot/Coleta/EntradasAoVivo` | `pages/configuracao` | `Infra/WiseServiceTests`, `Iot/TestePingTests`, `Iot/ValidarEntradasTests`, `Iot/LeitorSinalWiseTests`, `Iot/ListaWiseTests` |
| UC28 | RF40 | `ExportImportController`, `ExportImportService` | `pages/configuracao` | `Infra/ExportImportRegrasTests` |
| UC29, UC30 | RF41, RF42 | `AtualizacaoController`, `Infrastructure/Atualizacao`; `Desktop/Form1` (servidor, firewall, atualizar) | `pages/configuracao`, `modals/AtualizacaoModal`, `utils/desktop.ts` | — |
| UC31, UC32 | RF39 | `ConfiguracaoController`, `ConfiguracaoService`, `UsuariosPadraoService` | `pages/configuracao` | `Infra/UsuarioClienteObrigatorioTests`, `Infra/UsuariosPadraoServiceTests`, `Infra/PerfilDesenvolvedorTests` |
| UC33–UC35 | RF43–RF45 | `DesenvolvedorController`, `LicencaDesenvolvedorController`, `InstalacoesRegistradasService`, `Iot/Diagnostico/LogEmMemoria`, `Iot/Simulacao` | `pages/desenvolvedor` | `Iot/AreaDesenvolvedorTests`, `Iot/SimuladorWiseTests`, `Iot/ParadasAleatoriasTests`, `Infra/InstalacoesRegistradasServiceTests`, `Iot/DiagnosticoColetaIotTests` |
| UC36 | RF46 | `Core/Plc`, `SmartLine.Plc` (parser, `S7DataSource`, simuladores) | — | `Plc/WsDataBlockParserTests`, `Plc/SimuladorContinuoTests`, `Plc/SimuladorRoteiroTests` |

**Lacunas que a matriz mostra**: ativação de licença, relatório em PDF, atualização e todo o frontend (inclusive a fila da estação) não têm teste automatizado; hoje são conferidos à mão no checklist de release ([9](09-operacao-e-manutencao.md)).

## 14.10 Como manter este guia

- **Funcionalidade nova**: um `UC` novo (se é um objetivo novo de um ator) ou um `RF` novo ligado a um `UC` existente; linha na matriz de 14.9; o detalhe da tela continua indo para o [catálogo](13-catalogo-de-funcionalidades.md).
- **Regra de negócio nova ou alterada**: linha em 14.7, junto do teste que a cobre.
- **Nível de acesso mudou**: coluna "Nível mínimo" de 14.4 e a tabela de [3.3](03-api-e-seguranca.md).
- **Entrou o Modo Automático**: UC36 e RF46 passam a ✅, ganham especificação em 14.5 e o PLC entra no diagrama de Medição.
- Número aposentado não volta: marque como "removido em dd/mm/aaaa" em vez de apagar a linha.
