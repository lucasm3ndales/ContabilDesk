# Padrões de interface

Resumo operacional. O histórico e o porquê de cada escolha estão em `decisoes.md` (seção "Padrões de tela"). Tudo aqui vale para **todas** as telas.

## 1. Qual canal usar para cada mensagem

| Situação | Canal | Como |
|---|---|---|
| Escolher uma competência (ex.: mover arquivo) | **Modal** de escolha | `await dialogs.PickPeriodAsync(título, mensagem, competênciaInicial, textoConfirmar, textoCancelar)`; devolve `null` se cancelar |
| Confirmar ação que perde dados ou é destrutiva (descartar, limpar, apagar) | **Modal** de confirmação | `await dialogs.ConfirmAsync(título, mensagem, textoConfirmar, textoCancelar)`; a opção segura é a padrão; Esc cancela |
| Erro inesperado (exceção, falha de banco, falha do "backend") | **Modal** de erro | `catch` no ViewModel → `Trace.TraceError(exception)` → `await dialogs.ShowErrorAsync("Algo deu errado", "<o que falhou>. Tente novamente; se o problema continuar, feche e abra o aplicativo.")`. Já é registrado no histórico |
| Erro de preenchimento (campo vazio, formato inválido, duplicado) | **Embaixo do campo** | `FormField.Error` ligado a uma propriedade de erro; some quando o usuário edita o campo; todos os erros aparecem de uma vez ao salvar. Nunca em modal |
| Estado da tela (lista vazia, busca sem resultado, falta selecionar empresa) | **`Notice`** na tela | Visível enquanto a condição valer; só depois da primeira carga (evita "piscar") |
| Resultado de uma ação ou evento que não exige decisão (cadastrado, concluído, vence em breve) | **Notificação** | `await notifications.PublishAsync(NotificationKind.Success, "Empresa cadastrada", "Razão · CNPJ")` → toast + sino + histórico. `highlight: false` = só histórico |
| Resposta direta a um clique, já visível na tela (resultado da busca por CNPJ) | `Notice` no local + registro silenciado | `PublishAsync(..., highlight: false)` |

Regras: nunca duas mensagens para a mesma coisa no mesmo lugar; nunca `MessageBox` próprio, nem `Notice` de erro para exceção; publicar notificação **nunca** pode quebrar a operação principal (o serviço engole a falha).

Textos: português claro, frase curta, dizer o que fazer. Título de erro padrão: "Algo deu errado".

## 2. Componentes reutilizáveis (`src/ContabilDesk.UI/Controls`, `Services`)

| Componente | Uso |
|---|---|
| `IconButton` | Botão de texto **com ícone no início** (`Symbol`). Estilos: `Classes="accent"` (principal), `Classes="ghost"` (discreto, ex.: Voltar) |
| `IconOnlyButton` | Botão só de ícone 32x32 para **linhas de tabela** e cabeçalhos; `Label` obrigatório vira tooltip e nome de acessibilidade; fundo transparente, fundinho no hover |
| `FormField` | Rótulo + asterisco vermelho (`IsRequired`) + conteúdo + erro (`Error`) |
| `RequiredHint` | "* campos obrigatórios" sutil, uma vez por formulário |
| `Notice` | Aviso na tela: `Kind` (Info, Success, Warning, Error), `Title`, `Message`, ação opcional à direita (`Content`) |
| `KindIcon` | Ícone colorido por tipo (usado nas notificações) |
| `FileDropZone` | Área de **envio de arquivos** (arrastar e soltar + botão). Recebe `SelectCommand` (botão) e `DropCommand` (recebe a lista de caminhos locais); só aceita arquivos; destaca ao arrastar; `IsEnabled` falso a deixa esmaecida |
| `PageContainer` | Contêiner de **toda** página: centraliza, limita a largura (`MaxContentWidth`, padrão 1280; formulários 520), margem de 32 px, responsivo. `MinContentHeight` faz a página rolar quando a janela é baixa demais (usar nas listagens) |
| `TableViewModel<TRow>` (`ViewModels`) | Estado de **toda** listagem: busca, ordenação e paginação (10, 25, 50 ou 100 por página; padrão 10) |
| `TableToolbar` | Linha de filtros da listagem: **busca primeiro**, filtros extras como conteúdo |
| `TablePager` | Paginação **acima** da tabela; o conteúdo (resumo, totais) fica à esquerda |
| `TableSort` | `controls:TableSort.Table` na `DataGrid`: o clique no cabeçalho ordena todos os registros, não só a página, e marca a coluna |
| `DatePickerBox` | Campo de data com máscara `dd/mm/aaaa` e calendário. Usado pelo período da `TableToolbar` |
| `SearchSelect` | Lista de escolha com busca (`ItemsSource`, `SelectedItem`, `PlaceholderText`). Mostra `ToString()` do item; para achar também por outro valor (CNPJ sem máscara), o item implementa `ISearchableOption`. Setas, Enter e Esc funcionam sem salvar nem sair do formulário |
| `CopyButton` | Copia `Text` para a área de transferência (`Label` diz o quê). O próprio ícone confirma por 2 s; não gera notificação nem histórico. Use em todo valor que o usuário leva para outro sistema (chave de acesso, por exemplo) |
| `FormPageViewModel<TForm>` (`ViewModels`) | Base de página com lista e formulário: `Form`, `IsListing`, `IsEditing`, `BackCommand`, `SaveCommand`, pergunta de descarte e erro inesperado. O formulário implementa `IEditForm` (`IsDirty`) |
| `TextMask` | `controls:TextMask.Pattern="AA.AAA.AAA/AAAA-00"` (`0` dígito, `A` letra ou número em maiúscula, demais literais) |
| `NumberMask` | `controls:NumberMask.Kind="Money"` ou `"Percent"`: barra caracteres inválidos e formata ao sair do campo |
| `IDialogService` | Modais de confirmação e de erro (fila: nunca dois ao mesmo tempo) |
| `IFilePickerService` | Seletor de documentos, de anexo, de arquivos de parâmetros (JSON) e de pasta |
| `IFileLauncher` | Abre um arquivo no programa padrão do computador (recibo anexado, planilha de revisão) |
| `NotificationService` (Core) + `NotificationCenterViewModel` | Sino, painel lateral, toast e histórico (200 itens) |

