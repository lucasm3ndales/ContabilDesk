# Testes

## Projetos

| Projeto | Framework | O que testa | Banco/UI reais? |
|---|---|---|---|
| `ContabilDesk.Core.Tests` | xUnit v2 | Regras de negócio, validações, serviços (com fakes) | Não |
| `ContabilDesk.Data.Tests` | xUnit v2 | Repositórios e migrações contra **SQLite real** em arquivo temporário (`TestDatabase`) | Banco sim |
| `ContabilDesk.Sefaz.Tests` | xUnit v2 | Integrações externas com `HttpMessageHandler` falso (`StubHandler`), sem rede | Não |
| `ContabilDesk.UI.Tests` | **xUnit v3** + Avalonia.Headless | ViewModels (fakes) e telas (renderização headless) | Tela sim (headless) |
| `ContabilDesk.Tests.Shared` | biblioteca | Fakes compartilhados: `FakeCompanyRepository`, `FakeNotificationRepository`, `FakeSettingStore`, `FakeCnpjLookup`, `FixedTimeProvider` | — |

Asserções: **AwesomeAssertions** (não FluentAssertions). Falsos só da UI (`FakeDialogService`, `FakeThemeService`) ficam em `UI.Tests`. `TestContext` (em `UI.Tests`) monta ViewModels e serviços com todos os fakes: use-o em testes de tela.

## O que cobrir por camada

**Núcleo**: caminho feliz, cada regra de validação, limites (mínimo, máximo, vazio, só espaços), normalização, duplicidade, busca (acento, maiúsculas, máscara, vários termos), falha do repositório (`FailWith`).

**Dados**: gravar e ler todos os campos; unicidade; **valor gravado sem máscara** (ler a coluna com `context.Database.SqlQueryRaw<string>("SELECT Coluna AS Value FROM Tabela")`); busca ponta a ponta com o serviço real.

**ViewModels**: listar/filtrar, salvar novo e editar, validação (erros por campo e formulário **continua aberto**), inativar/reativar, `Voltar` com e sem alteração, descartar/continuar, **falha de banco → modal de erro e estado preservado**, notificações publicadas (tipo, título, mensagem), resposta antiga descartada (`Gate` do `FakeCnpjLookup`).

**Telas (headless)**: obrigatórios com asterisco, botões com ícone, `Enter`/`Esc`, máscara digitando/colando/apagando, ações da linha como `IconOnlyButton` com `Label` e tooltip, estados vazios, centralização em janela larga e estreita.

Para cada bug corrigido, escreva primeiro o teste que o reproduz.

## Técnicas de teste de tela (UI.Tests)

```csharp
[AvaloniaFact]
public async Task Exemplo()
{
    var window = new MainWindow { DataContext = _context.MainWindow };
    window.Show();
    await _context.MainWindow.StartAsync();
    Dispatcher.UIThread.RunJobs();
    AvaloniaHeadlessPlatform.ForceRenderTimerTick();
    ...
}
```

- Digitar: `window.KeyTextInput("texto")`; teclas: `window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None)`.
- Clicar: `Avalonia.VisualExtensions.TranslatePoint(controle, new Point(w/2, h/2), window)` + `window.MouseDown(ponto, MouseButton.Left)` + `window.MouseUp(...)` + `Dispatcher.UIThread.RunJobs()`.
- Achar controles: `window.GetVisualDescendants().OfType<T>()` (`Avalonia.VisualTree`); sempre filtrar por `IsEffectivelyVisible`.
- Posições: compare `TranslatePoint` (ex.: "Voltar" acima de "Salvar"; conteúdo centralizado).
- Testes com tempo (toast): durações curtas (`ToastDuration`), `Task.Delay(ms, Xunit.TestContext.Current.CancellationToken)`.
- Modais reais (`DialogService`): ver `DialogServiceTests` (`FAContentDialog.Hide(resultado)`, Esc, fila).

## Capturas de imagem (verificação visual)

Somente da janela, em renderização headless, em teste **temporário**:

1. Criar `tests/ContabilDesk.UI.Tests/Scratch/Shots.cs` com um `[AvaloniaFact]` que só roda se existir a variável `CD_SHOTS`, monta o estado desejado e salva `window.CaptureRenderedFrame()!.Save(caminho)` depois de `RunJobs` + `ForceRenderTimerTick`.
2. Rodar: `CD_SHOTS=<pasta do scratchpad> dotnet test tests/ContabilDesk.UI.Tests --filter "FullyQualifiedName~Shots"`.
3. Abrir a imagem e conferir (janela larga **e** estreita; tema claro **e** escuro quando fizer diferença).
4. **Apagar a pasta `Scratch`** e confirmar com `grep -rn "CD_SHOTS\|Scratch" src tests --include=*.cs` (resultado vazio).

**Nunca** capturar a tela inteira do computador (pode expor dados privados).

## Convenções

- Nome: `Metodo_CondicaoOuResultado` (`Save_KeepsFormOpenAndShowsFailureInAModal`). Um comportamento por teste; `[Theory]` para variações.
- Sem comentários. Dados de teste fictícios (CNPJ válido de exemplo: `11.222.333/0001-81`; alfanumérico oficial: `12.ABC.345/01DE-35`).
- Relógio sempre fixo (`FixedTimeProvider`, `TestContext.Now` = 2026-12-11 10:00 -03:00).
- Teste que **não pode falhar** não vale: confira que ele falha sem a correção (um teste da seleção do menu e outro de "toast" já passaram vazios por engano).

## Comandos

O CI usa `dotnet build ContabilDesk.sln -c Release -warnaserror`. Para ver todos os avisos antes de enviar, compile com `--no-incremental`: avisos de analisador não reaparecem em projeto que não foi recompilado.

```bash
dotnet build ContabilDesk.sln
dotnet test ContabilDesk.sln
dotnet test tests/ContabilDesk.UI.Tests --filter "FullyQualifiedName~NomeDaClasse"
```

Contagem de referência (2026-12-16, fim da Fase 1): Core 429, Data 132, Sefaz 21, UI 499. Se sumir teste sem motivo, investigue.

CNPJs em código, teste e script são sempre fictícios (o padrão `11.222.333/0001-81` ou a raiz `90.000.1xx`), nunca de empresa real, mesmo sendo dado público. Nomes de empresa de exemplo levam "(TESTE)" quando aparecem na tela.
