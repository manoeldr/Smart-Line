# 3. API e segurança

> Parte da [documentação do Smart Line Scan](README.md). Controllers em `backend/SmartLine.API/Controllers`; políticas em `Autorizacao/Politicas.cs`.

## 3.1 Convenções

- Base: `http://<servidor>:5278/api`. Em desenvolvimento o Vite (`:5173`) faz proxy de `/api` para `:5278`.
- JSON com enums como **texto** (`JsonStringEnumConverter`): `"TipoColeta": "SemiAutomatico"`.
- Datas em ISO 8601 **UTC** com sufixo `Z`.
- Autenticação por `Authorization: Bearer <jwt>`. Erros: `401` sem token ou com token inválido (o frontend volta para o login), `403` sem permissão ou sem licença, `400` validação, `404` não encontrado.
- Swagger em `/swagger` apenas em Development.
- Toda rota `/api/*` exceto `/api/licenca/*` passa pelo `LicencaMiddleware`: sem licença ativa responde `403 {"mensagem":"Sistema não licenciado para esta máquina."}`. Arquivos estáticos (o frontend) são servidos mesmo sem licença, para a tela de ativação carregar.

## 3.2 Autenticação e autorização

### Login e token

`POST /api/auth/login` `{ login, senha }` → `{ token, usuario }`. O token (`AuthService`) carrega as claims `sub` (id), `nome`, `nivel`, `clienteId` e expira em `JWT_EXPIRES_HOURS` (padrão **8 h**), assinado com `JWT_SECRET` (HS256, mínimo 32 caracteres). O frontend guarda o token em `localStorage` e, ao receber `401`, grava a URL atual em `sessionStorage` e redireciona para `/login?expirou=1`.

Senhas de usuários comuns são BCrypt. O usuário de nível **Desenvolvedor** ignora o hash: a senha aceita é `ILicencaService.GerarSenhaDesenvolvedor(mac)` para qualquer placa física do computador onde o **backend** roda ([ADR 0009](adr/0009-senha-desenvolvedor-derivada.md)).

### Níveis e políticas

| Política | Níveis | Uso |
|---|---|---|
| *(sem política, só `[Authorize]`)* | todos, inclusive Cliente | Leitura: Overview, Dashboard, detalhe, relatório |
| `Operacao` | Administrador, Desenvolvedor, Auditor | Iniciar/finalizar coleta, classificar paradas, criar motivos, editar regras e textos das entradas |
| `AdministradorOuDesenvolvedor` | Administrador, Desenvolvedor | Usuários, cadastro/ping/entradas dos WISE, exportar/importar, folha timbrada |
| `Desenvolvedor` | Desenvolvedor | `api/dev/*` (logs, coleta, simulador, licença), apagar folha timbrada |

O perfil **Desenvolvedor é reservado**: `ConfiguracaoService` lança `PerfilReservadoException` (→ 403) se um Administrador tentar ver, editar, desativar ou atribuir esse nível. Regras de negócio adicionais (por exemplo, só o dono ou Admin/Desenvolvedor finaliza uma sessão Manual de outro usuário) ficam nos serviços, não nas políticas.

## 3.3 Endpoints

Legenda da coluna **Quem**: `*` = qualquer usuário logado · `Op` = política `Operacao` · `AD` = `AdministradorOuDesenvolvedor` · `Dev` = `Desenvolvedor` · `Chave` = chave de API de aplicação externa (`X-Api-Key`) · `—` = anônimo.

### Licença e autenticação

| Método e rota | Quem | O que faz |
|---|---|---|
| `GET /api/licenca/status` | — | `{ ativa, macAddress }`. Também usado pela estação para testar o servidor. |
| `POST /api/licenca/ativar` | — | `{ chave }` — aceita se bater com qualquer placa física do PC. |
| `POST /api/auth/login` | — | Login. |
| `POST /api/auth/recuperar-senha` | — | `{ login, codigo, novaSenha }`: troca a senha com o código de recuperação do dia (`ILicencaService.GerarCodigoRecuperacao(mac, login, dia)` = HMAC do segredo com `recuperacao|MAC|login|yyyy-MM-dd`; aceita hoje e ontem, qualquer placa física). Uma resposta de erro só. Não vale para Desenvolvedor. |
| `POST /api/dev/licenca/codigo-recuperacao` | Dev | `{ macAddress, login }` → código de hoje para aquela instalação (o mesmo do `LicenseGenerator <MAC> <login>`). |

