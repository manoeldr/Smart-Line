# 4. Frontend

> Parte da [documentação do Smart Line Scan](README.md). Código em `frontend/src`.

## 4.1 Stack e build

React 19 + TypeScript 6 + Vite 8, Tailwind CSS v4 (plugin `@tailwindcss/vite`), React Router 7, Recharts 3, @dnd-kit. Scripts (`package.json`): `npm run dev` (Vite em `:5173` com proxy `/api → :5278`), `npm run build` (`tsc -b && vite build` → `dist/`), `npm run lint`.

Em produção, `dist/` é copiado para `backend/SmartLine.API/wwwroot` e servido pelo próprio backend com fallback para `index.html` (SPA). O `wwwroot` está no `.gitignore`.

## 4.2 Rotas e áreas

`router.tsx`:

| Rota | Página | Área (`data-area` no `<html>`) |
|---|---|---|
| `/painel` | `pages/painel` (sem login, fora do `Layout`) | operacional |
| `/login` | `pages/login` | operacional |
| `/overview` (padrão) | `pages/overview` | operacional |
| `/medicao` | `pages/medicao` | operacional |
| `/dashboard` | `pages/dashboard` | operacional |
| `/relatorios` | `pages/relatorios` | operacional |
| `/visao/estatisticas`, `/visao/imagem` | `pages/visao` (seção **Visão** do menu; `/visao` leva à Imagem) | operacional |
| `/configuracao` | `pages/configuracao` (abas por `?aba=`) | configuracao |
| `/desenvolvedor` | `pages/desenvolvedor` (abas) | desenvolvedor |

Em `/`, o router decide entre o sistema e o painel: **dentro do `.exe`** (servidor e estações, pelo `noDesktop()`) ou em **localhost** (o próprio servidor e o `npm run dev`) segue para `/overview`; de qualquer outro endereço — alguém da rede digitando o IP do servidor no navegador — redireciona para `/painel`. As demais rotas continuam acessíveis pelo link "Entrar" do painel.

Antes de qualquer rota o router consulta `GET /api/licenca/status`; sem licença, mostra `pages/ativacao`. `ProtectedRoute` exige token; `Layout` monta `Sidebar` + `Topbar` + `Outlet`. Indicador de carregamento único: `components/Carregando.tsx` (a engrenagem da marca girando no sentido horário, sem texto; `tamanho` 16 em linha, 28 numa área) — não escrever "Carregando..." nas telas. O menu (`Sidebar`) tem os grupos **Operação** (Medição, Relatórios), **Monitoramento** (Overview, Dashboard) e **Sistema** (Configurações, Desenvolvedor); mostra Configurações só para Administrador/Auditor/Desenvolvedor e Desenvolvedor só para o nível Desenvolvedor, e é recolhível pela engrenagem (`smartline.menu.recolhido`).

## 4.3 Estado global

- **`AuthContext`**: `usuario` (decodificado do JWT), `token`, `clienteId` e `linhaId` globais, `login`, `logout`, `setClienteId`, `setLinhaId`. O **cliente e a linha escolhidos no topo** valem para Overview e Medição; o último cliente fica em `smartline.ultimoCliente` e a última linha por cliente em `smartline.ultimaLinha.<clienteId>`. Administrador/Desenvolvedor trocam cliente e linha; Auditor/Cliente só a linha (`ClienteSelectorModal`).
- **`ThemeContext`**: tema claro/escuro em `smartline.tema`, aplicado no `index.html` antes do primeiro desenho (sem piscar).
- **Filtro de data do topo** (`Topbar` + `DateFilterModal`): um dia só, começando em hoje; bolinha nos dias com sessão (`GET /api/clientes/{id}/datas-com-sessao`). Overview, Dashboard e Relatórios leem esse dia.
- **`components/SessaoGlobal/Watcher`**: observa a sessão Manual ativa em qualquer tela para o contador regressivo de término (5 min antes da previsão, com estender/finalizar).

Não há biblioteca de estado (Redux, Zustand…): cada página busca seus dados pelos `services/` e mantém estado local; o que precisa sobreviver ao F5 vai para a URL.

## 4.4 Padrões obrigatórios

### Estado na URL para o F5 (`hooks/useParametroUrl.ts`)
Tudo que está "aberto" numa tela — modal, aba, item em edição, painel escolhido — fica em `?nome=valor`. Trocar de página pelo menu limpa os parâmetros. Exemplos: `?maquina=` (+ `?sessao=`, `editarParada`, `historicoParada`), `?semMotivo=1`, `?configurar=`, `?aba=`, `?editar=`, `?linha=`/`?semi=`, `?validar=`/`?ping=`, `?painel=`, `?blocos=`. Modais de **ação** (confirmar, motivo da parada, leitura final, filtros) **não** entram. Modal novo que abre um item deve seguir o padrão. A rolagem de cada página é mantida por `hooks/useManterRolagem.ts` (`smartline.rolagem`).

