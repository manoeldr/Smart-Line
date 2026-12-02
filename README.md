# Smart Line Scan

**Monitoramento e auditoria de linhas de produção industrial, com OEE calculado a partir do que acontece na máquina.**

O Smart Line Scan acompanha uma linha de envase — despaletizadora, lavadora, enchedora, rotuladora, encaixotadora, paletizadora — máquina por máquina: quanto produziu, quando parou, por que parou e qual é a eficiência real de cada uma e da linha. Serve para a auditoria presencial de um turno e para o acompanhamento contínuo da fábrica, com o resultado na tela em tempo real e num relatório em PDF para o cliente.

---

## Para que serve

- **Enxergar a linha ao vivo**: cada máquina com produção, refugo, tempo rodando e parado, situação atual e OEE, mais a máquina **crítica** (a que dita o ritmo da linha) em destaque. A mesma tela vai para uma TV no corredor, sem login.
- **Saber por que a linha parou**: toda parada tem início, fim, duração e um motivo — interno (da própria máquina), externo (falta de garrafa, bloqueio na saída, outra máquina) ou programado (troca de produto, refeição). O principal motivo de parada de cada máquina aparece no painel; o Pareto por motivo, no detalhe.
- **Medir a eficiência de verdade**: OEE, Disponibilidade, Performance e Qualidade calculados num lugar só, com o tempo sem comunicação fora da conta e sem "0 %" quando o número não existe.
- **Entregar ao cliente**: relatório em PDF do dia de uma linha, com resumo geral, V-Graph, indicadores, produção por hora, paradas e linha do tempo por máquina — em folha timbrada, exportado ou enviado por e-mail.

Funciona em **um computador servidor** na planta e quantas **estações** forem precisas (notebooks dos auditores), tudo num único programa para Windows que não depende de internet nem de banco de dados externo. Uma estação que perde o servidor continua apontando e envia o que gravou quando a conexão volta.

---

## Os modos de medição

O sistema tem três formas de coletar o que acontece na máquina. Todas alimentam a mesma **medição** (uma sessão por máquina), e por isso todas chegam aos mesmos indicadores, telas e relatório.

### Manual

O auditor acompanha a linha presencialmente, com o notebook. Ao iniciar a medição informa a velocidade nominal, a produção até então e a previsão de término; de hora em hora lança a leitura do contador da máquina e os campos extras daquela máquina (temperatura, pressão, o que o cliente quiser); a cada parada clica **Parada**, escolhe o motivo quando a máquina volta a rodar e, se quiser, tira uma foto. Não precisa de nenhum equipamento na máquina.

### Semi Automático (IoT)

Cada máquina recebe um módulo **Advantech WISE-4051** (um ou mais por máquina) ligado ao contador de produção, ao de refugo e aos sensores da linha — falta de garrafas na entrada, bloqueio na saída, falta de caixas. O WISE envia as leituras por Wi‑Fi para o servidor a cada 10 segundos e o sistema faz o resto, sem operador:

- **Produção** é a contagem de pulsos (com um multiplicador quando o contador conta caixas ou pacotes), gravada a cada 5 minutos.
- **Parada** é detectada quando o contador fica parado por um tempo configurável (padrão 60 s); o início é o instante do último incremento.
- **Motivo** vem das **regras de classificação** da máquina: cada regra diz qual combinação de sensores explica a parada (por exemplo, "sensor de entrada ativo = falta de garrafas"). A primeira causa identificada fica na parada; sem causa, ela conta como interna e pode ser classificada depois.
- **Sem comunicação**: 90 s sem notícia do WISE marcam o período como fora do ar. Esse tempo não conta nem como rodando nem como parado, e a produção feita nele aparece à parte.

A coleta é contínua: vira o dia à meia-noite e só termina quando alguém finaliza. O modo foi validado na bancada com o aparelho real.

### Automático (PLC) — em desenvolvimento

Leitura direta do controlador da máquina, pelo protocolo S7, de um bloco de dados no padrão **Weihenstephan** (contadores, estado, programa e falha). A camada de leitura está pronta e testada com simuladores; falta o serviço de coleta contínua e as telas. Vai reaproveitar toda a parte comum já construída para o Semi Automático (eventos, gravação, virada do dia, sem comunicação).

---

## Como os cálculos são feitos

A unidade de cálculo é a **medição** de uma máquina (um turno no Manual; um dia no IoT). O cálculo é um só, no servidor, e todas as telas apenas mostram o resultado.

### 1. O tempo é dividido em fatias

```
Tempo total = Fim − Início   (ou até agora, se a medição está em andamento)
            = Rodando + Parada interna + Parada externa + Parada programada + Sem comunicação

Tempo disponível = Total − Sem comunicação − Programada
Tempo rodando    = Disponível − Interna − Externa
```

Parada sem motivo conta como interna. As cinco fatias sempre somam o total — é um dos testes do sistema.

### 2. Os indicadores da máquina

| Indicador | Como é calculado |
|---|---|
| **Disponibilidade** | Rodando ÷ Disponível |
| **Performance** (Eficiência) | Produção real ÷ (Rodando × Velocidade nominal), no máximo 100 % |
| **Qualidade** | (Produção real − Refugo real) ÷ Produção real |
| **OEE** | Disponibilidade × Performance × Qualidade |
| **MTBF** | Tempo rodando ÷ número de paradas internas |
| **MTTR** | Tempo parado interno ÷ número de paradas internas |

