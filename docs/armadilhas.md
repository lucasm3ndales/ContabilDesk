# Armadilhas conhecidas

Formato: **sintoma → causa → solução**. Acrescente aqui tudo que custar mais de dez minutos.

## Avalonia 12 / FluentAvalonia

- **Cabeçalho do `DataGrid` com texto invisível** → o tema não define os pincéis do DataGrid → definir em `App.axaml` (`ThemeDictionaries`: `DataGridColumnHeaderForegroundBrush` etc.).
- **`FASymbol.Info/Warning/Error` não existem** → o conjunto é limitado → usar `CommentFilled`, `ImportantFilled`, `AlertUrgentFilled`; para o resto, conferir o nome. Ícone próprio é proibido.
- **Binding não compila (`AVLN2000`)** → bindings são compilados → declarar `x:DataType` na view e em cada `DataTemplate`.
- **Botão derivado (`IconButton`) sem estilo** → precisa de `protected override Type StyleKeyOverride => typeof(Button);`.
- **`ContentTemplate` não aparece** quando `Content` é nulo (ex.: `IconOnlyButton` sem texto) → montar o ícone no próprio controle e usá-lo como `Content`.
- **`PseudoClasses.Set` não existe** → é extensão de `Avalonia.Controls` (`using Avalonia.Controls;`).
- **`TranslatePoint` não encontrado ou ambíguo** → `Avalonia.VisualExtensions.TranslatePoint(visual, ponto, relativoA)`; com `using Avalonia.VisualTree` escreva o nome completo.
- **Badge ou elemento cortado** → margem negativa fora dos limites do pai é cortada → manter tudo dentro da área do controle.
- **Elemento `Stretch` com `MaxWidth` fica colado à esquerda?** → não: no Avalonia ele centraliza (base do `PageContainer`).
- **`MaskedTextBox`** não serve: trata `.` como separador decimal da cultura, não aceita texto formatado digitado e perde o cursor → usar `TextMask`/`NumberMask`.
- **`FAContentDialog` não fecha com Esc** → o `DialogService` trata `Key.Escape` no `KeyDown`.
- **Esc fecha o painel e também aciona "Voltar"** → tratar o Esc em `KeyDown` com `RoutingStrategies.Tunnel` na janela e marcar `Handled`.
- **Menu lateral muda de seleção mesmo com navegação recusada** → depois do `NavigateAsync`, ressincronizar com `Dispatcher.UIThread.Post(..., DispatcherPriority.Background)` (o item selecionado é o que combina com `CurrentPage.Title`).
- **ViewModel atualizando coleção fora da thread de UI** → `NotificationCenterViewModel` captura `SynchronizationContext.Current` na criação e posta nele; siga o mesmo padrão para eventos vindos de tarefas em segundo plano.
- **Clique fora do painel não fecha** → só elementos com fundo recebem cliques: o fundo do painel é um `Button.backdrop` com `Background="Transparent"`, que ocupa a janela e fecha ao clicar.
- **`CalendarDatePicker` sem texto de exemplo** → o `PlaceholderText` não chega à caixa interna quando o formato é customizado, e texto inválido é desfeito em silêncio → usar o `DatePickerBox`, que repassa o texto, aplica a máscara e reage a `DateValidationError`.


## Dados / EF Core / SQLite

- **`ORDER BY` em `DateTimeOffset` falha no SQLite** → gravar `DateTime` local e ordenar por `Id`.
- **`dotnet ef` não encontrado** → é ferramenta local: `dotnet dotnet-ef ...` (manifesto `dotnet-tools.json`; `dotnet tool restore`). A fábrica de design (`ContabilDeskContextFactory`) usa `design.db`, que é ignorado pelo git.
- **Migração criada mas tabela não aparece** → `DatabaseInitializer` aplica na abertura; confira se a migração tem o `Designer` e se o `ContabilDeskContextModelSnapshot` foi atualizado.
- **Duplicidade de CNPJ com máscara diferente** → sempre `Cnpj.Normalize` antes de consultar e gravar.

## Domínio

