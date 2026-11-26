# 7. Ambiente de desenvolvimento e fluxo de trabalho

> Parte da [documentação do Smart Line Scan](README.md). Como subir o projeto do zero, as convenções e o dia a dia.

## 7.1 Requisitos

- **.NET 10 SDK** — `global.json` pede `10.0.302` com `rollForward: latestMinor`.
- **Node.js 20+** — só para o frontend.
- **Windows** para `SmartLine.Desktop` (WinForms/WebView2) e para o `publicar-desktop.ps1`. Backend, frontend e testes rodam em qualquer sistema.
- **WebView2 Runtime** no PC que roda o `.exe` (vem com o Windows 11; no Windows 10 pode ser preciso instalar).
- IDEs: Rider (backend), VS Code (frontend). Não há configuração compartilhada no repositório (`.idea/` e `.vscode/` no `.gitignore`).

## 7.2 Subir tudo em desenvolvimento

```bash
# 0. clonar
git clone https://github.com/manoeldr/Smart-Line.git && cd Smart-Line
# 1. .env na raiz (ver 7.3) — o mínimo é JWT_SECRET com 32+ caracteres
# 2. backend — migra o banco sozinho (não precisa de dotnet ef), broker MQTT na 1883, API na 5278, Swagger em /swagger
cd backend
dotnet run --project SmartLine.API/SmartLine.API.csproj
# 3. frontend — Vite na 5173 com proxy /api → 5278
cd ../frontend && npm install && npm run dev
# 4. licença: no primeiro acesso o sistema pede a chave do MAC deste computador
cd ../backend/SmartLine.LicenseGenerator && dotnet run -- <MAC_ADDRESS>
```

Não é necessário Docker nem PostgreSQL: o banco é um arquivo SQLite local, criado e migrado ao iniciar. Clientes, linhas e máquinas são cadastrados pela própria interface (Configurações).

O backend cria `admin`/`admin123` e o `desenvolvedor` na primeira subida (ver [8.3](08-build-publicacao-e-instalacao.md)); o projeto `backend/Seed` ficou só como utilitário antigo, com o caminho do banco no código.

Em Development o backend imprime no console a **senha do Desenvolvedor** deste computador.

**Simulador de WISE**: pela tela (Desenvolvedor → Simulador de WISE) ou pelo console:
`dotnet run --project SmartLine.SimuladorWise -- maquinas=4 intervalo=20 ritmo=600 pulso=1,1,1,84` (IPs `127.0.0.21`–`.24`; a 4ª conta caixas de 84 e precisa do multiplicador 84 no S2 da medição; `quedas=10` para ver quedas de comunicação logo). Comandos: `1 falta`, `1 semrede`, `1 auto`, `1 manual`, `todas parada`, `status`, `sair`. "Arquivo bloqueado por…" = instância antiga rodando (`Stop-Process -Id <n>`).

Cada máquina simulada publica de um IP próprio (`127.0.0.21`, `.22`…), cadastrado em Configurações → Dispositivos IoT (os do simulador interno já aparecem lá sozinhos). Por padrão as máquinas param sozinhas, em intervalos e por motivos sorteados, e a comunicação cai de vez em quando (rede ou WISE sem energia).

| Parâmetro | Padrão | O que faz |
|-----------|--------|-----------|
| `maquinas` | 2 | Quantos WISE simular (1 a 50) |
| `intervalo` | 20 | Segundos entre publicações |
| `ritmo` | 600 | Garrafas por minuto que a linha produz (um valor ou um por máquina) |
| `pulso` | 1 | Garrafas por pulso do contador, um por máquina: `pulso=1,1,1,84` faz a 4ª mandar ritmo÷84 pulsos/min. Cadastre o mesmo número como multiplicador da máquina no SmartLine |
| `auto` | sim | Paradas e quedas automáticas (`nao`: só por comando) |
| `rodando` / `paradaMin` / `paradaMax` | 10 / 1 / 5 | Minutos médios entre paradas e duração delas |
| `desligar` | sim | Quedas de comunicação automáticas |
| `http` | 80 | Porta da interface HTTP de cada WISE simulado (zerar contadores); `0` desliga |
| `esvaziamento` | 30 | Segundos que o contador ainda anda depois de uma falta na entrada (S8, S1), como o produto que ainda está dentro da máquina, e que demora a voltar quando a falta acaba; bloqueio na saída para na hora. `0` = imediato |
| `quedas` / `quedaMin` / `quedaMax` | 60 / 3 / 10 | Minutos médios entre quedas e duração delas |

