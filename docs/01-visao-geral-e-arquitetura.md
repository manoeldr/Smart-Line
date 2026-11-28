# 1. Visão geral e arquitetura

> Parte da [documentação do Smart Line Scan](README.md). Última revisão: 23/10/2026.

## 1.1 O que é o sistema

**Smart Line Scan** (código: *SmartLine*, sigla *SLS*) é um sistema de monitoramento e auditoria de linhas de produção industrial. Ele registra o que acontece em cada máquina de uma linha — produção, paradas e seus motivos — e calcula os indicadores clássicos de eficiência: **OEE** (Disponibilidade × Performance × Qualidade), **MTTR** e **MTBF**. Os dados ficam disponíveis em tempo real (Overview, Dashboard), em detalhe por sessão de medição e em relatórios PDF para o cliente final.

É desenvolvido por Manoel Rodrigues (PLC Programmer, Sanmartin — Caxias do Sul/RS) e usado pela Sanmartin e por seus clientes em plantas de envase/bebidas. O repositório é `github.com/manoeldr/Smart-Line`; a pasta local de trabalho é `D:\Smart Line`.

### Os três modos de medição

| Modo | Quem gera os dados | Estado |
|---|---|---|
| **Manual** | Um auditor acompanha a máquina presencialmente e registra produção, paradas e leituras extras na tela de Medição. | Completo e validado |
| **Semi Automático (IoT)** | Um módulo **Advantech WISE-4051** por máquina conta pulsos de produção e lê sensores da linha; publica por **MQTT** num broker embutido no próprio sistema. O sistema transforma isso em produção, paradas e motivos sem operador. | Completo; validado na bancada com WISE real em 13/10/2026 |
| **Automático (PLC)** | Leitura direta de um bloco de dados Weihenstephan no **PLC** da máquina via protocolo **S7 (PUT/GET)**. | Camada de leitura pronta e testada; faltam o serviço de coleta contínua, a classificação de estados e as telas |

Os três modos convergem no mesmo modelo: toda medição é uma **Sessão** de uma **MaquinaLinha**, com **Produções**, **Paradas** e **LeiturasExtra**, e o OEE é calculado num lugar só (`OeeService`). Veja [2. Modelo de domínio](02-modelo-de-dominio-e-dados.md) e [6. Cálculo de OEE](06-calculo-de-oee.md).

## 1.2 Stack

| Camada | Tecnologia | Observações |
|---|---|---|
| Backend | ASP.NET Core 10, EF Core 10 | API REST + arquivos estáticos do frontend buildado |
| Banco | SQLite (arquivo `smartline.db` ao lado do executável) | Migrations aplicadas automaticamente na subida |
| Frontend | React 19, Vite 8, TypeScript 6, Tailwind CSS v4, React Router 7, Recharts 3, @dnd-kit | SPA servida pelo backend em produção |
| IoT | MQTTnet.Server (broker embutido, porta 1883) | WISE-4051 publica direto no backend |
| PLC | S7netplus 0.20 | Leitura do DB Weihenstephan via PUT/GET |
| PDF | PuppeteerSharp (Edge/Chrome headless) no servidor; `CoreWebView2.PrintToPdfAsync` no desktop | Uma só renderização (a tela React) |
| Autenticação | JWT (System.IdentityModel.Tokens.Jwt), BCrypt.Net-Next | Token 8 h no `localStorage` |
| Licença | HMAC-SHA256 do MAC address | Validação offline |
| Desktop | WinForms + WebView2, `.exe` self-contained single-file | Um `.exe` para servidor e estação |
| Testes | xUnit, FakeTimeProvider, SQLite em memória/arquivo | 359 métodos de teste (≈ 414 casos no `dotnet test`, contando cada `InlineData`), tudo sem hardware |
| Ferramentas | .NET 10 SDK (`global.json`: 10.0.302, `rollForward: latestMinor`), Node 20+ | Rider (backend), VS Code (frontend) |