### Chamadas HTTP (`services/api.ts`)
Sempre pelo `request<T>()` (ou `fetchAutenticado()` para arquivos): injeta o JWT, usa `cache: 'no-store'` e, em `401`, salva onde o usuário estava e redireciona para o login (a promessa nunca resolve, para nenhuma tela mostrar erro no meio). Um service por domínio (`sessaoService`, `coletaIotService`, `dashboardService`…), nunca `fetch` direto nas páginas.

### Trava síncrona contra clique duplo
`if (status === 'X') return` lendo `state` pode ser burlado por dois cliques antes do re-render. Botões que gravam (Salvar, Parada, Marcha) usam **também** uma `useRef` como trava síncrona. Aplicar em qualquer botão novo que faça `POST`.

### Cores e tema (`index.css`)
- **Neutros com nome**, que trocam com o tema: `fundo`, `superficie`, `superficie-2/3`, `campo`, `borda`, `borda-forte`, `borda-suave`, `texto`, `texto-2/3/4`. Usar `bg-superficie`, `text-texto-2`, `border-borda`… **Nunca** `zinc-*`/`blue-*` direto nas telas nem `dark:`.
- **Cor de destaque por área** (`accent-*` + `accent-fg` para texto sobre o cheio): operacional = preto (branco no escuro), Configurações = cinza, Desenvolvedor = vermelho. O router define `data-area` e o CSS troca a paleta.
- **Cores de dados** (séries de gráficos) são paleta própria, validada para daltonismo. Tipos de parada em todo lugar: interna `#e60000`, externa `#f5b800`, programada `#8b5cf6`, sem comunicação cinza-claro. Produção em azul `#1961ac`.
- Classes compostas ficam em `styles/*.ts` (`btnPrimary`, `cardPadded`, `tableBodyRow`, `modalPanel`, `areaGrafico`…). Todo gráfico Recharts vai dentro de `areaGrafico` (sem área de seleção nem moldura de foco).
- Checkbox é sempre `components/Switch.tsx`; confirmações usam `ConfirmModal`, nunca `confirm()`.

### Textos
Sem jargão técnico fora da Área do Desenvolvedor: nada de "MQTT", "IP do servidor", "porta". O ping diz só "WISE conectado"/"WISE desconectado". Termos fixos: **Refugo** (não "Rejeito"), **IoT** nas telas (não "Semi Automático"), "paradas sem classificação", etiqueta "Crítica", coluna "Identificação". Motivo de parada: `maxLength={28}`.

### Gráficos
Produção por hora: barra no **início** da hora (14:00 = 14:00–14:59), hora em andamento tracejada, velocidade nominal como linha tracejada vermelha com marca no eixo, número da hora na vertical. Paradas por hora: eixo com 15 % de folga arredondado a múltiplo de 5.

## 4.5 Páginas

