# Registro de decisões

Registro cronológico do **porquê** das escolhas. O resumo operacional (o que fazer ao codar) está em `padroes-de-interface.md`, `arquitetura.md` e `receita-crud.md`; o índice em `README.md`.

## 2026-12-11
- **Nome**: solução `ContabilDesk`; os projetos seguem o padrão `ContabilDesk.<Camada>` (ver a seção de arquitetura abaixo).
- **Ambiente de dev**: Linux (Fedora). Alvo de execução: Windows 11 `win-x64`.
- **Plataforma**: .NET 10 (LTS), C# 14.
- **Interface**: Avalonia UI 12.2.1 + FluentAvalonia 3.1.0 (no lugar de WPF, que não roda no Linux). Tema via `FluentAvaloniaTheme`; controles com prefixo `FA` (ex.: `FANavigationView`).
- **Asserções nos testes**: AwesomeAssertions (fork Apache 2.0) no lugar de FluentAssertions, cuja licença mudou a partir da v8 (uso comercial pago).
- **Formato da solução**: `.sln` (não `.slnx`), por compatibilidade com ferramentas.
- **Certificado A1**: acesso por `ICertificateProvider` (a criar em `Core/Certificate`), com implementação Windows e uma de teste para Linux.

## Arquitetura e convenções de código (revisado)
- **Arquitetura**: MVVM na interface, dentro do projeto UI (pastas `Views/` e `ViewModels/`), e camadas por responsabilidade nos projetos. Os nomes do MVVM (Model, View, ViewModel) ficam como **pastas**, não como projetos: MVVM descreve só a camada de tela, e "Model" é ambíguo (entidade, regra, DTO).
- **Projetos**: `ContabilDesk.Core` (entidades + regras de negócio + interfaces), `ContabilDesk.Data` (EF Core), `ContabilDesk.Sefaz`, `ContabilDesk.UI` (Avalonia, executável); testes `ContabilDesk.Core.Tests`, `ContabilDesk.Data.Tests`, `ContabilDesk.Sefaz.Tests` e `ContabilDesk.UI.Tests`, mais `ContabilDesk.Tests.Shared` (fakes usados por mais de um projeto de teste).
- **Dependências**: UI → Core; Data e Sefaz → Core; a UI monta tudo (injeção de dependência). Core não conhece Avalonia, EF Core nem Windows. ViewModels não usam tipos do Avalonia.
- **Idioma do código**: inglês. Termos brasileiros sem tradução ficam como são (`Sefaz`, `Cnpj`, `NFe`, `Cfop`, `Ncm`, `Inss`, `Irrf`, `Fgts`, `SimplesNacional`, `LucroPresumido`, `LucroReal`).
- **Nomes**: claros, sem abreviações, sem exagero de tamanho e **sem preposições** (nada de `De`, `Para`, `Of`, `For`, `To`, `From`, `By`).
- **Glossário**: Competência = `Period`; Arquivo = `Document`; Nota = `Invoice`; Lançamento = `JournalEntry`; Pendência = `Issue`; Folha = `Payroll`; Movimento do extrato = `StatementEntry`.
- Identificadores sem acento. Textos exibidos ao usuário e documentação ficam em português.
- **Sem comentários no código** (nem inline, nem XML doc): os nomes devem bastar.

## Tema visual
- Dois temas minimalistas: escuro com destaque **branco** e claro com destaque **preto**.
- **Fundos**: menu e conteúdo têm a mesma cor, separados só por uma linha vertical fina (conteúdo sem cantos arredondados). Escuro em preto neutro, combinando com o destaque branco (`#0E0E0E`, linha `#262626`); claro em off-white suave (`#F0F1F4`, linha `#D6DAE0`), sem branco puro. Sobrescrito em `App.axaml` (`ThemeDictionaries`).
- Segue o tema do sistema na abertura; botão no rodapé do menu lateral (ícone + texto quando aberto), com os mesmos ícones `FASymbolIcon` do menu (`WeatherSunny` / `WeatherMoon`).
- A cor de destaque é trocada em `ThemeService` (`FluentAvaloniaTheme.CustomAccentColor`). A escolha do usuário é salva na tabela `Setting` (chave `theme`) e restaurada na abertura; sem escolha salva, segue o tema do sistema.
- **Cursor**: mão em todo elemento clicável, definido globalmente em `App.axaml`. Botões só de ícone têm tooltip e nome de acessibilidade.

## Navegação
- **Menu lateral** (detalhado em `planejamento.md`, 6.0): grupo **Cadastros** (Empresas, Certificados), grupo **Fechamento do mês** (Competência, Busca de notas, Notas fiscais, Extrato bancário, Lançamentos, Folha, Pendências, Obrigações) e grupo **Sistema** no rodapé, nesta ordem: Histórico e lixeira, Configurações e Tema (o último). Títulos de seção em fonte 15 semibold (altura 34) e itens em fonte 13, para o título se destacar e o menu inteiro caber na altura padrão da janela (700px). A ordem segue o fluxo do mês; os nomes seguem o vocabulário do escritório e as três áreas do escopo (Contábil, Fiscal e Folha).
- **Integração com o governo** (NF-e, NFS-e, NFC-e e certificado A1) tem lugar próprio no menu (Certificados e Busca de notas), embora só seja implementada na fase 3.
- **Seletor de empresa e competência**: fixo no topo da área de conteúdo, compartilhado pelas telas do grupo "Fechamento do mês". As empresas vêm do cadastro (Empresas), só as ativas; o mês é `AAAA-MM` (mês e ano em listas, com setas de mês anterior e próximo), padrão = mês anterior ao atual. A última escolha é lembrada na tabela `Setting` (`selection.company` e `selection.period`); empresa inativada ou removida é descartada. As telas de Cadastro não mostram o seletor. Sem empresas, a barra avisa para cadastrar uma. O estado vive em `WorkSelection` (Core) e a barra é `SelectionBarViewModel`.
- **Tema**: é um item do rodapé do menu (o último do rodapé, abaixo de Configurações), para ficar igual aos demais itens, sem linha separadora.
- **Tela inicial**: sempre **Empresas** (item selecionado ao abrir o app).

