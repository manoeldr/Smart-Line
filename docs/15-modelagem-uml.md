# 15. Modelagem UML

> Parte da [documentação do Smart Line Scan](README.md). Estado em 27/11/2026 (versão 1.2.3). Este guia é a visão de **projeto de software**: como o sistema é dividido (pacotes, componentes, implantação), o que ele guarda (classes) e como se comporta (estados, sequências, atividades), fechando com a estratégia de testes. Os requisitos e casos de uso que estes modelos atendem estão em [14. Requisitos e casos de uso](14-requisitos-e-casos-de-uso.md) — os `UC`, `RF` e `RN` citados aqui são de lá.

## 15.1 Mapa dos diagramas

Os diagramas são Mermaid, conferidos contra o código da versão acima. Os que já existiam em outros guias não são repetidos.

| Visão | Diagrama | Onde |
|---|---|---|
| Requisitos | Casos de uso (5 diagramas) e hierarquia de atores | [14.2 e 14.3](14-requisitos-e-casos-de-uso.md) |
| Contexto | Sistema, pessoas e sistemas externos | [1.3](01-visao-geral-e-arquitetura.md#13-diagrama-de-contexto) |
| Estrutura | Pacotes (projetos e dependências) | 15.2 |
| Estrutura | Componentes | 15.3 |
| Estrutura | Contêineres de um servidor | [1.4](01-visao-geral-e-arquitetura.md#14-diagrama-de-contêineres-um-pc-servidor) |
| Estrutura | Classes: cadastro, medição, motor de coleta, eventos, serviço de coleta, OEE | 15.4 |
| Dados | Entidade-relacionamento | [2.2](02-modelo-de-dominio-e-dados.md#22-diagrama) |
| Comportamento | Estados: sessão, medição Manual, máquina na coleta IoT, parada, computador na rede | 15.5 |
| Comportamento | Sequência: medição Manual e coleta IoT (visão geral) | [1.6](01-visao-geral-e-arquitetura.md#16-fluxos-principais) |
| Comportamento | Sequência: ativação e login, iniciar coleta, parada e sem comunicação, fila da estação, relatório, atualização | 15.6 |
| Comportamento | Atividades: processar uma amostra, virar o dia, calcular o OEE | 15.7 |
| Físico | Implantação | 15.8 |
| Qualidade | Estratégia de testes | 15.9 |

## 15.2 Diagrama de pacotes

Um pacote por projeto da solução (`backend/SmartLine.slnx`) mais o frontend. A seta é "depende de".

```mermaid
flowchart TB
    subgraph APRES["Apresentação"]
        FRONT["frontend<br/>React + TypeScript"]
        DESK["SmartLine.Desktop<br/>WinForms + WebView2"]
    end
    subgraph SERV["Serviço"]
        API["SmartLine.API<br/>controllers, políticas, middleware"]
    end
    subgraph ADAPT["Adaptadores"]
        INFRA["SmartLine.Infrastructure<br/>EF Core, serviços, relatório"]
        IOT["SmartLine.Iot<br/>broker MQTT, coleta, simulador"]
        PLC["SmartLine.Plc<br/>parser do DB, S7, simuladores"]
    end
    subgraph NUCLEO["Núcleo"]
        CORE["SmartLine.Core<br/>entidades, interfaces, OeeService,<br/>motor de coleta, eventos"]
    end
    subgraph FERR["Ferramentas"]
        TESTS["SmartLine.Tests"]
        SIMW["SmartLine.SimuladorWise"]
        LIC["SmartLine.LicenseGenerator"]
        SEED["Seed"]
        LEG["ImportLegacy"]
    end
    FRONT -. "HTTP /api" .-> API
    DESK -. "sobe o processo · HTTP" .-> API
    FRONT -. "ponte WebView2" .-> DESK
    API --> INFRA
    API --> IOT
    API --> CORE
    INFRA --> CORE
    IOT --> CORE
    PLC --> CORE
    TESTS --> API
    TESTS --> INFRA
    TESTS --> IOT
    TESTS --> PLC
    SIMW --> IOT
    LIC --> INFRA
    SEED --> INFRA
    LEG --> INFRA
```

**Regra de dependência** (RNF10): o Núcleo não conhece ninguém; os Adaptadores conhecem só o Núcleo; a API junta tudo. É o que permite testar OEE e coleta sem banco, sem broker e sem hardware. O `SmartLine.Plc` ainda não é referenciado pela API: entra quando o serviço de coleta do Modo Automático existir (UC36).

## 15.3 Diagrama de componentes

Os componentes em execução num servidor e as interfaces por onde conversam. Componentes tracejados são planejados.

```mermaid
flowchart LR
    subgraph CLI["Cliente (aplicativo ou navegador)"]
        SPA["SPA React<br/>páginas, modais, serviços HTTP"]
        FILA["Fila de gravações<br/>localStorage + IndexedDB"]
        PONTE["Ponte desktop<br/>Form1 ⇄ window.smartlineDesktop"]
    end
    subgraph BACK["SmartLine.API (um processo)"]
        MW["LicencaMiddleware<br/>JWT + políticas"]
        CTRL["Controllers REST"]
        subgraph APL["Serviços de aplicação"]
            SMED["Medição<br/>Sessao, Producao, Parada,<br/>GuardaDeMedicao"]
            SCOL["Coleta<br/>Acompanhamento, RegistradorColeta,<br/>Retomada, Classificação"]
            SCON["Consulta<br/>Dashboard, SessaoDetalhe,<br/>Painel, Cliente"]
            SCFG["Cadastro<br/>Configuracao, Maquina, Wise,<br/>Regras, ExportImport"]
            SLIC["Acesso<br/>Auth, Licenca, Instalacoes"]
        end
        OEE["OeeService<br/>(cálculo único)"]
        MOTOR["Motor de coleta<br/>EstadoMaquinaIot + MotorRegras"]
        COLETA["ColetaIotService<br/>uma fila por máquina"]
        BROKER["BrokerMqttService"]
        REDE["Rede do WISE<br/>ping, zerar, sinal"]
        PDF["RelatorioPdfService"]
        ATU["AtualizacaoService"]
        COLPLC["Coleta do PLC"]:::planejado
    end
    DB[("smartline.db<br/>SQLite")]
    ARQ[/"ImagesStopReason<br/>folha timbrada"/]
    WISE{{"WISE-4051"}}
    PLCX{{"PLC"}}:::planejado
    GH{{"GitHub Releases"}}
    NAV{{"Edge/Chrome<br/>sem janela"}}

    SPA -- "REST + JWT" --> MW --> CTRL
    SPA --- FILA
    SPA -- "postMessage" --> PONTE
    CTRL --> SMED & SCOL & SCON & SCFG & SLIC
    CTRL --> PDF & ATU
    SCON --> OEE
    SMED & SCOL & SCON & SCFG & SLIC --> DB
    SMED --> ARQ
    WISE -- "MQTT 1883" --> BROKER --> COLETA
    COLETA --> MOTOR
    COLETA -- "IRegistradorColeta" --> SCOL
    REDE -- "HTTP 80" --> WISE
    CTRL --> REDE
    PDF --> NAV
    ATU -- "HTTPS" --> GH
    PLCX -. "S7 102" .-> COLPLC
    COLPLC -. "IRegistradorColeta" .-> SCOL
    classDef planejado stroke-dasharray: 5 5
```

O ponto de extensão é `IRegistradorColeta`: quem entende a máquina (o motor IoT hoje, o do PLC amanhã) emite `EventoColeta`; quem grava produção, paradas, virada do dia e sem comunicação é um só ([ADR 0006](adr/0006-eventos-de-coleta-comuns.md)).

## 15.4 Diagramas de classes

Só os atributos que carregam regra; a lista completa de colunas está em [2.3](02-modelo-de-dominio-e-dados.md). Toda entidade tem `Id: Guid`.

### Cadastro

```mermaid
classDiagram
    direction LR
    class Cliente {
        +string Nome
        +string? Estado
        +bool Ativo
    }
    class Linha {
        +string Nome
        +bool Ativo
    }
    class Maquina {
        +string Nome
        +string? Descricao  «sigla»
        +int QuantidadeWise  «1..4»
    }
    class MaquinaLinha {
        +TipoColeta TipoColeta
        +decimal VelocidadeNominal
        +decimal SobreVelocidade
        +bool Critica
        +bool MedeProducao
        +int TempoDeteccaoParadaSegundos  «Z»
        +int Ordem
    }
    class MotivoParada {
        +string Nome  «até 28»
        +TipoParada Tipo
        +Guid? MaquinaId  «nulo = planejado da instalação»
    }
    class CampoMaquina {
        +string Nome
        +string? Unidade
        +int Ordem
    }
    class TextoEntradaWise {
        +CanalWise Canal
        +string Nome
        +string? TextoAtivo
        +string? TextoNormal
    }
    class ConjuntoRegras {
        +Guid? MaquinaId  «padrão»
        +Guid? MaquinaLinhaId  «personalizado»
    }
    class RegraClassificacao {
        +int Prioridade
        +int NumeroWise
        +bool Ativa
    }
    class CondicaoRegra {
        +TipoCondicao Tipo
        +CanalWise? Canal
        +int? TempoMinimoSegundos
    }
    class Usuario {
        +string Login
        +string SenhaHash
        +NivelUsuario Nivel
        +Guid? ClienteId
    }
    class Wise {
        +string EnderecoIp
        +string? Nome
    }
    class Licenca {
        +string Chave
        +string MacAddress
        +DateTime AtivadaEm
    }
    class TipoColeta {
        <<enumeration>>
        Manual
        SemiAutomatico
        Automatico
    }
    class TipoParada {
        <<enumeration>>
        Interna
        Externa
        Planejada
    }
    class NivelUsuario {
        <<enumeration>>
        Administrador
        Auditor
        Cliente
        Desenvolvedor
    }
    class TipoCondicao {
        <<enumeration>>
        SensorEmAlarme
        SensorForaDeAlarme
        TempoParadaMinimo
    }
    Cliente "1" *-- "0..*" Linha
    Cliente "0..1" o-- "0..*" Usuario
    Linha "1" *-- "0..*" MaquinaLinha
    Maquina "1" <-- "0..*" MaquinaLinha : instancia
    Maquina "1" *-- "0..*" MotivoParada
    Maquina "1" *-- "0..*" CampoMaquina
    Maquina "1" *-- "0..8" TextoEntradaWise
    Maquina "1" -- "0..1" ConjuntoRegras : padrão
    MaquinaLinha "1" -- "0..1" ConjuntoRegras : personalizado
    ConjuntoRegras "1" *-- "0..*" RegraClassificacao
    RegraClassificacao "1" *-- "1..*" CondicaoRegra
    RegraClassificacao "0..*" --> "1" MotivoParada : atribui
    MaquinaLinha ..> TipoColeta
    MotivoParada ..> TipoParada
    Usuario ..> NivelUsuario
    CondicaoRegra ..> TipoCondicao
```

`Maquina` é o **catálogo** (o tipo de máquina, igual em qualquer cliente); `MaquinaLinha` é aquela máquina **numa linha de um cliente**, com velocidade, Z e forma de coleta próprios. As regras efetivas de uma `MaquinaLinha` são as personalizadas, se existirem; senão, as do catálogo.

### Medição

```mermaid
classDiagram
    direction LR
    class Sessao {
        +DateTime Inicio
        +DateTime? Fim
        +DateTime? PrevisaoTermino
        +StatusSessao Status
        +TipoColeta TipoColeta
        +decimal VelocidadeNominal  «cópia»
        +MotivoFechamentoSessao? MotivoFechamento
        +string? IniciadaNoComputador
    }
    class Producao {
        +DateTime Hora
        +int Quantidade  «contador»
        +int Refugo  «contador»
        +bool SemComunicacao
    }
    class Parada {
        +DateTime Inicio
        +DateTime? Fim
        +string? FotoPath
        +TipoEfetivo() TipoParada
    }
    class HistoricoClassificacaoParada {
        +Guid? MotivoAnteriorId
        +Guid? MotivoNovoId
        +Guid? UsuarioId
        +DateTime AlteradoEm
    }
    class LeituraExtra {
        +DateTime Hora
        +decimal Valor
    }
    class SessaoCampo
    class Acompanhamento {
        +DateTime IniciadoEm
        +DateTime? FinalizadoEm
        +int TempoDeteccaoParadaSegundos  «cópia de Z»
        +DateTime? UltimaMensagemWiseEm
        +EmAndamento() bool
    }
    class AcompanhamentoWise {
        +int Numero
        +string EnderecoIp
        +bool EmUso
        +DateTime? UltimaMensagemEm
    }
    class AcompanhamentoCanal {
        +int NumeroWise
        +CanalWise Canal
        +int Multiplicador
        +long? UltimoValorBruto
    }
    class PeriodoSemComunicacao {
        +DateTime Inicio
        +DateTime? Fim
        +bool ProducaoNaoRecuperada
    }
    class StatusSessao {
        <<enumeration>>
        EmAndamento
        Finalizada
    }
    class MotivoFechamentoSessao {
        <<enumeration>>
        Manual
        ViradaDoDia
    }
    MaquinaLinha "1" <-- "0..*" Sessao : mede
    Usuario "1" <-- "0..*" Sessao : inicia
    Sessao "1" *-- "1..*" Producao
    Sessao "1" *-- "0..*" Parada
    Sessao "1" *-- "0..*" SessaoCampo
    Sessao "1" *-- "0..*" LeituraExtra
    SessaoCampo "0..*" --> "1" CampoMaquina
    LeituraExtra "0..*" --> "1" CampoMaquina
    Parada "0..*" --> "0..1" MotivoParada
    Parada "0..*" --> "0..1" RegraClassificacao : classificada por
    Parada "1" *-- "0..*" HistoricoClassificacaoParada
    MaquinaLinha "1" <-- "0..*" Acompanhamento
    Acompanhamento "1" *-- "1..4" AcompanhamentoWise
    Acompanhamento "1" *-- "1..*" AcompanhamentoCanal
    Acompanhamento "0..1" o-- "1..*" Sessao : uma por dia
    MaquinaLinha "1" <-- "0..*" PeriodoSemComunicacao
    Sessao ..> StatusSessao
    Sessao ..> MotivoFechamentoSessao
```

A `Sessao` é a unidade do OEE nos três modos. No Manual ela é a medição inteira; no Semi Automático o `Acompanhamento` é a medição (contínua) e cada dia dela é uma `Sessao` — por isso o cálculo de OEE é um só. `PeriodoSemComunicacao` pertence à `MaquinaLinha`, não à sessão: um período pode atravessar a meia-noite.

### Motor de coleta

```mermaid
classDiagram
    direction LR
    class EstadoMaquinaIot {
        +SituacaoMaquina Situacao
        +ClassificacaoParada? ClassificacaoAtual
        +Processar(AmostraWise) List~EventoColeta~
        +Verificar(DateTime agoraUtc) List~EventoColeta~
        +AtualizarConfiguracao(ConfiguracaoColetaIot, DateTime) List~EventoColeta~
        +Encerrar(DateTime agoraUtc) List~EventoColeta~
        +SensoresEmFalha() Set~EntradaWise~
        +WisesCalados(DateTime) Set~int~
    }
    class SituacaoMaquina {
        <<enumeration>>
        AguardandoPrimeiraAmostra
        Rodando
        Parada
        SemComunicacao
    }
    class ConfiguracaoColetaIot {
        +Multiplicadores
        +SensoresLidos
        +Wises
        +TimeSpan TempoDeteccaoParada
        +TimeSpan TempoSemComunicacao
        +Regras
    }
    class AmostraWise {
        +DateTime TimestampUtc
        +int Wise
        +Contadores
        +Estados
    }
    class MotorRegras {
        <<static>>
        +Preparar(regras) List~Regra~
        +Classificar(regras, ContextoParada) ClassificacaoParada
    }
    class Regra {
        +int Wise
        +Condicoes
        +Bate(ContextoParada) bool
    }
    class ClassificacaoParada {
        +TipoParada Tipo
        +Guid? MotivoParadaId
        +Guid? RegraId
        +EhNaoClassificada() bool
    }
    class EventoColeta {
        <<abstract>>
    }
    EstadoMaquinaIot --> SituacaoMaquina
    EstadoMaquinaIot --> ConfiguracaoColetaIot
    EstadoMaquinaIot ..> AmostraWise : consome
    EstadoMaquinaIot ..> EventoColeta : emite
    EstadoMaquinaIot ..> MotorRegras : usa
    ConfiguracaoColetaIot o-- Regra
    MotorRegras ..> ClassificacaoParada : devolve
```

`EstadoMaquinaIot` é **puro**: não lê relógio, não acessa banco, não conhece MQTT — o tempo entra pelos parâmetros. Não é seguro para uso concorrente; quem garante uma chamada por vez é a fila da máquina no `ColetaIotService`.

### Eventos de coleta

```mermaid
classDiagram
    direction LR
    class EventoColeta {
        <<abstract>>
        +DateTime InstanteUtc
    }
    class ProducaoApurada {
        +long Garrafas
        +long Rejeito
        +bool SemComunicacao
    }
    class ParadaIniciada {
        +ClassificacaoParada Classificacao
    }
    class ParadaReclassificada {
        +ClassificacaoParada Classificacao
    }
    class ParadaEncerrada
    class ComunicacaoPerdida
    class ComunicacaoRestabelecida {
        +bool ProducaoNaoRecuperada
    }
    class ContadorReiniciado {
        +string Contador
        +long ValorAnterior
        +long ValorNovo
    }
    EventoColeta <|-- ProducaoApurada
    EventoColeta <|-- ParadaIniciada
    EventoColeta <|-- ParadaReclassificada
    EventoColeta <|-- ParadaEncerrada
    EventoColeta <|-- ComunicacaoPerdida
    EventoColeta <|-- ComunicacaoRestabelecida
    EventoColeta <|-- ContadorReiniciado
```

Os eventos são o contrato entre quem entende a máquina e quem grava: o motor IoT os emite hoje e o coletor do PLC emitirá os mesmos ([ADR 0006](adr/0006-eventos-de-coleta-comuns.md)).

### Serviço de coleta e fontes de dados

```mermaid
classDiagram
    direction LR
    class BrokerMqttService {
        <<hosted service>>
        +IpsConectados()
    }
    class ColetaIotService {
        <<hosted service>>
        +Situacao(maquinaLinhaId)
        +FinalizarAsync()
        +RecarregarConfiguracoesAsync()
        +VerificarAgoraAsync()
    }
    class ParserWise
    class EstadoMaquinaIot
    class EventoColeta {
        <<abstract>>
    }
    class IRegistradorColeta {
        <<interface>>
        +RegistrarAsync(acompanhamentoId, eventos)
        +ConsolidarProducaoAsync()
        +VirarDiaAsync()
    }
    class RegistradorColeta
    class IPlcDataSource {
        <<interface>>
        +LerAsync() LeituraPlc
    }
    class S7DataSource
    class SimuladorContinuo
    class SimuladorRoteiro
    BrokerMqttService ..> ColetaIotService : entrega mensagens
    ColetaIotService ..> ParserWise : mensagem → AmostraWise
    ColetaIotService "1" o-- "0..*" EstadoMaquinaIot : um por máquina em coleta
    EstadoMaquinaIot ..> EventoColeta : emite
    ColetaIotService ..> IRegistradorColeta : entrega os eventos
    IRegistradorColeta ..> EventoColeta : grava
    IRegistradorColeta <|.. RegistradorColeta
    IPlcDataSource <|.. S7DataSource
    IPlcDataSource <|.. SimuladorContinuo
    IPlcDataSource <|.. SimuladorRoteiro
```

`IPlcDataSource` desacopla o futuro coletor do Modo Automático da forma de comunicação: `S7DataSource` fala com o PLC e os dois simuladores permitem rodar e testar sem hardware.

### Cálculo de OEE

```mermaid
classDiagram
    direction LR
    class IOeeService {
        <<interface>>
        +Calcular(Sessao, velocidadeNominal, medeProducao, periodosSemComunicacao) OeeResultado
    }
    class OeeService {
        +TempoSemComunicacaoMs(periodos, inicio, fim)$ double
        +ProducaoSemComunicacao(Sessao)$
    }
    class OeeResultado {
        <<record>>
        +double TempoTotalMs
        +double TempoPlanejadoMs
        +double TempoSemComunicacaoMs
        +double TempoDisponivelMs
        +double TempoInternoMs
        +double TempoExternoMs
        +double TempoRodandoMs
        +double Disponibilidade
        +double? Performance
        +double Qualidade
        +double? Oee
        +int Producao
        +int Refugo
        +int NumParadasInternas
        +int NumParadasExternas
        +int NumParadasPlanejadas
    }
    class SessaoDetalheService
    class DashboardService
    class ClienteService
    class PainelService
    IOeeService <|.. OeeService
    OeeService ..> OeeResultado : devolve
    SessaoDetalheService ..> IOeeService
    DashboardService ..> IOeeService
    ClienteService ..> IOeeService
    PainelService ..> DashboardService
    PainelService ..> ClienteService
```

`Performance` e `Oee` são anuláveis de propósito (RN04): a tela mostra "—", nunca 0 %.

## 15.5 Diagramas de estados

### Sessão

```mermaid
stateDiagram-v2
    [*] --> EmAndamento : iniciar medição (Manual)<br/>iniciar coleta (IoT)<br/>abertura na virada do dia
    EmAndamento --> EmAndamento : leitura de produção<br/>estender previsão (Manual)
    EmAndamento --> Finalizada : finalizar com leitura final (Manual)
    EmAndamento --> Finalizada : finalizar coleta (IoT)<br/>MotivoFechamento = Manual
    EmAndamento --> Finalizada : meia-noite (IoT)<br/>MotivoFechamento = ViradaDoDia
    Finalizada --> [*]
    note right of Finalizada
        Só a sessão finalizada
        entra no relatório (RN17)
    end note
```

### Medição Manual (o que o Auditor vê)

```mermaid
stateDiagram-v2
    [*] --> Configurando : escolher a máquina
    Configurando --> Rodando : Iniciar medição
    state "Em medição" as EM {
        Rodando --> Parada : Parada<br/>abre Parada sem motivo
        Parada --> Rodando : Marcha<br/>pede o motivo e fecha a Parada
        Rodando --> Pausada : Pausar medição<br/>motivo planejado
        Pausada --> Rodando : Retomar
    }
    Rodando --> AvisoDeTermino : faltam 5 min para a previsão
    AvisoDeTermino --> Rodando : Estender
    AvisoDeTermino --> LeituraFinal : Finalizar
    Rodando --> LeituraFinal : Finalizar medição
    LeituraFinal --> [*] : confirmar leitura final
```

A situação (Rodando, Parada, Pausada) não é uma coluna: é derivada da `Parada` aberta da sessão e do tipo do motivo dela, e é reconstruída do banco ao reabrir a tela (RF12).

### Máquina na coleta Semi Automática (`SituacaoMaquina`)

```mermaid
stateDiagram-v2
    direction LR
    [*] --> AguardandoPrimeiraAmostra : T1
    [*] --> SemComunicacao : T2
    AguardandoPrimeiraAmostra --> Rodando : T3
    AguardandoPrimeiraAmostra --> SemComunicacao : T4
    Rodando --> Parada : T5
    Parada --> Parada : T6
    Parada --> Rodando : T7
    Rodando --> SemComunicacao : T8
    Parada --> SemComunicacao : T9
    SemComunicacao --> Rodando : T10
```

| # | Gatilho | Eventos emitidos |
|---|---|---|
| T1 | Coleta iniciada (UC11) | — |
| T2 | Coleta retomada depois de o backend reiniciar | — (o período sem comunicação é aberto desde a última mensagem gravada) |
| T3 | Primeira amostra de todos os WISE da medição; os valores viram a referência dos contadores | — |
| T4 | 90 s sem nenhuma amostra de algum WISE | `ComunicacaoPerdida` (desde o início da coleta) |
| T5 | Amostra mostra a produção sem incremento há Z segundos ou mais | `ParadaIniciada` (início = último incremento, já com a classificação das regras) |
| T6 | Parada ainda **sem motivo** e uma regra passa a valer (sensor mudou, tempo mínimo atingido, regras editadas) | `ParadaReclassificada` (primeira causa) |
| T7 | Amostra com incremento de produção | `ParadaEncerrada` |
| T8 | 90 s sem mensagem de algum WISE | `ComunicacaoPerdida` (desde a última mensagem) |
| T9 | 90 s sem mensagem, com parada em curso | `ParadaEncerrada` + `ComunicacaoPerdida`, ambos no instante da última mensagem |
| T10 | Todos os WISE voltam a publicar | `ComunicacaoRestabelecida` + `ProducaoApurada` marcada sem comunicação (a diferença dos contadores) |

Finalizar a coleta (UC13) encerra a máquina em qualquer estado; se havia parada em curso, sai `ParadaEncerrada`. Em qualquer estado com amostras, contador que anda gera `ProducaoApurada` e contador que volta gera `ContadorReiniciado`.

Duas regras que o diagrama deixa explícitas: **só amostra abre parada** (WISE calado vira sem comunicação, nunca parada fantasma) e **da falta de comunicação volta-se sempre para Rodando** (não há histórico para afirmar que a máquina está parada).

### Parada da coleta automática

```mermaid
stateDiagram-v2
    [*] --> AbertaSemMotivo : ParadaIniciada sem regra
    [*] --> AbertaClassificada : ParadaIniciada com regra
    AbertaSemMotivo --> AbertaClassificada : ParadaReclassificada (primeira causa)
    AbertaSemMotivo --> AbertaClassificada : classificação manual
    AbertaSemMotivo --> EncerradaSemMotivo : ParadaEncerrada
    AbertaClassificada --> EncerradaClassificada : ParadaEncerrada
    AbertaClassificada --> AbertaClassificada : classificação manual (com histórico)
    EncerradaSemMotivo --> EncerradaClassificada : classificação manual (com histórico)
    EncerradaClassificada --> EncerradaClassificada : reclassificação manual (com histórico)
    EncerradaClassificada --> [*]
    note right of EncerradaSemMotivo
        "Parada sem classificação":
        conta como Interna (RN06)
    end note
```

### Computador na rede (modo local, estação, sem conexão)

```mermaid
stateDiagram-v2
    [*] --> ModoLocal : toda abertura do programa<br/>(sobe o próprio backend)
    ModoLocal --> EstacaoConectada : Conectar-se a um servidor<br/>(reinicia)
    state "Estação (vale para esta abertura)" as EST {
        EstacaoConectada --> EstacaoSemConexao : pulso de 10 s falha<br/>ou chamada falha por rede
        EstacaoSemConexao --> EstacaoSemConexao : gravação → entra na fila
        EstacaoSemConexao --> Reenviando : pulso volta
        Reenviando --> EstacaoConectada : fila vazia
        Reenviando --> EstacaoSemConexao : falha de rede
        Reenviando --> FilaParada : servidor recusa um item
        FilaParada --> Reenviando : Tentar de novo / Descartar
    }
    EstacaoConectada --> ModoLocal : Utilizar esse PC como servidor (reinicia)
    EstacaoSemConexao --> ModoLocal : Desconectar do servidor e<br/>seguir no modo local (reinicia)
    EstacaoConectada --> [*] : fechar o programa
```

A troca de papel é feita em Configurações → Servidor (UC29); se o servidor não responde ao abrir, o programa avisa e segue no modo local. "Modo local" é o computador servindo a si mesmo — é o que o **servidor** da planta faz o tempo todo. Conectar-se a um servidor vale para **uma abertura**: o aplicativo consome o `servidor.txt` ao subir e guarda o endereço em `ultimo-servidor.txt` para sugerir da próxima vez, de modo que uma estação fora da rede nunca fica presa tentando conectar. A fila sobrevive a fechar o programa e é enviada quando a estação se conectar de novo.

## 15.6 Diagramas de sequência

### Ativação da licença e login (UC01, UC02)

```mermaid
sequenceDiagram
    actor P as Pessoa
    participant T as Tela (React)
    participant M as LicencaMiddleware
    participant L as LicencaController / LicencaService
    participant A as AuthController / AuthService
    participant DB as Banco
    T->>L: GET /api/licenca/status
    L-->>T: { ativa: false, macAddress }
    T-->>P: tela de Ativação com o MAC
    Note over P: o suporte gera a chave daquele MAC (UC33)
    P->>T: chave
    T->>L: POST /api/licenca/ativar { chave }
    L->>L: HMAC-SHA256(segredo, MAC) de cada placa física
    L->>DB: grava Licenca
    L-->>T: ativada
    P->>T: login e senha
    T->>M: POST /api/auth/login
    M->>A: licença ativa → segue
    A->>DB: busca Usuario
    alt nível Desenvolvedor
        A->>A: compara com a senha derivada do MAC
    else demais níveis
        A->>A: confere o hash BCrypt
    end
    A-->>T: { token JWT 8 h, usuario }
    T->>M: demais chamadas com Authorization: Bearer
    M->>M: sem licença → 403 · token inválido → 401 · política → 403
```

### Iniciar a coleta Semi Automática (UC11)

```mermaid
sequenceDiagram
    actor A as Auditor
    participant T as Configurar medição
    participant C as ColetaIotController
    participant S as AcompanhamentoService
    participant DB as Banco
    participant Z as ZeradorContadoresWise
    participant W as WISE-4051
    participant K as ColetaIotService
    A->>T: escolher a máquina IoT
    T->>C: GET /coleta-iot/maquina/{id}/ultima-configuracao
    C-->>T: WISE, entradas e multiplicadores da última vez
    T->>C: GET /dispositivos-iot
    C-->>T: WISE com situação (conectado, desconectado, em uso)
    A->>T: WISE, entradas, produção até então → Iniciar coleta
    T->>C: POST /coleta-iot/iniciar
    C->>C: cada WISE do pedido está conectado ao broker?
    C->>S: IniciarAsync(pedido)
    S->>S: valida: WISE livre, máquina sem coleta em andamento
    S->>DB: Acompanhamento + AcompanhamentoWise + AcompanhamentoCanal
    S->>DB: Sessao do dia + Producao inicial (produção até então)
    S-->>C: { acompanhamentoId, sessaoId }
    loop cada WISE da medição
        C->>Z: ZerarAsync(ip, contadores marcados)
        Z->>W: PATCH /di_value/slot_0 (ClrCnt)
        Z->>W: lê de novo para conferir
        Z-->>C: zerou / não zerou
    end
    C-->>T: { acompanhamentoId, sessaoId, avisoContadores? }
    T-->>A: coleta em andamento (aviso em amarelo se não zerou)
    Note over K,DB: em até 1 s o motor encontra a coleta nova no banco
    K->>DB: carrega a configuração da coleta
    K->>K: cria a fila da máquina (EstadoMaquinaIot em AguardandoPrimeiraAmostra)
    W->>K: primeira mensagem = referência dos contadores
```

### Parada, classificação e perda de comunicação (UC12)

```mermaid
sequenceDiagram
    participant W as WISE-4051
    participant K as ColetaIotService (fila da máquina)
    participant E as EstadoMaquinaIot
    participant R as MotorRegras
    participant G as RegistradorColeta
    participant DB as Banco
    W->>K: amostra (contador de produção igual há Z s)
    K->>E: Processar(amostra)
    E->>R: Classificar(regras, sensores, duração)
    R-->>E: NaoClassificada
    E-->>K: ParadaIniciada (início = último incremento)
    K->>G: RegistrarAsync
    G->>DB: Parada sem motivo
    W->>K: amostra (S8 ativo)
    K->>E: Processar(amostra)
    E->>R: Classificar
    R-->>E: regra 1 → "Falta de garrafas na entrada"
    E-->>K: ParadaReclassificada (primeira causa)
    K->>G: RegistrarAsync
    G->>DB: Parada.MotivoId, RegraClassificacaoId
    Note over W,K: o WISE silencia
    loop a cada 1 s
        K->>E: Verificar(agora)
    end
    E-->>K: ParadaEncerrada + ComunicacaoPerdida (instante da última mensagem)
    K->>G: RegistrarAsync
    G->>DB: Parada.Fim · PeriodoSemComunicacao aberto
    W->>K: amostra (voltou, contador andou)
    K->>E: Processar(amostra)
    E-->>K: ComunicacaoRestabelecida + ProducaoApurada (SemComunicacao = true)
    K->>G: RegistrarAsync
    G->>DB: PeriodoSemComunicacao.Fim · Producao (SemComunicacao = true)
```

### Gravação sem servidor e reenvio (UC10)

```mermaid
sequenceDiagram
    actor A as Auditor
    participant T as Tela de Medição
    participant F as fila.ts
    participant LS as localStorage / IndexedDB
    participant P as conexaoServidor.ts (pulso 10 s)
    participant API as Servidor
    A->>T: registrar parada
    T->>F: gravarOuGuardar(item, otimista)
    F->>API: POST /api/paradas
    API--xF: falha de rede (sem resposta, tempo limite, 502/503/504)
    F->>LS: guarda o item com o horário real e id local
    F->>P: marcarSemConexao()
    F-->>T: resultado otimista (a tela segue)
    T-->>A: faixa "sem conexão" · "1 registro aguardando"
    loop a cada 10 s
        P->>API: GET /api/licenca/status
    end
    API-->>P: respondeu
    P->>F: quandoReconectar → reenviarFila()
    loop cada item, na ordem
        F->>API: chamada original (ids locais trocados pelos de verdade)
        alt aceito
            API-->>F: 2xx
            F->>LS: remove o item, guarda o id de verdade
        else recusado (400/403)
            API-->>F: erro
            F->>LS: marca o erro e para a fila
            T-->>A: item marcado: Tentar de novo ou Descartar
        end
    end
```

### Relatório em PDF e e-mail (UC19)

```mermaid
sequenceDiagram
    actor U as Usuário
    participant T as Tela Relatórios (folha A4)
    participant D as Form1 (aplicativo)
    participant API as RelatorioController
    participant S as RelatorioPdfService
    participant N as Edge/Chrome sem janela
    participant O as Outlook
    U->>T: Exportar PDF
    alt dentro do aplicativo
        T->>D: postMessage { tipo: exportarPdf, nome }
        D->>U: onde salvar?
        D->>D: PrintToPdfAsync da própria tela
        D-->>T: pdfExportado
    else pelo navegador
        T->>API: POST /api/relatorios/pdf { linhaId, data, produto, blocos, maquinas }
        API->>S: gerar
        S->>N: abre a mesma tela de Relatórios e imprime
        N-->>S: PDF
        S-->>T: arquivo
    end
    opt Enviar por e-mail (aplicativo)
        U->>T: destinatário, assunto, mensagem
        T->>D: postMessage { tipo: enviarEmail, … }
        D->>D: PrintToPdfAsync numa pasta
        D->>O: nova mensagem com o PDF anexado
        D-->>T: emailAberto
    end
```

A folha que o usuário confere na tela é a que sai no PDF: há uma renderização só ([ADR 0010](adr/0010-relatorio-uma-renderizacao.md)).

### Atualização do sistema (UC30)

```mermaid
sequenceDiagram
    actor A as Administrador
    participant T as Barra do topo
    participant API as AtualizacaoController / AtualizacaoService
    participant GH as GitHub Releases
    participant D as Form1 (aplicativo deste PC)
    participant SC as Script de troca
    T->>API: GET /api/atualizacao
    API->>GH: última release (cache de 3 h)
    GH-->>API: tag vX.Y.Z, notas, pacote
    API-->>T: versão publicada + máquinas medindo
    T->>T: publicada > versão deste computador?
    T-->>A: botão Atualizar
    A->>T: confirmar
    T->>D: postMessage { tipo: atualizar }
    D->>GH: baixa SmartLine-vX.Y.Z.zip
    D-->>T: atualizacaoAndamento
    D->>SC: inicia e fecha o programa
    SC->>SC: guarda a atual em versao-anterior\
    SC->>SC: copia a nova (sem tocar em .env, servidor.txt, banco, fotos)
    alt deu certo
        SC->>D: reabre na versão nova
    else falhou
        SC->>SC: volta a anterior · atualizacao.log
        SC->>D: reabre e avisa
    end
```

Quem troca os arquivos é sempre o aplicativo **do computador em que a pessoa está**: numa estação, pedir pela API atualizaria o servidor em vez dela.

## 15.7 Diagramas de atividades

### Processar uma amostra do WISE (`EstadoMaquinaIot.Processar`)

```mermaid
flowchart TD
    I([Amostra do WISE]) --> O{"mais antiga que<br/>a última?"}
    O -- sim --> X([ignora])
    O -- não --> P{"WISE desta<br/>medição?"}
    P -- não --> X
    P -- sim --> VC["Verifica comunicação até aqui<br/>(pode emitir ComunicacaoPerdida)"]
    VC --> SC{"estava sem<br/>comunicação?"}
    SC -- "sim, e todos os WISE voltaram" --> CR["ComunicacaoRestabelecida"]
    SC -- não --> SEN
    SC -- "sim, mas ainda há WISE calado" --> SEN
    CR --> SEN["Atualiza os sensores lidos"]
    SEN --> CNT["Para cada contador marcado:<br/>incremento = (bruto − anterior) × multiplicador"]
    CNT --> RV{"contador<br/>voltou?"}
    RV -- sim --> CRE["ContadorReiniciado<br/>(novo valor vira referência)"]
    RV -- não --> SOMA["Soma em produção (S2, S5, S6)<br/>ou refugo (S3)"]
    CRE --> PA
    SOMA --> PA{"houve produção<br/>ou refugo?"}
    PA -- sim --> EV["ProducaoApurada<br/>(marcada sem comunicação se veio da volta)"]
    PA -- não --> CAL
    EV --> CAL{"ainda há<br/>WISE calado?"}
    CAL -- sim --> F([fim: nem parada nem marcha])
    CAL -- não --> RET{"primeira amostra ou<br/>volta da comunicação?"}
    RET -- sim --> ROD["Situação = Rodando<br/>último incremento = agora"]
    RET -- não --> PRD
    ROD --> PRD{"produziu?"}
    PRD -- "sim, e estava Parada" --> PE["ParadaEncerrada<br/>Situação = Rodando"]
    PRD -- "sim" --> VP
    PRD -- não --> VP
    PE --> VP{"Rodando e sem incremento<br/>há Z ou mais?"}
    VP -- sim --> PI["Classifica pelas regras<br/>ParadaIniciada (início = último incremento)"]
    VP -- não --> RC{"Parada sem motivo e<br/>alguma regra bate agora?"}
    RC -- sim --> PR["ParadaReclassificada<br/>(primeira causa)"]
    RC -- não --> FIM([devolve os eventos])
    PI --> FIM
    PR --> FIM
```

### Relógio da coleta: verificação, gravação e virada do dia

```mermaid
flowchart TD
    T([a cada 1 s, por máquina em coleta]) --> V["EstadoMaquinaIot.Verificar(agora)"]
    V --> E{"eventos?"}
    E -- sim --> R["RegistradorColeta.RegistrarAsync<br/>(paradas, sem comunicação)"]
    E -- não --> M
    R --> M{"passou da meia-noite<br/>de America/Sao_Paulo?"}
    M -- sim --> C1["Grava a produção pendente<br/>na sessão do dia que acabou"]
    C1 --> F1["Fecha a sessão<br/>MotivoFechamento = ViradaDoDia"]
    F1 --> P1{"parada<br/>aberta?"}
    P1 -- sim --> P2["Fecha à meia-noite e reabre<br/>no dia novo com o mesmo motivo"]
    P1 -- não --> N1
    P2 --> N1["Abre a sessão do dia novo<br/>primeira Producao = contador onde parou<br/>herda o computador"]
    N1 --> CINCO
    M -- não --> CINCO{"múltiplo de 5 min<br/>do relógio?"}
    CINCO -- sim --> G["ConsolidarProducaoAsync<br/>Producao = valor do contador"]
    CINCO -- não --> FIM([espera o próximo segundo])
    G --> FIM
```

A virada também é conferida **antes de cada mensagem**, para uma amostra de depois da meia-noite nunca cair no dia anterior.

### Calcular o OEE de uma sessão (`OeeService.Calcular`)

```mermaid
flowchart TD
    I([Sessão + velocidade nominal + períodos sem comunicação]) --> TT["Tempo total = fim (ou agora) − início"]
    TT --> FAT["Separa as fatias:<br/>programadas · sem comunicação · internas · externas"]
    FAT --> DISP["Disponível = total − sem comunicação − programadas"]
    DISP --> ROD["Rodando = disponível − internas − externas"]
    ROD --> D["Disponibilidade = rodando ÷ disponível"]
    D --> MP{"a máquina mede<br/>produção?"}
    MP -- não --> NULO["Performance = nula · OEE = nulo<br/>Qualidade = 100 %"]
    MP -- sim --> PR["Produção real = última leitura − primeira<br/>− produção sem comunicação"]
    PR --> Q["Qualidade = (produção real − refugo real) ÷ produção real<br/>100 % se não há produção ou refugo real"]
    Q --> L2{"há 2 leituras<br/>ou mais?"}
    L2 -- não --> NULO2["Performance = nula · OEE = nulo<br/>(só existe a produção até então)"]
    L2 -- sim --> PERF["Performance = produção real ÷<br/>(rodando × velocidade nominal), até 100 %"]
    PERF --> OEE["OEE = Disponibilidade × Performance × Qualidade"]
    OEE --> FIM([OeeResultado])
    NULO --> FIM
    NULO2 --> FIM
```

Nulo é diferente de zero: a tela mostra "—" (RN04), e Disponibilidade e Qualidade continuam valendo. Fórmulas e casos de borda em [6. Cálculo de OEE](06-calculo-de-oee.md).

## 15.8 Diagrama de implantação

```mermaid
flowchart TB
    subgraph PLANTA["Rede local da planta"]
        subgraph SRV["PC servidor — Windows"]
            EXE1["SmartLineScan.exe<br/>janela + WebView2"]
            API["SmartLine.API.exe<br/>HTTP 5278 · MQTT 1883"]
            DB[("smartline.db")]
            FS[/"ImagesStopReason · folha timbrada<br/>.env · servidor.txt"/]
            EXE1 --> API
            API --> DB
            API --> FS
        end
        subgraph ESTN["Estações — Windows (0..n)"]
            EXE2["SmartLineScan.exe<br/>conectado ao servidor<br/>(Configurações → Servidor)"]
            LOC[("fila local<br/>localStorage · IndexedDB")]
            EXE2 --- LOC
        end
        subgraph TVN["TV / navegador da rede (0..n)"]
            NAV["Navegador → /painel"]
        end
        subgraph MAQ["Máquina da linha (1..n)"]
            W["WISE-4051 (1 a 4)<br/>Wi-Fi, IP fixo"]
            PLC["PLC Siemens<br/>(Modo Automático, planejado)"]:::planejado
        end
    end
    subgraph NET["Internet (opcional)"]
        GH["GitHub Releases<br/>manoeldr/smartline-atualizacoes"]
    end
    EXE2 -- "HTTP 5278" --> API
    NAV -- "HTTP 5278" --> API
    W -- "MQTT 1883 (publica)" --> API
    API -- "HTTP 80 (zerar, sinal, entradas)" --> W
    API -. "S7 102 (PUT/GET)" .-> PLC
    API -- "HTTPS (consulta de versão)" --> GH
    EXE1 -- "HTTPS (download)" --> GH
    EXE2 -- "HTTPS (download)" --> GH
    classDef planejado stroke-dasharray: 5 5
```

| Nó | O que roda | Dados que guarda |
|---|---|---|
| PC servidor | O `.exe` e a API como processo filho; broker, coleta, relatório | **Tudo o que é da instalação**: banco, fotos, folha timbrada, `.env` |
| Estação | O mesmo `.exe`, sem API: a WebView2 abre a tela do servidor | Só a fila de gravações e as leituras guardadas para trabalhar sem servidor |
| TV / navegador | Nada instalado | Nada |
| WISE-4051 | Firmware do aparelho | Contadores (zerados pelo sistema ao iniciar a medição) |

Portas a liberar no servidor: **5278** (sistema) e **1883** (WISE) — o botão da aba Servidor faz isso (UC29). Instalação, firewall e backup em [8](08-build-publicacao-e-instalacao.md) e [9](09-operacao-e-manutencao.md).

## 15.9 Estratégia de testes

```mermaid
flowchart TB
    subgraph PIR["Onde cada coisa é testada"]
        direction TB
        E2E["Bancada e campo — à mão<br/>WISE real, segundo computador, relatório, atualização"]
        INT["Integração — automático<br/>serviços + SQLite real, broker MQTT em memória,<br/>coleta ponta a ponta com relógio falso"]
        UNI["Unidade — automático<br/>OeeService, EstadoMaquinaIot, MotorRegras,<br/>parsers do WISE e do PLC, simuladores"]
        E2E --- INT --- UNI
    end
```

| Nível | O que cobre | Como | Onde |
|---|---|---|---|
| Unidade | Regras puras: OEE (RN01–RN05), máquina de estados da coleta (RN09–RN11, RN15), regras de classificação (RN10), parsers | Sem banco, sem rede, sem relógio — o tempo é parâmetro | `SmartLine.Tests/OeeServiceTests`, `Iot/EstadoMaquinaIot*Tests`, `Iot/MotorRegrasTests`, `Iot/ParserWiseTests`, `Plc/` |
| Integração | Gravação dos eventos, virada do dia (RN12), consolidação (RN13), retomada, guarda de medição (RN08), perfis (RN20), exportação/importação | SQLite de verdade (`BancoEmMemoria`/`BancoEmArquivo`), broker em memória, `FakeTimeProvider` | `SmartLine.Tests/Infra`, `Iot/ColetaIot*Tests`, `Iot/BrokerMqttServiceTests` |
| Sistema, sem hardware | O sistema inteiro com WISE simulados (UC35) e PLC simulado | Desenvolvedor → Simulador de WISE; `SimuladorContinuo` | Bancada de desenvolvimento |
| Aceitação em bancada e campo | WISE-4051 real, estação em outro computador, relatório, atualização | Checklist de release | [9](09-operacao-e-manutencao.md) |

**Em números (27/11/2026):** 421 métodos de teste (`[Fact]`/`[Theory]`) em 51 arquivos — 185 em `Infra/`, 177 em `Iot/`, 45 em `Plc/` e 14 na raiz —, que executam mais de 480 casos (cada `[Theory]` roda uma vez por linha de dados).

**Regras** ([7.7](07-ambiente-de-desenvolvimento.md)): teste novo para toda regra de negócio nova ou corrigida; nada de hardware, rede ou relógio real; cenários de tempo com `FakeTimeProvider` e a verificação chamada à mão.

**O que não tem teste automatizado** (ver a matriz em [14.9](14-requisitos-e-casos-de-uso.md#149-rastreabilidade)): o frontend inteiro — inclusive a fila da estação —, a ativação da licença, o relatório em PDF e a atualização. O frontend passa por `tsc` e `eslint`; o resto é conferido no checklist de release.

## 15.10 Como manter este guia

- **Entidade nova ou atributo com regra**: diagrama de classes em 15.4 e o ER de [2.2](02-modelo-de-dominio-e-dados.md), no mesmo commit da migration.
- **Estado ou evento novo na coleta**: diagrama de estados de 15.5, a atividade de 15.7 e [5](05-coleta-iot-semi-automatico.md).
- **Projeto novo na solução ou dependência nova entre projetos**: 15.2 e a tabela de [1.5](01-visao-geral-e-arquitetura.md).
- **Porta, processo ou computador novo na instalação**: 15.8 e [8](08-build-publicacao-e-instalacao.md).
- **Entrou o Modo Automático**: tirar o tracejado de "Coleta do PLC" (15.3) e do PLC (15.8), e acrescentar o estado da máquina e a sequência da coleta por S7.
- Antes de commitar, confira que os blocos `mermaid` desenham (prévia do Markdown no editor ou a página no GitHub): um diagrama com erro de sintaxe aparece como texto.
