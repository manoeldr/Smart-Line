# 6. Cálculo de OEE e indicadores

> Parte da [documentação do Smart Line Scan](README.md). Implementação única em `backend/SmartLine.Core/Services/OeeService.cs`; testes em `SmartLine.Tests/OeeServiceTests.cs`. As fórmulas foram validadas contra o `calculations.py` do sistema legado com dados reais importados.

## 6.1 Princípio

**Um cálculo só.** `OeeService.Calcular(sessao, velocidadeNominal, medeProducao, periodosSemComunicacao)` devolve um `OeeResultado`; Overview, Dashboard, detalhe da máquina e relatório **só exibem** esses números. Nenhuma tela refaz tempos ou percentuais.

A unidade de cálculo é a **Sessão** (uma medição Manual, ou um dia de coleta IoT). Indicadores de linha derivam das sessões das máquinas (seção 6.6).

## 6.2 Fatias de tempo ([ADR 0011](adr/0011-fatias-de-tempo-oee.md))

```
Tempo total = Fim − Início            (Fim = agora, se em andamento)
            = Rodando + Parada interna + Parada externa + Parada programada + Sem comunicação
```

| Fatia | Como é apurada |
|---|---|
| **Sem comunicação** | Soma dos `PeriodoSemComunicacao` recortados pelo intervalo da sessão (o aberto vai até o fim). Só IoT. |
| **Programada** | Paradas com motivo `Planejada` (fechadas + a em curso). |
| **Interna** | Paradas com motivo `Interna` **ou sem motivo** (`Parada.TipoEfetivo`). |
| **Externa** | Paradas com motivo `Externa`. |
| **Disponível** | `Total − Sem comunicação − Programada` |
| **Rodando** | `Disponível − Interna − Externa` — o **único** "tempo rodando" do sistema |

Teste `Fatias_SomamOTempoTotal` garante que as cinco fatias somam o total.

## 6.3 Indicadores da sessão

| Indicador | Fórmula | Observações |
|---|---|---|
| **Disponibilidade** | `Rodando ÷ Disponível × 100` | Internas **e** externas descontam (mudou em 21/10/2026; antes externa não penalizava). |
| **Produção exibida** | `Quantidade` da **última** leitura | É o contador da máquina, não uma soma. |
| **Refugo exibido** | `Refugo` da última leitura | |
| **Produção real do turno** | `última − primeira − produção sem comunicação` (≥ 0) | Uso interno. A primeira leitura é a "produção até então". |
| **Refugo real** | idem com `Refugo` | |
| **Performance (Eficiência)** | `ProduçãoReal ÷ (RodandoHoras × VelocidadeNominal) × 100`, limitada a **100 %** | **Indisponível (`null`)** se `MedeProducao = false` ou se a sessão tem **menos de duas leituras**. |
| **Qualidade** | `(ProduçãoReal − RefugoReal) ÷ ProduçãoReal × 100` | 100 % quando não há produção ou refugo real. No Modo Automático ficará `null` (máquinas sem contagem de refugo). |
| **OEE** | `Disponibilidade × Performance × Qualidade` (frações) × 100 | **`null` sempre que Performance for `null`.** |
| **MTTR** | `Tempo interno ÷ nº de paradas internas` | "Falha" = parada interna; externas não entram (bug corrigido em 2026). |
| **MTBF** | `Rodando ÷ nº de paradas internas` | |
| **Intervalo médio entre externas** | `Rodando ÷ nº de paradas externas` | `SessaoDetalheDto.IntervaloMedioExternasMs`. |
| **Contagens** | nº de paradas total, internas, externas, programadas | |

Arredondamento: percentuais com 1 casa; tempos em ms inteiros.

### Por que `null` e não 0 %
Um 0 % "calculado" é indistinguível de "deu zero mesmo". Casos sem OEE: máquina sem contador físico; sessão sem segunda leitura (os primeiros minutos de uma medição, quando só há a produção até então); máquina sem sessão no período. A tela mostra "—". Na visão Linha, uma máquina sem OEE **nunca** é a referência — antes, uma medição recém-iniciada virava a "pior" e zerava a linha inteira (bug corrigido em 23/10).

## 6.4 Produção por hora

- Cada barra é a **diferença** entre apontamentos consecutivos dentro da hora, no **início** da hora (14:00 = 14:00–14:59). Toda hora da sessão aparece, mesmo zerada (`ProducaoPorHora`, backend).
- Produção feita **sem comunicação** aparece em cinza empilhada (modal da máquina) ou somada numa barra só "produção bruta" (relatório), dividida pelas horas do período em proporção ao tempo.
- Hora em andamento tracejada. Velocidade nominal como linha de referência.
- Produção acumulada × esperada: utilitário `utils/producaoAcumulada.ts`.

## 6.5 Diferenças entre os modos

| | Manual | Semi Automático (IoT) | Automático (PLC) |
|---|---|---|---|
| Leituras de produção | A cada hora, pelo auditor | A cada 5 min, consolidadas | A cada 5 min, consolidadas (o PLC é lido a cada segundo) |
| Início da parada | Clique em "Parada" | Último incremento do contador | Instante em que o sinal de situação saiu de "rodando", confirmado depois de Z |
| Motivo | Escolhido no modal | Regras sobre sensores (primeira causa) | O sinal de parada que o PLC informa (primeira causa), pelo texto da linha na tabela de PLC |
| Sem comunicação | Não existe | Fora do OEE | Fora do OEE |
| Refugo | Informado nas leituras | Contador S3 | Linha "Refugo" da tabela de PLC, se houver |
| Velocidade nominal | Da sessão | Da sessão | Da sessão |
| Fim da sessão | Finalizar (leitura final) | Virada à meia-noite ou finalizar | Virada à meia-noite ou finalizar |

O detalhe de cada modo está em [Medição Manual](17-medicao-manual.md), [Coleta IoT](05-coleta-iot-semi-automatico.md) e [Coleta por PLC](16-coleta-plc-automatico.md).

## 6.6 Indicadores de linha (`DashboardService`, visão Linha e Overview)

- **Máquina de referência**: a **crítica** com OEE calculável; se houver mais de uma crítica, a de pior OEE; sem crítica com sessão, a de pior OEE entre as que medem produção. OEE, Disponibilidade, Eficiência, Qualidade e Produção da linha são os dela.
- **Refugo, tempo parado e número de paradas**: soma de todas as máquinas.
- Paradas por hora e por motivo: por máquina, lado a lado (não empilhadas), com quantidade e tempo (`TempoParadoMaquinaDto.Quantidade`).
- Máquina sem sessão no período: OEE/Performance `null`.

## 6.7 Checklist para mudar o cálculo

1. Alterar só `OeeService` (e `DashboardService` se for regra de linha).
2. Atualizar/adicionar teste em `OeeServiceTests` (inclusive `Fatias_SomamOTempoTotal`).
3. Conferir com uma sessão real importada do legado se o resultado continua batendo onde a regra não mudou.
4. Registrar a mudança aqui, na seção "Como os cálculos são feitos" do README da raiz (versão resumida), no [catálogo de funcionalidades](13-catalogo-de-funcionalidades.md) e, se for estrutural, num ADR.
5. Conferir as telas que mostram as fatias (relatório "Resumo geral", página da máquina com 16 quadros) — elas exibem o que o backend manda, mas rótulos novos precisam caber (~138 px).
