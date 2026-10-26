# ADR 0009 — Senha do Desenvolvedor derivada do segredo + MAC, fora do banco

**Status:** Aceito; revisão (senha fixa) em discussão desde 20/10/2026 · **Data:** 09/10/2026

## Contexto
O nível Desenvolvedor dá acesso a logs, simulador (que injeta dados) e geração de licença. Um Administrador do cliente não pode alcançar isso, nem alterando o banco.

## Decisão
O usuário `desenvolvedor` existe em toda instalação com `SenhaHash` fictício. A senha aceita é `HMAC(segredo, "desenvolvedor|MAC")` para qualquer placa física do computador **onde o backend roda**. O Administrador não vê, não edita e não atribui o nível (`PerfilReservadoException` → 403). Exportação de quem não é Dev não leva Desenvolvedores. A senha é mostrada na aba Licença e pelo `LicenseGenerator`, junto com a chave.

## Alternativas consideradas
- Senha fixa no código — fácil de lembrar, mas se vazar abre **todas** as instalações; está no binário. Se for adotada, guardar só hash forte (PBKDF2/Argon2) de uma frase longa.
- Meio-termo: manter a derivada e facilitar a consulta (versão do `LicenseGenerator` no celular).

## Consequências
- Numa estação, a senha é a do **servidor**.
- Suporte precisa do MAC do PC para calcular a senha.
- Decisão de trocar por senha fixa está em aberto ([doc 10](../10-roadmap-e-decisoes-em-aberto.md)).
