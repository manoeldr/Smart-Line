# 2. Modelo de domínio e dados

> Parte da [documentação do Smart Line Scan](README.md). Entidades em `backend/SmartLine.Core/Entities`, mapeamento em `backend/SmartLine.Infrastructure/Data`.

## 2.1 Visão geral

O domínio se organiza em três camadas:

1. **Catálogo** (`Entities/Global`): o que é igual para toda a instalação — máquinas do catálogo, seus motivos de parada, campos extras, textos das entradas do WISE e regras de classificação padrão; e a licença.
2. **Cliente** (`Entities/Tenant`): clientes, usuários, linhas e as máquinas *dentro* de uma linha (`MaquinaLinha`), com a configuração específica daquela instalação da máquina.
3. **Medição** (`Entities/Tenant`): sessões, produções, paradas, leituras extras, acompanhamentos IoT, períodos sem comunicação.

A separação Global/Tenant é um resquício de um desenho multi-cliente anterior; hoje o banco é um só por instalação. Ela continua útil porque o plano de nuvem ([10. Roadmap](10-roadmap-e-decisoes-em-aberto.md)) volta a precisar da distinção "cadastro compartilhado × dados de um cliente".

## 2.2 Diagrama

```mermaid
erDiagram
    Cliente ||--o{ Linha : tem
    Cliente ||--o{ Usuario : "pode ter (Cliente/Auditor)"
    Linha ||--o{ MaquinaLinha : "ordena"
    Maquina ||--o{ MaquinaLinha : "instanciada em"
    Maquina ||--o{ MotivoParada : catalogo
    Maquina ||--o{ CampoMaquina : "campos extras"
    Maquina ||--o{ TextoEntradaWise : "S1..S8"
    Maquina ||--o| ConjuntoRegras : "regras padrão"
    MaquinaLinha ||--o| ConjuntoRegras : "regras personalizadas"
    ConjuntoRegras ||--o{ RegraClassificacao : contem
    RegraClassificacao ||--o{ CondicaoRegra : exige
    RegraClassificacao }o--|| MotivoParada : atribui
    MaquinaLinha ||--o{ Sessao : mede
    MaquinaLinha ||--o{ Acompanhamento : "coleta IoT"
    MaquinaLinha ||--o{ PeriodoSemComunicacao : registra
    Acompanhamento ||--o{ AcompanhamentoCanal : "canais marcados"
    Acompanhamento ||--o{ AcompanhamentoWise : "aparelhos"
    Acompanhamento ||--o{ Sessao : "sessões diárias"
    Usuario ||--o{ Sessao : inicia
    Sessao ||--o{ Producao : leituras
    Sessao ||--o{ Parada : eventos
    Sessao ||--o{ SessaoCampo : "campos escolhidos"
    Sessao ||--o{ LeituraExtra : valores
    Parada }o--o| MotivoParada : motivo
    Parada }o--o| RegraClassificacao : "classificada por"
    Parada ||--o{ HistoricoClassificacaoParada : historico
    Wise }o..o{ Acompanhamento : "por EnderecoIpWise"
    Licenca
```

## 2.3 Entidades

### Catálogo

| Entidade | Campos relevantes | Notas |
|---|---|---|
| `Maquina` | `Nome`, `Fabricante`, `Descricao`, `Ativo` | O "tipo" de máquina. A mesma `Maquina` pode estar em várias linhas/clientes. |
| `MotivoParada` | `MaquinaId?`, `Nome` (≤ 28 caracteres, cortado em `MaquinaService.LimitarNome`), `Tipo` (`Interna`/`Externa`/`Planejada`), `Ativo` | Interno/externo pertencem a uma máquina. Planejado (04/11) é da instalação inteira: `MaquinaId` nulo, lista única em Configurações → Geral (migrations `MotivosPlanejadosGlobais` (coluna anulável) e `MotivosPlanejadosSoltosDaMaquina` (só dados: solta os antigos da máquina — no SQLite o EF reconstrói a tabela no fim da migration, então o UPDATE precisa vir numa migration separada)). Remover = `Ativo = false`. |
| `CampoMaquina` | `Nome`, `Unidade`, `Ordem`, `Ativo` | Campos extras da coleta Manual (temperatura, pressão…). |
| `TipoMedicao` / `Medicao` | — | Legado; sem uso nas telas atuais. Candidato a remoção numa migration futura. |
| `TextoEntradaWise` | `MaquinaId`, `Canal` (S1–S8), `Nome`, `TextoAtivo`, `TextoNormal` | Como a tela chama cada entrada do WISE naquela máquina. |
| `ConjuntoRegras` | `MaquinaId` **ou** `MaquinaLinhaId` (exclusivos) | Conjunto do catálogo (padrão da máquina) ou personalizado para a máquina de uma linha. |
| `RegraClassificacao` | `Prioridade`, `Nome`, `MotivoParadaId`, `Ativa`, `NumeroWise` (1–4) | Avaliadas em ordem de prioridade, entre todos os WISE; a primeira cujas condições batem decide. As condições leem os sensores do WISE da regra. |
| `CondicaoRegra` | `Tipo` (`SensorEmAlarme` = ativo/1, `SensorForaDeAlarme` = normal/0, `TempoParadaMinimo`), `Canal`, `TempoMinimoSegundos` | Todas as condições de uma regra precisam valer. |
| `Licenca` | `Chave`, `MacAddress`, `AtivadaEm` | Registro único por instalação. |

