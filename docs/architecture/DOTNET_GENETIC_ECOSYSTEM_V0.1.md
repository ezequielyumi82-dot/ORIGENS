# Genética agregada e divisão de linhagens .NET v0.1

## Estado e integração

GeneticEcosystemSystem coordena a ecologia, o registro de linhagens e os pools genéticos no mesmo tick. O registro genético schema 1 armazena contagens diploides agregadas por espécie, habitat e locus. Cada locus contém contagens inteiras de alelos declarados.

## Transição

1. Validar identidades, ticks, populações e contagens alélicas.
2. Avançar recursos e populações e atualizar o histórico de extinções.
3. Amostrar os pools para as populações finais. A aptidão alélica relativa tem valor padrão 1. A mutação pode trocar uma cópia por outro alelo já declarado.
4. Processar migrações explícitas na ordem fornecida, transferindo indivíduos e cópias sem reposição.
5. Processar solicitações explícitas de divisão na ordem fornecida. As solicitações são consumidas no tick.
6. Validar novamente o estado integrado.

As cópias são amostradas independentemente por locus. A divisão usa amostragem sem reposição e conserva cada alelo por habitat e locus. A espécie descendente herda os parâmetros demográficos e genéticos da ancestral. Os estoques permanecem únicos e os eventos de divisão registram as transferências.

## Contratos e limites

Cada espécie possui um pool e cada pool contém todos os habitats. As contagens de cada locus devem somar duas vezes a população local. O conjunto de loci e alelos deve ser consistente entre habitats de uma espécie. Os IDs são ordenados ordinalmente para processamento. O RNG do runner controla a amostragem e seu checkpoint é restaurado quando uma transição falha.

Uma divisão exige IDs novos e uma distribuição positiva que respeite a população ancestral após o tick. A divisão total pode extinguir a linhagem ancestral. Os diagnósticos de recursos e demografia descrevem a etapa anterior à divisão.

Uma política opcional acumula observações consecutivas e dispara a divisão quando os limiares são atendidos. Divergência, tamanho da população isolada e distribuição candidata são fornecidos pelo chamador. Os valores padrão seguem o protótipo experimental e não são calibrados. A amostragem por cópia tem custo linear no número de cópias e requer avaliação de desempenho para populações grandes. O modelo não representa genótipos individuais, ligação ou recombinação. A migração é fornecida por solicitações explícitas e registrada no histórico. A escolha automática de rotas e taxas permanece pendente. As hipóteses são experimentais e precisam de calibração científica.

## Persistência

O estado integrado, as solicitações pendentes e o histórico de divisões podem ser serializados pelo envelope de snapshot existente. O replay depende da mesma implementação, algoritmo RNG e semântica numérica.
