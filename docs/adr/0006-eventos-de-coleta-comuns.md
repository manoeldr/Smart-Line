# ADR 0006 — Interpretação pura emitindo eventos; gravação comum a IoT e PLC

**Status:** Aceito · **Data:** setembro/2026

## Contexto
O Semi Automático e o Automático têm fontes diferentes (sensores por MQTT × bloco de dados S7), mas o que precisam gravar é o mesmo: produção consolidada, paradas com motivo, períodos sem comunicação, virada do dia.

## Decisão
Separar em duas camadas com uma fronteira de **eventos** (`SmartLine.Core/Coleta/EventosColeta.cs`: `ProducaoApurada`, `ParadaIniciada`, `ParadaReclassificada`, `ParadaEncerrada`, `ComunicacaoPerdida`, `ComunicacaoRestabelecida`, `ContadorReiniciado`). Quem interpreta (`EstadoMaquinaIot`; futuro classificador do PLC) é **puro**: não lê relógio, banco nem rede; o tempo entra por parâmetro. Quem registra (`RegistradorColeta`) só consome eventos.

## Alternativas consideradas
- Serviço monolítico por modo — descartado (duplicaria virada, consolidação e gravação).

## Consequências
- Horas de operação são testadas em milissegundos com `FakeTimeProvider`.
- O Modo Automático deve emitir os **mesmos eventos** para reutilizar `RegistradorColeta`, a virada e o OEE.
- `ColetaIotService` mantém **uma fila por máquina** porque o estado puro não é thread-safe.
- O cliente WS/S7 e o serviço de fundo do Automático devem ficar em `SmartLine.Plc`/`SmartLine.Iot` para entrar num futuro "coletor local" sem retrabalho.