| Página | Componentes | Dados |
|---|---|---|
| **Overview** | `LinhaCard`, `MaquinaCard` (situação ao vivo, IoT/Crítica, paradas sem classificação, finalizar, borda amarela sem comunicação), `GaugesCritica` + `useRodizioDeMaquinas`, `GraficoPrincipalMotivo`, `CardProducaoCritica`, `useLinhaGeral` | `GET clientes/{id}/linhas?data=` a cada 30 s; `GET dashboard/linhas/{id}/geral` |
| **Medição** | `SelecaoMaquina` → `ConfigurarSemiAuto` (IoT) ou configuração Manual → `TelaMedicao`; `MedicoesEmAndamento`; modais `MotivoParada`, `PausarMedicao`, `PrevisaoTermino`, `LeituraFinal` | `sessoes`, `producoes`, `paradas`, `coleta-iot`, `dispositivos-iot` |
| **Dashboard** | visão Máquinas (`MaquinaDashboardCard`) / Linha (`LinhaGeral`); switch "Só em medição"; seletor de gráficos; máquinas ocultas pela legenda | `dashboard/linhas/{id}` e `/geral`; atualiza a cada 5 min |
| **Relatórios** | `SecaoDadosMedicao`, `SecaoResumoGeral`, `SecaoIndicadores`, `PaginaMaquina` (`partesMaquina.ts` divide em folhas), `LinhaDoTempo`, `TimelineSessao`; `blocos.ts` liga/desliga blocos; `listasRelatorio.ts` guarda Produto/Responsável/e-mail no navegador | `sessoes/{id}/detalhe`, `dashboard/.../geral`; exportar via `POST relatorios/pdf` ou ponte desktop |
| **Visão** (câmeras do sistema de visão; a seção só aparece no menu com alguma câmera cadastrada — a `Sidebar` confere `visao/equipamentos` ao abrir e a cada minuto) | `Imagem`: um quadro por câmera da linha do topo, na ordem da linha (`useCamerasDaLinha`, 5 s), com a foto atualizada a cada 1 s (`useFotoCamera`: busca por `fetchAutenticado` + blob, uma por vez, pausa com a aba escondida), contadores, última leitura, sem comunicação e **Zerar** (Administrador, Desenvolvedor e Auditor; `ConfirmModal`); clicar amplia (`?camera=`). `Estatisticas`: câmera (`?camera=`) e o dia do filtro do topo; totais, um gráfico de barras por hora para cada tipo de garrafa e o % de tombadas por hora (hoje atualiza a cada 30 s). `contadores.ts` dá nome, ordem e cor aos tipos (os desconhecidos aparecem com o nome que vieram). | `visao/equipamentos?linhaId=`, `…/{id}/camera?modo=imagem`, `…/{id}/estatisticas`, `…/{id}/zerar` |
| **Configurações** | abas `Usuarios`, `Clientes` (+ `Linhas` e `MaquinaLinhaSemiModal`), `Maquinas` (+ `SemiAutomaticoMaquina`), `Integracoes` (câmeras do sistema de visão com `EquipamentoVisaoModal` — linha e "depois da máquina" — e chaves de API, cujo texto aparece uma vez só ao gerar; 10 s), `DispositivosIot` (+ `WiseModal`, `ValidarEntradasModal`, `PingModal`), `ExportImport`, `Relatorio` (folha timbrada), `Servidor` | `configuracao/*`, `dispositivos-iot`, `regras-classificacao`, `entradas-wise`, `export-import`, `modelo-relatorio` |
| **Desenvolvedor** | abas `Logs` (2 s), `Coleta` (`StatusBroker` + tabela do motor + WISE vistos), `Simulador`, `SimuladorVisao` (liga o sistema de visão simulado; 2 s), `Licenca` (gerar chave + caderninho de instalações, com copiar chave/senha por linha) | `dev/*` |
| **Painel de fábrica** | cópia do Overview sem menu nem modais: `GaugesCritica`, `LinhaCard`, `GraficoPrincipalMotivo` e `TimelineMaquinas` da linha em medição, alternando entre as linhas a cada 30 s (nomes no topo fixam uma), "Nenhuma medição em andamento" quando não há nada rodando, e link "Entrar" no pé. `MaquinaCard` só fica clicável quando recebe `onAbrir`; `GaugesCritica` aceita `maquina`, preenchida pelo `useRodizioDeMaquinas` — o mesmo hook do Overview, que sem crítica em medição passa uma máquina por vez (30 s, reiniciado ao trocar de linha), usando os fatores de OEE que vêm em `LinhaDashboardDto.maquinas`. `TimelineMaquinas` é só desenho (recebe `sessoes` e `agoraMs`) e hoje só o detalhe da máquina a usa; `GraficoProducaoLinha` (em `components/graficos`) é compartilhado por Dashboard, Overview e painel | `GET painel` a cada 30 s e quando a aba volta a ficar visível |
| **Modais compartilhados** | `MaquinaDetalheModal` (ocupa a área principal — menos o menu, por `modalOverlayTela` + `--largura-menu` publicada pela Sidebar, e menos a barra do topo; `?painel=` Gráficos/Linha do tempo, esta com a barra `TimelineMaquinas` da própria medição fixa (`sticky`) em cima da lista de eventos; `PainelColetaIot` retrátil), `ParadasSemMotivoModal`, `EditarMotivoParadaModal`, `HistoricoParadaModal`, `EnviarRelatorioEmailModal`, `ClienteSelectorModal`, `DateFilterModal` | |

## 4.6 Ponte com o desktop (`utils/desktop.ts`)

