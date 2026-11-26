# 12. Histórico de versões e mudanças

> Parte da [documentação do Smart Line Scan](README.md). O que entrou em cada versão, da mais nova para a mais antiga. A versão vive em `backend/Directory.Build.props` e só é alterada ao fechar uma release (tag `vX.Y.Z` no repositório público de pacotes — ver [8.4](08-build-publicacao-e-instalacao.md#84-atualizar-uma-instalação-existente)). O que falta fazer está no [roadmap](10-roadmap-e-decisoes-em-aberto.md); o detalhe de cada recurso, no [catálogo de funcionalidades](13-catalogo-de-funcionalidades.md).

## 1.2.3 (26/11)

- **26/11** — Overview com três gráficos embaixo: principal motivo de parada interna por máquina, produção por hora e o **V-Graph da linha** (velocidade nominal de cada máquina na ordem da linha, a crítica em destaque; **ritmo real** = velocidade agora ao vivo, média da medição no relatório; **pico de produção** = maior velocidade momentânea da medição, em traço pontilhado vermelho). O mesmo V-Graph no Resumo geral do relatório. Rótulos dos gráficos pela **sigla** da máquina (campo "Sigla" obrigatório no cadastro, junto com o nome; antes "Descrição"). Cadastro de linhas mostra quantas máquinas cada linha tem. Cards das máquinas mais baixos (botão de paradas sem classificação só quando há alguma). Simulador em medição segue a velocidade nominal da medição (piques até a sobrevelocidade, nunca acima).
- **23/11** — Gestão de usuários só pelo Desenvolvedor; o Administrador vê e edita apenas a própria conta.
- **26/11** — README da raiz resumido (apresentação geral); funcionalidades em detalhe e histórico de versões passam para a documentação técnica.

## 1.2.2 (11/11)

- Conexão do WISE em três estados — **conectado** (verde), **conectando** (laranja: responde na rede pelo HTTP do sinal, mas ainda não abriu a conexão no broker) e **desconectado** (vermelho).
- Coluna **Qualidade de Sinal** em Dispositivos IoT e as barras de sinal no bloco Coleta IoT do detalhe da máquina (nível lido do WISE por `/wlan_value` a cada minuto).
- Barra de título do `.exe` na cor do tema; todo "Carregando…" (tela e `.exe`) virou a engrenagem da marca girando.

## 1.2.1 (05/11)

- **05/11** — "Esqueci minha senha" com código de recuperação do dia gerado pelo suporte (sem internet, sem outro PC).
- **05/11** — Relatório só de medições finalizadas, com o campo Máquinas para escolher quais entram; menu lateral em Operação (Medição, Relatórios) e Monitoramento (Overview, Dashboard).
- **04/11** — Motivos de paradas planejadas viram uma lista só da instalação, editável em Configurações → Geral (antes cada um pertencia a uma máquina e era compartilhado pela linha; os existentes entram na lista pela migration); corrigido o motivo criado ao pausar que era gravado como interno.
- **03/11** — A leitura inicial da medição Manual (contador e campos extras ao iniciar) passa a ir para o servidor como primeira leitura da sessão — antes ficava só na tela e a primeira hora de produção se perdia no cálculo. O pacote deixa de levar a cópia `SmartLine.Desktop.exe` (todas as instalações na 1.1.4+; `-ComExeAntigo` para uma que tenha ficado).

## 1.2.0 (03/11) — Um ou mais WISE por máquina

- Quantidade de WISE no cadastro da máquina, abas por WISE no Configurar medição e nas regras (catálogo e máquina da linha), produção somando todos, comunicação acompanhada por WISE, painel e Área do Desenvolvedor mostrando cada aparelho; medições antigas seguem como WISE 1.
- Configurar medição abre como na última medição IoT da máquina.
- Simulador com esvaziamento e WISE da mesma medição se comportando como uma máquina.
- **30/10 (acabamento)** — Ajuda "Ligações do WISE" (desenho do aparelho com uma linha de cada borne até o sensor da máquina, nos três lugares), tela "Carregando…" na abertura e na troca de servidor, abas Geral/Servidor/Exportar-Importar/Licença em cards lado a lado, versão só na aba Geral, e o script de publicação com backup datado do banco (depois de perder o banco do PC de desenvolvimento numa publicação que falhou).

## 1.1.4 → 1.1.7 (28/10) — Estação de verdade

- Toda abertura começa no modo local e conectar-se a um servidor (ou voltar) é na hora, sem fechar o programa.
- Estação sem servidor inicia e aponta medição Manual com o que tem guardado, com foto e início/fim pela fila.
- `SmartLineScan.exe` com atalho pela aba Geral; tema do computador; cliente em branco ao abrir; tela nova na hora depois de atualizar (cache); dados da tela de cada PC fora do pacote.

## 1.1.0 → 1.1.1 (27/10) — Rede em produção

- Medição presa ao usuário e ao computador que a iniciou (o servidor é exceção); Auditor e Cliente sempre atrelados a um cliente.
- Estação que perde o servidor guarda as gravações e envia quando a conexão volta (estado do servidor sempre na barra do topo).
- Atualização automática pelo GitHub Releases (repositório público `smartline-atualizacoes`, só Administrador e Desenvolvedor, com aviso das máquinas medindo).
- Primeiro teste em campo com servidor, estação e painel no navegador.
- Overview preenchendo a tela (gauges alternando entre as máquinas em medição quando a crítica não mede, produção da crítica no lugar da linha do tempo, cards sempre com os quatro números), detalhe da máquina ocupando a área toda com a linha do tempo fixa, versão no menu lateral, importação tolerante a sessões de usuários que não vieram no pacote.

## 1.0 (até 26/10) — Base do sistema

- **26/10** — **Painel de fábrica**: tela de TV sem login no endereço do servidor, com as linhas em medição ao vivo, servida por um endpoint anônimo só de leitura. **Primeira entrada e caderninho do suporte**: Administrador e Desenvolvedor garantidos na subida do backend e a lista de instalações atendidas na aba Licença, com chave e senha derivadas do MAC.
- **23/10** — **Modo Semi Automático (IoT) finalizado**: fatias de tempo do OEE num cálculo só, MTBF/MTTR por parada interna, OEE indisponível em vez de 0 % (e a referência da visão Linha saindo só de máquinas com OEE calculável), Área do Desenvolvedor completa no pacote instalado, backend escutando a rede e a aba Configurações → Servidor, onde cada computador escolhe ser servidor ou estação e libera o firewall sozinho.
- **Relatório em PDF para o cliente**: tela de Relatórios com folha A4 na tela, blocos liga/desliga, folha timbrada, exportação pelo servidor e envio por e-mail.
- **13/10** — **Bancada com o WISE-4051 real**: tópico e JSON no formato esperado, contadores e sensores lidos, zerar por HTTP funcionando, perda e retorno de comunicação; guia de configuração do WISE em [5](05-coleta-iot-semi-automatico.md).
- Filtros de data com um dia só, começando por hoje; tempo de parada (Z) no Adicionar máquina; SQLite nativo atualizado.
- Exportação/Importação leva regras, textos das entradas, cadastro de WISE, Z, histórico de paradas e trechos sem comunicação.
- **Área do Desenvolvedor**: logs do backend, situação da coleta e simulador de WISE dentro do sistema, sem terminal.
- Zerar os contadores do WISE por HTTP ao iniciar a medição; licença aceitando qualquer placa de rede física; filtro por data do Overview mostrando a sessão do dia.
- F5 mantém modais, abas, tema e rolagem; filtros de data com bolinha nos dias com sessão.
- **Dashboard — visão Linha**: OEE pela máquina crítica, paradas somadas por máquina, produção por hora da crítica.
- **Modo Semi Automático (IoT)**: broker MQTT embutido, cadastro de WISE com ping, coleta contínua com virada do dia e retomada após reinício, regras de classificação por sensor, produção até então, perda de comunicação fora do OEE, simulador de WISE com paradas e quedas automáticas.
- **Modo Automático — camada de leitura do PLC**: mapa do DB Weihenstephan, parser puro, contrato `IPlcDataSource`, implementação S7 e simuladores.
- Migração de dados do sistema legado, com fórmulas de OEE/MTBF validadas contra o código original.
- Empacotamento self-contained (`.exe`) e janela nativa com WebView2; backend servindo o frontend buildado (processo único).
- Migração completa de PostgreSQL para SQLite.
- Reformulação de níveis de usuário; sistema de licença amarrado ao MAC address, com detecção estável.
- Exportação/Importação de dados via `.zip`; sistema de estilos Tailwind centralizado.
- Dashboard com métricas, gráficos e linha do tempo; captura e visualização de foto de parada.
- Modo Manual completo (medição, paradas, leituras, contador de término, persistência de estado robusta).
