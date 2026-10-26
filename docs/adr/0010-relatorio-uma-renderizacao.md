# ADR 0010 — Relatório com uma só renderização: tela React = PDF

**Status:** Aceito · **Data:** 13–19/10/2026

## Contexto
O cliente final recebe um relatório em PDF. Manter um gerador de PDF separado (QuestPDF) a partir dos mesmos DTOs significaria duas renderizações para manter iguais, com risco de divergência de números e visual.

## Decisão
O relatório é uma **página React** (`pages/relatorios`) montada com os mesmos serviços e componentes do Dashboard e do detalhe da sessão, já **paginada em A4** na tela. Exportar = imprimir essa página: no desktop, `CoreWebView2.PrintToPdfAsync` (sem caixa de impressão); pelo navegador/servidor, `POST /api/relatorios/pdf` abre a própria tela num Edge/Chrome headless (`RelatorioPdfService`, PuppeteerSharp) e imprime. Blocos ligáveis (`blocos.ts`), folha timbrada opcional (Configurações → Relatório). E-mail com o PDF anexado pelo Outlook (MAPI) ou `mailto:` + pasta aberta.

## Alternativas consideradas
- QuestPDF no backend — descartado (duas renderizações).
- `window.print()` só — mantido como plano B em Mac/Linux.

## Consequências
- O que se vê na tela é o que sai no PDF; os números são os do backend.
- Variáveis `RELATORIO_URL_BASE` (dev: Vite) e `NAVEGADOR_PDF` (caminho do Edge/Chrome se a busca automática falhar).
- Listas de Produto/Responsável/e-mail ficam no navegador de propósito.
- Fontes e grades do relatório são fixas (ver [doc 4](../04-frontend.md)); folhas por máquina em `partesMaquina.ts`.