### Cliente

| Entidade | Campos relevantes | Notas |
|---|---|---|
| `Cliente` | `Nome`, `Estado`, `Ativo` | O nome e o estado entram no caminho das fotos e no relatório. |
| `Usuario` | `ClienteId?`, `Nome`, `Login`, `SenhaHash` (BCrypt), `Nivel`, `Email?`, `Ativo` | `Nivel`: `Administrador`, `Auditor`, `Cliente`, `Desenvolvedor`. O Desenvolvedor tem `SenhaHash` fictício: a senha é derivada ([ADR 0009](adr/0009-senha-desenvolvedor-derivada.md)). |
| `Linha` | `ClienteId`, `Nome`, `Ativo` | |
| `MaquinaLinha` | `LinhaId`, `MaquinaId`, `TipoColeta` (`Manual`/`SemiAutomatico`/`Automatico`), `VelocidadeNominal`, `SobreVelocidade`, `Critica`, `MedeProducao`, `TempoDeteccaoParadaSegundos` (Z, padrão 60), `Ordem`, `Ativo` | A configuração daquela máquina **naquela linha**. `MedeProducao=false` → sem Performance/OEE. Z precisa ser maior que o filtro de 10 s dos sensores no WISE. |
| `Wise` | `EnderecoIp`, `Nome?`, `CriadoEm` | Cadastro dos WISE da instalação. IPs `127.*` são simulados e somem na subida. |

### Integrações externas

| Entidade | Campos relevantes | Notas |
|---|---|---|
| `ChaveApi` | `Nome`, `Hash`, `Final`, `CriadaEm`, `RevogadaEm?`, `UltimoUsoEm?` | Chave que uma aplicação externa manda em `X-Api-Key`. Só o **SHA-256** é gravado (índice único); o texto aparece uma vez, ao gerar. Revogada não volta. `UltimoUsoEm` é regravado no máximo uma vez por minuto. |
| `EquipamentoVisao` | `Codigo` (único, maiúsculo), `Nome?`, `LinhaId?`, `DepoisDaMaquinaLinhaId?`, `EnderecoSistema?`, `ChaveSistema?`, `CriadoEm` | Uma câmera do sistema de visão. Não é de nenhuma máquina: fica num trecho de transporte, identificado pela linha e pela máquina de onde o transporte sai (nulo = início da linha). É pelo código que a leitura acha a câmera. `EnderecoSistema` e `ChaveSistema` são do sentido inverso (SmartLine → sistema de visão: zerar e imagem); a chave fica em texto porque precisa ser enviada, e a API nunca a devolve. Apagar a linha ou a máquina de referência deixa o equipamento sem linha ou sem posição (`SetNull`). |
| `LeituraVisao` | `Id` (o `id` enviado), `EquipamentoVisaoId`, `Horario`, `RecebidaEm`, `Contadores` (JSON) | Leitura crua, como chegou. A chave primária é o `id` do sistema de visão: reenvio não duplica. Some com o equipamento (`Cascade`). Índice `(EquipamentoVisaoId, Horario)`. **Não entra em produção, refugo nem OEE** nesta fase. |
| `ZeramentoVisao` | `EquipamentoVisaoId`, `UsuarioId`, `Em` | Quem mandou zerar os contadores de uma câmera e quando. Só é gravado depois de o sistema de visão confirmar. Usuário protegido (`Restrict`); some com o equipamento. |

### Medição