## Padrões de tela (valem para todas as telas)
- **Data e hora**: sempre as do sistema operacional (`TimeProvider.System`, hora local), injetadas por `TimeProvider` para permitir teste com relógio fixo.
- **Formulários**: campo obrigatório leva **asterisco vermelho** no rótulo; sem asterisco é opcional. Cada formulário mostra, de forma sutil, "* campos obrigatórios" (`RequiredHint`). Os campos usam `FormField` (rótulo, asterisco e mensagem de erro abaixo do campo); o erro some quando o usuário edita o campo. Todos os erros aparecem de uma vez ao salvar.
- **Botões**: sempre com **ícone no início** indicando a ação (`IconButton` com `Symbol`). Inativar usa `BlockContact` (cadastro bloqueado) e Reativar usa `Undo` (desfaz a inativação); `Pause` e `Play` não, porque sugerem mídia. Botão só de ícone leva tooltip e nome de acessibilidade.
- **Avisos**: componente `Notice` (`Controls/Notice.cs`) com quatro tipos (`NoticeKind`): **Info**, **Success**, **Warning** e **Error**. Tem ícone do tipo, título, mensagem e, opcionalmente, uma ação (botão com ícone) à direita. Ícones do próprio conjunto `FASymbol`, sempre preenchidos: `CommentFilled` (info), `ImportantFilled` (aviso) e `AlertUrgentFilled` (erro), porque o conjunto não tem os ícones clássicos de "i", triângulo e círculo com X. Não desenhar ícones próprios. Cores: erro e aviso vêm dos brushes do sistema; info usa `NoticeInfoBrush` (azul, definido em `App.axaml` para os dois temas), pois a cor de destaque do app é branca/preta. Usado hoje para "nenhuma empresa cadastrada" (lista de empresas, sem ação, pois a própria tela já tem o botão "Nova empresa", e barra do seletor, com ação "Ir para Empresas") e "nenhuma empresa encontrada" (filtro sem resultado).
- **Largura e centralização das páginas (responsivo)**: todo conteúdo de página fica dentro do `PageContainer`, que centraliza o conteúdo na área ao lado do menu, limita a largura máxima e mantém 32 px de margem nas laterais. Em janelas estreitas o conteúdo ocupa o espaço disponível; em telas grandes sobra espaço igual dos dois lados, em vez de tudo colado à esquerda. Larguras padrão: **listagens e telas gerais 1280 px** (`MaxContentWidth`, padrão do componente) e **formulários 520 px** (`MaxContentWidth="520"`). Telas novas usam o mesmo componente; nenhuma define largura fixa nem margem própria.
- **Voltar no lugar de Cancelar**: telas de formulário (cadastro e edição) não têm botão "Cancelar". No topo, **fixo** (não rola com o formulário), fica um botão discreto com seta e o texto "Voltar para <lista>" (`IsCancel`, ou seja, o Esc também volta). Embaixo fica só a ação principal ("Salvar", `IsDefault`, ou seja, o Enter salva).
- **Aviso ao descartar (modal)**: se o formulário **não foi alterado**, Voltar sai direto. Se foi (compara com o estado inicial: texto sem espaços nas pontas, regime, anexo e situação), abre um **modal** "Descartar as alterações?" com "Descartar" e "Continuar editando" (a opção segura é a padrão; Esc = continuar editando). O mesmo modal vale ao clicar em **qualquer item do menu lateral** durante a edição: a navegação só acontece se o usuário descartar (`PageViewModel.ConfirmLeaveAsync`); o destaque do menu volta para a página que está aberta.
- **Modal x aviso na tela**: tudo que **exige decisão ou atenção** vira **modal** (confirmações de ação destrutiva ou de perda de dados; **erros inesperados**, como exceções e falhas de banco ou de "backend"). **Informação** continua como `Notice` na tela (resultado da busca por CNPJ, lista vazia, etc.). Erro de **validação** do usuário fica embaixo do próprio campo, sem modal.
- **Componentes reutilizáveis em todo o app**: modais e demais utilitários são **componentes únicos**, nunca recriados por tela. Modais: `IDialogService` (`ConfirmAsync`, `ShowErrorAsync`), registrado no contêiner, injetado nos ViewModels, com implementação `DialogService` (FluentAvalonia `FAContentDialog`) e `FakeDialogService` nos testes; os modais entram em fila (nunca dois ao mesmo tempo). Tela: `IconButton`, `IconOnlyButton`, `FormField`, `RequiredHint`, `Notice`, `TextMask`, `NumberMask`. Precisou de um padrão novo (ex.: modal de entrada de dados, de progresso)? Estende-se o componente compartilhado em vez de montar um específico na tela.
- **Central de notificações (sino)**: o ícone de sino fica sempre à direita da faixa superior (na mesma linha da barra de seleção de empresa e competência), com um contador vermelho de não lidas (99+) que fica sempre inteiro dentro da área do sino (sem margem negativa, que cortaria a bolinha) e com folga da borda direita da janela. Clicar abre uma gaveta na lateral direita, **por cima** do conteúdo (não empurra a tela), com o histórico, do mais novo para o mais antigo: ícone do tipo, título, mensagem, hora (relógio do sistema: "Hoje, 10:30", "Ontem, 23:59", "09/12/2026 08:05") e uma bolinha nas não lidas. Clicar em um item marca como lido; no topo há "Marcar tudo como lido", "Limpar" (pede confirmação em modal) e "Fechar". Fecha pelo sino, pelo X, clicando fora ou com Esc (o Esc fecha o painel antes de qualquer outro atalho da tela).
- **O que vai para o sino**: eventos e resultados que não exigem decisão: empresa cadastrada/atualizada/inativada/reativada, resultado da busca por CNPJ e, no futuro, resultados de buscas e sincronizações, vencimento de certificado, pendências. **Erros mostrados em modal também ficam registrados** (para reler o texto depois). Quem publica usa sempre o `NotificationService` (Core), único e reutilizável: `PublishAsync(tipo, título, mensagem, highlight)`. Publicar **nunca quebra** a operação principal (falha ao gravar a notificação só vai para o log).
- **Toast**: ao publicar com `highlight` (padrão), aparece um aviso no canto inferior direito por 5 segundos (pode fechar no X), e fica no histórico. Não aparece com o painel aberto. Registros silenciosos (`highlight: false`) vão só para o histórico: erros já mostrados em modal e o resultado da busca por CNPJ (que já aparece embaixo do campo).
- **Histórico persistente**: tabela `Notifications` no SQLite (tipo, título, mensagem, data e hora local, lida), guarda as **200 mais recentes** (as mais antigas são apagadas ao publicar). Título até 120 e mensagem até 500 caracteres (o excedente vira "…").
- **Erros inesperados em geral**: exceções não tratadas na tela (`Dispatcher.UIThread.UnhandledException`) e na inicialização mostram o mesmo modal "Algo deu errado" e são registradas no log (`Trace`); o aplicativo não fecha.
- **Listagens**: a coluna **Ações é sempre a primeira** da tabela e fica **congelada** (`FrozenColumnCount`), para os botões não ficarem escondidos pela rolagem horizontal quando a tabela crescer.
- **Botões em tabelas**: ações dentro de linhas de listagem são **botões só de ícone** (`IconOnlyButton`, 32 x 32): fundo transparente, um fundinho sutil ao passar o mouse, **tooltip e nome de acessibilidade obrigatórios** (propriedade `Label`, ex.: "Editar empresa"). Sem texto, para economizar espaço. A regra "todo botão tem ícone" continua valendo; botões de texto grandes ficam para ações da tela (Nova empresa, Salvar).
- **Máscaras**: todo campo com formato esperado **tem máscara** na digitação; o **banco guarda só o valor, sem máscara** (a máscara existe apenas na tela). Isso também simplifica filtros e buscas. Texto colado em qualquer formato (com ou sem pontuação, com espaços ou quebra de linha) é reformatado. Implementação reutilizável em `UI/Controls`: `TextMask.Pattern` (padrão com `0` = dígito e `A` = letra ou número em maiúscula; o resto é literal; os separadores só aparecem quando há mais um caractere, para o Backspace funcionar) e `NumberMask.Kind` (`Money` e `Percent`: barra letras e símbolos e formata ao sair do campo, `1234,5` vira `1.234,50`; ponto ambíguo não é descartado em silêncio, o erro explicativo aparece ao salvar). Padrões previstos: CNPJ `AA.AAA.AAA/AAAA-00` (alfanumérico), CPF `000.000.000-00`, CEP `00000-000`, telefone `(00) 00000-0000`, data `00/00/0000`, competência `0000-00`. O `MaskedTextBox` do Avalonia foi descartado: trata o ponto da máscara como separador decimal da cultura e se perde com o cursor e a colagem.
- **Cultura**: `pt-BR` definida na inicialização (números, moeda e datas).
- **Tabelas**: `DataGrid`; as cores dos cabeçalhos, linhas e seleção são definidas em `App.axaml`, porque o tema do FluentAvalonia não as fornece (sem isso o texto do cabeçalho fica transparente).

