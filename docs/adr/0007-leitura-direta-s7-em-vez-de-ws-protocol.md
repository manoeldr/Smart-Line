# ADR 0007 — Leitura direta do DB via S7 (PUT/GET) em vez de WS Protocol

**Status:** Aceito · **Data:** setembro/2026

## Contexto
A primeira hipótese do Modo Automático era falar **Weihenstephan Standard (WS Protocol)** com o PLC: TCP na porta 5000/50000, mensagens de 8 bytes, um TagId por dado. Ao estudar o projeto TIA Portal das máquinas da Sanmartin, viu-se que não há servidor WS no PLC: existe um **DB** com a nomenclatura Weihenstephan (`WS_Total_Pallet_50001`, `WS_Cur_State_00300`…), populado por uma FC — o padrão é vocabulário, não serviço de rede.

## Decisão
Ler o DB inteiro (**88 bytes**, 22 pontos UDInt/Real, big-endian) de uma vez via **S7 PUT/GET** com S7netplus. Parser puro `byte[88] → LeituraPlc` (`WsDataBlockParser`, `WsDataBlockLayout`); `EstadoWs` como **flags** (potências de 2). Contrato `IPlcDataSource` (uma instância por máquina, conexão preguiçosa, reutilizável, não thread-safe, timestamp UTC) desacopla o coletor da comunicação; `S7DataSource` é a implementação real e há dois simuladores.

## Alternativas consideradas
- Implementar cliente WS Protocol — não há servidor para falar.
- OPC UA — não disponível nos PLCs atuais; o contrato permite adotar depois.

## Consequências
- Estado, alarme e contador vêm sempre do **mesmo instante** (uma leitura).
- Depende de PUT/GET habilitado no PLC e da porta 102 acessível.
- O que falta (classificação estado × programa, processamento de leituras consecutivas, reconexão com backoff, `BackgroundService`, configuração por máquina em JSON, telas) está no [doc 10](../10-roadmap-e-decisoes-em-aberto.md).
