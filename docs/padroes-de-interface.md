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
| `PageContainer` | Contêiner de **toda** página: centraliza, limita a largura (`MaxContentWidth`, padrão 1280; formulários 520), margem de 32 px, responsivo |
| `TextMask` | `controls:TextMask.Pattern="AA.AAA.AAA/AAAA-00"` (`0` dígito, `A` letra ou número em maiúscula, demais literais) |
| `NumberMask` | `controls:NumberMask.Kind="Money"` ou `"Percent"`: barra caracteres inválidos e formata ao sair do campo |
| `IDialogService` | Modais de confirmação e de erro (fila: nunca dois ao mesmo tempo) |
| `NotificationService` (Core) + `NotificationCenterViewModel` | Sino, painel lateral, toast e histórico (200 itens) |

Ícones: **só** do conjunto `FASymbol` (não criar ícone próprio). Já em uso: `Add`, `Edit`, `Save`, `Find`, `Back`, `BlockContact` (inativar), `Undo` (reativar), `Delete`, `Accept`, `Dismiss`, `Alert` (sino), `CommentFilled`/`ImportantFilled`/`AlertUrgentFilled` (info/aviso/erro). O conjunto não tem "Info", "Warning" nem "Error"; confira o nome existente antes de usar (a compilação falha se não existir).

## 3. Regras de tela

**Páginas**
- Conteúdo sempre dentro de `PageContainer`. Nenhuma tela define largura fixa nem margem própria.
- Título da página: `FontSize="28"`, `SemiBold`; ação principal ("Nova empresa") à direita do título, com ícone.
- A faixa superior (56 px) tem a barra de seleção (empresa e competência, só nas páginas que `RequiresSelection`) e o sino. Não colocar outra coisa ali.

**Listagens**
- `DataGrid` com a coluna **Ações primeiro e congelada** (`FrozenColumnCount="1"`), só com `IconOnlyButton`.
- Busca por texto: `trim`, sem diferenciar maiúsculas, acentos nem máscara (CNPJ com ou sem pontos), vários termos = todos precisam casar.
- Filtro "Mostrar inativas" mostra **somente** as inativas.
- Estado vazio: `Notice` "Nenhuma <coisa> cadastrada" (sem botão repetido) e "Nenhuma <coisa> encontrada" quando há filtro.
- Cores do `DataGrid` vêm de `App.axaml` (o tema não define; sem isso o cabeçalho fica transparente).

**Formulários**
- Fluxo em **tela própria** (não em diálogo): cabeçalho fixo com `Voltar para <lista>` (`IconButton` ghost, `IsCancel="True"`), título, `RequiredHint`; campos; **somente** "Salvar" no rodapé (`IsDefault="True"`). Não existe botão "Cancelar".
- Voltar ou navegar com alteração não salva → modal "Descartar as alterações?" (comparar com o estado inicial; espaços nas pontas não contam). Sem alteração, sai direto.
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
