# Estado de continuidade — 09/12/2026

## Materiais recebidos

Origens4.zip foi inspecionado. O pacote contém um programa C++17 de benchmark sintético, com main.cpp, CMakeLists.txt, plot_results.py e configurações VS Code. O exemplo gera métricas sobre uma lista fixa de clados e energia sintética; não contém ORIGENS.sln nem projetos C#.

Conforme autorização do usuário para reconstruir arquivos ausentes, foi criada uma nova baseline .NET 8 em engines/dotnet/. Ela respeita os sete limites de projeto citados no dossiê, mas não é apresentada como recuperação ou reprodução exata da Stage 4 original.

## Baseline .NET reconstruída

- Abstractions: contratos de RNG e módulos de simulação.
- Determinism: Xoshiro256** com inicialização SplitMix64 e checkpoint/restauração.
- Core: runner com ordenação explícita de sistemas e rollback do estado publicado e RNG em falha.
- Biology: alocação compartilhada de recursos alinhada ao contrato Multi-Resource v0.1.
- Persistence: envelope JSON com versão de schema; não há migração ainda.
- ConsoleApp: runner headless técnico, sem alegações de simulação científica.
- UnitTests: NUnit para determinismo, ordenação/rollback, balanços ambientais e snapshots.

Documentação: DOTNET_CORE_RECONSTRUCTION_V0.1.md e ADR-014 em docs/architecture/.

## Validação

- GitHub Actions [.NET 8 CI run 48412369599](https://github.com/ezequielyumi82-dot/ORIGENS/actions/runs/48412369599), commit bcba9eb: restore e build Release passaram com 0 avisos e 0 erros; NUnit passou 12/12.
- GitHub Actions [ORIGENS CI run 48412369691](https://github.com/ezequielyumi82-dot/ORIGENS/actions/runs/48412369691), mesmo commit: seis suítes JavaScript concluíram com sucesso.
- O SDK .NET 8 não está instalado no ambiente local; a validação .NET ocorreu no runner remoto. Esses resultados validam a base reconstruída, não compatibilidade com os fontes originais Stage 4.

O ecossistema JavaScript permanece na branch de integração; não foi substituído. O PR #1 permanece em rascunho e não será mesclado sem autorização explícita.