## Cadastro de empresas
- **Campos**: CNPJ\*, razão social\* (até 150), regime tributário\* (Simples Nacional, Lucro Presumido, Lucro Real), anexo do Simples, RBT12 (Simples), percentual de presunção do lucro (Presumido) e situação ativa/inativa. Campos que não se aplicam ao regime escolhido são limpos ao salvar.
- **CNPJ**: aceita o formato numérico e o **alfanumérico** (em vigor a partir de julho de 2026: valor do caractere = código − 48, pesos 6,5,4,3,2,9,8,7,6,5,4,3,2). Guardado **sem máscara** (14 caracteres, maiúsculas, único; coberto por teste que lê a coluna do SQLite) e exibido formatado, com máscara na digitação. Rejeita sequência de caracteres iguais.
- **Números no formulário** (`DecimalInput`): só o formato brasileiro. Milhar com ponto (opcional, em grupos de três) e decimais com **vírgula**: `1.234,56` e `1234,56` valem; `1234.56`, `7.5`, `12.34.56` e `-5` são recusados com mensagem explicando, para que `7.5` nunca vire 75 em silêncio. Presunção do lucro não aceita separador de milhar. Máximo de duas casas decimais; RBT12 até `CompanyService.Rbt12Max` (cabe em `decimal(18,2)`).
- **CNPJ duplicado**: a mensagem diz quando a empresa existente está **inativa** e como reativá-la ("Mostrar inativas"). O campo CNPJ não tem limite de caracteres, para não cortar um CNPJ colado com espaços ou quebra de linha; a normalização limpa a pontuação.
- **Falhas de acesso ao banco** na tela de Empresas (carregar, salvar, inativar/reativar) não derrubam o app: aparece um `Notice` de erro, o formulário continua aberto e o erro vai para o `Trace`.
- **Teclado no formulário**: Enter salva (`IsDefault`) e Esc cancela (`IsCancel`).
- **Busca na lista**: ignora espaços nas pontas e repetidos, maiúsculas e acentos. Procura por trecho ("contém", como um `LIKE %texto%`). No nome, cada palavra digitada precisa aparecer, em qualquer ordem (`quente padaria` acha "Padaria Pão Quente"). No CNPJ, aceita trecho com ou sem pontuação (`11.222.333/0001-81`, `222333`, `0001-81`, `12ABC345`). A busca é feita em memória no `CompanyService`.
- **Busca de dados pelo CNPJ** (botão "Buscar dados" ao lado do campo CNPJ): consulta gratuita à base pública da Receita Federal por API comunitária, **só quando o usuário clica** (nunca automática). Provedores em ordem: **BrasilAPI** e, se estiver fora do ar, **Minha Receita** (mesmo formato de resposta; o "não encontrado" do primeiro não consulta o segundo). Código em `ContabilDesk.Sefaz/Registry` (`HttpCnpjLookup`, `FallbackCnpjLookup`, registro por `AddCnpjLookup()`), com a interface `ICnpjLookup` no Core. Sem chave e sem cadastro; timeout de 8 s por provedor; User-Agent genérico.
- **O que a busca preenche**: razão social e **sugestão** de regime. Preenche **só campos vazios**, nunca sobrescreve o que o usuário digitou ou alterou (o que a própria busca preencheu pode ser trocado por uma nova busca, por exemplo depois de corrigir o CNPJ). Anexo, RBT12 e percentual de presunção continuam manuais. Mostra um aviso com a origem e pede conferência; aviso amarelo se a situação cadastral não for ativa, se o CNPJ não for encontrado ou se o serviço estiver indisponível. A empresa sempre pode ser cadastrada à mão.
- **Sugestão de regime** (`CnpjRegistration.SuggestRegime`): optante pelo Simples ou MEI = Simples Nacional; senão, a forma de tributação da ECF mais recente (apenas "Lucro Real" e "Lucro Presumido"; arbitrado, imune e isenta não geram sugestão). É sugestão, o contador confirma, coerente com "o sistema não decide regime".
- **Limites conhecidos**: base da Receita atualizada cerca de uma vez por mês (dados com até uns 45 dias); serviços comunitários, sem contrato nem garantia; o CNPJ alfanumérico foi aceito no formato pela BrasilAPI, mas ainda não foi comprovada uma consulta real de CNPJ alfanumérico (revisar quando houver um). **Privacidade**: só o CNPJ (dado público) sai do computador, mas o operador da API pode saber quais CNPJs o escritório consulta; exceção ao princípio "dados locais". Pendente: chave liga/desliga em Configurações, quando a tela existir.
- **Exclusão**: empresa não é apagada, é **inativada** (some do seletor e pode ser reativada). Na lista, a caixa "Mostrar inativas" mostra **somente** as inativas (e não ativas e inativas juntas), então ao reativar a empresa ela sai dessa lista.
- **Banco**: SQLite em `LocalApplicationData/ContabilDesk/contabildesk.db` (no Windows, `%LOCALAPPDATA%`). Migrations aplicadas na abertura do app. Ferramenta `dotnet-ef` como local tool (`dotnet-tools.json`): `dotnet dotnet-ef migrations add <Nome> --project src/ContabilDesk.Data --output-dir Migrations`.
- **Fakes de teste**: ficam em `tests/ContabilDesk.Tests.Shared` (namespace `ContabilDesk.Tests.Shared`, depende só do Core): `FakeCompanyRepository`, `FakeSettingStore`, `FakeCnpjLookup`, `FixedTimeProvider`. Um fake que só um projeto usa fica no próprio projeto (ex.: `FakeThemeService` na UI.Tests). Nova duplicação entre projetos de teste vai para o Shared.
- **Testes de UI**: `ContabilDesk.UI.Tests` usa `xunit.v3` (exigido pelo Avalonia.Headless.XUnit 12) e renderização Headless, sem abrir janela real.