- **Produção real** é a diferença entre a última e a primeira leitura (a "produção até então" informada no início não entra), descontada a produção feita sem comunicação. A **Produção exibida** nas telas é o contador da máquina, como ele está.
- Quando o número **não existe**, a tela mostra **"—"**, nunca 0 %: máquina sem contador de produção, medição que ainda não tem a segunda leitura (os primeiros minutos) ou máquina sem medição no período.

### 3. Os indicadores da linha

- A linha é representada pela **máquina crítica** (a mais lenta por projeto, a que limita a linha — normalmente a enchedora). OEE, Disponibilidade, Performance, Qualidade e Produção da linha são os dela. Se houver mais de uma crítica, vale a de pior OEE; sem crítica medindo, a de pior OEE entre as que contam produção.
- Refugo, tempo parado e número de paradas da linha são a **soma de todas as máquinas**.
- O **V-Graph** mostra a velocidade nominal de cada máquina na ordem da linha (numa linha bem dimensionada o desenho é um "V", com a crítica no fundo), o **ritmo real** de cada uma (ao vivo, a velocidade agora; no relatório, a média da medição = produção ÷ tempo rodando) e o **pico de produção** (a maior velocidade momentânea vista na medição).

### 4. Produção por hora

Cada barra é a diferença entre as leituras consecutivas dentro da hora (14:00 = 14:00–14:59). A hora em andamento aparece tracejada, a produção sem comunicação em cinza, e a velocidade nominal como linha de referência. A produção acumulada é comparada com a esperada (rodando × nominal) ao longo do turno.

As fórmulas foram validadas contra o sistema anterior da empresa, com dados reais importados. O detalhe (arredondamentos, casos limite, diferenças entre os modos) está em [Cálculo de OEE](docs/06-calculo-de-oee.md).

---

## O que o sistema entrega

| Tela | O que mostra |
|---|---|
| **Overview** | Linhas e máquinas do cliente ao vivo, indicadores da crítica, principal motivo de parada por máquina, produção por hora e V-Graph da linha; filtro por dia |
| **Painel de fábrica** | O Overview numa TV ou em qualquer navegador da rede, sem login, só das linhas em medição |
| **Medição** | Iniciar, apontar e finalizar a medição Manual; iniciar e acompanhar a coleta IoT |
| **Dashboard** | Visão Máquinas (uma medição por card) e visão Linha (indicadores, produção, paradas por hora e por motivo de todas as máquinas) |
| **Detalhe da máquina** | Todos os indicadores, gráficos de produção e paradas, linha do tempo de marcha/parada com motivos, histórico e fotos |
| **Relatórios** | PDF A4 do dia de uma linha, com blocos liga/desliga, folha timbrada, exportação e envio por e-mail |
| **Configurações** | Clientes, linhas e máquinas (velocidade nominal, sobrevelocidade, campos extras, motivos, regras IoT), usuários, dispositivos IoT, servidor/estação, exportação e importação |

Completam o sistema: níveis de acesso (Administrador, Auditor, Cliente, Desenvolvedor), licença por computador sem internet, atualização automática, exportação/importação entre computadores, importação do sistema anterior e uma Área do Desenvolvedor com logs, diagnóstico da coleta e um simulador de WISE para testar tudo sem hardware.

---

## Tecnologia, em uma linha

Backend em **ASP.NET Core 10** com **SQLite** (um arquivo, sem servidor de banco), frontend em **React + TypeScript**, broker **MQTT** embutido para os WISE, leitura **S7** para os PLCs, tudo empacotado num único `.exe` para Windows com janela nativa (WebView2). Mais de 480 testes automatizados, todos sem hardware.

---

## Documentação

A documentação técnica completa está em [`docs/`](docs/README.md):

| Para quem | Guias |
|---|---|
| Quem chega ao projeto | [Visão geral e arquitetura](docs/01-visao-geral-e-arquitetura.md) · [Catálogo de funcionalidades](docs/13-catalogo-de-funcionalidades.md) · [Histórico de versões](docs/12-historico-de-versoes.md) · [Roadmap](docs/10-roadmap-e-decisoes-em-aberto.md) |
| Usuários | [Manual do usuário](docs/11-manual-do-usuario.md) |
| Engenharia de software | [Requisitos e casos de uso](docs/14-requisitos-e-casos-de-uso.md) (atores, casos de uso, requisitos, regras de negócio, rastreabilidade) · [Modelagem UML](docs/15-modelagem-uml.md) (classes, estados, sequência, atividades, componentes, implantação, testes) |
| Desenvolvedores | [Ambiente de desenvolvimento](docs/07-ambiente-de-desenvolvimento.md) (como subir o projeto) · [Modelo de dados](docs/02-modelo-de-dominio-e-dados.md) · [API e segurança](docs/03-api-e-seguranca.md) · [Frontend](docs/04-frontend.md) · [Coleta IoT](docs/05-coleta-iot-semi-automatico.md) · [Cálculo de OEE](docs/06-calculo-de-oee.md) · [Decisões de arquitetura (ADR)](docs/adr/README.md) |
| Quem instala e dá suporte | [Build, publicação e instalação](docs/08-build-publicacao-e-instalacao.md) · [Operação e manutenção](docs/09-operacao-e-manutencao.md) |

---

## Licença

Todos os direitos reservados. Este software é proprietário e não pode ser copiado, modificado ou distribuído sem autorização expressa do autor.

© 2026 Manoel Rodrigues. Todos os direitos reservados.