Dentro do `.exe`, o `Form1` injeta `window.smartlineDesktop` (modo cliente, endereço, porta, IPs locais) antes da página carregar e escuta `window.chrome.webview.postMessage`. O helper expõe `noDesktop()`, `situacaoDesktop()`, `pedirAoDesktop(msg)` e `ouvirDesktop(cb)`. Mensagens: `exportarPdf` → `pdfExportado`; `enviarEmail` → `emailAberto`/`emailErro`; `testarServidor` → `servidorTestado`; `salvarServidor` → `servidorSalvo` (reinicia o app); `liberarFirewall` → `firewallResultado`; `atualizar` → `atualizacaoAndamento`/`atualizacaoErro` (baixa a release e reinicia). `window.smartlineDesktop` traz também `computador` e `versao`; `AvisoAtualizacao` (barra do topo, Administrador/Desenvolvedor) compara a `versao` local com a release e abre `AtualizacaoModal`. Fora do `.exe` as telas que dependem disso avisam (Servidor) ou caem no caminho do navegador (PDF pelo servidor).

## 4.6-A Fila de gravações e pulso com o servidor

`services/conexaoServidor.ts`: pulso de 10 s em `GET /api/licenca/status` (tempo limite 5 s), `useConexaoServidor()`, `marcarSemConexao()` (uma chamada que falhou por rede derruba o status na hora) e `quandoReconectar(f)`. Ligado em `Layout` por `iniciarPulso()`.

`services/fila.ts`: `gravarOuGuardar(item, otimista)` tenta a chamada; se `ehFalhaDeRede(e)` (`TypeError` do fetch, `AbortError`, 502/503/504 — `api.ts`), guarda em `smartline.fila` e devolve `otimista()`. Com algo já na fila, toda gravação nova entra atrás (ordem). `reenviarFila()` (no reconectar) envia um a um; `criaIdLocal` + `smartline.fila.ids` traduzem ids `local-…` de sessões e paradas, no caminho e no corpo (`substituirIdsNoCorpo`); recusa do servidor marca `erro` no item e para (resolve-se no `StatusServidor`: `tentarDeNovo`, `descartarDaFila`). Serviços que passam por ela: `sessaoService.abrir` (id local + `inicio` real; `pages/medicao/index.tsx` restaura a sessão do `localStorage` enquanto ela não chega ao servidor ou quando o servidor está fora), `paradaService.abrir/fechar`, `producaoService.registrar`, `leituraExtraService.registrar`, `sessaoService.estender/fechar/finalizar` (`fim` real). A foto da parada: `paradaService.uploadFoto` tenta direto; sem servidor, com a parada ainda local ou com fila na frente, `guardarFoto` põe o arquivo no IndexedDB (`services/fotosLocais.ts`, banco `smartline`, loja `fotos`) e um item com `fotoChave` na fila, que o reenvio manda em multipart.

`components/layout/StatusServidor.tsx`: indicador na barra do topo (sempre na estação; no servidor só com fila) e a lista da fila. `TelaMedicao` mostra uma faixa quando está sem conexão ou com fila.

## 4.7 Chaves de armazenamento do navegador

`smartline.dev.simuladorVisao` (formulário do simulador de visão); `token` (localStorage); `clienteId` (sessionStorage: o cliente escolhido vale enquanto o programa está aberto — abrir de novo começa sem cliente, 28/10); `smartline.fila` e `smartline.fila.ids` (gravações aguardando o servidor e a tradução dos ids locais; as fotos da fila ficam no IndexedDB `smartline`/`fotos`); `smartline.tema`, `smartline.menu.recolhido`, `smartline.ultimaLinha.<id>`, `smartline.dashboard.{visao,graficoProducao,graficoParadas,maquinasOcultas,soEmMedicao}`, `smartline.painelColetaIot.aberto`, `smartline.relatorio.blocos` (sessionStorage: volta tudo marcado a cada abertura), `smartline.relatorio.<listas>`, `smartline.dev.simulador`, `smartline.rolagem` (sessionStorage), `smartline.voltarAposLogin` (sessionStorage).

## 4.8 Checagens

Na pasta `frontend/`:

```bash
node node_modules/typescript/bin/tsc -p tsconfig.app.json --noEmit
node node_modules/eslint/bin/eslint.js src
```

Podem levar mais de um minuto. O lint tem 9 avisos antigos em telas legadas; não aumentar esse número.

## 4.9 Identidade visual

Nome na tela: **Smart Line Scan** (menu, login, ativação, título da aba, janela do desktop). Marca: `components/Logo.tsx` — quadrado preto com engrenagem branca em SVG (32 px no menu, 40 px no login/ativação); `public/favicon.svg` igual; `icon.ico` do desktop é a mesma engrenagem em 7 tamanhos. Barra de rolagem fina (4 px, translúcida). Namespaces e chaves internas continuam `SmartLine`/`smartline.*`.
