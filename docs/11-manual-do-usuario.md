# 11. Manual do usuário — Smart Line Scan

> Parte da [documentação do Smart Line Scan](README.md). Escrito para quem **usa** o sistema no dia a dia: auditores, supervisores, administradores e o cliente final. Sem termos técnicos; o que é de instalação e suporte está em [8](08-build-publicacao-e-instalacao.md) e [9](09-operacao-e-manutencao.md).

## 11.1 O que o sistema faz

O Smart Line Scan acompanha as máquinas de uma linha de produção e mostra, em tempo real e no histórico:

- **quanto a máquina produziu** e quanto foi refugo;
- **quando e por que parou** (motivo interno, externo ou programado);
- os indicadores de eficiência: **OEE**, **Disponibilidade**, **Performance (Eficiência)** e **Qualidade**, além de **MTTR** e **MTBF**;
- um **relatório em PDF** pronto para o cliente.

Os dados entram de duas formas: **Manual** (um auditor registra na tela) ou **IoT** (um aparelho na máquina conta sozinho).

## 11.2 Entrar

1. Abra o **Smart Line Scan** pelo ícone (engrenagem preta) ou pelo endereço que o responsável passou.
2. Informe **login e senha**. O acesso dura 8 horas; depois disso o sistema pede o login de novo e volta para onde você estava.
3. Se aparecer uma tela de **ativação** pedindo uma chave, o computador ainda não foi liberado: fale com o suporte.
4. **Esqueceu a senha?** Um Administrador troca em Configurações → Usuários. Sem Administrador por perto, clique em **Esqueci minha senha** na tela de login: informe ao suporte o seu **login** e o **código do computador** que aparece ali; o suporte devolve um **código de recuperação**, que vale só naquele dia. Digite o código, a senha nova e pronto — tudo sem internet.
5. Numa **estação** (computador que usa os dados do servidor): o programa sempre abre no modo local; para trabalhar no servidor, vá em Configurações → Servidor → "Conectar-se a um servidor" (o endereço já vem preenchido) → Salvar: a tela troca na hora. Vale até fechar o programa; para voltar antes, clique no status do servidor no topo → "Desconectar". Se o servidor não responder, o programa avisa e abre no modo local mesmo assim.

### Níveis de acesso
| Nível | Pode |
|---|---|
| **Cliente** | Ver Overview, Dashboard, detalhe das máquinas e gerar relatórios |
| **Auditor** | Tudo do Cliente + fazer medições, classificar paradas, criar motivos, configurar linhas e máquinas |
| **Administrador** | Tudo do Auditor + usuários, clientes, aparelhos IoT, exportar/importar, servidor |
| **Desenvolvedor** | Suporte técnico (não é um nível para uso normal) |

## 11.3 A barra do topo

- **Cliente · Linha**: o botão mostra o cliente e a linha que você está vendo. Clique para trocar. Overview e Medição mostram só essa linha.
- **Data**: por padrão é **hoje, ao vivo**. Clique para ver outro dia — os dias que tiveram medição aparecem com uma bolinha. Overview, Dashboard e Relatórios usam esse dia.
- **Tema claro/escuro** e o **menu** (recolhível pela engrenagem).

## 11.4 Overview — a linha agora

A tela inicial. Para a linha escolhida:

- **Indicadores da linha** (meias-luas): OEE, Disponibilidade, Performance e Qualidade da **máquina crítica** (a que limita a linha), mais Produção e Refugo.
- **Cards das máquinas**, na ordem da linha. Cada um mostra a situação: **Rodando**, **Parada** (com o motivo), **Pausada**, ou os dados da **última medição** quando não há medição em andamento. Etiquetas **Crítica** e **IoT**. Nas máquinas IoT: "N paradas sem classificação" e o botão **Finalizar** (para quem pode).
- Card com **borda amarela**: o aparelho da máquina parou de se comunicar ("Sem comunicação há X min"). O tempo sem comunicação **não** entra no OEE.
- **Principal motivo de parada interna por máquina** e a **Produção por hora** da máquina de referência. A linha do tempo de cada máquina está no detalhe dela (clique no card → aba **Linha do tempo**), onde aparece a barra da medição inteira (verde = rodando; vermelho = parada interna; amarelo = externa; roxo = programada; cinza = sem comunicação) em cima da lista de eventos.
- Botão **Paradas sem classificação**: lista das paradas automáticas que ainda não têm motivo, para classificar direto da lista.
- Clique no card para abrir o **detalhe da máquina**.