## Identidade visual
- **Ícone do app**: "C" com duas barras. Variante escura (branco sobre preto neutro: `icon-dark.svg/png`) e clara (preto sobre off-white: `icon-light.svg/png`); o ícone da janela troca com o tema (`MainWindow.axaml.cs`). `icon.ico` (executável) usa a variante escura.
- **Menu lateral**: sem logo nem nome do app (a identidade fica no ícone da janela). O botão de recolher fica em `PaneCustomContent`, e não em `PaneHeader`, porque o `PaneHeader` some quando o menu está recolhido. O botão nativo de recolher está desligado; o estado é `IsPaneOpen` no ViewModel.
- **Fonte**: Inter embutida (`fonts:Inter#Inter`), com `UseSystemFontOnWindows="False"`, para ficar igual no Windows e no Linux.
- **Nome e versão**: "Contabil Desk v0.1.0" exibido discretamente no canto inferior direito; vem de `<Version>` no `ContabilDesk.UI.csproj`.
- **Biblioteca de ícones**: pendente. Hoje todos os ícones de interface são `FASymbolIcon` (FluentAvalonia); só o logo é traço próprio.

## VS Code
- Pasta `.vscode/` versionada: `launch.json` (debug Debug e Release), `tasks.json` (build, build-release, run, test, publish-windows), `settings.json` (solução padrão) e `extensions.json` (C# Dev Kit, C#, Avalonia).
- Abrir o VS Code na pasta `ContabilDesk/` (raiz da solução).

## Agentes de IA (MCP) — fase final
- **Decisão**: o sistema será feito primeiro para uso manual, completo. **Por último** (Fase 4) ganha um servidor **MCP** para que agentes de IA (Claude Desktop, Claude Code) o usem. Desenho completo em `planejamento.md`, seção 16.
- **Arquitetura**: novo projeto `ContabilDesk.Mcp` (console, referencia Core e Data), transporte **stdio**, SDK oficial de C#. É mais uma porta de entrada ao lado da UI (`UI` e `Mcp` → `Core` ← `Data`). Servidor HTTP embutido no app só se a atualização ao vivo da tela fizer falta.
- **Ferramentas**: de tarefa (não de tabela), com respostas resumidas e paginadas, arquivos por caminho. O sistema faz o trabalho determinístico; o agente decide só o ambíguo. Nunca haverá ferramenta de exclusão, de transmissão ao governo, de leitura do certificado/senha, nem comando ou SQL livre.
- **Privacidade**: usar agente em nuvem envia dados de clientes ao provedor (LGPD) e contraria o princípio "dados locais". Por isso é **opcional e desligado por padrão**, com o mínimo de dados e decisão consciente do contador.
- **Regras para o desenvolvimento de agora** (para não gerar retrabalho): operações de negócio como serviços do Core com entrada e saída explícitas; serviços recebem empresa e competência como parâmetro e **não** dependem de `WorkSelection` (estado só da tela); nenhum serviço abre diálogo (arquivo entra por caminho); toda escrita registra a **origem** (Usuário ou Agente) no histórico; operações devolvem resumo; o banco passará a usar WAL e `busy_timeout`.
- **O agente usa o sistema como ele é**: cada ferramenta chama um serviço do Core que a tela também usa, passando pelas mesmas validações. Não existe operação exclusiva do agente nem regra mais frouxa para ele.
- **Permissões configuráveis** em uma aba "Agentes de IA" dentro de Configurações: chave geral (desligada por padrão), grupos de ferramentas (Consulta, Fechamento, Julgamento, Fiscal; ao ligar, só Consulta vem ativa), empresas liberadas, privacidade da folha, pastas permitidas e lista de atividade do agente. A permissão é aplicada **no servidor** e lida a cada chamada; ferramenta desligada não aparece para o agente. **Só a interface altera as permissões**: não haverá ferramenta de configuração para o agente.
- **Suporte inicial: apenas Claude** (Claude Desktop e Claude Code). Outros clientes MCP não serão testados nem terão código específico por ora.
- **A confirmar na hora de fazer**: versão estável do SDK de MCP em C#; se o pacote `.mcpb` aceita executável .NET; política de privacidade e retenção do provedor do modelo.

## Etapa 2: Upload e identificação (2026-12-11)
- **Competência**: `Period` (empresa + mês, índice único) é criada ao abrir o mês pela primeira vez (`PeriodService.EnsureAsync`). A página "Competência" (`PageKeys.Period`) reage à barra de seleção só enquanto está aberta (`PageViewModel.Deactivate`).
- **Arquivos**: o original nunca é alterado nem apagado; o sistema copia para `documents/<cnpj>/<aaaa-mm>/<hash12>_<nome>` ao lado do banco. Caminho gravado é relativo. Nome do arquivo é sanitizado (sem caminhos, caracteres inválidos ou ponto inicial).
- **Duplicidade**: SHA-256 em fluxo; índice único (competência + hash) no banco; a mensagem diz quando o duplicado está na lixeira ("Restaure o arquivo").
- **Tipo**: detectado pelo conteúdo, não pela extensão. XML (`infNFe` + `mod` 55/65 = NF-e/NFC-e; elemento com "nfse" = NFS-e; DTD proibido), OFX por cabeçalho, PDF por `%PDF-` + palavras do nome (extrato, holerite, contracheque), planilha `.xlsx/.xlsm` com "folha"/"lancamentos" no nome. PDF fica sempre como "Conferir" até a leitura do conteúdo (Etapa 4). Tipo não reconhecido é guardado com status **Erro** e o motivo na coluna Validação. Limite de 50 MB por arquivo.
- **Lixeira**: mover para a lixeira não pede confirmação (é reversível) e avisa pelo sino; restaurar volta ao status anterior (`PreviousStatus`). Nada é apagado do disco.
- **Mensagens**: resumo de sucesso e de problemas por notificação (até 3 linhas + "e mais N"); falha inesperada em modal.
- **Componentes novos**: `FileDropZone` (reutilizável) e `IFilePickerService` (seletor de arquivos substituível em testes). Serviços do Core recebem empresa e período por parâmetro (preparado para o MCP).
- **Nomes**: `FindByCnpjAsync` → `FindAsync(string cnpj)`; `OptedForSimples/Mei` → `IsSimples/IsMei` (sem preposições).

## Etapa 3: Leitura fiscal (2026-12-11)
- **Quando lê**: logo depois do envio. `DocumentService.ImportAsync` chama `InvoiceService.ProcessAsync` para documentos NF-e, NFC-e e NFS-e. O documento vira **Validado** (coluna Validação mostra "Saída, nº 5") ou **Erro** com o motivo. O arquivo é lido de novo da pasta do app (`IDocumentStorage.OpenReadAsync`, recusa caminho fora da pasta de documentos).
- **Leitor puro** (`InvoiceReader`): navega por nome local, sem depender do namespace. DTD proibido, sem resolver entidades externas, limite de 10 MB. Valores só em formato invariante (`1234.56`); **vírgula decimal é recusada com erro** em vez de adivinhada, para nunca gravar um valor 100 vezes maior. Data de emissão fica como está escrita (hora do emitente, sem converter fuso).
- **Chave**: NF-e/NFC-e exigem `Id="NFe"+44 dígitos` (ou `chNFe` do protocolo); NFS-e nacional, `Id="NFS"+50 dígitos`; NFS-e ABRASF não tem chave, então usamos `NFSE-<município>-<CNPJ do prestador>-<número>`. Índice único **empresa + chave**: a mesma nota vinda de outro arquivo (ou, na Etapa 5, da busca) é recusada como "já foi lida".
- **Classificação**: emitente = CNPJ da empresa → Saída; destinatário/tomador = CNPJ da empresa → Entrada; nenhum dos dois → o documento fica com **Erro** (regra "CNPJ deve bater") e nada é gravado. Se for os dois, vale Saída. O `tpNF` da NF-e (nota de entrada própria) fica para a validação com XML reais.
- **Pendências** (`Issue`, área Fiscal, não-bloqueantes, a nota é gravada): data fora da competência (média), serviço tomado com ISS retido (média), quebra de numeração das **próprias** notas por tipo e série (baixa; saltos acima de 20 números são ignorados). Evita duplicar a mesma descrição na competência; nunca apaga pendência. A tela Pendências ainda não existe: por ora aparecem resumidas (3 + "e mais N") em Notas fiscais.
- **LGPD**: CPF nunca é gravado; sem CNPJ (pessoa física ou consumidor), o nome também não é gravado e a tela mostra "Pessoa física ou consumidor".
- **Lixeira**: nota de documento na lixeira some da lista (`InvoiceService.ListAsync` filtra pelos documentos ativos), volta ao restaurar. A chave continua reservada.
- **Modelo**: `Invoice` ganhou `CompanyId`, `PeriodId`, `Kind`, `IssuerName`, `RecipientName`, `IsIssRetained`; `Cfop`/`Ncm` ficam só em `InvoiceItem`; `Issue` ganhou `Code`.
- **A confirmar com XML reais**: IBS/CBS (`total/IBSCBSTot/gIBS/vIBS`, `gCBS/vCBS`), PIS/COFINS da NFS-e nacional e variações ABRASF por município.
- **Nome**: `KeyFromId` virou `ExtractKey` (sem preposição).

## Correções de interface e revisão de memória (2026-12-11)
- **Seletor de competência**: a lista de anos não é mais recriada a cada troca; é ajustada no lugar. A causa exata do sumiço da seleção não foi reproduzida em teste (hipótese: recriar os itens enquanto o dropdown fecha); a correção elimina o mecanismo.
- **Erros de binding** corrigidos: título do formulário de Empresas, toast do sino, visibilidade da barra de seleção e o botão "Ir para Empresas" (agora `SelectionBarViewModel.OpenCompaniesCommand`, definido pela janela principal). Teste `BindingErrorTests` impede a volta.
- **Memória**: revisadas assinaturas de evento, `HttpClient`, streams, contextos do EF e timers; nada crítico. Ajustados: a janela cancelava a assinatura do `PropertyChanged` do ViewModel só no fim (agora troca corretamente) e cada troca de tema criava um novo `WindowIcon` (agora são guardados os dois). `MemoryLeakTests` cobre telas coletadas, notificações limitadas a 200 e heap estável após 300 trocas de competência.

## Etapa 4: Contábil (2026-12-11)
- **Processadores de documento**: `DocumentService` recebe uma lista de `IDocumentProcessor` (notas, extratos; folha na Etapa 5) e chama o que aceita o tipo logo após o envio. Documento vira Validado ou Erro com o motivo, igual às notas.
- **OFX** (`OfxReader`): lê SGML e XML, UTF-8 ou Latin1. Só aceita valor com ponto decimal (`-150.50`); vírgula é **recusada com erro**, como nas notas. Sinal do valor define crédito ou débito; guardamos o valor positivo mais o tipo. Sem saldo por linha (o OFX só traz o saldo final), então o modelo não tem `Balance`. Mesmo FITID + data + valor + tipo em outro arquivo da mesma competência não duplica o movimento (arquivos que se sobrepõem).
- **PDF de extrato** (PdfPig): heurística por linha ("dd/mm[/aaaa] histórico valor [C|D]"; segundo valor na linha é saldo e é ignorado; linhas "SALDO" ignoradas). Sem C/D nem sinal negativo, o sinal é deduzido por palavras do histórico e o movimento fica **com sinal incerto**. PDF sem texto (escaneado) falha com a orientação de usar o OFX. Todo extrato em PDF gera pendência "PDF, conferir" (regra 7) e, havendo sinal incerto, outra pendência. PDF só é lido como extrato quando o nome indica extrato; os demais ficam "PDF, conferir" sem leitura.
- **Conciliação** (`ReconciliationService.RunAsync`, botão Conciliar): ordem do escopo. 1) crédito = valor da nota de saída (valor cheio ou líquido do ISS retido) vira recebimento de cliente; 2) débito = valor da nota de entrada vira pagamento a fornecedor; cada nota casa uma vez só (vence a data de emissão mais próxima); 3) regras por palavra-chave; 4) o resto fica "SEM CLASSIFICACAO" e gera uma pendência por movimento. Valor exato apenas: recebimento parcial ou agrupado fica sem classificação (limite conhecido).
- **Regras por palavra-chave**: ignoram acento e maiúsculas, a palavra-chave precisa **começar uma palavra** do histórico (DAS não pega "TODAS"; TARIFA pega "TARIFAS"), a mais longa vale primeiro, direção crédito/débito/ambos.
- **Reexecução**: reclassifica todos os movimentos, apaga e recria só os lançamentos **sugeridos e não confirmados**, mantém os confirmados (e não recria o lançamento do movimento já confirmado) e recria as pendências "sem classificação" ainda abertas. Pendências revisadas nunca são apagadas.
- **Lançamentos sugeridos**: recebimento = débito no banco, crédito em Clientes; pagamento = débito em Fornecedores, crédito no banco; regra de crédito = débito no banco, crédito na conta da regra; regra de débito = débito na conta da regra, crédito no banco. Histórico do lançamento cita a nota ("Recebimento da nota nº 5 - Cliente").
- **Parâmetros em arquivo**: `tables/chart-of-accounts.json` (contas, conta do banco, de clientes e de fornecedores) e `tables/classification-rules.json`. Os arquivos do repositório são **modelos de exemplo** que o contador deve trocar; uma cópia em `%LOCALAPPDATA%/ContabilDesk/tables/` tem prioridade. Validação rigorosa (conta inexistente, código repetido, regra sem palavra-chave) com mensagem em português, mostrada em modal ao conciliar. Os modelos vão para a saída do build e do publish.
- **Telas**: Extrato bancário (filtro "somente sem classificação", resumo, ícone de sinal incerto, botão Conciliar) e Lançamentos (Ações primeiro e congelada, confirmar e desfazer, filtro de não confirmados). Confirmar não gera notificação porque a linha muda na hora; a conciliação publica o resumo no sino (aviso se sobrar movimento sem classificação).
- **Pendente**: edição manual das contas e reclassificação à mão, conta do banco por empresa, tela Pendências.

