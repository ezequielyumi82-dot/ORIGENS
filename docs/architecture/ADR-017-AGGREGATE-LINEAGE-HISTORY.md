# ADR-017 — Histórico agregado de linhagens

## Status

Aceito para a baseline .NET reconstruída em 21/12/2026.

## Contexto

O núcleo já executa populações por habitat. O protótipo JavaScript mantém identidades e extinções, enquanto a baseline .NET ainda não possuía um registro persistente dessas relações.

## Decisão

Adicionar um registro versionado com uma linhagem por espécie, ancestralidade opcional, contagens por habitat e histórico de extinções. O sistema integrado valida o registro antes do tick ecológico e atualiza as contagens e extinções após a transição.

## Consequências

O registro acompanha snapshots e permite retomar o histórico com o mesmo runner. A versão inicial recebe as identidades ancestrais na criação e rejeita reativação de linhagens extintas. Especiação dinâmica, partição genética e critérios de isolamento serão tratados em incrementos próprios.
