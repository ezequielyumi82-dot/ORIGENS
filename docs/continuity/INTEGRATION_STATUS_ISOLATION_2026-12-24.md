# Estado de continuidade — isolamento observado e especiação

## Ponto de partida

O commit 64d0c4c validou genética agregada, migração e partição explícita com 41 testes NUnit.

## Incremento

O estado opcional IsolationState registra política, observações pendentes, contadores consecutivos e decisões. Quando as observações fornecidas pelo chamador atendem aos limiares por ticks consecutivos, o runner cria IDs estáveis de espécie e linhagem e executa a partição conservativa. Ausência de observação ou falha de um limiar reinicia a contagem. Os padrões 0,25, 10 indivíduos e 3 ticks acompanham o protótipo experimental e não são calibrados.

## Limites

Divergência genética, população isolada e distribuição candidata são informadas pelo chamador. O sistema não infere isolamento biológico a partir dos pools agregados. Permanecem pendentes calibração, desempenho para populações grandes e replay multiplataforma.

## Validação

- [CI .NET 8](https://github.com/ezequielyumi82-dot/ORIGENS/actions/runs/51615772094) aprovou restore, build Release com 0 avisos e 0 erros e 47 testes NUnit.
- [CI JavaScript](https://github.com/ezequielyumi82-dot/ORIGENS/actions/runs/51615772102) concluiu com sucesso.
- A validação .NET foi executada no GitHub Actions.
