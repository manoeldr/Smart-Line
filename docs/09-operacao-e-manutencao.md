# 9. Operação e manutenção

> Parte da [documentação do Smart Line Scan](README.md). Para quem dá suporte a uma instalação: onde olhar, como fazer backup, o que fazer quando algo dá errado.

## 9.1 Onde estão as coisas numa instalação

| O quê | Onde |
|---|---|
| Programa | pasta do `SmartLine.Desktop.exe` (ex.: `C:\SmartLineScan`) |
| Banco | `smartline.db` (+ `-wal`, `-shm`) na mesma pasta |
| Fotos | `ImagesStopReason/` na mesma pasta |
| Configuração | `.env`, `servidor.txt` |
| Logs | Desenvolvedor → **Logs** (últimas 2.000 linhas desde que o backend subiu; somem ao reiniciar). Não há arquivo de log em disco. |
| Processos | `SmartLine.Desktop.exe` (janela) e `SmartLine.API.exe` (backend, oculto). Fechar a janela encerra o backend. |
| Portas | 5278 (API/tela), 1883 (MQTT), ICMP (ping aos WISE) |
| Licença | tabela `Licencas` no banco; chave amarrada ao MAC |

## 9.2 Backup e restauração

**Nunca copie o `smartline.db` com o sistema aberto** — em modo WAL a cópia pode sair corrompida ou sem as últimas gravações.

Opção A (sistema fechado): feche a janela, confira que `SmartLine.API.exe` saiu, copie `smartline.db` (os `-wal`/`-shm` somem ao fechar direito).

Opção B (sistema aberto, cópia consistente), com `sqlite3` ou Python:
```sql
VACUUM INTO 'C:\Backups\smartline-2026-10-23.db';
```
```python
import sqlite3; sqlite3.connect(r"C:\SmartLineScan\smartline.db").execute(r"VACUUM INTO 'C:\Backups\smartline-2026-10-23.db'")
```

Copie também `ImagesStopReason/` e o `.env`. No PC do cliente normalmente **não há Python nem `sqlite3`**: lá, use a opção A (fim do expediente) ou Configurações → Exportar (todas as categorias) como cópia de segurança. Onde houver Python, uma tarefa agendada diária com o comando acima, guardando 30 dias, resolve até existir o backup automático (dívida 3 abaixo).

**Restaurar**: fechar o sistema, trocar `smartline.db` pela cópia (apagar `-wal`/`-shm` antigos), repor `ImagesStopReason/`, abrir. A licença vem junto no banco (é do mesmo MAC).

**Levar dados para outro PC**: não copie o banco (a licença não vale lá); use Exportar/Importar.

## 9.3 Rotina de verificação (sugestão semanal)

1. Overview: nenhuma máquina IoT com borda amarela ("Sem comunicação") sem explicação.
2. Configurações → Dispositivos IoT: todos os WISE "conectados"; nenhum "conectado sem cadastro" inesperado.
3. Desenvolvedor → Logs com filtro "avisos e erros": nada recorrente.
4. Desenvolvedor → Coleta: filas sem acúmulo; "última mensagem" recente em todas as coletas.
5. Espaço em disco (fotos crescem).
6. Backup do dia existe.

## 9.4 Problemas conhecidos e o que fazer