| Entidade | Campos relevantes | Notas |
|---|---|---|
| `Sessao` | `MaquinaLinhaId`, `UsuarioId`, `Inicio`, `Fim?`, `PrevisaoTermino?`, `Status` (`EmAndamento`/`Finalizada`), `TipoColeta`, `VelocidadeNominal`, `SobreVelocidade`, `AcompanhamentoId?`, `MotivoFechamento?` (`Manual`/`ViradaDoDia`) | A unidade de cálculo do OEE. Velocidade copiada da `MaquinaLinha` no início (uma mudança de cadastro depois não altera sessões passadas). |
| `Producao` | `SessaoId`, `Quantidade`, `Refugo`, `Hora`, `SemComunicacao` | **Leituras de contador**, não incrementos: `Quantidade` é o valor acumulado da máquina naquele instante. A primeira leitura é a "produção até então". `SemComunicacao=true` marca a leitura gravada na volta da comunicação. |
| `Parada` | `SessaoId`, `MotivoId?`, `Inicio`, `Fim?`, `FotoPath?`, `RegraClassificacaoId?` | `MotivoId` nulo = não classificada → conta como Interna (`TipoEfetivo()`). `FotoPath` é relativo a `ImagesStopReason/`. |
| `HistoricoClassificacaoParada` | `MotivoAnteriorId?`, `MotivoNovoId?`, `UsuarioId?`, `AlteradoEm` | Auditoria de cada troca de motivo (automática ou manual). |
| `SessaoCampo` | `SessaoId`, `CampoMaquinaId` | Quais campos extras o auditor escolheu coletar nesta sessão. |
| `LeituraExtra` | `SessaoId`, `CampoMaquinaId`, `Hora`, `Valor` (decimal) | Valor do campo extra em cada apontamento. |
| `Acompanhamento` | `MaquinaLinhaId`, `UsuarioId`, `IniciadoEm`, `FinalizadoEm?`, `FinalizadoPorId?`, `TempoDeteccaoParadaSegundos`, `EnderecoIpWise?` (IP do WISE 1), `UltimaMensagemWiseEm?` | Uma **coleta IoT contínua**: começa quando alguém inicia a medição Semi Automática e só acaba quando alguém finaliza. Gera uma `Sessao` por dia (virada à meia-noite). |
| `AcompanhamentoWise` | `AcompanhamentoId`, `Numero` (1–4), `EnderecoIp`, `EmUso`, `UltimaMensagemEm?` | Cada WISE da medição (03/11). `EmUso` cai ao finalizar; índice único de `EnderecoIp` com `EmUso = 1` garante um aparelho por medição em andamento. |
| `AcompanhamentoCanal` | `NumeroWise`, `Canal`, `Multiplicador`, `UltimoValorBruto?`, `UltimoValorEm?` | Canais marcados na medição, por WISE, com o fator garrafas/pulso e o último contador visto (base da retomada). |
| `PeriodoSemComunicacao` | `MaquinaLinhaId`, `Inicio`, `Fim?`, `ProducaoNaoRecuperada` | Trechos em que o WISE silenciou. Por máquina da linha, não por sessão: atravessa a virada do dia. |

## 2.4 Invariantes e regras que o código assume

- **Toda data é UTC.** Grava-se `DateTime.UtcNow`; na leitura, o `ValueConverter` global do `SmartLineDbContext` força `DateTimeKind.Utc` em todo `DateTime` e `DateTime?`. Sem isso o JSON sai sem `Z` e o navegador interpreta como hora local. O "dia" da fábrica (virada da sessão IoT) é calculado em `America/Sao_Paulo` por `CalendarioColeta` (com o id do Windows como reserva).
- **Uma sessão em andamento por `MaquinaLinha`.** No Manual, uma por usuário também (`GET /api/sessoes/ativa-do-usuario`).
- **Um acompanhamento em andamento por `MaquinaLinha` e cada WISE (`AcompanhamentoWise.EnderecoIp` em uso) em uma medição só.** Um WISE em uso não pode ser escolhido para outra medição nem ter o IP trocado. A máquina do catálogo diz quantos WISE a medição pede (`Maquina.QuantidadeWise`, 1 a 4) e cada regra de classificação pertence a um deles (`RegraClassificacao.NumeroWise`).
- **Uma parada aberta por sessão** (`Fim` nulo). No IoT, a parada tem a *primeira causa* identificada e não troca de motivo sozinha depois.
- **`Producao` é leitura de contador.** Produção do turno = última − primeira (menos as marcadas sem comunicação). Nunca somar `Quantidade`.
- **Enums gravados como `int`** (`TipoColeta`, `TipoParada`, `NivelUsuario`, `StatusSessao`, `CanalWise`, `TipoCondicao`): valores novos sempre no fim; nunca reordenar.
- **Ids determinísticos para o que o seed cria.** `RegrasPadraoIot.IdDeterministico(maquinaId, chave)` gera o mesmo GUID em qualquer computador (UUID v5 sobre SHA-256), para a exportação/importação não duplicar motivos e regras padrão.
- **Velocidade nominal e Z são copiados para a sessão/acompanhamento** no início; alterar o cadastro depois vale só para medições novas (exceto regras e Z do IoT, que recarregam na hora para a coleta em andamento — ver [5. Coleta IoT](05-coleta-iot-semi-automatico.md)).

