# ADR 0012 — Tabelas de PLC configuráveis em vez de layout fixo do bloco

**Status:** Proposto · **Data:** dezembro/2026

## Contexto
O [ADR 0007](0007-leitura-direta-s7-em-vez-de-ws-protocol.md) decidiu ler o DB por S7 e, junto, fixou no código o layout do bloco Weihenstephan da paletizadora (88 bytes, `WsDataBlockLayout`) e os estados (`EstadoWs`). Ao planejar a coleta (02/12/2026), o Manoel apontou que o endereço de cada dado muda de fabricante para fabricante, que na própria Sanmartin o DB das máquinas é diferente do DB dos transportes, e que o sistema pode ir para outros mercados além de bebidas. Além disso, a classificação de `Stopped`/`Idle`/`Prepared` dependia de informação do PLC ainda não levantada.

## Decisão
O que ler e como interpretar passa a ser **cadastro**: tabelas de PLC criadas em Configurações, sem número fixo, do zero ou por cópia. Cada tabela tem os **dados** (dado, obrigatório, tipo, endereço) e os **status** (valor, texto, conta como rodando / interna / externa / programada), mais a forma de ler o status (por bit ou por valor). Ao iniciar a medição escolhe-se a tabela e informa-se o IP e o número do DB; o acompanhamento guarda cópia da tabela. O layout Weihenstephan da Sanmartin vira a tabela padrão que acompanha o sistema. Detalhes no [doc 16](../16-coleta-plc-automatico.md).

Continua valendo do ADR 0007: leitura direta por S7 PUT/GET, uma requisição por ciclo, contrato `IPlcDataSource`.

## Alternativas consideradas
- Manter o layout fixo e variar só o número do DB — não cobre outro fabricante nem os transportes.
- Layout fixo com "endereços próprios" opcionais por medição — obrigaria a redigitar endereços a cada início e não resolve os textos e a classificação dos status.
- Um perfil por fabricante no código — cada caso novo exigiria versão nova do sistema.

## Consequências
- Máquina nova de outro fabricante = tabela nova, sem mexer no código.
- A classificação dos status é escolha do usuário na tabela; o sistema não precisa conhecer o significado de cada estado.
- `WsDataBlockParser` e `EstadoWs` deixam de ser o caminho de leitura; `LeituraPlc` encolhe para os dados da tabela; o `S7DataSource` passa a ler uma lista de endereços.
- Tabela errada produz dados errados sem erro aparente: por isso o "Testar leitura" antes de iniciar e o valor de status desconhecido visível no painel.
- Os simuladores obedecem à mesma tabela.
