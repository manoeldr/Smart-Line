# ADR 0004 — Mapa fixo de entradas do WISE no código; sem polaridade fixa

**Status:** Aceito · **Data:** setembro/2026; polaridade revista em 19/10/2026

## Contexto
Todos os WISE da Sanmartin são ligados do mesmo jeito (S2/S5/S6 produção, S3 refugo, S1/S4/S7/S8 sensores). Tornar isso cadastro por aparelho abriria espaço para configuração inconsistente entre máquinas e estações.

## Decisão
O mapa S1–S8 é **constante no código** (`MapaWise`/`DefinicaoCanal`). Trocar a ligação de um sensor é mudança de **versão**, não de configuração. O que é configurável por medição: quais contadores estão marcados e seus multiplicadores, e quais sensores estão ligados. Desde 19/10 **não há polaridade por canal**: ativo = 1, normal = 0 em todos; se a falha é com o sensor ativo ou normal é a **regra de classificação** da máquina que diz.

## Alternativas consideradas
- Mapa por WISE no cadastro — descartado (inconsistência; o exportar/importar teria de carregar isso).
- Polaridade fixa por canal (versão até 18/10) — descartada: sensores NA/NF variam por instalação e a regra já expressa isso.

## Consequências
- Textos das entradas por máquina (`TextoEntradaWise`) são só rótulo.
- `DefinicaoCanal.NivelAlarme = true` em todos; `EstaEmAlarme` passou a significar "está ativo" (nome histórico mantido).
- Na instalação, quem tem sensor que acusa em 0 troca a condição da regra para "Sensor normal".
