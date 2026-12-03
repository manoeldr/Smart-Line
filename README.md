# Smart Line Scan

**Monitoramento e auditoria de linhas de produção industrial, com OEE calculado a partir do que acontece na máquina.**

O Smart Line Scan acompanha uma linha de envase máquina por máquina: quanto produziu, quando parou, por que parou e qual é a eficiência de cada uma e da linha. O resultado aparece na tela em tempo real e num relatório em PDF para o cliente.

---

## Como funciona

1. **Cadastro**: clientes, linhas e as máquinas de cada linha, com a velocidade nominal e os motivos de parada. Uma máquina é marcada como **crítica**: a que dita o ritmo da linha.
2. **Medição**: em cada máquina inicia-se uma medição, por um dos três modos abaixo. Ela registra a produção, o refugo e cada parada, com início, fim e motivo — interno (da própria máquina), externo (falta ou acúmulo na linha) ou programado.
3. **Indicadores**: a partir disso o sistema calcula **OEE = Disponibilidade × Performance × Qualidade**, além de MTBF e MTTR. O cálculo é um só, no servidor, igual para os três modos. A linha é representada pela máquina crítica.
4. **Telas e relatório**: Overview ao vivo (também numa TV, sem login), Dashboard, detalhe de cada máquina com gráficos e linha do tempo, e o relatório em PDF do dia.

Roda em **um computador servidor** na planta e em quantas **estações** forem precisas, num único programa para Windows, sem depender de internet nem de banco de dados externo.

---

## Os modos de medição

Os três alimentam a mesma medição, e por isso chegam aos mesmos indicadores, telas e relatório. Cada máquina da linha pode usar um modo diferente. Cada modo tem um guia detalhado, linkado no nome.

| Modo | De onde vêm os dados | Precisa de |
|---|---|---|
| **Manual** | O auditor lança a leitura do contador de hora em hora e marca cada parada com o motivo | Nada na máquina |
| **Semi Automático (IoT)** | Um módulo **WISE-4051** ligado ao contador e aos sensores da máquina envia as leituras por Wi‑Fi | Um WISE por máquina |
| **Automático (PLC)** | O sistema lê o próprio controlador da máquina, pela rede (S7) | Acesso de rede ao PLC |

**[Manual](docs/17-medicao-manual.md)** — Para a auditoria presencial. O auditor informa a produção e as paradas pelo notebook, e pode registrar campos extras e fotos.

**[Semi Automático (IoT)](docs/05-coleta-iot-semi-automatico.md)** — A produção é a contagem de pulsos do contador. A parada é detectada quando o contador fica parado por um tempo configurável, e o motivo vem de regras sobre os sensores (por exemplo, "sensor de entrada ativo = falta de garrafas").

**[Automático (PLC)](docs/16-coleta-plc-automatico.md)** — A situação da máquina, os contadores e outros dados vêm direto do PLC. O que ler e onde está cada dado fica numa **tabela de PLC** configurável, o que permite atender máquinas de fabricantes diferentes sem mudar o sistema. O motivo da parada é o próprio estado que o PLC informa.

Nos dois modos automáticos a coleta é contínua: vira o dia à meia-noite, só termina quando alguém finaliza, e o tempo **sem comunicação** fica fora da conta do OEE.

---

## Tecnologia

Backend em **ASP.NET Core 10** com **SQLite**, frontend em **React + TypeScript**, broker **MQTT** embutido para os WISE e leitura **S7** para os PLCs, tudo num único `.exe` para Windows. Mais de 800 testes automatizados, todos sem hardware: há simuladores de WISE e de PLC dentro do próprio sistema.

---

## Documentação

O detalhe de tudo está em [`docs/`](docs/README.md):

| Para quem | Guias |
|---|---|
| Quem chega ao projeto | [Visão geral e arquitetura](docs/01-visao-geral-e-arquitetura.md) · [Catálogo de funcionalidades](docs/13-catalogo-de-funcionalidades.md) · [Histórico de versões](docs/12-historico-de-versoes.md) · [Roadmap](docs/10-roadmap-e-decisoes-em-aberto.md) |
| Usuários | [Manual do usuário](docs/11-manual-do-usuario.md) |
| Cada modo de medição, em detalhe | [Manual](docs/17-medicao-manual.md) · [Semi Automático (IoT)](docs/05-coleta-iot-semi-automatico.md) · [Automático (PLC)](docs/16-coleta-plc-automatico.md) |
| Como os indicadores são calculados | [Cálculo de OEE](docs/06-calculo-de-oee.md) |
| Desenvolvedores | [Ambiente de desenvolvimento](docs/07-ambiente-de-desenvolvimento.md) · [Modelo de dados](docs/02-modelo-de-dominio-e-dados.md) · [API e segurança](docs/03-api-e-seguranca.md) · [Frontend](docs/04-frontend.md) · [Requisitos e casos de uso](docs/14-requisitos-e-casos-de-uso.md) · [Modelagem UML](docs/15-modelagem-uml.md) · [Decisões de arquitetura (ADR)](docs/adr/README.md) |
| Quem instala e dá suporte | [Build, publicação e instalação](docs/08-build-publicacao-e-instalacao.md) · [Operação e manutenção](docs/09-operacao-e-manutencao.md) |

---

## Licença

Todos os direitos reservados. Este software é proprietário e não pode ser copiado, modificado ou distribuído sem autorização expressa do autor.

© 2026 Manoel Rodrigues. Todos os direitos reservados.