### Painel de fábrica (sem login)

| Método e rota | Quem | O que faz |
|---|---|---|
| `GET /api/painel` | — | As linhas **em medição** no formato que os blocos do Overview consomem: a linha (como `clientes/{id}/linhas`) e a visão geral (como `dashboard/linhas/{id}/geral`, que já traz os fatores de OEE por máquina). Para a tela de TV (`pages/painel`). |

Único endpoint de negócio anônimo, e fechado por construção: **só GET**, **sem nenhum parâmetro** (o dia é sempre hoje, pelo relógio do servidor) e devolve apenas nome de cliente, linha e máquina, situação e números do dia — e só das linhas com alguma máquina medindo agora (sem medição, devolve lista vazia). Não há como pedir outro dia, outro cliente ou dado de cadastro por aqui. `PainelService` não calcula nada próprio: junta `IClienteService.GetLinhasAsync` (situação ao vivo, como o Overview) com `IDashboardService.GetLinhaGeralAsync` (indicadores, como a visão Linha); o controller acrescenta por cima a situação do motor e o WISE conectado, como o Overview faz. A licença continua valendo — o `LicencaMiddleware` bloqueia tudo em `/api` numa máquina não licenciada.

### Integrações com aplicações externas

| Método e rota | Quem | O que faz |
|---|---|---|
| `POST /api/v1/integracoes/visao/leituras` | Chave | `{ leituras: [{ id, equipamento, horario, contadores }] }`, de 1 a 500. Cada leitura é avaliada separadamente; resposta `{ aceitas, repetidas, recusadas: [{ id, motivo }] }`. `400` sem a lista, `401` sem chave válida, `413` acima de 500. |
| `GET /api/integracoes/chaves` | AD | Chaves de API, inclusive revogadas — nome, final, datas. Nunca o texto. |
| `POST /api/integracoes/chaves` | AD | `{ nome }` → gera a chave e devolve o texto dela (`chave`) **só nesta resposta**. |
| `DELETE /api/integracoes/chaves/{id}` | AD | Revoga; a chave para de valer na hora. |
| `GET /api/integracoes/visao/equipamentos`, `POST …`, `PUT …/{id}`, `DELETE …/{id}` | AD | Cadastro das câmeras: `{ codigo, nome?, linhaId?, depoisDaMaquinaLinhaId?, enderecoSistema?, chaveSistema? }` (vindo só a máquina de referência, a linha é a dela). Na edição, `chaveSistema` nula mantém a atual e vazia remove. Remover apaga as leituras do equipamento. |
| `GET /api/visao/equipamentos?linhaId=` | * | Situação de cada câmera (de uma linha, na ordem em que estão nela, ou de todas): contadores da leitura mais recente, `semComunicacao` (nunca enviou ou mais de 90 s sem leitura), `temCamera`, e quem zerou por último. |
| `GET /api/visao/equipamentos/{id}/estatisticas?inicio=&fim=` | * | Quanto a câmera contou no período (até 31 dias): `totais` por tipo e `porHora` (hora cheia em UTC, só as que tiveram leitura). Calculado por `ContagemVisao` a partir dos acumulados: diferença entre leituras; contador que voltou = zerado. |
| `POST /api/visao/equipamentos/{id}/zerar` | Op | Manda o sistema de visão zerar os contadores da câmera e registra quem zerou. `502` com `mensagem` se ele recusar ou não responder em 10 s (não há nova tentativa); `400` se o equipamento não tem o endereço do sistema de visão. |
| `GET /api/visao/equipamentos/{id}/camera?modo=` | * | A imagem da câmera, repassada do sistema de visão: vídeo MJPEG se houver, senão a foto (`modo=video`/`modo=imagem` força um deles). O cabeçalho `X-SmartLine-Camera` diz qual veio. `502` se o sistema de visão não entregar. |
| `GET /api/dev/simulador-visao`, `POST …/ligar`, `POST …/desligar` | Dev | Sistema de visão simulado: `{ cameras, intervaloSegundos, garrafasPorMinuto, tombadasPercentual }`. Ligar cadastra os equipamentos `SIM-VISAO-01…` apontando para o simulador. |
| `POST /api/dev/visao-simulada/api/v1/equipamentos/{codigo}/zerar`, `GET …/video`, `GET …/imagem` | Chave | O simulador visto de fora: os endpoints que o contrato pede **do sistema de visão**, com a chave do simulador. `404` com ele desligado. |

