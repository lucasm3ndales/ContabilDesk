---
name: fechar-etapa
description: Checklist de encerramento de uma entrega no ContabilDesk (build limpo, todos os testes, app abre, sem restos temporários, documentação atualizada, resumo ao usuário). Use ao terminar qualquer tarefa ou etapa antes de responder que está pronto.
---

# Fechar etapa

Execute na ordem e só diga "pronto" depois de ver os resultados.

1. **Build sem avisos**: `dotnet build ContabilDesk.sln` → "0 Warning(s)" e "0 Error(s)".
2. **Todos os testes**:
   ```bash
   for t in Core Data Sefaz UI; do dotnet test tests/ContabilDesk.$t.Tests 2>&1 | grep -E "Passed!|Failed!"; done
   ```
   Nenhum "Failed". Se algum falhar, mostre a saída e corrija; não relativize.
3. **O app abre**: `timeout 8 dotnet run --project src/ContabilDesk.UI --no-build` deve terminar por tempo (código 124) sem "exception"/"unhandled" na saída (redirecione para o scratchpad e use `grep -ci`).
4. **Sem restos**: `grep -rn "CD_SHOTS\|Scratch" src tests --include=*.cs | grep -v /obj/` vazio; nenhum arquivo temporário no repositório (`git status`).
5. **Revisão**: rode a skill `revisar-padroes` no que mudou.
6. **Documentação**: marcar o item em `docs/planejamento.md` (seção 13); decisão nova em `docs/decisoes.md`; padrão novo em `docs/padroes-de-interface.md` ou `docs/arquitetura.md`; problema novo em `docs/armadilhas.md`; atualizar as contagens de teste em `docs/testes.md` se mudaram bastante.
7. **Verifique as afirmações**: tudo que for dito ao usuário (incluindo "foi feito") deve ter sido conferido por teste, `grep` ou captura. O que não foi possível verificar (ex.: clique real no app) deve ser dito claramente.
8. **Resposta ao usuário** (português): o que mudou, o que foi verificado e como, pontos de atenção e pendências. Sem enfeite.
