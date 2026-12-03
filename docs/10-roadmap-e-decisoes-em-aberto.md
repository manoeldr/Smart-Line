# 10. Roadmap e decisões em aberto

> Parte da [documentação do Smart Line Scan](README.md). Estado em 23/10/2026. O que já foi entregue está no [histórico de versões](12-historico-de-versoes.md); aqui fica o que vem pela frente e o que ainda precisa ser decidido.

## 10.1 Ordem das frentes

1. **Modo Automático (PLC)** — completo pela tela e testado com o simulador de PLC (03/12/2026); falta a bancada com PLCSIM Advanced e PLC real. Ver [guia 16](16-coleta-plc-automatico.md).
2. **Rede/Multi-usuário em campo** — tudo pronto (backend em `0.0.0.0`, aba Servidor, firewall automático); falta o teste com um segundo PC real na planta.
3. **Relatórios: recortes período/planta** — hoje é uma linha + um dia. Só se o cliente pedir.
4. **Migração para a nuvem** — decidido o caminho; sem orçamento/prazo. Fase 0 pode começar quando houver folga.
5. **Multiplataforma (macOS/Linux)** — só planejamento.

## 10.2 Modo Automático — plano

> **Atualizado em 02/12/2026:** o desenho vigente está no [doc 16](16-coleta-plc-automatico.md) (tabelas de PLC configuráveis, [ADR 0012](adr/0012-tabelas-de-plc-configuraveis.md)). O texto abaixo é o plano de setembro; onde divergir, vale o doc 16.

**O que já existe** (`SmartLine.Plc`, `SmartLine.Core/Plc`): mapa do DB Weihenstephan (88 bytes, 22 pontos), parser puro `WsDataBlockParser`, `EstadoWs` como flags, `IPlcDataSource`, `S7DataSource` (S7netplus), `SimuladorRoteiro` (determinístico) e `SimuladorContinuo`, testes em `SmartLine.Tests/Plc`. Ver [ADR 0007](adr/0007-leitura-direta-s7-em-vez-de-ws-protocol.md).

**Decisões tomadas**
- Sessão diária automática por máquina, fechada e reaberta à meia-noite — reutiliza `Sessao` e o `OeeService`.
- Período sem comunicação **sai do tempo disponível** (igual ao IoT).
- Velocidade nominal: a do PLC quando > 0, senão a cadastrada.
- **Qualidade `null`** (as máquinas da Sanmartin não contam refugo) → OEE de dois fatores; não comparar diretamente com o Manual.
- Configuração de conexão por máquina gravada como **JSON** (suporta outros protocolos sem migration).
- Cliente e serviço de fundo ficam em `SmartLine.Plc`/`SmartLine.Iot` para entrarem no coletor local da nuvem.

**Peças que faltam** (ordem sugerida)
1. **Classificador** `EstadoWs × programa → rodando / Interna / Externa / fora do disponível`, com teste por tabela. Depende de levantar os valores de `WS_Cur_Mode_00100` e `WS_Cur_Prog_00200` (Networks 26 e 27 da FC). Tratar bit desconhecido explicitamente; `Nenhum` (boot) não é parada.
2. **Processador de leituras consecutivas**: diffs do contador → `ProducaoApurada`; transições de estado → `ParadaIniciada`/`Reclassificada`/`Encerrada`; exceção `PlcIndisponivelException` → `ComunicacaoPerdida`/`Restabelecida`. Puro, nos moldes de `EstadoMaquinaIot`, emitindo os **mesmos eventos** ([ADR 0006](adr/0006-eventos-de-coleta-comuns.md)).
3. **Reconexão com backoff** como decorator de `IPlcDataSource`.
4. **`BackgroundService`** de coleta: uma fila por máquina, relógio, consolidação a cada 5 min, virada do dia, retomada — reaproveitando `RegistradorColeta` e `RetomadaColetaService` (generalizar onde ainda assume WISE: `EnderecoIpWise`, canais).
5. **Modelo**: `TipoColeta.Automatico` já existe; `Acompanhamento` ganha a configuração de conexão (JSON) e qual TagId é o contador de produção (paletizadora = `TotalPaletes`, enchedora = `TotalGarrafas`).
6. **Endpoints e telas**: iniciar acompanhamento automático (escolher máquinas, IP do PLC, rack/slot, DB, TagId do contador), situação ao vivo, paradas sem classificação (mesma tela do IoT).
7. Bancada com um PLC real: PUT/GET habilitado, porta 102.

**Em aberto**: quem pode iniciar/finalizar (proposta: mesma política `Operacao` do IoT); timeout e política de reconexão (proposta: 90 s = sem comunicação, backoff 1→30 s); mapeamento `CodigoFalha` → `MotivoParada` (proposta: tabela por máquina do catálogo, editável como as regras IoT, com fallback "sem classificação").

## 10.3 Migração para a nuvem — resumo do plano