A tela se atualiza sozinha a cada 30 segundos.

## 11.5 Painel de produção (sem login, para TV)

Em qualquer computador da rede do servidor — ou numa TV com navegador — digite o **endereço do servidor** na barra de endereço (ex.: `192.168.10.171:5278`) e o **Painel de produção** abre direto, sem pedir login.

- É a **mesma tela do Overview**: indicadores da máquina crítica, cards das máquinas, principal motivo de parada e linha do tempo — só que sem login e sem poder clicar em nada.
- Mostra **as linhas que estão sendo medidas agora**. Linha sem medição não aparece, e quando não há nenhuma medição em andamento a tela mostra só "Nenhuma medição em andamento".
- Com mais de uma linha medindo, a tela **troca de linha sozinha a cada 30 segundos**; os nomes ficam no alto e, clicando num deles, a tela fixa naquela linha.
- Quando a **máquina crítica da linha não está sendo medida**, as meias-luas mostram uma máquina em medição de cada vez, trocando a cada 30 segundos (o cabeçalho diz qual é e "2 de 3"). Com a crítica medindo, elas são dela, como sempre.
- A **faixa colorida** de cada máquina segue as cores do Overview: verde rodando, vermelho parada interna, amarelo externa, laranja programada, âmbar sem comunicação, cinza sem medição.
- Atualiza sozinho a cada 30 segundos e também quando a tela volta a ficar visível (TV que dormiu não mostra número velho).
- É **só para olhar**: não dá para abrir histórico, relatório nem configuração por ali. Quem tem usuário entra pelo link **Entrar**, no canto de baixo.
- Quem abre o sistema pelo programa instalado (no servidor ou numa estação) continua caindo no login, como sempre.

## 11.6 Medição Manual (Auditor)

Você acompanha a máquina presencialmente e registra o que acontece.

> **A medição fica no computador em que foi iniciada.** Se você entrar com o mesmo usuário em
> outro computador, vai **ver** a medição (no Overview e na lista de medições em andamento), mas
> não vai conseguir lançar leitura, registrar parada nem finalizar — isso evita duas pessoas
> apontando a mesma linha. Pelo computador servidor dá para operar qualquer medição. A coluna
> **Computador**, na lista de medições em andamento, mostra onde cada uma foi iniciada.

**Iniciar**
1. Menu **Medição** → escolha a **máquina** da linha.
2. **Configurar medição**: forma de medição, **velocidade nominal** (unidades por hora), **sobre velocidade (%)**, **produção até então** (o número que o contador da máquina mostra agora — é a primeira leitura da medição; a produção do turno é contada a partir dela), quais **campos extras** você vai anotar (temperatura, pressão…) e a **previsão de término**.
3. **Iniciar medição**.

**Durante a medição**
- O cronômetro mostra o tempo total e o **tempo parado**.
- **Marcha** / **Parada**: ao clicar em Parada a máquina fica parada; ao voltar para Marcha o sistema pergunta o **motivo** (escolha da lista ou cadastre um novo ali mesmo — até 28 caracteres). Enquanto estiver parada, **Tirar foto** registra uma foto da parada pela câmera ou por arquivo.
- **Pausar**: parada programada (refeição, troca de turno), com o motivo compartilhado entre as máquinas da linha.
- **Leituras**: a cada hora, informe a **produção** (o número do contador, não a diferença), o **refugo** e os campos extras, e clique em **Salvar**.
- Se você sair da tela, trocar de computador ou o sistema reiniciar, a medição **continua de onde parou** — inclusive o tempo da parada atual.
- Cinco minutos antes da **previsão de término** aparece um aviso em qualquer tela: **estender** ou **finalizar**.