## Mover arquivo para outra competência (2026-12-11)
- **Motivo**: a pessoa pode enviar o arquivo na competência errada. Apagar e reenviar não resolvia: a chave da nota continua reservada pelo documento antigo ("já foi lida de outro arquivo"). A ação **Mover para outra competência** (botão de ícone na tabela da tela Competência, modal `IDialogService.PickPeriodAsync` começando no mês anterior) corrige sem perder nada. É reversível (dá para mover de volta), então não pede confirmação e avisa pelo sino.
- **O que acontece** (`DocumentService.MoveAsync`): bloqueia se o arquivo estiver na lixeira, na mesma competência ou se o mesmo conteúdo (hash) já existir no destino (mensagem diz se está na lixeira de lá). Depois move o arquivo no disco (`<cnpj>/<aaaa-mm>/`), atualiza o documento e pede ao processador (`IDocumentProcessor.CheckMoveAsync` e `MoveAsync`) para levar os dados lidos.
- **Notas**: a nota muda de competência; as pendências abertas do documento são apagadas e recalculadas para o destino (fora da competência, ISS retido) e a quebra de numeração é refeita nas duas competências. Pendência já revisada nunca é apagada nem movida.
- **Extratos**: os movimentos mudam de competência e voltam a "ainda não conciliado"; os lançamentos sugeridos ligados a eles são apagados; movimentos que já existem no destino (mesmo FITID, data, valor e tipo) são descartados e o documento informa quantos. **Bloqueia se houver lançamento confirmado ligado ao extrato**: a pessoa desfaz a confirmação em Lançamentos e move. É preciso clicar em **Conciliar** de novo nas duas competências (o aviso do sino lembra).
- **Falha no banco** depois de mover o arquivo: o arquivo volta para a pasta antiga e o erro vai para o modal.
- **Limite conhecido**: mover uma nota não refaz a conciliação dos extratos que já casaram com ela; rodar Conciliar de novo resolve.

