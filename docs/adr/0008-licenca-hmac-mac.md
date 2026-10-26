# ADR 0008 — Licença por HMAC-SHA256 do MAC, validada offline

**Status:** Aceito · **Data:** agosto/2026; "qualquer placa física" em 08/10/2026

## Contexto
O software é proprietário e vendido por instalação; as plantas nem sempre têm internet.

## Decisão
Chave = HMAC-SHA256(segredo embutido, MAC) truncado a 24 hex em 6 grupos de 4. Gerada pelo `SmartLine.LicenseGenerator` (ou pela aba Licença da Área do Desenvolvedor) e ativada em `POST /api/licenca/ativar`. A validação aceita a chave se o MAC for de **qualquer placa física** do PC (ligada ou não), ignorando adaptadores virtuais por OUI e por descrição. `LicencaMiddleware` bloqueia toda a API (exceto `/api/licenca`) sem ativação; o frontend é servido para a tela de ativação carregar.

## Alternativas consideradas
- Servidor de licenças online — descartado (sem internet garantida).
- Chave por disco/CPU — MAC é mais estável e visível ao suporte.

## Consequências
- Tirar o cabo e ficar no Wi-Fi não pede ativação de novo.
- O segredo está no binário e é descompilável; a proteção é contra o uso casual, não contra engenharia reversa. Trocar o MAC no Windows é a brecha conhecida.
- Portar para Linux/macOS exige detecção de placa física por sistema — se falhar, quebra a licença inteira.
