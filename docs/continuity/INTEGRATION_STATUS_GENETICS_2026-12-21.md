# Estado de continuidade — genética e divisão .NET

## Ponto de partida

O commit c236411 validou o registro de linhagens com 27 testes .NET. O PR #1 permanece em rascunho.

## Incremento

GeneticEcosystemSystem integra ecologia, linhagens e pools genéticos. O estado schema 1 mantém contagens por locus e habitat, aptidão alélica e taxa de mutação. Solicitações explícitas de divisão criam descendentes e repartem cópias sem reposição, preservando recursos e histórico.

O contrato está em DOTNET_GENETIC_ECOSYSTEM_V0.1.md e a decisão em ADR-018.

## Pendências

- Implementar migração com transferência conservativa de cópias.
- Avaliar critérios de isolamento e especiação automática com revisão científica.
- Medir desempenho para populações grandes e validar replay multiplataforma.
- Comparar resultados com o protótipo e calibrar os parâmetros.
- Manter o PR em rascunho até autorização explícita de merge.