Comandos no console (número da máquina ou `todas` + ação): `rodando`, `falta`, `minimo`, `saida`, `caixas`, `parada`, `desligar`, `semrede`, `reiniciar`, `auto`, `manual`, além de `status` e `sair`.

Dentro do backend, um WISE simulado **em medição segue a velocidade da medição** (26/11): o ritmo fica na nominal (oscilando até ±2 %), de vez em quando dá um pique de 20–60 s entre a nominal e a sobrevelocidade, e **nunca passa de nominal × (1 + sobrevelocidade)**; com mais de um WISE contando produção na mesma medição, a nominal é dividida entre eles; fora de medição vale o ritmo do formulário. E WISE simulados que estão **na mesma medição** (máquina com mais de um WISE) se comportam como uma máquina só: o comando ou a parada automática num deles põe o sensor nele e faz a contagem dos outros parar junto (com o esvaziamento) e voltar junto; no automático, só o de menor número sorteia as paradas e os outros acompanham. As quedas de comunicação continuam de cada aparelho.

**Desktop em dev**: `SmartLine.Desktop/bin/Debug/net10.0-windows/servidor.txt` com `localhost:5173` abre a janela apontando para o Vite.

## 7.3 Variáveis de ambiente (`.env`)

Carregado por `DotNetEnv`: primeiro ao lado do `.exe`, senão `../../.env` a partir do diretório atual (`dotnet run` na pasta `backend`). Nunca commitado.

| Variável | Padrão | Uso |
|---|---|---|
| `JWT_SECRET` | **obrigatória** | ≥ 32 caracteres; assina o token. |
| `JWT_EXPIRES_HOURS` | `8` | Validade do login. |
| `DATABASE_URL` | `Data Source=<pasta do exe>/smartline.db` | Connection string do SQLite. |
| `MQTT_HABILITADO` | `true` | `false` desliga o broker (estações). |
| `MQTT_PORTA` | `1883` | Porta do broker. |
| `MQTT_LOG_BRUTO` | `false` | `true` grava cada mensagem do WISE no log (bancada). |
| `WISE_HTTP_PORTA` / `WISE_HTTP_USUARIO` / `WISE_HTTP_SENHA` | `80` / `root` / `00000000` | Acesso HTTP aos WISE para zerar contadores. Iguais em todos os WISE da instalação. |
| `RELATORIO_URL_BASE` | vazio (o próprio backend) | Em dev: `http://localhost:5173` para o PDF headless abrir a tela do Vite. |
| `NAVEGADOR_PDF` | vazio (busca automática) | Caminho do Edge/Chrome. |
| `ASPNETCORE_ENVIRONMENT` | `Development` via `launchSettings.json` | Em produção o `.exe` não define → Production (sem Swagger, sem senha no log). |

`ASPNETCORE_URLS` não vai no `.env`: o `Form1` do desktop define `http://0.0.0.0:5278` ao subir a API.

## 7.4 Como trabalhamos (convenções com o Claude e entre pessoas)