| Sintoma | Causa provável | O que fazer |
|---|---|---|
| Tela de **ativação** depois de atualizar | Pacote republicado sem preservar o banco, ou MAC mudou (placa trocada) | Restaurar backup do banco; ou gerar nova chave para o MAC mostrado |
| **"Sistema não licenciado"** na estação | A estação está apontando para um servidor sem licença, ou para si mesma | Conferir `servidor.txt` da estação e a licença do servidor |
| Estação **não conecta** (aviso "Servidor não encontrado" ao abrir) | IP errado, servidor fechado, firewall sem a 5278, IP do servidor mudou (DHCP) | Configurações → Servidor → Testar conexão; fixar IP do servidor; Liberar firewall |
| WISE **"desconectado"** / card amarelo | Wi-Fi do WISE, IP do PC mudou, porta 1883 bloqueada, WISE configurado com "Private Server" em vez de iSensing MQTT | Ping pelo sistema; conferir Cloud do WISE; firewall 1883; Desenvolvedor → Coleta → "WISE vistos pelo broker" (se o IP aparece ali, rede e MQTT estão certos) |
| WISE conectado mas **sem produção** | Canal errado no modo (DI em vez de Counter), DCOM sem 0 V comum, multiplicador zerado, canal não marcado na medição | Validar entradas; conferir modo DI/Counter e o jumper −Vs/DCOM; refazer a medição com os canais certos |
| **Parada sem classificação** sempre | Sensor acusa no nível oposto ao da regra; Z menor que o filtro do sensor | Trocar a condição da regra para "Sensor normal" (ou vice-versa); Z ≥ 60 s |
| Aviso **"contadores do WISE não zeraram"** | `.env` sem `WISE_HTTP_*`, senha do WISE diferente, firmware que ignora o PATCH | A medição funciona mesmo assim (produção é diferença); ajustar `.env`; conferir `http://<ip>/di_value/slot_0/ch_1` |
| Produção **absurda** (milhões) | Multiplicador da medição × pulsos já multiplicados (ex.: 84 na medição e `pulso=84` no simulador invertido) | Conferir multiplicador: garrafas por **pulso**; no simulador, `pulso=N` faz a máquina mandar ritmo÷N pulsos |
| **OEE "—"** | Máquina sem contador (`MedeProducao=false`), sessão com uma leitura só (recém-iniciada), sem sessão no dia | Comportamento esperado; ver [6. OEE](06-calculo-de-oee.md#63-indicadores-da-sessão) |
| Hora dos gráficos **deslocada** | `DateTime` sem UTC em algum DTO; relógio do PC errado | Conferir relógio/fuso do Windows; reportar |
| **Exportar PDF** falha pelo navegador | Edge/Chrome não encontrado no servidor; `RELATORIO_URL_BASE` apontando para dev | `NAVEGADOR_PDF` no `.env`; em produção deixar `RELATORIO_URL_BASE` vazio. No `.exe` o PDF sai pela WebView2, sem depender disso |
| **E-mail** não abre com anexo | Só "novo Outlook" instalado (sem MAPI) | O sistema cai em `mailto:` + abre a pasta com o PDF para arrastar |
| **"Arquivo bloqueado"** ao publicar | Pacote ou simulador aberto | O script encerra; senão `Stop-Process -Name SmartLine.API,SmartLine.Desktop` |
| Dados sumiram após **importar** | Importação é upsert, não apaga — mas regras espelham a origem (a que sumiu lá sai aqui) | Conferir a prévia antes de importar; restaurar backup |
| Log cheio de `Advantech/.../data` | `MQTT_LOG_BRUTO=true` esquecido | Voltar para `false` e reiniciar |

## 9.5 Diagnóstico pela Área do Desenvolvedor

Entrar como `desenvolvedor`. A senha é derivada do MAC do **servidor**: aba Licença de outra instalação ou `LicenseGenerator`.

- **Logs**: filtro tudo / avisos e erros / só erros, texto, atualização a cada 2 s, "seguir o fim", exceção abre ao clicar. Filtros ficam na URL.
- **Coleta**: broker (porta, conectados, processadas/descartadas/perdidas); coletas em andamento como o motor as vê; WISE vistos pelo broker.
- **Simulador**: reproduz qualquer cenário sem hardware (parada por sensor, sem rede, sem energia, reinício do contador).
- **Licença**: placas de rede deste PC; gera chave + senha para um MAC (serve para ativar outra máquina do cliente no local).

## 9.6 Checklist de release

Antes de publicar um pacote para um cliente:
1. `git status` limpo do que vai sair; commit com mensagem convencional.
2. Frontend: `tsc` e `eslint` sem erros novos.
3. Backend: `dotnet test` — todos passando.
4. `.env` de produção sem `MQTT_LOG_BRUTO=true`, sem `RELATORIO_URL_BASE`; com `WISE_HTTP_*`.
5. `.\publicar-desktop.ps1 -Zip`.
6. Teste de fumaça no pacote: abrir, login, Overview carrega; iniciar e finalizar uma medição Manual; se IoT, ligar o simulador e ver produção chegar; exportar um PDF.
7. Atualizar o README (seções afetadas e Roadmap) e, se mudou regra de negócio, o doc correspondente aqui.
8. Entregar o zip com a lista do que mudou e instruções de atualização ([8.4](08-build-publicacao-e-instalacao.md#84-atualizar-uma-instalação-existente)).

## 9.7 Manutenibilidade — estado atual e dívidas

**Pontos fortes**: Core sem dependências; um cálculo de OEE; coleta pura e testada; convenções de UI centralizadas (`styles/`, tokens de cor); textos na língua do usuário; documentação viva no README.

**Dívidas conhecidas** (ordem sugerida de ataque):
1. **Sem log em disco** — logs somem ao reiniciar; um `ILoggerProvider` para arquivo rotativo ao lado do `LogEmMemoria` resolve.
2. **Sem versão exposta** — exibir a versão do assembly na aba Licença/About.
3. **Sem backup automático** — tarefa agendada ou `BackgroundService` noturno com `VACUUM INTO`.
4. **Segredo da licença no código** e senha dev derivada dele ([ADR 0008](adr/0008-licenca-hmac-mac.md), [0009](adr/0009-senha-desenvolvedor-derivada.md)).
5. **Entidades legadas** `TipoMedicao`/`Medicao` sem uso; `build.sh`, `clean.sh`, `docker-compose.yml` na raiz; `CampoData.tsx` já removido (16–19/10).
6. **9 avisos antigos de lint** no frontend.
7. ~~`ImportLegacy` e `LicencaMiddleware` com alterações locais fora do git~~ — resolvido: commitados em 19/10 (`LicencaMiddleware`) e 20/10 (`ImportLegacy`).
8. **Pegadinhas de portabilidade** (fuso por id do Windows já tratado em `CalendarioColeta`; caminhos com `\`; `System.Management`; Interop Outlook) — ver multiplataforma no [doc 10](10-roadmap-e-decisoes-em-aberto.md).
9. **Testes de frontend**: não existem (só `tsc`/`eslint`); candidatos: `utils/*.ts` puros (`tempo`, `timelineParadas`, `producaoAcumulada`, `partesMaquina`).