- **CNPJ alfanumérico**: valor do caractere = código ASCII − 48; pesos 6,5,4,3,2,9,8,7,6,5,4,3,2; as duas últimas posições são sempre dígitos. Lista oficial de exemplo: `12.ABC.345/01DE-35`.
- **Número digitado `7.5` virando 75 / `1234.56` virando 123456** → parse frouxo; usar `DecimalInput` estrito (pt-BR, ponto só como milhar em dinheiro).
- **`SaveResult.Failure([])` é sucesso** (`Errors.Count == 0`). Um formulário com só erro de leitura de campo fechava sem salvar → tratar `!isParsed || errors.Count > 0`.
- **Aviso de lista vazia "piscando" antes da carga** → flag `_isLoaded`.
- **Resposta antiga de rede/banco sobrescreve a nova** → `_refreshVersion`; no CNPJ, descartar o resultado se o CNPJ mudou durante a busca.
- **Busca de CNPJ**: 404/400 = `NotFound`; 429/5xx/rede/timeout/corpo inválido = `Unavailable`; só `Unavailable` aciona a fonte de reserva.

## Testes

- **Aviso `xUnit1051` (UI.Tests, xUnit v3)** → passar `Xunit.TestContext.Current.CancellationToken` em `Task.Delay` etc. Escreva `Xunit.TestContext` por extenso: o projeto tem a própria classe `TestContext`.
- **Teste headless não acha o botão/ícone** → faltou `Dispatcher.UIThread.RunJobs()` e `AvaloniaHeadlessPlatform.ForceRenderTimerTick()` antes de consultar a árvore visual.
- **Teste passa mas não prova nada** → lista que nunca é preenchida, seleção que nunca muda. Faça o teste falhar de propósito (ou registre a sequência esperada, como `selected.Should().Equal("Folha", "Empresas")`).

## Processo

- **Script de edição que "não grava"**: depois de qualquer alteração em lote por script, confirme com `grep`/`git diff` que a mudança está no arquivo antes de dizer que foi feita (uma sincronização do menu lateral foi dada como pronta sem ter sido gravada).
- **Resíduos de teste temporário** (`Scratch`, `CD_SHOTS`): conferir com `grep` ao final.

## Bindings e memória

- **Erro de binding no log** (`[Binding] An error occurred binding ... Value is null`): acontece quando o caminho passa por algo nulo (`Form.Title` com `Form` nulo, `Toast.Kind` sem toast, `$parent[Window].DataContext` antes de o contexto existir). `FallbackValue` **não** silencia. Soluções: `DataContext="{Binding Form}"` em um contêiner (contexto nulo não gera erro); propriedades no ViewModel que nunca são nulas (`ToastKind`, `ToastTitle`); expor o comando no próprio ViewModel em vez de subir até a janela. O teste `BindingErrorTests` percorre as páginas e falha se qualquer binding registrar erro: rode-o ao criar tela nova.
- **ComboBox e `ObservableCollection`**: não esvazie e recrie a lista de itens a cada sincronização (`Clear` + `Add`); o controle pode ficar sem seleção enquanto o valor do ViewModel continua certo. Ajuste a lista no lugar (insere/remove só o que mudou), como em `SelectionBarViewModel.SyncYears`.
- **Vazamento de memória**: ViewModels são singletons e vivem o app todo. Quem assina evento de um singleton (`WorkSelection.Changed`) precisa cancelar a assinatura ao sair da página (`Deactivate`). Não assine evento com lambda sem guardar o delegate. `MemoryLeakTests` navega 40 ciclos entre páginas e confere por `WeakReference` que as telas antigas são coletadas; repita esse padrão para tela com assinatura nova.

## Avisos, nomes e largura de coluna

- **Build "0 avisos" que não é**: a compilação incremental não repete avisos de analisador (como `xUnit1051`) de projeto já compilado. Confira com `--no-incremental -warnaserror`, como o CI.
- **Nome que já existe no .NET**: `ActivityKind` colide com `System.Diagnostics.ActivityKind` (erro CS0104). Por isso o histórico usa `RunKind` e `RunOrigin`.
- **Coluna esmagada em janela estreita**: `Width` sozinho não impede o `DataGrid` de encolher a coluna quando há colunas com `*`. Defina `MinWidth`.