**Finalizar**
- **Finalizar medição** → informe a **leitura final** (produção, refugo e campos extras). Pronto: a sessão vai para o histórico.
- Um Administrador pode finalizar a medição de outro usuário pelo card do Overview.

### Se a estação perder o servidor no meio da medição

Pode continuar — e pode até **começar** uma medição sem servidor. Aparece uma faixa vermelha no alto da medição e, na barra do topo, "Sem conexão com o servidor há X": o início, cada leitura, parada, foto e pausa que você registrar fica **guardado neste computador** e é enviado sozinho, na ordem, assim que o servidor voltar — com o horário em que você registrou, não o do envio. Depois que voltar, a barra do topo mostra "N registros aguardando" até esvaziar.

Se a estação **abrir** já sem servidor, aparece uma faixa vermelha no alto: dá para iniciar e apontar medições Manuais do mesmo jeito (com as máquinas e motivos da última vez), e tudo vai quando o servidor voltar; as outras telas ficam vazias. Se o servidor não vai voltar logo, clique no status do servidor no topo → "Desconectar-se do servidor" e trabalhe com os dados deste computador.

Um cuidado: **não feche nem recarregue a tela** enquanto estiver sem servidor (a tela vem dele, e sem ele não volta — o que já estava guardado não se perde, vai quando reabrir conectado). Se o servidor recusar algum registro guardado (por exemplo, a medição foi finalizada por outra pessoa enquanto isso, ou alguém iniciou outra na mesma máquina), ele aparece na lista da barra do topo com o motivo, para você tentar de novo ou descartar.

## 11.7 Medição IoT (aparelho na máquina)

Nas máquinas com aparelho instalado, ninguém precisa ficar na frente dela.

**Iniciar coleta**
1. Menu **Medição** → escolha a máquina (etiqueta IoT).
2. Escolha o **aparelho** da lista (só os **conectados** e **livres** podem ser escolhidos).
   Se a máquina tem **mais de um aparelho** (Configurações → Máquinas → aba IoT → "Quantidade de WISE dedicados para a máquina"), aparecem as abas **WISE 1, WISE 2…**: em cada uma, escolha o aparelho e marque as entradas dele. A produção soma os contadores de todos; só dá para iniciar com todos escolhidos e conectados.
   Na dúvida de qual borne do WISE recebe cada sensor, o botão **"? Ligações do WISE"** (aqui e na aba Semi Automático da máquina, em Configurações → Máquinas) abre o desenho do aparelho com uma linha de cada entrada até o sensor desta máquina.
3. Informe a **produção até então** (o contador da máquina agora).
4. Confira os **contadores** (produção e refugo) e, se a máquina conta caixas, o **multiplicador** (unidades por caixa). Ligue ou desligue os **sensores** que existem naquela máquina (em cada aba, quando há mais de um aparelho). A tela já abre do jeito que ficou na **última medição** desta máquina (entradas, multiplicadores e aparelho); só mude o que for diferente desta vez.
5. **Iniciar coleta**. O sistema zera os contadores do aparelho; se não conseguir, avisa em amarelo — a medição funciona do mesmo jeito.

**O que acontece sozinho**
- A produção é gravada a cada 5 minutos.
- Quando o contador para de andar por um tempo (configurável, padrão 1 minuto), o sistema registra uma **parada** e tenta descobrir o motivo pelos sensores (falta de garrafas na entrada, acúmulo na saída…). Se nenhum sensor explica, a parada fica **sem classificação** e alguém escolhe o motivo depois (Overview → Paradas sem classificação, ou na linha do tempo da máquina). O motivo dado pela pessoa não é trocado pelo sensor.
- À **meia-noite** o dia é fechado e um novo começa, sem ninguém fazer nada. O OEE é por dia.
- Se o aparelho ficar sem comunicação, o card fica com borda amarela; quando voltar, a produção feita no período aparece em **cinza** nos gráficos e **não** conta para o OEE.