Ícones: **só** do conjunto `FASymbol` (não criar ícone próprio). Já em uso: `Add`, `Edit`, `Save`, `Find`, `Back`, `BlockContact` (inativar), `Undo` (reativar), `Delete`, `Accept`, `Dismiss`, `Alert` (sino), `CommentFilled`/`ImportantFilled`/`AlertUrgentFilled` (info/aviso/erro). O conjunto não tem "Info", "Warning" nem "Error"; confira o nome existente antes de usar (a compilação falha se não existir).

## 3. Regras de tela

**Páginas**
- Conteúdo sempre dentro de `PageContainer`. Nenhuma tela define largura fixa nem margem própria.
- Título da página: `FontSize="28"`, `SemiBold`; ação principal ("Nova empresa") à direita do título, com ícone.
- A faixa superior (56 px) tem a barra de seleção (empresa e competência, só nas páginas que `RequiresSelection`) e o sino. Não colocar outra coisa ali.

**Listagens**
- Toda tabela tem, nesta ordem: `TableToolbar` (busca e depois filtros), `TablePager` e a `DataGrid` ligada ao mesmo `TableViewModel`. Nunca preencher `Rows` direto: usar `Table.Load`.
- Tabela com data tem filtro de período: basta informar a `DateColumn` ao criar o `TableViewModel`. A barra mostra busca, período (data inicial e final, as duas inclusas) e depois os outros filtros.
- A tela chama `Table.Follow(contexto)` ao carregar: ao mudar de empresa ou competência, o período é limpo.
- A barra sempre tem o botão "Limpar filtros", desligado quando não há o que limpar. Ele zera a busca, o período e os filtros da tela. Todo filtro extra novo precisa ser registrado com `Table.Add(new ExtraFilter(...))` e chamar `Table.NotifyFilters()` ao mudar.
- Todas as colunas precisam caber na janela padrão (1280 x 760); há teste para isso. Colunas de largura fixa levam também `MinWidth` igual, para a tabela rolar em janela estreita em vez de esmagá-las.
- Ordenação: toda coluna de dados é ordenável (chave = `SortMemberPath`, registrada no `TableViewModel` com o **valor real**: data, número, não o texto formatado). Sem ordenação: "Ações" e textos livres como "Validação" (`CanUserSort="False"`).
- Toda lista tem uma **ordem padrão** (tabela abaixo) e o botão "Limpar ordenação", ao lado de "Limpar filtros", volta a ela. Os dois são independentes. A ordem escolhida vale até ser limpa ou o app fechar. Texto se ordena com `TextSearch.CreateOrder()` (números pelo valor), também na ordem padrão.
- Marcar ou desmarcar algo numa linha **não muda a posição dela**: atualize a linha no lugar (`PropertyChanged`), sem recarregar a tabela, e não ordene pelo campo marcado por padrão.
- Mudar busca, filtro, ordenação, tamanho da página, empresa ou competência volta à página 1; atualizar depois de uma ação mantém a página.
- Seleção em lote vale para todas as páginas e é limpa quando a busca muda.
- `DataGrid` com a coluna **Ações primeiro e congelada** (`FrozenColumnCount="1"`), só com `IconOnlyButton`.
- Busca por texto: `trim`, sem diferenciar maiúsculas, acentos nem máscara (CNPJ com ou sem pontos), vários termos = todos precisam casar.
- Filtro "Mostrar inativas" mostra **somente** as inativas.
- Estado vazio: `Notice` "Nenhuma <coisa> cadastrada" (sem botão repetido) e "Nenhuma <coisa> encontrada" quando há filtro.
- Toda **frase explicativa ou de atenção** na tela usa `Notice` com título e mensagem (`Info` para orientar; `Warning` para limitação ou algo a resolver), nunca um `TextBlock` cinza. Texto solto fica só para dado, contagem, subtítulo e rótulo.
- Cores do `DataGrid` vêm de `App.axaml` (o tema não define; sem isso o cabeçalho fica transparente).