A rota que a aplicação externa chama tem **versão** (`v1`) e é a parte pública do contrato de integração com o sistema de visão; mudança que quebre quem já envia sai como `v2`. Ela não tem `[Authorize]`: quem chama não é um usuário, e no lugar do login vale a chave de API (`ExigeChaveDeApiAttribute`, um filtro de autorização que responde `401` antes de o corpo ser lido). A conferência do formato fica em `SmartLine.Integracoes` (`ValidadorLeituraVisao`: `id` UUID, código do equipamento, `horario` ISO 8601 **com fuso** e no máximo 5 minutos no futuro, contadores inteiros ≥ 0 com `em_pe` e `tombadas`); o que depende do banco (equipamento cadastrado, `id` repetido) fica em `LeiturasVisaoService`. Recusas vão para o log.

No sentido inverso, `ClienteSistemaVisao` chama o sistema de visão em `{enderecoSistema}/api/v1/equipamentos/{codigo}/zerar`, `/video` e `/imagem`, com a `chaveSistema` do equipamento em `X-Api-Key`, sem proxy do Windows e com 10 s de tempo limite (no vídeo, só até a resposta começar). A tela nunca fala direto com o sistema de visão: a chave fica no servidor. Cada tela que abre a imagem abre uma conexão própria com o sistema de visão (ainda não há compartilhamento). O simulador (`SimuladorVisao`) entrega as leituras pelo mesmo `ReceptorLeiturasVisao` e atende zerar e imagem por HTTP de verdade, neste mesmo backend — ao zerar, manda antes a última leitura com os valores finais, como o contrato exige.

### Clientes, linhas e Overview

| Método e rota | Quem | O que faz |
|---|---|---|
| `GET /api/clientes` | * | Todos os clientes (o frontend restringe a troca de cliente a Administrador/Desenvolvedor; Cliente e Auditor ficam no seu). |
| `GET /api/clientes/{id}` | * | Detalhe. |
| `GET /api/clientes/{id}/datas-com-sessao?linhaId=` | * | Dias com sessão (bolinhas dos calendários). |
| `GET /api/clientes/{id}/linhas?data=yyyy-MM-dd` | * | Linhas com máquinas e situação ao vivo; com `data`, a **sessão daquele dia** por máquina (`SessaoDia`). Base do Overview. |

### Configurações (CRUD)