## 1.3 Diagrama de contexto

```mermaid
flowchart LR
    subgraph Pessoas
        AUD[Auditor]
        ADM[Administrador]
        CLI[Cliente final]
        DEV[Desenvolvedor / Suporte]
    end
    subgraph Planta
        WISE[WISE-4051<br/>MQTT 1883 · HTTP 80]
        PLC[PLC Siemens<br/>S7 PUT/GET 102]
    end
    SLS[(Smart Line Scan<br/>servidor da planta)]
    EST[Estações<br/>mesmo .exe, servidor.txt com IP]
    NAV[Navegador<br/>http://servidor:5278]
    OUT[Outlook / mailto]

    AUD & ADM & DEV --> EST & NAV --> SLS
    CLI --> NAV
    WISE -- publica --> SLS
    SLS -- zera contadores --> WISE
    SLS -. lerá .-> PLC
    SLS -- PDF anexado --> OUT
```

## 1.4 Diagrama de contêineres (um PC servidor)

```mermaid
flowchart TB
    subgraph EXE["SmartLineScan.exe (WinForms + WebView2)"]
        FORM[Form1<br/>lê servidor.txt · sobe API · ponte window.smartlineDesktop]
        WV[WebView2 → http://localhost:5278]
    end
    subgraph API["SmartLine.API.exe (processo filho, ASPNETCORE_URLS=http://0.0.0.0:5278)"]
        CTRL[Controllers REST /api/*]
        STATIC[wwwroot — frontend buildado]
        MW[LicencaMiddleware · JWT · Políticas]
        BROKER[BrokerMqttService :1883]
        COLETA[ColetaIotService<br/>uma fila por máquina]
        LOG[LogEmMemoria 2000 linhas]
        SIM[SimuladorWise]
        PDF[RelatorioPdfService<br/>Edge/Chrome headless]
    end
    DB[(smartline.db<br/>SQLite WAL)]
    FOTOS[/ImagesStopReason/*.jpg/]
    ENV[.env · servidor.txt]

    FORM --> API
    WV --> STATIC & CTRL
    CTRL --> MW --> DB
    BROKER --> COLETA --> DB
    SIM -. publica .-> BROKER
    CTRL --> FOTOS
    API --> ENV
```

Em **modo estação** (`servidor.txt` com um IP), o `.exe` não sobe a API: a WebView2 abre direto `http://<ip-do-servidor>:5278`. Veja [ADR 0002](adr/0002-exe-unico-servidor-e-estacao.md).

## 1.5 Projetos da solução (`backend/SmartLine.slnx`)

| Projeto | Papel | Depende de |
|---|---|---|
| `SmartLine.Core` | Entidades, enums, interfaces de serviço, `OeeService`, motor puro da coleta IoT (`EstadoMaquinaIot`, `MotorRegras`), contratos do PLC (`IPlcDataSource`, `LeituraPlc`, `EstadoWs`), eventos de coleta. **Sem dependência de EF, MQTT ou ASP.NET.** | — |
| `SmartLine.Infrastructure` | `SmartLineDbContext`, migrations, implementações dos serviços ("Repositories"), gravação da coleta (`RegistradorColeta`, `RetomadaColetaService`), `RelatorioPdfService`. | Core |
| `SmartLine.Iot` | Broker MQTT embutido, `ColetaIotService` (hosted service), parser do WISE, ping, zerar contadores por HTTP, simulador de WISE, `LogEmMemoria`. | Core |
| `SmartLine.Integracoes` | Comunicação com **aplicações externas** (a primeira é o sistema de visão): chave de API (`ChaveDeApi`), contrato e conferência das leituras recebidas e as chamadas até o sistema de visão — zerar e imagem — (`Visao/`), e o sistema de visão simulado da Área do Desenvolvedor (`Simulacao/`). Separado do `SmartLine.Iot`, que é só do WISE. | Core |
| `SmartLine.Plc` | Layout e parser do DB Weihenstephan, `S7DataSource`, simuladores de PLC. | Core |
| `SmartLine.API` | Controllers, `Program.cs` (DI, JWT, políticas, migrations na subida), `LicencaMiddleware`, `wwwroot`. | Core, Infrastructure, Iot |
| `SmartLine.Desktop` | Janela nativa; sobe a API como processo filho; ponte WebView2 para PDF, e-mail, servidor/estação e firewall. | — (fala com a API por HTTP) |
| `SmartLine.Tests` | xUnit: `Infra/`, `Iot/`, `Plc/`, `OeeServiceTests`, `ParadaServiceTests`. | todos |
| `SmartLine.SimuladorWise` | Console que embrulha `SmartLine.Iot.Simulacao.SimuladorWise`. | Iot |
| `SmartLine.LicenseGenerator` | CLI: chave de licença + senha do Desenvolvedor a partir de um MAC. | Infrastructure |
| `Seed` | Cria o usuário `admin`/`admin123` via EF Core. | Infrastructure |
| `ImportLegacy` | Migra dados do sistema Python/SQLite antigo (uso pontual; as alterações que eram locais foram commitadas em 20/10). | Infrastructure |