| Lista | Ordem padrão |
|---|---|
| Empresas | Razão social, A–Z |
| Competência (arquivos) | Enviados por último primeiro |
| Notas fiscais | Emissão mais recente primeiro |
| Itens da nota | Número do item |
| Extrato bancário | Data, da mais antiga para a mais nova |
| Lançamentos | Data, da mais antiga para a mais nova |
| Pendências | Gravidade (alta, média, baixa) e, nela, as mais novas |
| Configurações: plano de contas | Código |
| Configurações: regras | Palavra-chave, A–Z |
| Folha | Funcionário, A–Z |
| Obrigações | Área e, nela, nome |
| Histórico | Mais recente primeiro |
| Lixeira | Enviados por último primeiro |

**Abas** (`TabControl`): só quando uma página reúne áreas independentes (hoje: Configurações e Histórico e lixeira). Estilo do `TabItem` definido uma vez em `App.axaml`. Opção simples (caixa de marcar, pasta) grava na hora, sem botão nem notificação; conjunto de campos que precisa ser gravado junto tem botão "Salvar" e pede confirmação ao sair com alteração.

**Formulários**
- Fluxo em **tela própria** (não em diálogo): cabeçalho fixo com `Voltar para <lista>` (`IconButton` ghost, `IsCancel="True"`), título, `RequiredHint`; campos; **somente** "Salvar" no rodapé (`IsDefault="True"`). Não existe botão "Cancelar".
- Voltar ou navegar com alteração não salva → modal "Descartar as alterações?" (comparar com o estado inicial; espaços nas pontas não contam). Sem alteração, sai direto.
- Escolha de **registro que pode crescer** (empresa, conta e o que vier) usa `SearchSelect`. `ComboBox` fica só para opções fixas e curtas (regime, gravidade, área, mês, itens por página).
- Obrigatório: asterisco vermelho; opcional: sem asterisco. Campos que não se aplicam a uma escolha ficam ocultos e são limpos ao salvar.
- Valores com formato esperado **têm máscara** e são **gravados sem máscara**: CNPJ `AA.AAA.AAA/AAAA-00`, dinheiro (`Money`), percentual (`Percent`); previstos: CPF `000.000.000-00`, CEP `00000-000`, telefone `(00) 00000-0000`, data `00/00/0000`, competência `0000-00`.
- Números: o usuário digita no padrão pt-BR (`1.234,56`); ponto ambíguo (`1234.56`) não é descartado em silêncio: gera o erro explicativo ao salvar (`DecimalInput` estrito).
- Ações que consultam serviço externo (ex.: "Buscar dados"): botão com ícone ao lado do campo, desabilita enquanto busca, resultado em `Notice` abaixo do campo, nunca sobrescreve o que o usuário digitou.
- Excluir não existe: **inativar** (e reativar). Arquivo "removido" vai para a lixeira interna.

**Teclado**: Enter salva (`IsDefault`), Esc volta (`IsCancel`), Esc também fecha modal e painel de notificações (o painel tem prioridade).

**Tema e cultura**: claro e escuro (persistidos em `Setting`); cursor de mão em tudo que clica (definido uma vez em `App.axaml`); cultura `pt-BR` definida no início.

## 4. Checklist de revisão de tela

- [ ] Conteúdo em `PageContainer`; sem largura fixa nem `Margin="32"` próprio
- [ ] Todo botão de texto tem ícone; botões de linha são `IconOnlyButton` com `Label`
- [ ] Obrigatórios com asterisco e `RequiredHint`; erros embaixo do campo
- [ ] Máscara em todo campo com formato; banco recebe valor sem máscara
- [ ] Exceções → modal de erro (nunca `Notice`); resultados → notificação
- [ ] Perda de dados → modal de confirmação; `Voltar` com `IsCancel`, `Salvar` com `IsDefault`
- [ ] Estados vazios com `Notice` (só depois da primeira carga)
- [ ] Textos em português, sem acento nos identificadores
- [ ] Testado em janela larga e estreita (mínimo 800 x 500)
