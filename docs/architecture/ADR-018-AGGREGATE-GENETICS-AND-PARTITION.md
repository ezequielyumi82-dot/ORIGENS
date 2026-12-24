# ADR-018 — Genética agregada e partição explícita

## Status

Aceito para a baseline .NET reconstruída em 24/12/2026.

## Contexto

A ecologia e o histórico de linhagens já avançam no runner .NET. O protótipo JavaScript mantém contagens alélicas e uma operação de partição pós-especiação.

## Decisão

Integrar pools diploides agregados por espécie e habitat. O sistema usa o RNG do runner para seleção alélica, mutação e deriva por amostragem. Solicitações explícitas de divisão são aplicadas após a evolução genética e preservam indivíduos e cópias por locus. A ancestralidade e o histórico de divisão ficam no estado persistido.

## Consequências

O modelo mantém contagens verificáveis e permite replay no mesmo ambiente. O custo da amostragem cresce com a população. A divisão exige uma solicitação externa. Migrações explícitas conservam cópias entre habitats antes das divisões. A avaliação de isolamento recebe observações externas. Os limiares e as observações não são inferências científicas automáticas. Calibração e equivalência numérica com JavaScript permanecem abertas.
