# Dinâmica populacional multiespécie .NET v0.1

## Escopo

O sistema EcosystemPopulationSystem integra a alocação multirrecursos a populações agregadas por habitat na baseline .NET reconstruída. O protótipo JavaScript permanece independente. Esta versão ainda não integra genética, linhagens, migração ou especiação.

## Estado e transição

Cada espécie define demandas por indivíduo e taxas de reprodução, mortalidade e mortalidade adicional por escassez. As taxas devem estar no intervalo [0, 1]. Cada habitat contém estoques próprios e contagens locais por espécie. Uma espécie ausente da lista local não participa daquele habitat. Os recursos demandados devem existir em todos os habitats.

A cada tick, a alocação existente regenera e consome cada estoque uma única vez. A satisfação de cada população corresponde à menor fração atendida entre suas demandas essenciais positivas. Demandas não essenciais consomem recursos e não limitam a satisfação.

Para uma população inicial N e satisfação S, os nascimentos esperados são N × reprodução × S. As mortes esperadas são limitadas a N e calculadas com N × (mortalidade + mortalidade adicional × (1 − S)). Cada valor é arredondado estocasticamente com o gerador recebido pelo contexto. Populações positivas consomem dois sorteios, inclusive quando os valores esperados são inteiros. Populações nulas não consomem sorteios.

Habitats e espécies são processados em ordem ordinal de ID. A transição retorna novas coleções e preserva as entradas. Os diagnósticos registram tick, balanços dos recursos e transições populacionais por habitat. A contagem máxima suportada é 2^53 − 1 para manter a representação inteira exata nas operações com double. O crescimento que ultrapassar esse limite é rejeitado.

## Verificação e limites

Os testes cobrem competição, independência entre habitats, escassez, ordem de entrada, ausência de mutação, entradas inválidas, população zero e retomada por snapshot. O runner restaura o RNG se uma transição falhar.

As taxas são heurísticas e ainda exigem calibração. A equivalência numérica com o JavaScript não foi estabelecida. A reprodução não representa indivíduos ou genótipos. O registro de linhagens e os pools genéticos continuam no protótipo JavaScript.
