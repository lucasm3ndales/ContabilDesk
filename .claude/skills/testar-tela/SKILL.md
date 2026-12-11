---
name: testar-tela
description: Escreve testes de ViewModel e de tela (Avalonia headless) do ContabilDesk e, quando preciso, captura imagens da janela de forma segura para conferir o visual. Use ao criar ou alterar qualquer tela, componente ou fluxo de interface.
---

# Testar tela

1. Leia `docs/testes.md` (técnicas headless, capturas, convenções) e `docs/armadilhas.md` (seção Testes).
2. **ViewModel primeiro**: use `TestContext` (já monta serviços e fakes). Cubra caminho feliz, validação (formulário continua aberto), falha de banco (`FailWith` → `FakeDialogService.Errors`), Voltar com e sem alteração (`FakeDialogService.ConfirmAnswer`), notificações publicadas (`FakeNotificationRepository.Stored`).
3. **Tela headless**: `[AvaloniaFact]`, `window.Show()`, `RunJobs()` + `ForceRenderTimerTick()` antes de consultar a árvore. Cliques com `MouseDown/MouseUp` no centro do controle, teclas com `KeyPressQwerty`. Sempre filtrar `IsEffectivelyVisible`.
4. **Verificação visual** (quando a mudança é de aparência): crie `tests/ContabilDesk.UI.Tests/Scratch/Shots.cs` que só roda com `CD_SHOTS` definido e salva `window.CaptureRenderedFrame()!.Save(...)`; rode com `CD_SHOTS=/tmp/claude-1000/s/055044841093/scratchpad/shots dotnet test tests/ContabilDesk.UI.Tests --filter "FullyQualifiedName~Shots"` (ou a pasta temporária da sessão); abra a imagem com a ferramenta Read; confira janela larga (1920) e estreita (900); depois **apague `Scratch`** e confirme: `grep -rn "CD_SHOTS\|Scratch" src tests --include=*.cs` sem resultado.
5. **Nunca** capturar a tela inteira do computador; só a janela do app via headless.
6. Garanta que cada teste novo **falha sem a correção** (não escreva asserções vazias).
7. Atenção: em `UI.Tests` (xUnit v3) use `Xunit.TestContext.Current.CancellationToken` em `Task.Delay`.