Decidido em 20/10: **caminho B** — coletor local na planta + servidor na nuvem (AWS preferida; Azure alternativa), uma nuvem para todos os clientes, PostgreSQL, fotos possivelmente fora do banco. Motivo: a Sanmartin ver todas as coletas sem exportar/importar. Internet das plantas não é confiável → o coletor mede sozinho e reenvia. Plano completo: documento "SmartLine — Plano de migração para a nuvem (coletor local + AWS)" no claude.ai (arquitetura, dono de cada dado, fila local, peças AWS, fases 0–4, oito decisões em aberto, riscos). Detalhe local em `claude/nuvem-andamento.md`.

**Fase 0 (sem nuvem, pode começar já)**: PostgreSQL em dev ao lado do SQLite; interface de arquivos (disco/S3) para fotos e folha timbrada; fuso do cliente nas consultas por dia; filtro por cliente em todos os endpoints.

**Decisão principal em aberto**: coletor com tela local (Manual funciona sem internet) ou só coleta. Recomendação: tela local só das operacionais.

## 10.4 Multiplataforma — resumo

Decidido em 20/10: **macOS como app nativo** (`.app`), Linux tanto faz (web ou app). PDF em Mac/Linux pode ficar com a caixa de impressão (`window.print()`). E-mail por `mailto:` depois. Clientes já podem usar pelo navegador em qualquer sistema.

Proposta técnica (a confirmar): casca desktop com **Photino.NET** substituindo o WinForms (um projeto para os três sistemas, mantendo o `servidor.txt`); assinatura e notarização Apple; testar cedo `window.print()` no WebKit; detecção de placa física por sistema (Linux `/sys/class/net/*/device`; Mac a definir) — se falhar, quebra a licença.

Pegadinhas a varrer: fuso por id do Windows (já tratado em `CalendarioColeta` com IANA primeiro), `\` em caminhos → `Path.Combine`, maiúsculas/minúsculas em imports e `wwwroot`, `Ping` sem privilégio no Linux, APIs Windows-only (`System.Management`, `Microsoft.Win32`, Interop Outlook), firewall por PowerShell → `ufw`/`firewalld`, Linux como servidor via systemd (`servidor.txt` vira variável do `.env`).

## 10.5 Decisões em aberto (todas)

| # | Decisão | Opções | Recomendação / estado |
|---|---|---|---|
| 1 | Senha do Desenvolvedor fixa × derivada | Fixa (fácil, mas se vazar abre todas as instalações e fica no binário) × derivada (atual) × derivada + consulta fácil | Manter derivada; se fixa, só hash forte de frase longa ([ADR 0009](adr/0009-senha-desenvolvedor-derivada.md)) |
| 2 | Dashboard e Relatórios seguirem a linha do topo | Sim (uma linha só) × seletor próprio (atual) | Perguntado em 19/10, sem resposta |
| 3 | Relatório: recortes sessão/período/planta | Implementar agora × esperar pedido | Esperar pedido; backend de período e planta não existe |
| 4 | Modo Automático — permissões, timeout, mapeamento de falhas | ver 10.2 | Propostas feitas em 10.2 |
| 5 | Nuvem — coletor com tela local? | ver 10.3 | Tela local só das operacionais |
| 6 | Multiplataforma — Photino × manter WinForms + web nos outros | ver 10.4 | Photino quando for a hora |
| 7 | ~~Alterações locais em `ImportLegacy/Program.cs` e `LicencaMiddleware.cs`~~ | Commitar × descartar | **Resolvida**: commitadas em 19/10 e 20/10 |
| 8 | Entidades `TipoMedicao`/`Medicao` e arquivos legados da raiz | Remover × manter | Remover numa migration de limpeza |
| 9 | Versão do sistema visível e log em disco | — | Fazer antes da próxima entrega a cliente ([9.7](09-operacao-e-manutencao.md#97-manutenibilidade--estado-atual-e-dívidas)) |

## 10.6 Pendências pequenas

- Relatório: conferir no Ctrl+P a 1ª folha da máquina com muitos motivos (~15).
- Ambiente de dev: `servidor.txt` do desktop com `localhost:5173`; `.env` da raiz com `MQTT_LOG_BRUTO=true` (voltar para `false` fora de bancada).
- Testar em campo um servidor com várias estações.
- Levantar `WS_Cur_Mode_00100` e `WS_Cur_Prog_00200` no PLC.

## 10.7 Documentos de acompanhamento

Os registros do dia a dia (o que mudou em cada data, decisões com o Manoel, pendências soltas) ficam em `claude/*.md` no claude.ai: `semi-automatico-iot-andamento.md`, `relatorio-andamento.md`, `nuvem-andamento.md`. Esta pasta `docs/` é a versão consolidada; quando uma decisão daqueles arquivos se firma, ela vem para cá (e, se for estrutural, vira ADR).