## Ações em lote na tela Competência (2026-12-11)
- **Seleção**: caixa de seleção dentro da coluna **Ações** (que continua primeira e congelada) e "Selecionar todos" na barra acima da tabela. A barra mostra "N arquivos selecionados" e os botões com ícone: Mover para outra competência, Mover para a lixeira (ou Restaurar, quando a lixeira está aberta) e Limpar seleção. Os botões por linha continuam existindo.
- **Regras**: o modal de competência abre **uma vez** para o lote todo. Lixeira e restauração em lote não pedem confirmação (reversíveis) e geram **uma** notificação ("3 arquivos movidos para a lixeira"). Na mudança de competência, os arquivos aceitos são movidos e os recusados (duplicado no destino, extrato com lançamento confirmado etc.) entram numa notificação de aviso com o motivo de cada um (até 3 linhas). Um erro inesperado no meio do lote para o processamento, mostra o modal e mantém o que já foi feito.
- **Seleção zerada** ao recarregar a lista, trocar empresa ou competência e alternar a lixeira, para nunca agir sobre linhas que o usuário não está vendo. Se a ação falhar sem concluir nenhum arquivo, a seleção é mantida para tentar de novo.

## Script de dados de teste (2026-12-11)
- **Onde**: `scripts/seed-test-data.cs`, programa de arquivo único do .NET 10 (`dotnet run scripts/seed-test-data.cs`) que referencia os projetos Data e Tests.Shared. A pasta `tables/` **não** serve para isso: ela guarda os **parâmetros** do aplicativo (plano de contas e regras), que seguem para o instalador; dado de teste fica fora do produto, em `scripts/`.
- **Como**: gera arquivos fictícios e os importa pelo `DocumentService` e pela conciliação reais, em vez de inserir linhas no banco. Assim a carga acompanha o modelo e exercita a leitura de verdade (inclusive os casos de erro, duplicidade, fora da competência e quebra de numeração).
- **Segurança**: só acrescenta, nunca apaga; recusa gravar em banco que já tenha empresas que não são de teste (a menos que use `--force`); semente fixa e CNPJs inventados, então rodar de novo não duplica. `PublishAot` desligado no script porque o padrão dos programas de arquivo único quebra o EF Core.
- **Ambiente separado**: `XDG_DATA_HOME` aponta o banco do script e do aplicativo (Linux) para uma pasta temporária.

## Configurações: plano de contas e regras no banco (2026-12-13)
- **Motivo**: o contador precisa ajustar contas e regras sem editar JSON à mão. O planejamento previa só leitura e importação (6.7); passou a ser edição no aplicativo, no SQLite. Tabelas de impostos e folha continuam previstas como leitura e importação, porque têm vigência.
- **Carga inicial**: os JSON de `tables/` (ou a cópia na pasta de dados) entram no banco quando não há nenhuma conta. Depois o banco é a única fonte. Regras repetidas no arquivo ficam só com a primeira.
- **Sem exclusão**: contas e regras são inativadas. Conta usada nos lançamentos ou em regra ativa não pode ser inativada. O **código da conta só muda enquanto ela não é usada** em regras (ativas ou inativas), contas dos lançamentos, extrato ou lançamentos, porque todos guardam o código; depois disso fica travado (2026-12-13).
- **Regras**: não podem existir duas com a mesma palavra-chave (ignorando acento, maiúsculas e pontuação) para o mesmo tipo de movimento; "Ambos" conflita com débito e com crédito.
- **Importação**: acrescenta e atualiza (reativando), nunca apaga. Qualquer problema recusa o arquivo inteiro. Pede confirmação.
- **Busca de CNPJ desligada**: o botão "Buscar dados" some e o comando fica bloqueado. Se a preferência não puder ser lida, a busca fica desligada.
- **Pastas**: a pasta de dados é só consulta (mover banco e arquivos exige cuidado próprio e não foi pedido). A pasta de saídas já é gravada, mas só será usada na Etapa 6.

## Listagens: busca, ordenação e paginação (2026-12-13)
- **Motivo**: nenhuma tabela paginava e só algumas tinham busca ou filtro, cada uma montada à sua maneira.
- **Um único modelo** (`TableViewModel<TRow>`) para as sete listagens: Empresas, Competência, Notas fiscais, Extrato bancário, Lançamentos, Plano de contas e Regras. Ordem na tela: busca, filtros extras, paginação, tabela.
- **Paginação em memória**, acima da tabela, com 10 (padrão), 25, 50 ou 100 registros. O volume de uma competência não justifica paginar no banco; se justificar, a troca fica dentro do modelo.
- **Ordenação feita pelo aplicativo**: a ordenação nativa da `DataGrid` só alcançaria a página exibida. `TableSort` intercepta o clique e marca o cabeçalho por classe de estilo.
- **Busca**: sem diferenciar maiúsculas nem acentos; todos os termos precisam aparecer (`TextSearch`). Empresas, contas e regras continuam filtradas pelos serviços do Core.
- **Totais** das telas continuam sendo os da competência inteira, independentemente da busca e da página.
- **Janela baixa**: a página rola em vez de esmagar a tabela.

## Filtro por período nas listagens (2026-12-13)

- **Onde**: nas quatro tabelas com data: Competência (data de envio), Notas fiscais (emissão), Extrato bancário e Lançamentos. Empresas, plano de contas e regras não têm data.
- **Como**: data inicial e final, as duas inclusas, cada uma opcional, dentro do `TableViewModel`. Vale para todas as páginas; os totais continuam sendo os da competência.
- **Contexto**: mudar de empresa ou competência limpa o período, porque as datas antigas esconderiam tudo. Trocar de tela e voltar mantém.
- **Entrada**: digitada com máscara ou escolhida no calendário, que abre no mês dos registros listados. Data inválida ou período invertido mostra o erro na própria barra.
- **Colunas**: as de Notas fiscais e Lançamentos foram estreitadas para caber na janela padrão; "Número / série" virou "Nº / série".
- **Limpar filtros**: um botão único na barra, em todas as listagens, volta busca, período e opções da tela ao padrão (inclusive "Mostrar lixeira" e "Mostrar inativas"). Não mexe em ordenação nem em registros por página. Não pede confirmação, porque não se perde nada. Substituiu o "X" do período.