| Método e rota | Quem | O que faz |
|---|---|---|
| `GET /api/configuracao/usuarios`, `PUT …/usuarios/{id}` | AD | Dev: lista completa e edita qualquer um. Administrador: `GET` devolve só a própria conta e `PUT` só aceita o próprio id (nome, login, e-mail, senha; nível/cliente/ativo ignorados). |
| `POST /api/configuracao/usuarios`, `DELETE …/usuarios/{id}` | Dev | Criar e remover usuários (23/11: só Desenvolvedor). |
| `GET/POST /api/configuracao/clientes`, `PUT/DELETE …/clientes/{id}` | * | Clientes. A restrição "Auditor só mexe em linhas" é feita na tela, não no backend. |
| `GET/POST /api/configuracao/linhas`, `PUT/DELETE …/linhas/{id}` | * | Linhas. |
| `GET/POST /api/configuracao/maquinas`, `PUT/DELETE …/maquinas/{id}` | * | Máquinas do catálogo (`quantidadeWise` no DTO). |
| `PUT /api/configuracao/maquinas/{id}/quantidade-wise` | * | `{quantidade}` (1–4): quantidade de WISE dedicados para a máquina. |
| `GET /api/configuracao/motivos-planejados`, `POST …` `{nome}`, `PUT …/{id}` `{nome}`, `DELETE …/{id}` | GET: *; demais: Admin/Dev | Motivos de paradas planejadas da instalação (aba Geral). `POST` com texto já existente devolve o existente; `DELETE` inativa. `POST /api/maquinas/{id}/motivos-parada` com `tipo: Planejada` cai na mesma lista. |
| `GET/POST /api/configuracao/maquinas/{maquinaId}/campos`, `PUT/DELETE /api/configuracao/campos/{id}` | * | Campos extras. |
| `GET/POST /api/configuracao/linhas/{linhaId}/maquinas` | * | Máquinas da linha (`MaquinaLinha`). |
| `PUT/DELETE /api/configuracao/linhas/{linhaId}/maquinas/{maquinaLinhaId}` | * | Editar (velocidade, crítica, mede produção, Z — recarrega a coleta em andamento) / remover. |
| `PATCH /api/configuracao/linhas/{linhaId}/maquinas/reordenar` | * | Ordem por drag-and-drop. |
| `GET /api/maquinas/{id}/motivos-parada` | * | Motivos da máquina. |
| `POST /api/maquinas/{id}/motivos-parada`, `DELETE /api/maquinas/motivos-parada/{motivoId}` | Op | Criar/remover motivo (nome limitado a 28 caracteres). |
| `GET /api/configuracao/modelo-relatorio`, `GET …/imagem` | * | Folha timbrada e margens. |
| `POST /api/configuracao/modelo-relatorio`, `PUT …/margens` | AD | Enviar imagem / margens. |
| `DELETE /api/configuracao/modelo-relatorio` | Dev | Remover folha timbrada. |

### Medição Manual

| Método e rota | Quem | O que faz |
|---|---|---|
| `POST /api/sessoes` | * | Inicia sessão (velocidades, campos extras, produção até então, previsão de término). |
| `GET /api/sessoes/{id}` | * | Sessão com produções, paradas e leituras. |
| `GET /api/sessoes/ativa-do-usuario` | * | Sessão Manual em andamento do usuário logado — reconstrói a tela após F5/reinício. |
| `PATCH /api/sessoes/{id}/estender` | * | Nova previsão de término. |
| `PATCH /api/sessoes/{id}/fechar` | * | Encerra sem leitura final (interno). |
| `PATCH /api/sessoes/{id}/finalizar` | * (dono, Admin ou Dev) | Finaliza com leitura final. |
| `POST /api/producoes` | * | Leitura de produção/refugo (valor do contador). |
| `POST /api/leituras-extra` | * | Valores dos campos extras. |
| `POST /api/paradas` | * | Abre parada (motivo opcional). |
| `PATCH /api/paradas/{id}/fechar` | * | Fecha a parada (motivo, se faltava). |
| `POST /api/paradas/{id}/foto` (multipart) | * | Grava a foto em `ImagesStopReason/…` e salva `FotoPath`. |
| `GET /api/paradas/foto/{*caminho}` | * | Devolve a imagem. |

### Coleta Semi Automática (IoT)

