# Receita: criar um cadastro (CRUD)

Modelo de referência: **Empresas** (`Company`). Copie a estrutura, troque os nomes e siga os padrões de `padroes-de-interface.md`. Substitua `Thing` pelo nome da entidade (inglês, sem preposição; ver glossário em `planejamento.md`, seção 4).

Antes de começar: a entidade existe em `planejamento.md` (seção 5)? Se não, defina os campos e registre em `decisoes.md`.

## 1. Núcleo (`ContabilDesk.Core`)

1. `Entities/Thing.cs`: propriedades simples, `IsActive = true` se o cadastro pode ser inativado, `Clone()` (usado pelos fakes de teste). Enums em arquivos próprios.
2. `Things/IThingRepository.cs`: `ListAsync`, `FindAsync(int id)`, uma sobrecarga `FindAsync(string cnpj)` para a chave única quando houver (sobrecarga no lugar de `FindByCnpj`, porque nomes não levam preposição), `AddAsync`, `UpdateAsync`. Sem exclusão.
3. `Things/ThingFilter.cs`: `record` com `Search`, filtros específicos e `InactiveOnly` (padrão `false`).
4. `Things/ThingService.cs` (modelo: `CompanyService`):
   - `ListAsync(filter)`: busca tokenizada (cada termo precisa casar), sem acento, sem diferenciar maiúsculas; campo com máscara é comparado normalizado; `IsActive != filter.InactiveOnly`.
   - `ValidateAsync` e `SaveAsync` devolvem `SaveResult` com `ValidationError(Field, Message)` (mensagens em português, uma por campo); normaliza antes de gravar (tira máscara, `Trim`); duplicidade checada por chave única (mensagem diferente se o existente está inativo).
   - Limites como constantes públicas (`LegalNameMaxLength`) para a `Configuration` e a tela usarem os mesmos números.
   - `SetActiveAsync(id, isActive)`.
5. Testes em `tests/ContabilDesk.Core.Tests/Things/ThingServiceTests.cs` usando `FakeThingRepository` (em `Tests.Shared`: lista em memória, `Clone()` ao guardar e devolver, `FailWith`).

## 2. Dados (`ContabilDesk.Data`)

1. `Configurations/ThingConfiguration.cs`: tabela, chave, `IsRequired`, `HasMaxLength` (mesmas constantes do serviço), índice único da chave, `HasConversion<string>()` para enums, `HasPrecision(18, 2)` para dinheiro.
2. `DbSet<Thing>` em `ContabilDeskContext`.
3. `Repositories/ThingRepository.cs` com `IDbContextFactory<ContabilDeskContext>` (`await using var context = ...`, `AsNoTracking` nas leituras). Registrar em `ServiceCollectionExtensions.AddData`.
4. Migração: skill `nova-migracao`.
5. Testes em `tests/ContabilDesk.Data.Tests/Repositories/`: repositório contra SQLite real (`TestDatabase`), **incluindo um teste que lê a coluna crua com `SqlQueryRaw` e prova que o valor foi gravado sem máscara** quando houver campo mascarado.

## 3. Interface (`ContabilDesk.UI`)

ViewModels em `ViewModels/`:

- `ThingRowViewModel(Thing, Action<Row> edit, Func<Row, Task> toggleActive)`: propriedades de exibição (CNPJ formatado etc.) e comandos `Edit` e `ToggleActive`.
- `ThingFormViewModel`: campos como **texto** (`string`) com um erro por campo (`xxxError`), `Title` ("Nova …" / "Editar …"), `TryBuildThing(out Thing)` com parse estrito, `ApplyErrors(IEnumerable<ValidationError>)`, `ClearErrors`, e `IsDirty` (compara `CaptureState()` com o estado inicial). Editar o campo limpa o erro dele.
- Campo que escolhe outro registro (empresa, conta) usa `SearchSelect`, não `ComboBox`.
- `ThingsViewModel : FormPageViewModel<ThingFormViewModel>` (modelo: `IssuesViewModel`; a base já traz `Form`, `Voltar`, `Salvar` e a pergunta de descarte). Construtor recebe o serviço, `IDialogService` e `NotificationService`. Inclui:
  - `Rows`, filtros (`SearchText`, `ShowInactive`, ...), `Form`, `IsListing`/`IsEditing`, `HasRows`, `ShowNoXNotice`/`ShowNoResultsNotice` (só após `_isLoaded`).
  - `RefreshAsync` com `_refreshVersion` (descarta resposta antiga) e `try/catch` → `FailAsync`.
  - Comandos: `NewThing`, `Back` (usa `ConfirmLeaveAsync`), `Save`, e o `toggleActive` das linhas.
  - `Save`: parse falhou **ou** erros de validação → `Form.ApplyErrors` e **não fecha**; sucesso → fecha, `PublishAsync(Success, "… cadastrada/atualizada", descrição)`, recarrega.
  - `ConfirmLeaveAsync` sobrescrito: se `Form.IsDirty`, modal "Descartar as alterações?"; evita pergunta dupla (`_isAsking`).
  - `FailAsync(exception, mensagem)`: `Trace.TraceError` + `dialogs.ShowErrorAsync`.
  - `ActivateAsync`: fecha o formulário e recarrega.