Regra de dependência: **Core não conhece ninguém**; Iot e Plc conhecem só Core; Infrastructure conhece Core; API junta tudo. Isso é o que permite testar o motor de coleta e o OEE sem banco, sem broker e sem hardware, e é a base do plano de extrair um "coletor local" no futuro ([10. Roadmap](10-roadmap-e-decisoes-em-aberto.md)).

### Frontend (`frontend/src`)

| Pasta | Conteúdo |
|---|---|
| `pages/` | Uma pasta por tela: `overview`, `medicao`, `dashboard`, `relatorios`, `configuracao` (abas), `desenvolvedor` (abas), `login`, `ativacao` |
| `modals/` | Modais reutilizados entre telas (detalhe da máquina, motivo de parada, WISE, confirmação…) |
| `components/` | `layout/` (Layout, Sidebar, Topbar, ProtectedRoute), `iot/` (painel da coleta, editor de regras), `SessaoGlobal/Watcher` (contador de término em qualquer tela), `Logo`, `Switch`, `ConfirmModal`, `CampoComLista` |
| `services/` | Um cliente HTTP por domínio sobre `api.ts` (`fetch` com JWT, `cache: 'no-store'`, redirecionamento ao expirar) |
| `contexts/` | `AuthContext` (usuário, cliente e linha globais), `ThemeContext` |
| `hooks/` | `useParametroUrl` (estado na URL para o F5), `useManterRolagem`, `useModeloRelatorio` |
| `styles/` | Classes Tailwind centralizadas por tipo de elemento (`buttons`, `cards`, `tables`, `graficos`…) |
| `utils/` | `desktop.ts` (ponte WebView2), `tempo.ts`, `timelineParadas.ts`, `producaoAcumulada.ts`, `entradasWise.ts` |
| `types/index.ts` | Tipos TypeScript dos DTOs |

Detalhes em [4. Frontend](04-frontend.md).

## 1.6 Fluxos principais

### Medição Manual

```mermaid
sequenceDiagram
    actor A as Auditor
    participant F as Tela de Medição
    participant API
    participant DB
    A->>F: Selecionar máquina → Configurar medição
    F->>API: POST /api/sessoes (velocidade, campos, produção até então)
    API->>DB: Sessao + Producao inicial
    loop a cada hora / evento
        A->>F: Leitura de produção, Marcha/Parada/Pausa, foto
        F->>API: POST /producoes · POST /paradas · PATCH /paradas/{id}/fechar · POST /paradas/{id}/foto
    end
    A->>F: Finalizar (leitura final obrigatória)
    F->>API: PATCH /api/sessoes/{id}/finalizar
    Note over F,API: Ao reabrir a tela, GET /api/sessoes/ativa-do-usuario reconstrói o estado a partir do banco
```

### Coleta Semi Automática (IoT)