## Trabalho manual: pendências, classificação e lançamentos (2026-12-13)

Fecha os itens de código das etapas 3 e 4.

- **O que foi feito à mão nunca é desfeito pelo aplicativo**: conciliar de novo mantém a classificação manual, o lançamento ajustado e o confirmado, e as pendências revisadas ou com observação. Só o que ninguém tocou é recalculado.
- **Movimento classificado à mão**: nova situação `Manual`; a classificação mostrada é o nome da conta. O lançamento sugerido é refeito na hora e a pendência de "sem classificação" sai. A conta do banco não pode ser escolhida. "Desfazer" volta a "sem classificação", com confirmação.
- **Lançamento ajustado**: editar débito, crédito, histórico ou observação deixa o lançamento como "Ajustado" (`IsSuggested = false`). "Desfazer o ajuste" volta à sugestão, com confirmação. Confirmado não se edita; é preciso desfazer a confirmação.
- **Mover o arquivo do extrato** é recusado enquanto houver lançamento confirmado, ajustado ou movimento classificado à mão, para não perder trabalho em silêncio.
- **Pendência**: passou a guardar o movimento de origem (`StatementEntryId`), para sair quando ele é classificado. Pendências de arquivos na lixeira não aparecem. Não há exclusão: marca-se "Revisado".
- **Conta do banco por empresa** (`Company.BankAccountCode`): vazia usa a conta das Configurações. Conta usada assim não pode ser inativada nem ter o código alterado; se estiver inativa, conciliar é recusado com a explicação.
- **Itens da nota**: tela de consulta aberta pela lista. A coluna "Itens" saiu da lista, para caber a coluna de ações.
- **Formulários sobre tabelas do fechamento**: base única (`FormPageViewModel`) com "Voltar", "Salvar" e a pergunta de descarte. O formulário fica preso ao registro aberto, mesmo que a empresa ou a competência mude na barra.
- **Copiar para consultar fora do app**: o detalhe da nota copia a **chave de acesso**, que é o que os portais de NF-e e da NFS-e nacional pedem; o número sozinho se repete entre emitentes e séries. A NFS-e municipal (ABRASF) não tem chave (o código guardado é interno e não aparece na tela), então ali se copia o número. A confirmação fica no próprio botão, para não encher o histórico.
- **Marcar não move a linha**: nas Pendências a ordem é por gravidade e data, sem separar as revisadas, e marcar "Revisado" atualiza só aquela linha. Com "Somente em aberto" ligado, a recém-marcada fica visível (dá para desmarcar) até o filtro mudar ou a tela ser reaberta.

## Listas de escolha com busca (2026-12-14)

- **`SearchSelect`** substitui o `ComboBox` onde as opções são registros que crescem: empresa (barra do topo) e conta (empresa, classificar, editar lançamento, contas dos lançamentos, regra). A busca ignora maiúsculas e acentos; empresa também é achada pelo CNPJ sem máscara. Vale sempre nesses campos, mesmo com poucos registros, para o comportamento não mudar com o tempo.
- É um componente próprio (botão com lista suspensa), não o `AutoCompleteBox`, que aceita texto livre e deixaria o campo sem registro escolhido.


## Etapa 5: Folha (2026-12-15)

- **Sem planilha real**: o formato foi montado a partir do escopo (5.5). O aplicativo gera a planilha modelo (botão "Salvar planilha modelo"). Colunas: Funcionário e Salário base (obrigatórias), horas extras 50% e 100%, faltas em dias, outros proventos, outros descontos, custo do vale-transporte no mês e dependentes. O nome do arquivo precisa conter "folha" ou "lancamentos".
- **Tudo ou nada**: uma linha inválida recusa o arquivo inteiro, com o número da linha. Folha pela metade é pior que folha nenhuma. Número em texto só no padrão pt-BR (`3.000,50`); `3000.50` é recusado. CPF não é lido nem gravado; coluna desconhecida com dados vira pendência.
- **Tabelas**: `tables/payroll.json`, uma entrada por vigência, **lidas do arquivo** (não vão para o banco). Importar em Configurações acrescenta ou substitui a vigência de mesmo início e recusa arquivo incompleto ou com vigências sobrepostas. Campo ausente nunca vira zero.
- **Fontes de 2026** (conferidas em 2026-12-15): INSS, Portaria Interministerial MPS/MF nº 13/2026; IRRF, desconto simplificado, dependente e redução, página de 2026 da Receita Federal e Lei nº 15.270/2025; FGTS, Lei nº 8.036/1990, art. 15; vale-transporte, Decreto nº 10.854/2021, art. 114; dispensa de IRRF até R$ 10,00, Lei nº 9.430/1996, art. 67 (texto visto em resultado de busca, não no Planalto).
- **A confirmar com o contador**: divisor 220, mês de 30 dias, adicionais de 50% e 100%, alerta de horas extras em 30% do salário; a redução do IRRF calculada sobre o bruto, antes do INSS (é como os exemplos da Receita fazem, a lei só diz "rendimentos tributáveis"); a dispensa de R$ 10,00 aplicada ao salário.
- **Regras do cálculo**: bruto = salário + horas extras + outros proventos − faltas; outros proventos entram nas bases de INSS, IRRF e FGTS; outros descontos só no líquido; vale-transporte é o menor entre 6% do salário base e o custo informado; arredondamento em centavos, meio para cima (no INSS, só no total, o que pode diferir 1 centavo de outros sistemas).
- **Não calculado**: reflexo das horas extras no DSR (gera pendência), desconto do DSR nas faltas, férias, 13º, rescisão, adicionais, pensão, jornada diferente de 220 horas e aprendiz (FGTS de 2%).
- **Fora da vigência**: calcula com a tabela mais recente, marca a linha e gera pendência alta.
- **Recalcular**: relê todas as planilhas ativas da competência. Nada é editado à mão na folha, então refazer não perde trabalho. Se as tabelas estiverem inválidas, nada muda. Pendências revisadas são mantidas.
- **Funcionário repetido** (mesmo nome em duas linhas ou dois arquivos) gera pendência alta; o caso comum é a planilha corrigida enviada sem retirar a antiga.
- **Biblioteca**: ClosedXML, no Core (leitura e planilha modelo), como o PdfPig.

## Instalador: Velopack (2026-12-15)

- **Velopack em vez de Inno Setup ou scripts**: gera instalador, desinstalador e, depois, atualização automática, sem custo, e o pacote de Windows é montado no Linux (`scripts/build-installer.sh`). O amigo recebe só o `Setup.exe`.
- **Identificador `ContabilDeskApp`**: com `ContabilDesk`, o instalador usaria a mesma pasta do banco e dos documentos, e desinstalar apagaria os dados.
- **Sem CI e sem atualização automática por enquanto**: a atualização automática pede um repositório público só de instaladores, para não embutir token do GitHub no app.
- **Sem assinatura de código**, para não ter custo.
- **Ainda não testado em Windows.**