- Se a tela precisa de empresa e competência: `RequiresSelection => true`.

View em `Views/ThingsView.axaml` (modelo: `CompaniesView.axaml`):

- Raiz `Grid` com **dois** `PageContainer`: lista (largura padrão, `IsVisible="{Binding IsListing}"`) e formulário (`MaxContentWidth="520"`, `IsVisible="{Binding IsEditing}"`).
- Lista: título + botão "Nova …" (`IconButton` accent, `Symbol="Add"`), `TableToolbar` (busca e depois filtros), `TablePager`, `DataGrid` com `controls:TableSort.Table` e coluna **Ações primeiro** (`FrozenColumnCount="1"`, `IconOnlyButton` com `Label`), dois `Notice` de estado vazio. No ViewModel, um `TableViewModel<ThingRowViewModel>` com as colunas ordenáveis (e a `DateColumn`, se houver data); registrar cada filtro extra com `Table.Add`; preencher com `Table.Load`.
- Formulário: `IconButton` ghost "Voltar para …" (`IsCancel`), título, `RequiredHint`, `FormField`s (`IsRequired`, `Error`), máscaras (`TextMask`/`NumberMask`), e **somente** `IconButton` "Salvar" (`IsDefault`).
- `x:DataType` em todo `DataTemplate` e na view (bindings compilados).

Registro (não esquecer nenhum):

1. `Composition.cs`: `AddSingleton<ThingService>()` e `AddSingleton<ThingsViewModel>()`.
2. `App.axaml`: `<DataTemplate DataType="vm:ThingsViewModel"><views:ThingsView /></DataTemplate>`.
3. `PageKeys.cs`: nova chave; `MainWindowViewModel`: receber o ViewModel no construtor e tratá-lo no `switch` de `NavigateAsync`.
4. `MainWindow.axaml`: item do menu com `Tag` igual à chave (a seleção do menu acompanha `CurrentPage.Title`, então o texto do item deve ser igual ao `Title` da página).
5. `tests/ContabilDesk.UI.Tests/TestContext.cs`: montar o novo ViewModel com os fakes.

## 4. Testes de interface

- `ViewModels/ThingsViewModelTests.cs`: listar, buscar, filtrar, validar, salvar (novo e edição), inativar/reativar, **falhas** (`FailWith` → modal de erro e formulário continua aberto), Voltar com e sem alteração, notificações publicadas.
- `ViewModels/ThingFormViewModelTests.cs` se houver parse/regras próprias.
- `Views/ThingsViewTests.cs` (headless): campos obrigatórios com asterisco, botões com ícone, Enter e Esc, máscaras, ações da linha (`IconOnlyButton` com `Label` e tooltip), centralização em janela larga.
- Veja `testes.md`.

## 5. Documentação

- Marcar o item da etapa em `planejamento.md` (seção 13).
- Decisão nova (campo, regra, padrão) em `decisoes.md`; padrão novo de tela em `padroes-de-interface.md`.

## Armadilhas frequentes neste fluxo

- `SaveResult.Failure([])` é sucesso: quando só o parse da tela falhou, trate separado (`!isParsed || errors.Count > 0`).
- Resposta antiga de busca sobrescrevendo a nova: sempre versionar o refresh.
- "Piscar" do aviso de lista vazia antes da primeira carga: só exibir depois de `_isLoaded`.
- Filtro "Mostrar inativas" mostra **só** inativas, senão a empresa reativada continua aparecendo.
- Mais em `armadilhas.md`.