**Finalizar coleta**: pelo card do Overview ou no detalhe da máquina → **Finalizar coleta**. O aparelho fica livre para outra máquina.

## 11.8 Detalhe da máquina

Abre ao clicar no card (Overview, Dashboard ou tabela da linha). Mostra a medição em andamento ou a do dia escolhido:

- **Indicadores**: OEE, Eficiência, Disponibilidade, Qualidade, tempos rodando/parado, produção, refugo, MTTR e MTBF. **"—"** significa indisponível: a máquina não tem contador, ou a medição acabou de começar (ainda não há duas leituras), ou não houve medição no dia. Não é zero.
- **Gráficos**: Produção por hora (cada barra é a produção daquela hora; linha vermelha tracejada = velocidade nominal; hora atual tracejada), Paradas por hora, Paradas por motivo.
- **Linha do tempo**: cada marcha, parada (com motivo, início, fim e duração) e trecho sem comunicação. Em cada parada: **Editar motivo** e **Histórico** (quem classificou e quando); foto, se houver.
- Nas máquinas IoT, um bloco retrátil mostra a coleta **ao vivo**: aparelho, situação, sensores (chip amarelo = sensor indicando a causa de parada).

## 11.9 Dashboard

Escolha a linha. O dia é o do filtro do topo.

- **Visão Máquinas**: um card por máquina com os números exatos da medição (a em andamento, "ao vivo", ou a última do dia).
- **Visão Linha**: OEE, Disponibilidade, Eficiência, Qualidade e Produção da **máquina crítica**; Refugo, tempo parado e número de paradas **somados** de todas; produção por hora da crítica; paradas por hora e por motivo com uma cor por máquina (clique no nome na legenda para esconder/mostrar); tabela das máquinas (clique abre o detalhe).
- **Só em medição**: mostra só as máquinas que estão medindo agora (só em "hoje").
- Atualiza sozinho a cada 5 minutos.

## 11.10 Relatórios (PDF para o cliente)

1. Menu **Relatórios** → escolha a **linha** (o dia é o do topo).
2. Preencha **Produto** e **Responsável do cliente** (o sistema lembra os últimos usados).
3. Em **Máquinas**, escolha quais entram (vêm todas marcadas). Só aparecem as que têm **medição finalizada** no dia: uma máquina ainda em medição entra depois que a medição for finalizada — a lista avisa quais são.
4. Em **Conteúdo**, ligue ou desligue blocos: indicadores, produção por hora, paradas por motivo, paradas por hora, linha do tempo.
5. Confira o relatório **na própria tela**, já em folhas A4: dados da medição, resumo geral e indicadores da linha; depois uma seção por máquina.
6. **Exportar PDF**: no programa instalado o arquivo é salvo direto (só a janela "Salvar como"); pelo navegador o PDF é gerado pelo servidor. **Enviar por e-mail** abre o Outlook com o PDF anexado.

Se a empresa tiver **folha timbrada**, o Administrador a cadastra em Configurações → Relatório e ela sai de fundo em todas as páginas.

## 11.11 Configurações (Administrador / Auditor)

