# ADR 0005 — Período sem comunicação fica fora do OEE

**Status:** Aceito · **Data:** 01/10/2026

## Contexto
Quando o WISE (ou, no futuro, o PLC) silencia, não há evidência de que a máquina parou. Tratar o silêncio como parada criaria paradas fantasmas e derrubaria a Disponibilidade por falha de rede; tratar como "rodando" inflaria o indicador.

## Decisão
Depois de 90 s sem mensagem, abre-se um `PeriodoSemComunicacao`. Esse tempo **sai do tempo disponível**: nem rodando nem parado. A parada em curso é fechada no instante da última mensagem. Na volta, a produção feita no período (diferença dos contadores) é gravada numa leitura marcada `SemComunicacao` e **não entra** em Performance nem Qualidade — mas a Produção total exibida continua sendo o contador. Na tela: cinza, "Fora do OEE".

## Alternativas consideradas
- Sem comunicação = parada Interna — descartado (falha de rede não é falha da máquina).
- Ignorar e deixar o tempo como rodando — descartado (OEE inflado).

## Consequências
- `OeeService` recebe os períodos e os recorta pelo intervalo da sessão.
- O relatório mostra "Sem comunicação" como fatia explícita.
- O Modo Automático herda a mesma regra.
- Se um contador voltou do zero durante a queda, a produção do período não é recuperável (`ProducaoNaoRecuperada`), sem alarde na tela.