| Método e rota | Quem | O que faz |
|---|---|---|
| `GET /api/coleta-iot/canais` | * | Mapa fixo S1–S8 (tipo, função, descrição). |
| `GET /api/coleta-iot` | * | Coletas em andamento (com situação ao vivo). |
| `GET /api/coleta-iot/maquina/{maquinaLinhaId}` | * | Situação ao vivo de uma máquina (bloco da coleta). |
| `GET /api/coleta-iot/maquina/{maquinaLinhaId}/ultima-configuracao` | * | WISE, entradas e multiplicadores da última medição IoT da máquina (o Configurar medição abre preenchido); 204 se nunca mediu. |
| `POST /api/coleta-iot/iniciar` | Op | Inicia acompanhamento (`IniciarAcompanhamentoRequest`): `maquinaLinhaId`, `enderecoIpWise`, `velocidadeNominal`, `sobreVelocidade`, `canais[] {canal, multiplicador}` (contadores e sensores marcados), `producaoInicial` e, na máquina com mais de um WISE, `wises[] {numero, enderecoIp, canais[]}` (aí `enderecoIpWise`/`canais` são ignorados). Tenta zerar os contadores de cada WISE por HTTP; devolve `avisoContadores` se não conseguir (diz qual WISE). |
| `POST /api/coleta-iot/{acompanhamentoId}/finalizar` | Op | Grava a produção pendente e encerra. |
| `GET /api/coleta-iot/paradas/pendentes?maquinaLinhaId=&linhaId=&clienteId=&desde=&ate=&limite=200` | * | Paradas de coleta automática sem motivo. |
| `PUT /api/coleta-iot/paradas/{paradaId}/motivo` | Op | Classifica/reclassifica (gera histórico). |
| `GET /api/coleta-iot/paradas/{paradaId}/historico` | * | Histórico de classificação. |
| `GET /api/dispositivos-iot` | Op | WISE cadastrados + conectados sem cadastro, com situação (conectado/desconectado/em uso). |
| `POST /api/dispositivos-iot`, `PUT/DELETE …/{id}` | AD | Cadastro (ping antes de adicionar; não remove/altera IP em uso). |
| `GET /api/dispositivos-iot/entradas?ip=` | AD | Valores ao vivo dos 8 canais (Validar entradas). |
| `POST /api/dispositivos-iot/ping` | AD | "WISE conectado"/"desconectado". |
| `GET /api/dispositivos-iot/status` | AD | Situação do broker. |
| `GET /api/maquinas/{maquinaId}/entradas-wise` | * | Textos das entradas da máquina. |
| `PUT …/entradas-wise`, `POST …/entradas-wise/restaurar-padrao` | Op | Editar/restaurar textos. |
| `GET /api/regras-classificacao/catalogo/{maquinaId}` | * | Regras padrão da máquina. |
| `PUT …/catalogo/{maquinaId}`, `POST …/catalogo/{maquinaId}/restaurar-padrao` | Op | Salvar/restaurar — recarrega a coleta em andamento. Cada regra leva `numeroWise`; o conjunto devolve `quantidadeWise` da máquina. |
| `GET /api/regras-classificacao/maquina-linha/{maquinaLinhaId}` | * | Regras efetivas da máquina da linha (personalizadas ou herdadas). |
| `PUT …/maquina-linha/{id}`, `DELETE …/maquina-linha/{id}` | Op | Personalizar / remover personalização. |

### Dashboard, detalhe e relatórios

| Método e rota | Quem | O que faz |
|---|---|---|
| `GET /api/dashboard/linhas/{linhaId}?inicio=&fim=` | * | Visão Máquinas: um card por máquina com os números exatos de uma sessão. O switch "Só em medição" filtra na tela. |
| `GET /api/dashboard/linhas/{linhaId}/geral?inicio=&fim=` | * | Visão Linha: indicadores da máquina crítica, somas, paradas por hora/motivo por máquina. Também alimenta os gauges do Overview. |
| `GET /api/maquinas-linha/{maquinaLinhaId}/ultima-sessao-detalhe` | * | Detalhe da sessão ativa ou da última. |
| `GET /api/sessoes/{sessaoId}/detalhe` | * | Detalhe de uma sessão específica (`SessaoDetalheDto`: OEE, fatias de tempo, produção por hora, linha do tempo, trechos sem comunicação, `IntervaloMedioExternasMs`). |
| `POST /api/relatorios/pdf` | * | Gera o PDF da tela de Relatórios no servidor (Edge/Chrome headless) a partir de `{ linhaId, data, produto, responsavelCliente, blocos, maquinas? }` (`maquinas` = ids das máquinas da linha escolhidas, separados por vírgula; ausente = todas as com medição finalizada no dia). |

### Exportação e importação

| Método e rota | Quem | O que faz |
|---|---|---|
| `POST /api/export-import/exportar` | AD | `.zip` com `dados.json` + fotos, por categoria. |
| `POST /api/export-import/previa` (multipart) | AD | Contagem por categoria antes de importar. |
| `POST /api/export-import/importar` (multipart) | AD | Upsert por Id. |

### Atualização

