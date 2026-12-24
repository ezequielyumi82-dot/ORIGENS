# Estado de continuidade — 21/12/2026

## Ponto de partida

A branch de integração estava em 908df9b, com snapshots .NET schema v2 e checkpoint do RNG validados em CI. O PR #1 permanece em rascunho. A baseline .NET é uma reconstrução autorizada e não recupera os fontes Stage 4 originais.

## Incremento

O sistema EcosystemPopulationSystem conecta a alocação multirrecursos às populações agregadas por habitat. O estado de saída inclui balanços e transições populacionais. A ordem ordinal dos IDs e o RNG do contexto permitem reprodução da sequência na mesma implementação.

O contrato está em docs/architecture/DOTNET_ECOSYSTEM_POPULATION_V0.1.md. A decisão está no ADR-016.

## Pendências

- Integrar genética e linhagens com conservação de populações e cópias alélicas.
- Validar replay em outras plataformas e avaliar a calibração das taxas.
- Avaliar migração, especiação e paridade com o protótipo em incrementos próprios.
- Manter o PR em rascunho até revisão e autorização explícita de merge.

## Validação concluída

- [CI .NET 8](https://github.com/ezequielyumi82-dot/ORIGENS/actions/runs/50893052679) concluiu restore, build Release com 0 avisos e 0 erros, e 20 testes NUnit aprovados.
- [CI JavaScript](https://github.com/ezequielyumi82-dot/ORIGENS/actions/runs/50893052783) concluiu com sucesso.
- O log da CI registra avisos de depreciação do runtime das ações utilizadas. A atualização dessas ações permanece pendente.
- A validação .NET foi executada no GitHub Actions. O SDK não está instalado no ambiente local.