- **Passo a passo**: uma página ou etapa por vez, cada uma com o seu commit.
- **Quem faz o quê**: o Claude cria e altera arquivos direto em `D:\Smart Line`; o Manoel roda os testes do backend e faz o commit; **push no fim do dia**, quando ele pedir. O Claude passa só `git add` + `git commit`.
- **Mensagens de commit**: Conventional Commits em português — `feat:`, `fix:`, `refactor:`, `test:`, `docs:`, `chore:`; escopo opcional (`feat(iot): …`). Ex.: `fix: modais voltam abertos depois do F5`.
- **Antes de `git add -A`**: conferir o `git status` e perguntar sobre arquivos de outro trabalho em andamento. (`ImportLegacy/Program.cs` e `LicencaMiddleware.cs`, que ficavam fora dos commits, já foram commitados em 19 e 20/10 e voltaram a ser arquivos comuns.)
- **Com arquivos apagados**: `git add -A <pastas>`.
- **Não compila na pasta do Claude**: o ambiente dele não tem .NET; quem builda e testa o backend é o Manoel. O frontend o Claude checa com `tsc` e `eslint` (abaixo).
- **Textos para o usuário** sem jargão técnico; termos fixos em [4. Frontend](04-frontend.md#textos).

## 7.5 Checagens antes do commit

Frontend (na pasta `frontend/`; pode passar de 1 min):
```bash
node node_modules/typescript/bin/tsc -p tsconfig.app.json --noEmit
node node_modules/eslint/bin/eslint.js src
```
O lint tem 9 avisos antigos em telas legadas; não aumentar.

Backend (na pasta `backend/`, **com o backend parado**):
```bash
dotnet build SmartLine.API/SmartLine.API.csproj
dotnet test SmartLine.Tests/SmartLine.Tests.csproj
dotnet test SmartLine.Tests/SmartLine.Tests.csproj --filter "FullyQualifiedName~Iot"   # só uma frente
```
Com o simulador de console rodando, use sempre o caminho do projeto: ele trava a DLL compartilhada e o `dotnet build` da solução inteira falha. 359 métodos (`[Fact]`/`[Theory]`), ≈ 414 casos executados em 23/10/2026 — todos devem passar.

## 7.6 Migrations

Com o backend **parado**, na pasta `backend/`:
```bash
dotnet ef migrations add <NomeDaMigration> --project SmartLine.Infrastructure --startup-project SmartLine.API
```
A migration é aplicada sozinha na próxima subida. Regras:
- Nome em PascalCase descrevendo o que muda (`EmailDoUsuario`, `SemComunicacaoNaProducao`).
- Enums são `int`: valores novos sempre no **fim** do enum.
- Cópia/transformação de dados existentes vai no `Up()` da migration (o Claude ajusta depois do `add`, se preciso). **Exceção:** quando a mesma migration altera uma coluna (`AlterColumn`, ex.: tornar anulável), no SQLite o EF reconstrói a tabela só no **fim** da migration e um `Sql()` na mesma migration roda antes, contra a tabela velha (deu `NOT NULL constraint failed` em 04/11). Nesse caso o `UPDATE` vai numa **segunda migration** só de dados, escrita à mão (copiar o `.Designer.cs` da anterior trocando o id e o nome da classe).
- Conferir `SmartLineDbContextModelSnapshot.cs` no diff.
- Mapeamento das entidades da coleta em `Data/Configurations/ColetaAutomaticaConfiguration.cs`; o resto por convenção.

## 7.7 Testes — como são organizados

| Pasta | Infra de teste | Cobre |
|---|---|---|
| `SmartLine.Tests/Iot` | `Cenario.cs` (motor puro), broker em memória, `FakeTimeProvider` | Motor de estados, regras, parser, broker, serviço de coleta, zerar, simulador, ping |
| `SmartLine.Tests/Infra` | `BancoEmMemoria`/`BancoEmArquivo` (SQLite), `AmbienteColetaIot`, `CenarioColeta` | Gravação, retomada, virada, sem comunicação, dashboard/detalhe/overview com coleta, regras padrão, perfil Desenvolvedor, export/import |
| `SmartLine.Tests/Plc` | — | Parser do DB, simuladores |
| raiz | — | `OeeServiceTests`, `ParadaServiceTests` |

Regras: teste novo para toda regra de negócio nova ou corrigida; nada de hardware, rede ou relógio real; cenários de tempo com `FakeTimeProvider` e `IntervaloVerificacao = Timeout.InfiniteTimeSpan` chamando a verificação na mão.

## 7.8 Banco de desenvolvimento

`backend/SmartLine.API/bin/Debug/net10.0/smartline.db`. Para investigar um dado: copie com `VACUUM INTO` (ou com o backend parado) e consulte com `sqlite3` (Python `sqlite3` serve). Nunca edite via SQL com o sistema aberto; nunca insira GUID à mão.

## 7.9 Armadilhas conhecidas

- **Endereço novo na API devolvendo `<!doctype…`** no front: era cache do navegador da resposta antiga (`index.html` do fallback). Desde 30/09 o `api.ts` usa `cache: 'no-store'`; se voltar, é porque alguma chamada não passou pelo `request()`.
- **Login vence em 8 h**: a tela vai para `/login?expirou=1` e volta para onde estava.
- **`dotnet build` falha com DLL em uso**: simulador de console ou pacote `.exe` aberto.
- **Zerar WISE dá 400/timeout no `.exe`**: `.env` do pacote sem as variáveis `WISE_*`, ou proxy do Windows — já tratado com `UseProxy = false` (22/10).
- **GUID minúsculo/FK constraint**: dado inserido via SQL bruto.
- **Hora deslocada no gráfico**: `DateTime` sem `Kind = Utc` em algum DTO novo — o conversor do DbContext cobre as entidades, não valores calculados à mão (`DateTime.Now` é proibido; use `UtcNow` ou `TimeProvider`).
- **Paradas fantasmas ao mudar Z**: Z precisa ser maior que o filtro de 10 s dos sensores no WISE.
- **Arquivos legados na raiz**: `build.sh`, `clean.sh` (caminhos de um Mac antigo) e `docker-compose.yml` (PostgreSQL) não são usados; candidatos a remoção.