## Ordem das fases (2026-12-16)

- **Agentes de IA (MCP) passam a ser a Fase 2**, para o agente usar o que a Fase 1 já faz. Planejamento tributário, holerite e IBS/CBS viram a Fase 3; certificado A1, SEFAZ, NFS-e e assinatura de código, a Fase 4. Os registros anteriores deste arquivo usam a numeração antiga.
- **Nada do MCP foi programado.** A Fase 1 só ganhou o que evita retrabalho: a origem (Usuário ou Agente) no histórico.

## Fechamento da Fase 1 (2026-12-16)

- **Planilha de revisão**: botão na tela Competência. Abas RESUMO, PENDENCIAS, NOTAS_FISCAIS, EXTRATO, LANCAMENTOS_SUGERIDOS, FOLHA e CHECKLIST_OBRIGACOES, com as colunas amarelas "Revisado (S/N)" e "Observacao". **Nunca sobrescreve**: se o arquivo existe, o nome ganha data e hora, para não perder o que o contador escreveu nele. O que se digita na planilha não volta para o sistema. Texto vindo de arquivo entra como texto, nunca como fórmula.
- **Sem HOLERITES_PDF e APURACAO_PREVIA**: dependem da conferência de holerite e da apuração prévia (Fase 3).
- **Obrigações**: a lista vem de `tables/obligations.json` (troca pelo botão "Importar lista"), por regime e, nas anuais, pelo mês. A que acompanha o aplicativo é marcada como **exemplo** e não tem prazos: prazo errado é pior que nenhum. Só o que o contador preenche é gravado; registro preenchido continua visível se o regime ou a lista mudar.
- **Histórico**: falhar ao gravar o histórico não desfaz nem interrompe a operação. Cobre envio, lixeira, restauração, mudança de competência, conciliação, folha, planilha e obrigações. Edições linha a linha (classificação, lançamentos, pendências) e cadastros ficam de fora por enquanto.
- **Pagamento de nota de mês anterior**: a conciliação também procura nas notas das 3 competências anteriores que ainda não foram pagas. Três meses cobrem os prazos comuns sem aumentar muito a chance de casar um valor igual por engano.
- **Cópia do banco**: uma por dia, ao abrir o aplicativo e antes das migrações, em `backups` na pasta de dados (30 mais recentes, `VACUUM INTO`). Copia só o banco, não os arquivos enviados, e fica no mesmo disco: não substitui um backup externo.
- **CI e instalador no GitHub**: substitui o "sem CI" de 2026-12-15. O CI compila sem avisos e testa em Linux; uma tag `v*` gera o instalador e o guarda como artefato. Continua sem release pública, sem atualização automática e sem assinatura.

## Extrato em PDF: layout só com o dia (2026-12-29)

- **Motivo**: o primeiro extrato real (Banrisul, outubro de 2026) não era lido ("Nenhum movimento reconhecido"). Esse layout traz só o dia no começo da linha, o mês e o ano no cabeçalho (`MOVIMENTOS OUT/2026`), o nome do pagador na linha de baixo (`NOME: ...`), o sinal depois do valor (`213,73-`) e a linha `SALDO NA DATA` ao fim de cada dia.
- **Leitura**: o leitor por linha saiu de `PdfStatementReader` para `StatementLineParser`. Os formatos de data aceitos são só `dd/mm` e `dd/mm/aaaa` (ano com 2 dígitos deixou de valer); no layout novo a data completa é montada com o dia da linha e o mês e o ano do cabeçalho. No novo, a data vem do cabeçalho de mês mais o dia; linha sem dia pertence ao último dia visto; `NOME:` é anexado ao histórico do movimento anterior (para as regras de palavra-chave acharem o nome).
- **Sinal**: se algum débito vem com sinal e nenhum movimento tem C/D, o valor sem sinal é crédito. Antes era deduzido por palavras do histórico e ficava errado em "DEP DIN CX" (sem palavra reconhecida) e "ESTORNO TARIFA" (a palavra TARIFA vencia). "ESTORNO" agora sempre indica crédito na dedução.
- **Conferência pelo saldo**: com `SALDO ANT` e `SALDO NA DATA` no PDF, o dia só deixa de ser "sinal incerto" se a soma dos movimentos bater com a variação do saldo. Saldo que não bate mantém a incerteza (e a pendência), e como o saldo seguinte parte do anterior, os dias depois também ficam incertos.
- **Dado real**: o extrato usado na validação não entrou no repositório. Os testes usam um extrato fictício no mesmo formato.
- **Ainda não coberto**: layout de outros bancos; extrato com mais de um mês no mesmo PDF só funciona se cada mês tiver o seu cabeçalho `MOVIMENTOS`.

## Documentos que o código não lê: o agente de IA (2026-12-29)

- **Sistema com o agente em primeiro lugar**: o que o código não lê (comprovantes, guias, boletos, PDF escaneado, layouts de bancos desconhecidos) será lido pelo Claude Code do usuário e entregue ao sistema por ferramentas MCP (Fase 2), em campos estruturados. O código continua lendo o que é estruturado: XML, OFX e PDF de extrato com texto em layout conhecido.
- **Sem OCR e sem modelo de linguagem local no aplicativo.** Sem "anexar à mão" como alternativa: não será construído um caminho manual paralelo para esses documentos.
- **O sistema confere o que o agente entrega**: extrato transcrito só vale se a soma bater com o saldo inicial e o final; comprovante só vale se casar com um movimento do extrato (número do documento, ou valor e data) e tiver o CNPJ da empresa. O que não passar vira pendência "extraído por IA, conferir", com origem Agente no histórico.
- **Privacidade**: o agente passa a ler o arquivo, não só resumos, então o conteúdo sai do computador (seção 16.4 do planejamento). Continua opcional e desligado por padrão, e depende do aval dos clientes do escritório.
- **Ainda não programado**: a tabela para os dados do comprovante e as ferramentas de transcrição. A tela Obrigações já tem "Anexar arquivo" para recibos e guias das obrigações; isso é outro recurso e não foi alterado.

## Selo "Conferir" dos PDFs (2026-12-29)

- **Campo `Document.NeedsConference`** (migração `AddDocumentNeedsConference`): o selo "Conferir" na lista de arquivos deixou de ser deduzido do tipo. PDF genérico e holerite em PDF nascem com o selo, porque o código não lê o conteúdo e o agente de IA é quem transcreve.
- **Extrato em PDF**: o selo só fica se algum movimento for incerto (sinal não confirmado pelo saldo). Extrato conferido pelo saldo aparece como "Validado", com a mensagem "PDF lido, sem movimentos incertos". A pendência "extrato em PDF lido por heurística" continua sendo aberta sempre; não foi alterada.
- **Mensagem dos PDFs genéricos**: "PDF não lido pelo sistema: o conteúdo será transcrito pelo agente de IA." (a antiga dizia que o tipo era definido pela leitura do conteúdo, o que não é verdade: o tipo vem do nome do arquivo).
- **Dados existentes**: a migração marca o selo nos PDFs e holerites já gravados, e nos extratos com movimento incerto, e atualiza as mensagens antigas.