## 2.5 Banco de dados

- **Arquivo**: `smartline.db` ao lado do executável (ou `DATABASE_URL="Data Source=…"`). Em desenvolvimento: `backend/SmartLine.API/bin/Debug/net10.0/smartline.db`.
- **Modo WAL**: o SQLite cria `smartline.db-wal` e `smartline.db-shm`. **Nunca copie só o `.db` com o sistema aberto** — use `VACUUM INTO 'copia.db'` (ver [9. Operação](09-operacao-e-manutencao.md#92-backup-e-restauração)).
- **GUIDs como TEXT maiúsculo**: é assim que o EF Core grava. Inserir via SQL bruto com GUID minúsculo ou em outro formato quebra as FKs. Toda carga de dados passa pelo EF (`Seed`, `ImportLegacy`, importação).
- **Migrations** (`SmartLine.Infrastructure/Migrations`), aplicadas por `db.Database.Migrate()` na subida:

| Migration | Data | O que trouxe |
|---|---|---|
| `InitialCreateSqlite` | 29/07/2026 | Esquema inicial (pós-migração de PostgreSQL para SQLite) |
| `AdicionaMedeProducao` | 07/08 | `MaquinaLinha.MedeProducao` |
| `AdicionaColetaAutomatica` | 24/09 | Acompanhamento, canais, regras, condições, histórico de classificação, períodos sem comunicação |
| `DispositivoIotPorIp` | 28/09 | WISE identificado por IP |
| `TextosEntradasWise` | 29/09 | Textos das entradas por máquina |
| `WiseNaMedicao` | 29/09 | `Acompanhamento.EnderecoIpWise` |
| `CadastroWise` | 29/09 | Tabela `Wises` |
| `SemComunicacaoNaProducao` | 01/10 | `Producao.SemComunicacao` |
| `EmailDoUsuario` | 13/10 | `Usuario.Email` |
| `IntegracaoVisao` | 27/11 | Tabelas `ChavesApi`, `EquipamentosVisao` e `LeiturasVisao` |
| `VisaoPorLinhaEZeramento` | 28/11 | `EquipamentosVisao`: sai `MaquinaLinhaId`, entram `LinhaId` e `DepoisDaMaquinaLinhaId`; tabela `ZeramentosVisao` |

Como criar uma nova migration: ver [7. Ambiente de desenvolvimento](07-ambiente-de-desenvolvimento.md#76-migrations).

## 2.6 Arquivos fora do banco

| O quê | Onde | Observações |
|---|---|---|
| Fotos de parada | `ImagesStopReason/{Cliente}_{Estado}_{Linha}/{Cliente}_{Estado}_{Linha}_{Máquina}_{yyyyMMdd-HHmmss}.jpg` ao lado do executável | O banco guarda só `Parada.FotoPath` (relativo). Servidas por `GET /api/paradas/foto/{*caminho}`. |
| Folha timbrada do relatório | Gerenciada por `ModeloRelatorioService` (imagem + margens) | Singleton; `GET /api/configuracao/modelo-relatorio/imagem`. |
| Configuração | `.env` (segredos e opções), `servidor.txt` (servidor/estação) | Ambos ao lado do `.exe`. Ver [8. Build e instalação](08-build-publicacao-e-instalacao.md). |
| Preferências de tela | `localStorage` / `sessionStorage` do navegador (`smartline.*`) | De propósito fora do banco: tema, visão do Dashboard, blocos do relatório, listas de Produto/Responsável/e-mail. |

## 2.7 Exportação e importação

`ExportImportService` gera um `.zip` com `dados.json` + fotos, por categoria (Clientes+Linhas, Máquinas, Sessões, Usuários). A importação faz **upsert por Id**: regras espelham a origem, textos das entradas casam por máquina + canal, WISE por IP. Pacote de quem não é Desenvolvedor não leva nem traz usuários Desenvolvedor. Depois de importar, o sistema recarrega as configurações da coleta (`ColetaIotService.RecarregarConfiguracoesAsync`).
