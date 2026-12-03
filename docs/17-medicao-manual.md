# 17. Medição Manual

> Parte da [documentação do Smart Line Scan](README.md). É o modo em que o auditor acompanha a máquina presencialmente e registra o que acontece. O passo a passo para o usuário está no [Manual do usuário, 11.6](11-manual-do-usuario.md); as fórmulas, em [Cálculo de OEE](06-calculo-de-oee.md). Os outros modos: [Semi Automático (IoT)](05-coleta-iot-semi-automatico.md) e [Automático (PLC)](16-coleta-plc-automatico.md).

## 17.1 Visão geral

No Manual não há nenhum equipamento na máquina: quem informa a produção e as paradas é o auditor, pelo notebook. É o modo da auditoria presencial de um turno, e foi o primeiro do sistema — a medição (`Sessao`), as paradas, o cálculo de OEE, as telas e o relatório nasceram com ele e são os mesmos que os modos automáticos usam.

```mermaid
flowchart LR
    A[Auditor] -- inicia --> S[Medição da máquina]
    A -- leitura do contador<br/>a cada hora --> S
    A -- Parada / Marcha<br/>com o motivo --> S
    A -- leitura final --> S
    S --> O[OEE, telas e relatório]
```

Uma medição Manual é de **uma máquina** e de **um auditor**. Várias máquinas da mesma linha podem estar em medição ao mesmo tempo, cada uma num modo.

## 17.2 Iniciar

Medição → escolher a máquina → **Configurar medição** → forma **Manual**. Informa-se:

| Campo | O que é |
|---|---|
| Velocidade nominal | Unidades por hora. Vem do cadastro da máquina na linha e pode ser ajustada para esta medição |
| Sobre velocidade (%) | Quanto acima da nominal a máquina pode rodar |
| Produção até então | O número que o contador da máquina mostra agora. É a **primeira leitura**: a produção do turno é contada a partir dela |
| Campos extras | Quais campos da máquina serão anotados nesta medição (temperatura, pressão, consumo…). São cadastrados em Configurações → Máquina |
| Previsão de término | Obrigatória. É o que encerra uma medição esquecida aberta |

Máquina **sem contador de produção** não pede velocidade nem produção: a medição registra só as paradas.

Cada máquina só pode ter **uma medição em andamento**, em qualquer modo.

## 17.3 Durante a medição

- **Leituras**: a cada hora o auditor informa a **produção** (o número do contador, não a diferença), o **refugo** e os campos extras escolhidos.
- **Parada / Marcha**: ao clicar em **Parada**, a parada começa naquele instante. Ao voltar para **Marcha**, o sistema pede o **motivo** — escolhido da lista da máquina ou cadastrado ali mesmo (até 28 caracteres). O motivo tem um tipo: **interna** (da própria máquina) ou **externa** (falta ou acúmulo na linha).
- **Pausar**: parada **programada** (refeição, troca de produto). Os motivos de pausa são uma lista só da instalação, igual para todas as máquinas.
- **Foto**: com a máquina parada, dá para registrar uma foto da parada, pela câmera ou por arquivo.
- **Cronômetro**: mostra o tempo total da medição e o tempo parado acumulado.
- **Previsão de término**: cinco minutos antes aparece um aviso em qualquer tela do sistema, com as opções de estender ou finalizar.

A medição **continua de onde parou** se o auditor sair da tela, trocar de tela ou se o sistema reiniciar — inclusive o tempo da parada em curso, que é calculado pelo horário real de início.

## 17.4 Finalizar

**Finalizar medição** pede a **leitura final**: produção, refugo e campos extras. A sessão passa para o histórico e fica disponível no Dashboard, no detalhe da máquina e no relatório.

Um Administrador pode finalizar a medição de outro usuário.

## 17.5 A medição fica presa ao computador

A medição pertence ao **computador em que foi iniciada**. De outro computador, o mesmo usuário **vê** a medição (no Overview e em Medições em andamento), mas não consegue lançar leitura, registrar parada nem finalizar. Isso evita duas pessoas apontando a mesma máquina. Pelo computador servidor dá para operar qualquer medição.

## 17.6 Sem conexão com o servidor

O Manual é o único modo que funciona com a estação **sem o servidor**:

- Tudo o que o auditor registra — início, leitura, parada, foto, pausa, finalizar — tenta ir ao servidor. Se falhar por rede, fica **guardado no próprio computador** e a tela segue normalmente.
- Quando o servidor volta, os registros são enviados sozinhos, **na ordem** e com o **horário em que foram feitos**, não o do envio.
- Dá até para **iniciar** uma medição sem servidor, com as máquinas e os motivos carregados da última vez.
- Se o servidor recusar algum registro guardado (por exemplo, a medição foi finalizada por outra pessoa nesse meio-tempo), ele aparece numa lista na barra do topo, com o motivo, para tentar de novo ou descartar.

## 17.7 Como o Manual entra no cálculo

O cálculo é o mesmo dos outros modos ([Cálculo de OEE](06-calculo-de-oee.md)). O que é próprio do Manual:

| | Manual |
|---|---|
| Leituras de produção | A cada hora, pelo auditor |
| Início e fim da parada | Os cliques em Parada e Marcha |
| Motivo da parada | Escolhido pelo auditor |
| Refugo | Informado nas leituras |
| Sem comunicação | Não existe: não há aparelho para perder contato |
| Fim da medição | Finalizar, com a leitura final (ou a previsão de término) |
| Ritmo "agora" no V-Graph | Não há: usa-se a média da medição |

A **produção real** é a diferença entre a última e a primeira leitura; a "produção até então" informada ao iniciar não entra na conta. Parada sem motivo conta como interna.

## 17.8 Onde está no código

| O quê | Onde |
|---|---|
| Sessão, leituras, paradas, finalizar | `SmartLine.Infrastructure/Repositories`: `SessaoService`, `ParadaRegistroService`, `ProducaoService`, `LeituraExtraService` |
| Trava por computador | `IGuardaDeMedicao` |
| Telas | `frontend/src/pages/medicao/` (`SelecaoMaquina`, `TelaMedicao`, `MedicoesEmAndamento`) |
| Fila sem servidor | `frontend/src/services/fila.ts` |
| Cálculo | `SmartLine.Core/Services/OeeService` |
