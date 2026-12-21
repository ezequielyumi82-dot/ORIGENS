# Histórico de linhagens .NET v0.1

## Escopo

O registro mantém uma identidade de linhagem por espécie do ecossistema agregado. Cada identidade pode referenciar uma linhagem ancestral. O sistema LineageEcosystemSystem avança a ecologia e sincroniza as contagens por habitat no mesmo tick.

## Contrato

LineageHistory.Create inicia um registro com identidades explícitas. Espécies com população inicial zero recebem um registro de extinção no tick de criação. Para restaurar uma história existente, carregue o registro persistido.

O schema 1 contém o tick, identidades, populações por habitat, tick de extinção e histórico de extinções. Habitats onde uma espécie está ausente têm contagem zero no registro. Identidades de espécies e habitats permanecem estáveis durante um tick populacional.

A validação exige identidades únicas, referências ancestrais existentes e sem ciclos, datas coerentes, populações sincronizadas e um evento por extinção. Uma linhagem extinta não pode ser reativada. A transição produz novas coleções e mantém os registros anteriores.

## Verificação e limites

Os testes cobrem extinção específica, sobrevivência de outras linhagens, ausência de eventos duplicados, ancestralidade inválida, estado desatualizado, reativação e replay com snapshot.

A ancestralidade é fornecida na criação do registro. A criação de descendentes durante a simulação, a partição de populações e a integração de cópias alélicas permanecem pendentes. O módulo JavaScript continua sendo o protótipo experimental dessas operações. A identidade de linhagem não representa uma classificação taxonômica validada.
