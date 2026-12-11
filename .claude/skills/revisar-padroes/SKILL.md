---
name: revisar-padroes
description: Revisa código novo ou alterado do ContabilDesk contra as convenções de código, a arquitetura em camadas e os padrões de interface (mensagens, botões, formulários, máscaras, layout). Use antes de concluir uma tarefa ou quando o usuário pedir revisão.
---

# Revisar padrões

Veja o que mudou (`git status`, `git diff`) e confira cada item. Referências: `docs/arquitetura.md`, `docs/padroes-de-interface.md` (checklist da seção 4), `docs/planejamento.md` (convenções, seção 4).

## Verificações automáticas (devem retornar vazio)

```bash
grep -rnE "^\s*//|/\*|<summary>" src tests --include=*.cs | grep -v "/obj/\|/Migrations/"      # comentários
grep -rnE "DateTime\.(Now|UtcNow)|DateTimeOffset\.(Now|UtcNow)" src --include=*.cs                # relógio direto
grep -rn "using Avalonia\|using Microsoft.EntityFrameworkCore" src/ContabilDesk.Core --include=*.cs  # Core limpo
grep -rn "using Avalonia" src/ContabilDesk.UI/ViewModels --include=*.cs                          # ViewModel sem Avalonia
grep -rn "CD_SHOTS\|Scratch" src tests --include=*.cs | grep -v /obj/                              # restos de captura
grep -rnE "MessageBox|Content=\"Cancelar\"" src --include=*.cs --include=*.axaml               # padrões proibidos (botão Cancelar em formulário)
```

## Verificações manuais

- **Nomes**: inglês, sem abreviações, **sem preposição** (`De/Para/Of/For/To/From/By`: `FindCompany`, não `FindCompanyByCnpj`), sem acento; textos de tela em português.
- **Camadas**: regra de negócio no Core; Data só persistência; ViewModel sem tipos de Avalonia (exceto `NoticeKind`).
- **Mensagens**: exceção → `dialogs.ShowErrorAsync` (+ `Trace`); erro de campo → `FormField.Error`; estado vazio → `Notice`; sucesso → `NotificationService.PublishAsync`; perda de dados → `ConfirmAsync`.
- **Tela**: `PageContainer`; botões de texto com ícone; ações de linha `IconOnlyButton` com `Label`; coluna Ações primeiro; `Voltar` (`IsCancel`) + `Salvar` (`IsDefault`); asterisco + `RequiredHint`; máscara em campo com formato; valor gravado sem máscara.
- **Dados**: `TimeProvider` no lugar de `DateTime.Now`; enums como texto; sem exclusão física (inativar).
- **Segurança**: nenhum dado de cliente, certificado ou segredo em código, teste ou log; consultas externas só com dado público e `User-Agent` genérico.
- **Testes**: cada comportamento novo tem teste; falhas de banco cobertas; nenhum teste vazio.

Relate os problemas encontrados com arquivo e linha e corrija os que forem do escopo da tarefa.
