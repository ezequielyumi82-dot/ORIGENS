# Estado de continuidade — linhagens .NET

## Ponto de partida

O commit 48a61b1 concluiu a integração de populações e recursos por habitat no núcleo .NET. O PR #1 permanece em rascunho.

## Incremento

O registro de linhagens schema 1 mantém identidades, ancestralidade e extinções. LineageEcosystemSystem sincroniza o registro com cada transição ecológica. O contrato e as decisões estão em DOTNET_LINEAGE_HISTORY_V0.1.md e ADR-017.

## Pendências

- Integrar os pools genéticos agregados e validar conservação de cópias por locus.
- Implementar divisão explícita de linhagens e partição populacional e genética.
- Avaliar migração, especiação, paridade com o protótipo e replay multiplataforma.
- Calibrar as hipóteses demográficas e manter o PR em rascunho até autorização de merge.

## Validação

- [CI .NET 8](https://github.com/ezequielyumi82-dot/ORIGENS/actions/runs/50898538513) aprovou restore, build Release com 0 avisos e 0 erros e 27 testes NUnit.
- [CI JavaScript](https://github.com/ezequielyumi82-dot/ORIGENS/actions/runs/50898538458) concluiu com sucesso.
- A validação .NET ocorreu no GitHub Actions.
