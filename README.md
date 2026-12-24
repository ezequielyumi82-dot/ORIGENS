# ORIGENS

**ORIGENS** é um projeto de simulação evolutiva e emergente, concebido para crescer de ecossistemas locais até sistemas naturais e civilizacionais de maior escala.

Este repositório passa a ser a referência central do projeto. A integração será incremental: o protótipo web existente será preservado, enquanto o núcleo científico em C#/.NET será incorporado como uma camada independente.

## Estado atual do repositório

| Componente | Local | Situação |
|---|---|---|
| Protótipo Alpha 0.1 / Sprint 3B | `ORIGENS-Alpha01-Sprint3B/origens-prototipo/` | Já versionado; preservado |
| Núcleo C#/.NET 8 reconstruído | `engines/dotnet/` | Baseline mínima criada com autorização do usuário; não equivale à fonte Stage 4 original; restore, build Release e 47 testes NUnit passaram na CI |
| Documentação científica e roadmap geológico | `gemini-code-1785857912392.md` | Preservada como referência estratégica; requer reconciliação com o plano de implementação |
| CI automatizada | `.github/workflows/ci.yml` | Executa as seis suítes JavaScript do protótipo, população, genética, linhagens, evolução integrada e ecossistema multiespécie |
| Dinâmica populacional experimental | `ORIGENS-Alpha01-Sprint3B/origens-prototipo/population-dynamics.js` | Modelo agregado isolado; não integrado à interface nem ao núcleo C# |
| Ecossistema multiespécie | `ORIGENS-Alpha01-Sprint3B/origens-prototipo/multi-species-ecosystem.js` | Módulo experimental com estoques multirrecursos compartilhados, pools genéticos e linhagens independentes |
| Ambiente multirrecursos v0.1 | Mesmo módulo; contrato em `docs/architecture/MULTI_RESOURCE_ENVIRONMENT_V0.1.md` | Implementado na branch de integração; CI JavaScript aprovada; sem calibração científica ou paridade .NET validada |
| Dinâmica genética experimental | `ORIGENS-Alpha01-Sprint3B/origens-prototipo/genetic-dynamics.js` | Mutação, seleção alélica, deriva e fluxo gênico; adaptador experimental com a ecologia; integração agregada disponível no núcleo .NET |

> **Integridade do estado:** os fontes originais Stage 4 não foram encontrados. Com autorização do usuário, uma nova baseline .NET 8 foi reconstruída em engines/dotnet/ e passou restore, build Release e 47 testes NUnit no GitHub Actions. Ela não é apresentada como recuperação nem como equivalente aos arquivos originais.

## Executar o protótipo web

Requisitos: Node.js.

```bash
cd ORIGENS-Alpha01-Sprint3B/origens-prototipo
node tests-node.cjs
node population-dynamics.test.cjs
node genetic-dynamics.test.cjs
node lineage-dynamics.test.cjs
node integrated-evolution.test.cjs
node multi-species-ecosystem.test.cjs
```

Para explorar a interface, abra `index.html` em um navegador ou sirva a pasta por um servidor HTTP local. A página `tests.html` executa verificações adicionais no navegador.

## Núcleo .NET reconstruído

Foi criada uma baseline .NET 8 mínima, documentada em [DOTNET_CORE_RECONSTRUCTION_V0.1](docs/architecture/DOTNET_CORE_RECONSTRUCTION_V0.1.md) e [ADR-014](docs/architecture/ADR-014-DOTNET-CORE-RECONSTRUCTION.md). Ela não substitui o histórico do pacote Stage 4 ausente. Restore, build Release e NUnit passaram na CI .NET 8 (run 48412369599: 12/12 testes). A base continua identificada como reconstrução, não como recuperação dos fontes originais.

## Populações no núcleo .NET

