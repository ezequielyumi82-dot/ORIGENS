# Estado de continuidade — 15/12/2026

## Estado confirmado antes deste incremento

- Branch de integração em 5a684aa.
- Multi-Resource Environment v0.1 concluído na camada JavaScript e com uma primeira implementação de contrato em C#.
- A baseline .NET reconstruída já havia passado restore, build Release e 12 testes NUnit em CI; não é equivalente aos fontes Stage 4 não localizados.
- O SDK .NET não está instalado no ambiente local. A validação da branch é feita pelo workflow GitHub Actions.

## Incremento atual — snapshots determinísticos

A inspeção identificou que o snapshot persistia seed e estado do modelo, mas não o estado corrente do RNG. Reinicializar com apenas a seed recomeçaria a sequência pseudoaleatória e poderia divergir do estado anterior.

A implementação agora inclui no schema v2 o identificador do algoritmo RNG e seu checkpoint. SimulationRunner aceita tick e checkpoint inicial e valida o identificador do algoritmo. Foram ajustados testes para garantir que a próxima transição após restaurar snapshot é igual à transição da execução contínua, além de uma verificação de escassez proporcional entre dois consumidores.

Decisão: ADR-015. A documentação de reconstrução v0.1 registra o formato e limitações.

## Validação pendente

O commit deste incremento deve acionar restore, build Release, NUnit e CI JavaScript. Não declarar os novos resultados até que as execuções terminem. Não há migração de snapshots schema v1; ainda não havia snapshots publicados do núcleo reconstruído.
