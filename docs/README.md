# Documentação do Smart Line Scan

Esta pasta é a documentação consolidada do sistema: da arquitetura à manutenção, mais o manual do usuário. O [README da raiz](../README.md) é o resumo geral (o que o sistema é, como funciona e os modos de medição) para equipe, cliente e faculdade; cada modo tem o seu guia detalhado — [Manual](17-medicao-manual.md), [Semi Automático (IoT)](05-coleta-iot-semi-automatico.md) e [Automático (PLC)](16-coleta-plc-automatico.md); tudo o que é técnico — instalação, build, funcionalidades em detalhe, histórico e roadmap — está aqui.

## Guias

| # | Documento | Para quem | Responde |
|---|---|---|---|
| 1 | [Visão geral e arquitetura](01-visao-geral-e-arquitetura.md) | Quem chega ao projeto | O que é, stack, diagramas de contexto e contêineres, projetos da solução, fluxos principais, atributos de qualidade |
| 2 | [Modelo de domínio e dados](02-modelo-de-dominio-e-dados.md) | Dev backend | Entidades, relacionamentos, invariantes, banco SQLite, migrations, arquivos fora do banco |
| 3 | [API e segurança](03-api-e-seguranca.md) | Dev backend/frontend, integradores | Todos os endpoints com permissões, JWT, políticas, licença, o que não existe por decisão |
| 4 | [Frontend](04-frontend.md) | Dev frontend | Rotas, estado global, padrões obrigatórios (URL para o F5, cores, textos, trava de clique), páginas, ponte com o desktop |
| 5 | [Coleta IoT (Semi Automático)](05-coleta-iot-semi-automatico.md) | Dev, suporte de campo | WISE-4051, mapa S1–S8, mensagens, ciclo da coleta, sem comunicação, regras, serviço, diagnóstico |
| 6 | [Cálculo de OEE](06-calculo-de-oee.md) | Dev, quem explica números ao cliente | Fatias de tempo, fórmulas, quando é "—", produção por hora, diferenças entre modos, indicadores de linha |
| 7 | [Ambiente de desenvolvimento](07-ambiente-de-desenvolvimento.md) | Dev | Subir tudo, `.env`, convenções de trabalho e commit, checagens, migrations, testes, armadilhas |
| 8 | [Build, publicação e instalação](08-build-publicacao-e-instalacao.md) | Quem entrega e instala | `publicar-desktop.ps1`, pacote, servidor e estações, firewall, atualização |
| 9 | [Operação e manutenção](09-operacao-e-manutencao.md) | Suporte | Onde estão as coisas, backup/restauração, rotina, problemas conhecidos e solução, checklist de release, dívidas |
| 10 | [Roadmap e decisões em aberto](10-roadmap-e-decisoes-em-aberto.md) | Todos | Modo Automático, rede, nuvem, multiplataforma, decisões pendentes |
| 11 | [Manual do usuário](11-manual-do-usuario.md) | Auditores, administradores, cliente | Telas e fluxos sem termos técnicos |
| 12 | [Histórico de versões](12-historico-de-versoes.md) | Todos | O que entrou em cada versão, da mais nova para a mais antiga |
| 13 | [Catálogo de funcionalidades](13-catalogo-de-funcionalidades.md) | Equipe, suporte | Os três modos de medição e cada tela/recurso em detalhe, regra por regra (o antigo "Funcionalidades" do README) |
| 14 | [Requisitos e casos de uso](14-requisitos-e-casos-de-uso.md) | Analista, dev, faculdade | Atores, diagramas de casos de uso, especificações, requisitos funcionais e não funcionais, regras de negócio, rastreabilidade até código e testes |
| 15 | [Modelagem UML](15-modelagem-uml.md) | Dev, faculdade | Pacotes, componentes, classes, estados, sequência, atividades, implantação e estratégia de testes |
| 16 | [Coleta por PLC (Modo Automático)](16-coleta-plc-automatico.md) | Dev, suporte de campo | Tabelas de PLC, iniciar a medição, leitura S7, interpretação, serviço de coleta, campos extras, simulador de PLC; falta a bancada com PLC real |
| 17 | [Medição Manual](17-medicao-manual.md) | Todos | Como o auditor inicia, aponta e finaliza; trava por computador; trabalho sem servidor; o que é próprio do Manual no cálculo |

## Decisões arquiteturais

[`adr/`](adr/README.md) — um arquivo por decisão estrutural (SQLite, `.exe` único, broker embutido, mapa fixo do WISE, sem comunicação fora do OEE, eventos de coleta, S7 em vez de WS Protocol, licença, senha do Desenvolvedor, relatório, fatias de tempo). Decisão que muda ganha um ADR novo que substitui o anterior.

## Outros documentos

- [`Manual-Configuracao-WISE-4051.docx`](Manual-Configuracao-WISE-4051.docx) — configuração do aparelho pela tela web dele (também resumido em [5.3.1](05-coleta-iot-semi-automatico.md)).
- Versão para leitura e comentários no claude.ai, uma aba por guia: [Smart Line Scan — Documentação técnica](https://claude.ai/artifact/KnwXyj1zcLigTz6WyAMdRB). A fonte continua sendo esta pasta: corrija aqui primeiro e depois repasse ao doc.
- Especificações e planos no claude.ai: "Especificação do Modo Semi Automático (IoT)", "Plano de migração para a nuvem (coletor local + AWS)"; registros de andamento em `claude/*.md`.

## Como manter esta documentação

- **Mudou uma regra de negócio** (OEE, parada, coleta): atualize o guia correspondente e o [catálogo de funcionalidades](13-catalogo-de-funcionalidades.md) no mesmo commit (`docs:` ou junto do `feat:`/`fix:`); se a mudança altera o que o README da raiz resume (como funciona, modos de medição), ajuste lá também. O README da raiz é curto de propósito: o detalhe de cada modo fica no guia dele (5, 16 e 17).
- **Fechou uma versão ou entregou algo**: linha no [histórico](12-historico-de-versoes.md) (as entregas entre versões ficam em "Em desenvolvimento" até a próxima release).
- **Mudou uma decisão estrutural**: ADR novo em `adr/`, com "Substitui" apontando o anterior.
- **Endpoint novo ou alterado**: tabela em [3](03-api-e-seguranca.md).
- **Funcionalidade nova, regra de negócio nova ou nível de acesso alterado**: `UC`/`RF`/`RN` e a matriz de rastreabilidade em [14](14-requisitos-e-casos-de-uso.md); se mexe em entidade, estado da coleta, projeto da solução ou porta de rede, o diagrama correspondente em [15](15-modelagem-uml.md).
- **Tela nova ou fluxo novo**: [4](04-frontend.md) (dev) e [11](11-manual-do-usuario.md) (usuário).
- **Problema de campo resolvido**: linha nova na tabela de [9.4](09-operacao-e-manutencao.md#94-problemas-conhecidos-e-o-que-fazer).
- Datas no formato dd/mm/aaaa; termos fixos: Refugo, IoT, "paradas sem classificação", Smart Line Scan.