O sistema EcosystemPopulationSystem integra populações por habitat aos estoques compartilhados. O contrato e os limites estão em [Dinâmica populacional multiespécie .NET](docs/architecture/DOTNET_ECOSYSTEM_POPULATION_V0.1.md). O sistema integrado .NET acrescenta genética agregada e linhagens.

## Histórico de linhagens .NET

O sistema LineageEcosystemSystem sincroniza populações por habitat com um registro versionado de identidades, ancestralidade e extinções. Consulte [Histórico de linhagens](docs/architecture/DOTNET_LINEAGE_HISTORY_V0.1.md). A divisão explícita e a genética agregada estão disponíveis no sistema integrado.

## Genética e divisão explícita .NET

GeneticEcosystemSystem coordena populações, linhagens, seleção, mutação e deriva em contagens agregadas. A divisão explícita conserva cópias e indivíduos. Consulte [o contrato](docs/architecture/DOTNET_GENETIC_ECOSYSTEM_V0.1.md). Migração explícita conserva cópias entre habitats. A política configurável avalia observações de divergência e isolamento e cria divisões determinísticas após ticks consecutivos. As observações e taxas continuam heurísticas e devem ser fornecidas pelo chamador.

## Arquitetura-alvo

- **Clientes e protótipos:** interfaces web, desktop e, futuramente, mobile.
- **Simulation Core:** núcleo independente de interface, com regras determinísticas e contratos testáveis.
- **Domínios científicos:** biologia, ecologia, geologia e demais subsistemas, evoluindo em módulos desacoplados.
- **Infraestrutura:** persistência, replay, observabilidade, testes e ferramentas de desenvolvimento.

O protótipo web é uma referência funcional e histórica; não será confundido com o núcleo científico C#. Os dois poderão coexistir enquanto contratos e responsabilidades forem definidos.

## Documentação

- [Protótipo Alpha 0.1](ORIGENS-Alpha01-Sprint3B/origens-prototipo/README-ALPHA01.md)
- [Baseline científico e roadmap geológico](gemini-code-1785857912392.md)
- [Estado da integração de 16/11/2026](docs/continuity/INTEGRATION_STATUS_2026-11-16.md)
- [Estrutura e governança do repositório](docs/architecture/REPOSITORY_STRUCTURE.md)
- [Dinâmica populacional experimental v0.1](docs/architecture/POPULATION_DYNAMICS_V0.1.md)
- [ADR-007 — Decisão do modelo populacional](docs/architecture/ADR-007-POPULATION-DYNAMICS.md)
- [Dinâmica genética experimental v0.1](docs/architecture/GENETIC_DYNAMICS_V0.1.md)
- [ADR-008 — Decisão do modelo genético](docs/architecture/ADR-008-GENETIC-DYNAMICS.md)
- [Multi-Resource Environment v0.1](docs/architecture/MULTI_RESOURCE_ENVIRONMENT_V0.1.md)
- [ADR-013 — Ambiente multirrecursos](docs/architecture/ADR-013-MULTI-RESOURCE-ENVIRONMENT.md)
- [Reconstrução do núcleo .NET v0.1](docs/architecture/DOTNET_CORE_RECONSTRUCTION_V0.1.md)
- [ADR-014 — Reconstrução do núcleo .NET](docs/architecture/ADR-014-DOTNET-CORE-RECONSTRUCTION.md)
- [ADR-015 — Checkpoints determinísticos de snapshot](docs/architecture/ADR-015-DETERMINISTIC-SNAPSHOT-CHECKPOINTS.md)

## Princípios de desenvolvimento

1. Não declarar como implementado o que estiver apenas especificado.
2. Não declarar build, testes, determinismo multiplataforma ou desempenho validados sem evidências reproduzíveis.
3. Preservar histórico e compatibilidade de saves; mudanças de schema exigem migração explícita.
4. Manter o núcleo desacoplado de engines e interfaces.
5. Priorizar testes automatizados, rastreabilidade e documentação atualizada.
