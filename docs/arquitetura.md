# Arquitetura

## Camadas

```
UI (Views + ViewModels)  →  Core  ←  Data / Sefaz
```

| Projeto | Responsabilidade | Não pode usar |
|---|---|---|
| `ContabilDesk.Core` | Entidades, regras de negócio, validações, interfaces (repositórios, `ICnpjLookup`, `ISettingStore`) | Avalonia, EF Core, APIs do Windows |
| `ContabilDesk.Data` | EF Core + SQLite: contexto, configurações de entidade, repositórios, migrações | Regra de negócio, UI |
| `ContabilDesk.Sefaz` | Integrações externas (hoje: consulta de CNPJ via BrasilAPI e Minha Receita; fase 3: SEFAZ e certificado) | UI |
| `ContabilDesk.UI` | App Avalonia: `Views` (sem lógica), `ViewModels` (estado e comandos), `Controls` (componentes), `Services` (diálogos, tema), `Composition` (injeção) | Regra de negócio própria |
| `tests/*` | Um projeto de testes por camada + `Tests.Shared` (fakes compartilhados) | — |

ViewModels não usam tipos do Avalonia. Exceção aceita: o enum `ContabilDesk.UI.Controls.NoticeKind`. Tudo que precisa de janela, seletor de arquivo ou clipboard entra por uma interface em `UI/Services` (modelo: `IDialogService`).

## Mapa de pastas (o que já existe)

```
src/ContabilDesk.Core/
  Entities/        Company, Setting, Notification, LedgerAccount, KeywordRule, enums (TaxRegime, SimplesAnnex, NotificationKind)
  Companies/       ICompanyRepository, CompanyService, CompanyFilter, SaveResult, ValidationError
  Notifications/   INotificationRepository, NotificationService
  Periods/         YearMonth
  Registry/        ICnpjLookup, CnpjLookupResult, CnpjRegistration (sugestão de regime)
  Selection/       WorkSelection (empresa e competência escolhidas)
  Settings/        ISettingStore, SettingKeys
  Validation/      Cnpj (numérico e alfanumérico)
  Documents/       DocumentService, IDocumentProcessor (um processador por tipo de arquivo), detector de tipo
  Invoices/        InvoiceReader, InvoiceService (notas e pendências fiscais)
  Accounting/      OfxReader, PdfStatementReader (PdfPig), StatementService, ReconciliationService, LedgerService (plano de contas e regras)
src/ContabilDesk.Data/
  Configurations/  uma IEntityTypeConfiguration por entidade
  Repositories/    CompanyRepository, NotificationRepository, SettingStore
  Migrations/      geradas pelo dotnet-ef
src/ContabilDesk.Sefaz/Registry/   HttpCnpjLookup, FallbackCnpjLookup, ReceitaJsonParser
scripts/           seed-test-data.cs (dados de teste fictícios; fora do produto)
src/ContabilDesk.UI/
  Controls/        IconButton, IconOnlyButton, FormField, RequiredHint, Notice, KindIcon, PageContainer, TextMask, NumberMask, MaskPattern
  Services/        IDialogService/DialogService, IThemeService/ThemeService
  ViewModels/      uma página = um PageViewModel; formulário e linha em classes próprias
  Views/           MainWindow, CompaniesView, SettingsView, SelectionBarView, NotificationBellView, NotificationOverlayView, PlaceholderPageView
  Styles/Controls.axaml   estilos dos componentes
  Composition.cs   registro de tudo no contêiner
```

## Injeção de dependência

`Composition.Build(databasePath)` registra tudo como singleton (`AddData`, `AddCnpjLookup`, `TimeProvider.System`, serviços do Core, serviços de UI, ViewModels). `Composition.Initialize` aplica as migrações e carrega o tema antes de abrir a janela. Serviço novo = registrar em `Composition` (ou na extensão `AddData` / `AddCnpjLookup` da camada dele).

## Banco de dados

- SQLite em `LocalApplicationData/ContabilDesk/contabildesk.db` (`DatabaseLocation`). Migrações aplicadas na abertura (`DatabaseInitializer`).
- Repositórios usam `IDbContextFactory<ContabilDeskContext>` (um contexto por operação, `AsNoTracking` nas leituras).
- Enums gravados como texto (`HasConversion<string>()`); dinheiro com `HasPrecision(18, 2)`.
- **Dado com máscara nunca vai para o banco** (CNPJ guardado em 14 caracteres maiúsculos, único).
- Data e hora local gravadas como `DateTime` (`TimeProvider.GetLocalNow().DateTime`). Ordenar por `Id`, não por data (o provedor do SQLite não ordena `DateTimeOffset`).
- Mudança de modelo = migração (skill `nova-migracao`).

## Parâmetros (plano de contas e regras)

Ficam no SQLite (`LedgerAccount`, `KeywordRule` e três chaves de `Setting` para as contas dos lançamentos) e são editados em **Configurações**. `LedgerService` é o dono das regras e também implementa `IAccountingTablesProvider`, usado pela conciliação.

`tables/*.json` saem junto com o aplicativo e servem de **carga inicial** (só quando não há nenhuma conta no banco) e de formato de importação. No primeiro uso, uma cópia em `LocalApplicationData/ContabilDesk/tables/` tem prioridade (`JsonAccountingTablesProvider`). Alterar os JSON depois da carga **não muda nada**: use "Importar parâmetros".

## Padrões do núcleo

- **Serviço de domínio** (`CompanyService`): valida, normaliza e grava. Devolve `SaveResult` com `ValidationError(Field, Message)`. Mensagens em português, prontas para a tela. Cuidado: `SaveResult.Failure([])` conta como sucesso; uma falha de leitura de campo na tela precisa de tratamento próprio.
- **Repositório**: interface no Core, implementação no Data, falso em `Tests.Shared` (com `FailWith` para simular falha de banco e `Clone()` para não compartilhar referências).
- **Notificações**: `NotificationService.PublishAsync` nunca lança exceção (falha só vai para o log). Mantém as 200 mais recentes.
- **Seleção de trabalho**: `WorkSelection` guarda empresa e competência escolhidas e lembra a última escolha (`Setting`).
- **Tempo**: serviços recebem `TimeProvider`; testes usam `FixedTimeProvider`.
- **Consultas externas**: sempre atrás de uma interface do Core, com resultado tipado (`Found/NotFound/Unavailable`), timeout e reserva (`FallbackCnpjLookup`).

## Fluxo de navegação

`MainWindowViewModel.NavigateAsync(key, title)` primeiro pergunta à página atual (`PageViewModel.ConfirmLeaveAsync`, que abre o modal de descarte se houver alterações) e só então troca `CurrentPage`. Páginas que dependem de empresa e competência sobrescrevem `RequiresSelection` (mostra a barra de seleção). A `View` de cada página é ligada ao ViewModel por `DataTemplate` em `App.axaml`.
