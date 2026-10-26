# ADR 0001 — SQLite em arquivo local, sem servidor de banco

**Status:** Aceito · **Data:** julho/2026 (migration `InitialCreateSqlite`, 29/07)

## Contexto
O sistema roda num PC comum dentro da planta, instalado e operado por quem não é de TI. A primeira versão usava PostgreSQL (há um `docker-compose.yml` legado na raiz), o que exigia Docker ou um serviço de banco instalado e mantido em cada cliente.

## Decisão
Usar **SQLite** num arquivo (`smartline.db`) ao lado do executável, via EF Core (`Microsoft.EntityFrameworkCore.Sqlite`, bundle `e_sqlite3`). Migrations aplicadas automaticamente na subida (`db.Database.Migrate()`); `DATABASE_URL` permite trocar o caminho.

## Alternativas consideradas
- **PostgreSQL** — descartado pelo custo de instalação/operação no cliente.
- **SQL Server LocalDB** — só Windows e dependência extra.

## Consequências
- Instalação = copiar uma pasta. Backup = `VACUUM INTO`.
- Regras que o código precisa respeitar: GUID gravado como TEXT maiúsculo (nunca inserir via SQL bruto); `DateTime` sem fuso (conversor global forçando UTC); modo WAL (nunca copiar o `.db` com o sistema aberto).
- Um PC servidor atende várias estações; concorrência é baixa e bem servida pelo WAL.
- O plano de nuvem ([doc 10](../10-roadmap-e-decisoes-em-aberto.md)) prevê PostgreSQL de volta no servidor central — por isso o acesso a dados passa sempre pelo EF Core e as consultas evitam SQL específico de SQLite.
