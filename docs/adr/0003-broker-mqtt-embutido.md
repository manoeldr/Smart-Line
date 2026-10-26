# ADR 0003 — Broker MQTT embutido no backend

**Status:** Aceito · **Data:** setembro/2026

## Contexto
O WISE-4051 publica por MQTT. Instalar e configurar um broker separado (Mosquitto) em cada planta é mais um serviço para o cliente manter e mais um ponto de falha fora do controle do sistema.

## Decisão
Embutir um broker **MQTTnet.Server** no próprio backend (`BrokerMqttService`, hosted service, porta `MQTT_PORTA` = 1883). Sem autenticação nem TLS (rede industrial fechada). As mensagens recebidas vão para uma `CaixaDeEntradaMqtt` consumida pelo `ColetaIotService`. O IP de origem da conexão identifica o WISE.

## Alternativas consideradas
- Mosquitto externo — descartado pela operação.
- WISE em modo HTTP push ("Private Server") — descartado: o formato é pior e o MQTT já dá connect/disconnect.

## Consequências
- Nenhuma dependência externa; a situação do broker aparece na Área do Desenvolvedor.
- O PC que recebe os WISE precisa da porta 1883 liberada no firewall.
- `MQTT_LOG_BRUTO=true` grava cada mensagem no log para diagnóstico de bancada.
- Testes rodam contra o broker real em memória.
