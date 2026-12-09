# Estado de continuidade — 06/12/2026

## Estado confirmado

- Repositório: `ezequielyumi82-dot/ORIGENS`.
- Branch de integração: `integration/dotnet-core-2026-11-16`.
- PR #1: aberto, em rascunho e não mesclado.
- A implementação de Multi-Resource Environment v0.1 está no commit `75ca2d16dc6f43dac357b30f5500aab3ab892c35`; o commit `57b16dc04f4348fb7febacb24f1ecb40761ee4af` registrou o resultado de continuidade.
- GitHub Actions run [47523829371](https://github.com/ezequielyumi82-dot/ORIGENS/actions/runs/47523829371) concluiu com sucesso no commit `57b16dc...`.
- O workflow JavaScript executou seis suítes, totalizando 78 testes: Sprint 3B (3), Population Dynamics (11), Genetic Dynamics (17), Lineage Dynamics (14), Integrated Evolution (15) e Multi-Species Ecosystem (18).

## Etapa concluída — ambiente multirrecursos

O ecossistema JavaScript aceita estoques por habitat e recurso, demandas por espécie, limitação por recursos essenciais, alocação proporcional compartilhada e balanços explícitos com regeneração e excedente. A API escalar permanece compatível por meio do mapeamento para biomassa.

A especificação completa está em [MULTI_RESOURCE_ENVIRONMENT_V0.1.md](../architecture/MULTI_RESOURCE_ENVIRONMENT_V0.1.md), e a decisão em [ADR-013](../architecture/ADR-013-MULTI-RESOURCE-ENVIRONMENT.md). O modelo é experimental, agregado e não calibrado cientificamente. A CI aprovada verifica apenas os contratos cobertos pelos testes JavaScript; não valida C#/.NET, realismo ecológico, determinismo multiplataforma ou integração à interface.

## Núcleo .NET Stage 4 — bloqueio de origem

O dossiê histórico descreve uma solução .NET 8 composta por `ORIGENS.sln` e sete projetos:

- `Origens.Abstractions`
- `Origens.Determinism`
- `Origens.Core`
- `Origens.Biology`
- `Origens.Persistence`
- `Origens.ConsoleApp`
- `Origens.UnitTests`

A auditoria da branch confirmou que `engines/dotnet/` e esses arquivos não estão no repositório. A busca nas localizações de trabalho disponíveis e em Downloads também não encontrou a solução ou o backup Stage 4. A pasta `Downloads/Origens4` contém um projeto C++ com `CMakeLists.txt` e `main.cpp`, não a solução .NET descrita.

Não recriar os projetos por suposição. Para retomar a integração, é necessário fornecer o backup Stage 4 original ou os sete projetos com a solução e os documentos relacionados. Até então, restore, build Release e NUnit permanecem pendentes.

## Próxima sequência

1. Receber e inspecionar a solução Stage 4 original e suas dependências.
2. Comparar seus contratos com os módulos experimentais JavaScript e definir a importação para `engines/dotnet/`.
3. Preservar o protótipo web e a baseline geológica.
4. Executar restore, build Release e NUnit quando os arquivos estiverem disponíveis e houver SDK .NET 8.
5. Registrar falhas e resultados reais; não alegar validação sem execução.
6. Manter PR #1 em rascunho e não mesclar sem autorização explícita.


## Rechecagem — 09/12/2026

- A branch continua no commit `e86ac35acfd12258f1a1546de6ea9fd49b2502ee`; nenhum avanço posterior foi encontrado desde a sincronização documental de 06/12.
- As CI remotas das atualizações de documentação concluíram com sucesso, incluindo a run [47700917454](https://github.com/ezequielyumi82-dot/ORIGENS/actions/runs/47700917454). A evidência de 78 testes JavaScript continua válida para o código multirrecursos; nenhum teste .NET foi executado.
- Nova busca não encontrou `ORIGENS.sln` ou os projetos Stage 4 nos diretórios Codex e Downloads examinados. `Downloads/Origens4` é um projeto C++ sem relação com a solução .NET descrita no dossiê.
- O PR #1 segue aberto em rascunho e não foi mesclado.
- Próxima etapa permanece a inspeção/importação da solução Stage 4 original após seu fornecimento. Não reconstruir os projetos por suposição.
