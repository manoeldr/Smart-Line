# ADR 0012 — Tabelas de PLC configuráveis em vez de layout fixo do bloco

**Status:** Proposto · **Data:** dezembro/2026

## Contexto
O [ADR 0007](0007-leitura-direta-s7-em-vez-de-ws-protocol.md) decidiu ler o DB por S7 e, junto, fixou no código o layout do bloco Weihenstephan da paletizadora (88 bytes, `WsDataBlockLayout`) e os estados (`EstadoWs`). Ao planejar a coleta (02/12/2026), o Manoel apontou que o endereço de cada dado muda de fabricante para fabricante, que na própria Sanmartin o DB das máquinas é diferente do DB dos transportes, e que o sistema pode ir para outros mercados além de bebidas. Além disso, a classificação de `Stopped`/`Idle`/`Prepared` dependia de informação do PLC ainda não levantada.

## Decisão
O que ler e como interpretar passa a ser **cadastro**: tabelas de PLC criadas em Configurações, sem número fixo, do zero ou por cópia. Cada tabela é **uma lista só, de linhas livres**, com o número do DB no cabeçalho. Cada linha tem: texto, obrigatório (ou escolhido ao iniciar a medição), tipo de dado, endereço dentro do DB e **"usar como"** (rodando, parada interna/externa/programada, produção, refugo, velocidades, código de falha ou só mostrar). A ordem das linhas é a prioridade entre os sinais de situação. Ao iniciar a medição escolhe-se a tabela e informa-se o IP; o DB vem da tabela, ajustável; o acompanhamento guarda cópia da tabela. O bloco Weihenstephan da Sanmartin vira a tabela padrão que acompanha o sistema. Detalhes no [doc 16](../16-coleta-plc-automatico.md).

Continua valendo do ADR 0007: leitura direta por S7 PUT/GET, uma requisição por ciclo.

## Alternativas consideradas
- Manter o layout fixo e variar só o número do DB — não cobre outro fabricante nem os transportes.
- Layout fixo com "endereços próprios" opcionais por medição — obrigaria a redigitar endereços a cada início e não resolve os textos e a classificação dos status.
- Um perfil por fabricante no código — cada caso novo exigiria versão nova do sistema.

- Duas listas (seis dados fixos + valores da variável de status) — foi a primeira implementação (02/12/2026). Descartada ao ver a tela: o usuário não distinguia "dados" de "status", os dados não eram customizáveis e os campos extras ficavam de fora.

## Consequências
- Máquina nova de outro fabricante = tabela nova, sem mexer no código.
- O que cada linha significa é escolha do usuário ("usar como"); o sistema não precisa conhecer os estados de cada fabricante.
- Campos extras (água, soda, CO2, energia) entram na mesma tabela, como linhas "só mostrar".
- O sinal de situação pode ser um Bool ou um número inteiro comparado com o "valor" da linha (acrescentado em 03/12/2026: é como o próprio bloco Weihenstephan informa o estado, e cobre o PLC que usa 1, 2, 3…).
- O leitor de bloco fixo de setembro (`WsDataBlockParser`, `EstadoWs`, `LeituraPlc`, `S7DataSource`) saiu: a leitura é pela tabela (`FonteS7` + `DecodificadorPlc`), e o bloco Weihenstephan virou a tabela padrão.
- Tabela errada produz dados errados sem erro aparente: por isso o "Testar leitura" antes de iniciar e o valor de status desconhecido visível no painel.
- Os simuladores obedecem à mesma tabela.