| Método e rota | Quem | O que faz |
|---|---|---|
| `GET /api/atualizacao?forcar=` | AD | Última release do repositório de atualizações (`AtualizacaoService`, cache de 3 h, singleton) + `maquinasMedindo`. Só consulta: a troca de arquivos é do aplicativo local (ponte `atualizar` → `atualizacaoAndamento`/`atualizacaoErro`), que só aceita URL HTTPS do GitHub e confere que o zip tem os dois `.exe` antes de trocar qualquer coisa. |

### Área do Desenvolvedor

| Método e rota | Quem | O que faz |
|---|---|---|
| `GET /api/dev/logs?depoisDe=&nivel=&texto=&maximo=` | Dev | Últimas 2.000 linhas do log em memória (só o que é novo). |
| `GET /api/dev/wises` | Dev | Todo WISE visto pelo broker desde a subida. |
| `GET /api/dev/simulador`, `POST …/ligar`, `POST …/desligar`, `POST …/maquinas/{n}/comando` | Dev | Simulador de WISE dentro do backend (`n = 0` = todas). |
| `GET /api/dev/licenca`, `POST /api/dev/licenca/gerar` | Dev | Placas de rede deste PC; chave + senha do Desenvolvedor para um MAC. |
| `GET /api/dev/licenca/instalacoes`, `POST …`, `DELETE …/{id}` | Dev | Caderninho de instalações do suporte: identificação + MAC. A chave e a senha vão na listagem **derivadas do MAC** (`InstalacoesRegistradasService`), nunca gravadas. MAC normalizado e único por registro (`MacAddress`, em `Core/Licenciamento`). |

## 3.4 Segurança — o que existe e o que não existe

**Existe**

- JWT com expiração; BCrypt para senhas; políticas por nível no backend (não só na tela).
- Licença offline por HMAC-SHA256 do MAC, com `LicencaMiddleware` bloqueando a API inteira sem ativação ([ADR 0008](adr/0008-licenca-hmac-mac.md)).
- Perfil Desenvolvedor reservado e com senha derivada, impossível de alterar pelo banco.
- Validação de dono/nível em operações sensíveis nos serviços.
- Medição em andamento presa ao computador que a iniciou (`IGuardaDeMedicao`): o aplicativo manda `X-SmartLine-Computador` em toda chamada, a sessão guarda `IniciadaNoComputador`, e produção, leitura extra, parada, foto, estender, fechar e finalizar recusam com 403 vindo de outra estação. O servidor (nome igual ao dele, conexão loopback ou IP da própria placa) opera qualquer uma; sessão sem computador gravado segue liberada.
- Chave de API para aplicações externas (`X-Api-Key`): 192 bits aleatórios, gravada só como SHA-256, mostrada uma vez, revogável. Vale apenas nas rotas marcadas com `ExigeChaveDeApi` — não substitui o login em nenhuma outra.
- O painel de fábrica (`GET /api/painel`) é anônimo **de propósito** e é o único assim fora da licença e do login: quem está na rede do servidor vê a produção de hoje, mas não alcança histórico, cadastro nem nenhuma escrita (ver a observação na seção 3.3).

**Não existe (por decisão, dado o contexto de rede industrial fechada)**

- HTTPS: a API é HTTP puro na porta 5278 (`app.UseHttpsRedirection()` está no pipeline, mas nenhum endpoint HTTPS é configurado em produção). Uma exposição fora da LAN exigiria um proxy reverso com TLS.
- CORS: o frontend é servido pelo mesmo processo. Por isso a aba Servidor usa a ponte do WebView2 para testar outro servidor.
- Autenticação no broker MQTT (o WISE publica sem usuário/senha) e no acesso HTTP ao WISE (credenciais únicas da instalação no `.env`).
- Rate limiting, auditoria de login, bloqueio por tentativas.

**Segredos**: `JWT_SECRET`, `WISE_HTTP_SENHA` no `.env` (fora do git). O segredo da licença está **embutido no código** (`LicencaService.Segredo` e `LicenseGenerator`); o binário .NET descompila com facilidade — ver riscos em [10. Roadmap](10-roadmap-e-decisoes-em-aberto.md).