| Aba | Para quê |
|---|---|
| **Geral** | O que é deste computador: criar o **atalho** na área de trabalho e ver a versão instalada. E a lista de **motivos de paradas planejadas** (almoço, setup, troca de turno…) usada ao pausar qualquer medição: acrescentar, trocar o texto ou tirar da lista. |
| **Usuários** | Administrador: só a **própria conta** (nome, login, e-mail, senha). Criar usuários, mudar nível/cliente e desativar é com o suporte (Desenvolvedor). |
| **Clientes** | Clientes (nome, estado) e, dentro de cada um, as **Linhas**: quais máquinas, em que ordem (arraste), velocidade nominal, sobre velocidade, se é **crítica**, se **mede produção**, modo (Manual/IoT), tempo para detectar parada e regras de classificação específicas daquela linha. |
| **Máquinas** | Catálogo de máquinas: **nome** e **sigla** (os dois obrigatórios — a sigla, como ENC ou DPL, é o rótulo curto da máquina nos gráficos do Overview), fabricante, **campos extras** da coleta Manual, **motivos de parada** (interno/externo/programado) e, na aba IoT, a **quantidade de WISE dedicados para a máquina**, os nomes dos sensores e as **regras** padrão que dão motivo às paradas automáticas. |
| **Dispositivos IoT** | Cadastrar os aparelhos (endereço e nome), ver a conexão de cada um (**conectado**, **conectando** — ligado e na rede, mas ainda sem falar com o sistema — ou **desconectado**) e a qualidade do **Sinal** Wi‑Fi (Excelente / Bom / Fraco / Ruim — Fraco ou Ruim é hora de aproximar o roteador ou pôr um repetidor), **Validar entradas** (ver os 8 sinais ao vivo) e **Ping** ("conectado"/"desconectado"). Um aparelho em uso numa medição não pode ser removido. |
| **Relatório** | Folha timbrada (imagem) e margens do conteúdo. |
| **Exportar/Importar** | Levar e trazer cadastros e medições entre computadores, num arquivo `.zip`. A importação mostra uma prévia e não duplica o que já existe. |
| **Servidor** | Em cada computador, escolher se ele é **o servidor** da planta ou se **se conecta** a um servidor (informando o endereço e testando). O botão **Liberar agora** abre as portas necessárias no Windows (pede confirmação). Só funciona no programa instalado, não pelo navegador. |

Em todos os formulários, nada é gravado até clicar em **Salvar**. Exclusões pedem confirmação.

### Regras de classificação (IoT), em palavras simples
Uma regra diz: "se este sensor estiver **ativo** (ou **normal**) — e, se quiser, a parada já durar X segundos — então o motivo é tal". As regras são testadas na ordem; a primeira que bate decide. As quatro regras padrão são externas: falta de garrafas na entrada, abaixo do acúmulo mínimo, acúmulo na saída de garrafas, acúmulo na saída de caixas/pallets. Se na sua máquina um sensor "acusa" quando está em 0, troque a condição para **Sensor normal**. Alterações valem na hora, inclusive para medições em andamento.

Máquina com **mais de um aparelho**: as regras ficam em abas (WISE 1, WISE 2…), e cada regra olha só os sensores do seu aparelho. O botão **Copiar as regras do WISE 1** preenche a aba de outro aparelho com as mesmas regras, para ajustar depois. Entre os aparelhos, as regras do WISE 1 são testadas antes das do WISE 2, e assim por diante. Se um dos aparelhos para de falar, a máquina fica **sem comunicação** até todos voltarem.

## 11.12 Dicas rápidas

- **F5 não perde nada**: a tela volta com o mesmo modal, aba e item abertos.
- **Cores das paradas** em todo lugar: vermelho interna, amarelo externa, roxo programada, cinza sem comunicação.
- **Produção** é sempre o número do contador da máquina (a última leitura), nunca uma soma.
- **"—"** nos indicadores = não dá para calcular ainda, não é zero.
- Esqueceu de classificar uma parada? Overview → **Paradas sem classificação**.
- O aparelho IoT não precisa ser "zerado" à mão; o sistema conta a diferença.

## 11.13 Quando chamar o suporte

- Tela de ativação pedindo chave.
- "Servidor não encontrado" ao abrir uma estação, ou aparelho IoT "desconectado" que não volta. Antes de chamar, confira a rede: de preferência o servidor deve ficar conectado ao roteador por cabo, e uma estação no Wi‑Fi que oscila perde o servidor mesmo com tudo certo no programa (a medição continua e os dados vão quando a conexão voltar).
- Produção com número absurdo (multiplicador errado).
- Mensagens de erro em vermelho que se repetem.

Para o suporte, tenha à mão: o que você estava fazendo, a máquina e a hora. O responsável técnico consegue ver o registro do sistema na área de Desenvolvedor.
