# ADR 0011 — Cinco fatias de tempo no OEE; externa desconta disponibilidade

**Status:** Aceito · **Data:** 21/10/2026 · **Substitui:** regra de 30/09/2026 (externa dentro do "rodando")

## Contexto
Até 21/10 a parada externa ficava dentro do tempo rodando e derrubava a Eficiência; o tempo sem comunicação não tinha fatia própria; o relatório recalculava tempos. Isso dava somas que não fechavam e OEE diferente do padrão da indústria.

## Decisão
`Tempo total = Rodando + Interna + Externa + Programada + Sem comunicação`. `Disponível = Total − Sem comunicação − Programada`; `Rodando = Disponível − Interna − Externa` é o único tempo rodando do sistema. `Disponibilidade = Rodando ÷ Disponível` (externa desconta). MTTR e MTBF só com **internas** (falha = interna); externas ganham "Intervalo médio entre externas". Telas e relatório exibem as fatias do backend sem recalcular. Teste `Fatias_SomamOTempoTotal`.

## Alternativas consideradas
- Manter externa fora da disponibilidade — descartado (não é OEE padrão e escondia o impacto da linha a montante/jusante).

## Consequências
- OEE histórico comparável ao padrão (com a ressalva do OEE de dois fatores no Automático).
- Mudança de número em relação a sessões antigas; comunicar ao cliente quando comparar períodos anteriores a 21/10.