```mermaid
sequenceDiagram
    participant W as WISE-4051
    participant B as BrokerMqttService
    participant C as ColetaIotService (fila da máquina)
    participant E as EstadoMaquinaIot (puro)
    participant R as RegistradorColeta
    participant DB
    W->>B: Advantech/<MAC>/data a cada 10 s
    B->>C: CaixaDeEntradaMqtt
    C->>C: parser → IP → Acompanhamento em andamento
    C->>E: Processar(amostra)
    E-->>C: eventos (ParadaIniciada, ParadaReclassificada, ParadaEncerrada, ComunicacaoPerdida…)
    C->>R: RegistrarAsync(eventos)
    R->>DB: Parada / PeriodoSemComunicacao
    loop relógio (1 s)
        C->>E: Verificar(agora)
        C->>R: ConsolidarProducaoAsync a cada 5 min · virada do dia à meia-noite
    end
```

### Subida do backend

1. `Program.cs` carrega o `.env` (ao lado do `.exe`; senão `../../.env` em dev).
2. Registra serviços, broker, coleta, log em memória, simulador; exige `JWT_SECRET`.
3. `db.Database.Migrate()` — migrations pendentes.
4. `RegrasPadraoService.GarantirParaTodasAsync()` — regras IoT padrão para toda máquina do catálogo (idempotente).
5. Garante o usuário `desenvolvedor`; em Development imprime a senha dele no log.
6. Remove WISE simulados que sobraram (`127.*`).
7. `app.Urls = http://0.0.0.0:5278`; middleware de licença → autenticação → autorização → controllers → `wwwroot` com fallback para `index.html`.
8. Hosted services sobem: broker e, depois, `ColetaIotService` (que faz a **retomada** das coletas em andamento).

## 1.7 Decisões arquiteturais

As decisões estruturais estão registradas como ADRs em [`docs/adr/`](adr/README.md). As principais:

- [0001 — SQLite em arquivo local, sem servidor de banco](adr/0001-sqlite-arquivo-local.md)
- [0002 — Um só `.exe` decide ser servidor ou estação pelo `servidor.txt`](adr/0002-exe-unico-servidor-e-estacao.md)
- [0003 — Broker MQTT embutido no backend](adr/0003-broker-mqtt-embutido.md)
- [0004 — Mapa fixo de entradas do WISE no código](adr/0004-mapa-fixo-de-entradas-wise.md)
- [0005 — Período sem comunicação fica fora do OEE](adr/0005-sem-comunicacao-fora-do-oee.md)
- [0006 — Eventos de coleta comuns a IoT e PLC](adr/0006-eventos-de-coleta-comuns.md)
- [0007 — Leitura direta do DB via S7 em vez de WS Protocol](adr/0007-leitura-direta-s7-em-vez-de-ws-protocol.md)
- [0008 — Licença por HMAC do MAC address, validada offline](adr/0008-licenca-hmac-mac.md)
- [0009 — Senha do Desenvolvedor derivada, fora do banco](adr/0009-senha-desenvolvedor-derivada.md)
- [0010 — Relatório com uma só renderização (tela = PDF)](adr/0010-relatorio-uma-renderizacao.md)
- [0011 — Cinco fatias de tempo no OEE](adr/0011-fatias-de-tempo-oee.md)

## 1.8 Atributos de qualidade que guiam o projeto

- **Funcionar sem internet e sem servidor**: tudo roda num PC da planta; a licença valida offline.
- **Não perder dados**: estado da medição reconstruído do banco (não do navegador); coleta IoT retomada após reinício; produção pendente gravada no desligamento.
- **Testável sem hardware**: motor de coleta puro, broker em memória, relógio injetável, simuladores de WISE e PLC.
- **Um cálculo só**: OEE no `OeeService`; telas e relatório só exibem.
- **Linguagem do usuário**: telas sem jargão técnico (nada de "MQTT", "IP do servidor"); termos técnicos ficam na Área do Desenvolvedor.
