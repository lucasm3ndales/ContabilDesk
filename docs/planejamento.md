# Planejamento: Sistema Contábil Desktop (.NET)

> Guia de trabalho para o desenvolvimento, em modo "vibe coding", com revisão e testes a cada etapa.
> Base: o escopo do protótipo em Python (ESCRITORIO), versão 3.
> Documento vivo: atualizar conforme as decisões forem sendo tomadas.
> Ambiente de desenvolvimento: **Linux (Fedora)**. Alvo de execução: **Windows 11 (win-x64)**. Por isso a interface usa **Avalonia UI** e não WPF (ver seção 2).

---

## 1. Visão geral

Um aplicativo de desktop para Windows 11, de uso individual, que o contador usa para:

1. Cadastrar a empresa (CNPJ) que está atendendo no momento.
2. Subir os documentos do mês (XML de nota, extrato, planilha de folha, holerites).
3. Ver a lista de arquivos enviados, com status e validações.
4. Executar ações sobre esses arquivos (processar, conciliar, calcular, revisar).
5. Gerar a planilha de revisão do mês, com a lista de pendências.

O sistema **não transmite nada** para governo, não apaga arquivos e não decide regime tributário. O contador revisa e transmite.

### Princípios

- **Simples de manter**: um usuário, uma máquina, um executável.
- **Dados locais**: nada sai do computador, exceto consultas à SEFAZ e a atualização do programa. Única exceção planejada: o uso **opcional** de um agente de IA (seção 16), que fica desligado por padrão.
- **Sem apagar**: o que sai do fluxo vai para a lixeira interna.
- **Rastreável**: todo processamento gera histórico no banco.
- **Parâmetros fora do código**: alíquotas e tabelas ficam em tabelas editáveis, não fixas no código.

---

## 2. Decisões já tomadas

| Tema | Decisão | Motivo |
| --- | --- | --- |
| Linguagem | C# 14 (.NET 10, LTS) | Já usado na empresa; bom suporte a XML fiscal |
| Interface | Avalonia UI 12 com FluentAvalonia 3 (estilo Windows 11) | Multiplataforma: desenvolve e testa no Linux, executa no Windows. XAML parecido com WPF, modo escuro e Mica |
| Ambiente de dev | Linux (Fedora), .NET 10 SDK | WPF não roda no Linux; Avalonia roda nos dois |
| Plataforma de destino | Windows 11, `win-x64` | O contador usa Windows; o build final é gerado para essa plataforma |
| Padrão | MVVM (CommunityToolkit.Mvvm) | Separa tela da lógica, mais fácil de testar |
| Banco | SQLite com Entity Framework Core | Um arquivo, sem servidor, backup simples |
| Controle de versão | Git + GitHub (repositório privado) | Histórico e backup do código |
| Build e release | GitHub Actions | Gera o instalador a cada versão |
| Atualização automática | Velopack, com releases no GitHub | Gratuito e suporta Avalonia |
| Instalador | Gerado pelo Velopack | Um arquivo, sem instalar nada à mão |
| Planilhas | ClosedXML (Excel) | Gera a planilha de revisão sem precisar do Office |
| PDF | PdfPig (texto) | Lê extrato e holerite em PDF com texto |
| Certificado A1 | Windows (repositório de certificados) no uso real, atrás de uma interface (`ICertificateProvider`) | O Windows protege a chave privada; a interface permite testar no Linux com `.pfx` de teste |

### Pendente de decisão

- Biblioteca fiscal: Zeus DFe.NET para NF-e e NFC-e (licença a confirmar). NFS-e pelo Portal Nacional (ver seção 9).
- NFC-e: priorizar importação de XML; leitura da chave do cupom como complemento (ver seção 9.1).
- Assinatura digital do executável (ver seção 10, custos).
- Confirmar se o Zeus DFe.NET funciona no Linux (assinatura XML e certificado), para testar a camada fiscal no ambiente de dev.
- IDE no Linux: VS Code com C# Dev Kit ou JetBrains Rider (conferir a licença de uso).

---

## 3. Stack técnica

```
Linguagem .......... C# 14 / .NET 10 (LTS)
Interface .......... Avalonia UI 12 + FluentAvalonia 3 (Fluent / Windows 11)
MVVM ............... CommunityToolkit.Mvvm
Injeção de dep. .... Microsoft.Extensions.DependencyInjection
Banco .............. SQLite + Microsoft.EntityFrameworkCore.Sqlite
Logs ............... Serilog (arquivo local)
XML fiscal ......... System.Xml.Linq (nativo) + classes de NF-e
Planilhas .......... ClosedXML
PDF ................ PdfPig
OFX ................ parser próprio (formato simples)
Testes ............. xUnit + AwesomeAssertions
Atualização ........ Velopack
CI/CD .............. GitHub Actions
```

---

## 4. Estrutura do repositório

```
ContabilDesk/
├── .github/
│   └── workflows/
│       ├── ci.yml                     # build + testes a cada push
│       └── release.yml                # gera release e instalador ao criar tag
├── src/
│   ├── ContabilDesk.Core/             # entidades e regras de negócio (sem UI, EF Core ou Windows)
│   │   ├── Entities/                  # Company, Period, Document, Invoice...
│   │   ├── Fiscal/                    # NFe, NFCe, NFSe
│   │   ├── Accounting/                # OFX, PDF, conciliação, lançamentos
│   │   ├── Payroll/                   # INSS, IRRF, FGTS, vale-transporte
│   │   ├── Review/                    # planilha de revisão e pendências
│   │   ├── Validation/                # CNPJ, datas, duplicidade, XML
│   │   └── Certificate/               # interface ICertificateProvider
│   ├── ContabilDesk.Data/             # persistência: EF Core, migrations, repositórios
│   ├── ContabilDesk.Sefaz/            # integrações externas do governo: consulta de CNPJ (já feita) e, na fase 4, SEFAZ e certificado
│   └── ContabilDesk.UI/               # Avalonia (executável)
│       ├── Views/                     # telas
│       ├── ViewModels/                # estado e comandos das telas
│       ├── Styles/
│       └── App.axaml
├── tests/
│   ├── ContabilDesk.Core.Tests/
│   ├── ContabilDesk.Data.Tests/       # SQLite real
│   ├── ContabilDesk.Sefaz.Tests/
│   ├── ContabilDesk.UI.Tests/         # ViewModels e telas (Avalonia headless)
│   └── ContabilDesk.Tests.Shared/     # fakes compartilhados
├── tables/                            # parâmetros editáveis (JSON ou Excel)
│   ├── payroll.json                   # INSS, IRRF, FGTS, VT por vigência
│   ├── classification-rules.json      # palavra-chave -> conta
│   └── chart-of-accounts.json
├── docs/
│   ├── README.md                      # índice e como manter a documentação
│   ├── arquitetura.md                 # camadas, pastas, DI, banco
│   ├── padroes-de-interface.md        # regras de tela, componentes, canais de mensagem
│   ├── receita-crud.md                # passo a passo de um cadastro
│   ├── testes.md  armadilhas.md       # como testar e problemas conhecidos
│   ├── planejamento.md  decisoes.md   # este plano e o registro de decisões
│   └── escopo.md                      # escopo do ESCRITORIO (base)
├── .claude/skills/                    # skills do projeto (novo-crud, nova-migracao, testar-tela, revisar-padroes, fechar-etapa)
├── CLAUDE.md                          # guia para agentes de IA (aponta para docs/)
├── .gitignore                         # ignora bancos, certificados e saídas
├── README.md
└── ContabilDesk.sln
```

### Regra de ouro

- `ContabilDesk.Core` **não referencia Avalonia nem EF Core**. Assim as regras fiscais podem ser testadas sem abrir a tela.
- `ContabilDesk.Core` e `ContabilDesk.Data` **não usam APIs exclusivas do Windows** (registro, DPAPI, `X509Store`). O que for específico de Windows fica atrás de uma interface, com a implementação em `ContabilDesk.Sefaz` ou no app.
- Caminhos de arquivo sempre com `Path.Combine`, nunca com `\` fixo, para funcionar no Linux e no Windows.
- `.gitignore` deve excluir: `*.db`, `*.pfx`, `*.p12`, pastas de clientes e a pasta de saídas. **Nunca subir certificado, banco ou dado de cliente no GitHub.**

### Arquitetura: MVVM na interface, camadas por responsabilidade

```
UI (Views + ViewModels)  →  Core  ←  Data / Sefaz
```

- **Core** (`ContabilDesk.Core`): entidades e **regras de negócio** (fiscal, contábil, folha, validação). Define as interfaces que precisa (`ICertificateProvider`, repositórios). Não conhece UI, EF Core nem Windows.
- **Data** (`ContabilDesk.Data`) e **Sefaz** (`ContabilDesk.Sefaz`): implementam as interfaces do Core (banco SQLite, consulta à SEFAZ, certificado).
- **UI** (`ContabilDesk.UI`): app Avalonia. MVVM dentro do projeto: `Views/` (telas, sem lógica) e `ViewModels/` (estado e comandos, com CommunityToolkit.Mvvm). Também monta tudo por injeção de dependência.
- **Regra do ViewModel**: não usa tipos do Avalonia, para continuar testável. Se crescer, pode virar um projeto próprio.

### Convenções de código

- **Idioma**: código em **inglês** (classes, métodos, propriedades, variáveis). Termos brasileiros sem tradução ficam como são: `Sefaz`, `Cnpj`, `NFe`, `NFCe`, `NFSe`, `Cfop`, `Ncm`, `Inss`, `Irrf`, `Fgts`, `SimplesNacional`, `LucroPresumido`, `LucroReal`.
- **Nomes claros e curtos**: legíveis, sem abreviações (`Description`, não `Desc`) e sem exagero de tamanho. Siglas consagradas valem (`Xml`, `Pdf`, `Ofx`, `Cnpj`).
- **Sem preposições nos nomes** de classes, métodos e variáveis (nada de `De`, `Para`, `Of`, `For`, `To`, `From`, `By`). Exemplos: `ParseInvoice` e não `ParseInvoiceFromXml`; `FindCompany` e não `FindCompanyByCnpj`.
- **Glossário**: Competência = `Period`; Arquivo = `Document`; Nota = `Invoice`; Lançamento = `JournalEntry`; Pendência = `Issue`; Folha = `Payroll`.
- Identificadores sem acento. Textos exibidos ao usuário ficam em português.
- **Sem comentários no código** (nem inline, nem XML doc). A clareza vem dos nomes; o que precisar de explicação vira um método com nome claro ou entra em `docs/`.

---

## 5. Modelo de dados (SQLite)

```
Company
  Id, Cnpj, LegalName, TaxRegime (SimplesNacional | LucroPresumido | LucroReal),
  Annex, PresumedProfitRate, Rbt12, BankAccountCode, IsActive

Period                       (competência)
  Id, CompanyId, YearMonth (AAAA-MM), Status

Document                     (arquivo enviado)
  Id, PeriodId, OriginalName, StoredPath,
  Sha256Hash (único por período),
  Kind (NFe | NFCe | NFSe | Ofx | PdfStatement | Payroll | PaySlip),
  Size, UploadedAt, Status (Received | Validated | Failed | Processed | Reviewed | Trashed),
  Message, NeedsConference (mostra o selo "Conferir" na lista)

Invoice                      (nota fiscal)
  Id, DocumentId, CompanyId, PeriodId, Kind, AccessKey (único por empresa), Number, Series,
  IssuedAt, IssuerCnpj, IssuerName, RecipientCnpj, RecipientName, TotalAmount, Icms, Pis,
  Cofins, Iss, Ibs, Cbs, IsIssRetained, Direction (Incoming | Outgoing)
  (Cfop e Ncm ficam só nos itens)

InvoiceItem
  Id, InvoiceId, Description, Quantity, UnitPrice, TotalAmount, Ncm, Cfop

StatementEntry               (movimento do extrato)
  Id, DocumentId, PeriodId, Date, Description, Amount (positivo), Kind (Credit | Debit),
  ExternalId (FITID do OFX), Category, Classification (None | CustomerReceipt | SupplierPayment | Rule | Manual),
  AccountCode, InvoiceId?, Source (Ofx | Pdf), IsUncertain

JournalEntry                 (lançamento contábil)
  Id, PeriodId, Date, DebitAccount, CreditAccount, Amount, Description,
  StatementEntryId?, IsSuggested, IsReviewed, Note

PayrollRecord                (folha, por funcionário)
  Id, PeriodId, DocumentId, EmployeeName, Salary, Overtime50Hours, Overtime100Hours, Absences,
  OtherEarnings, OtherDiscounts, TransportCost, Dependents (entradas)
  Overtime50Pay, Overtime100Pay, AbsenceAmount, GrossPay, Inss, IrrfDeduction, UsesSimplifiedDiscount,
  IrrfBase, IrrfBeforeReduction, IrrfReduction, Irrf, TransportVoucher, Fgts, NetPay,
  TableValidity, IsOutsideValidity (resultado, sempre recalculável a partir da planilha)

Issue                        (pendência)
  Id, PeriodId, Area (Accounting | Fiscal | Payroll | General),
  Severity (High | Medium | Low), Code, Description, DocumentId,
  IsReviewed, Note, CreatedAt, StatementEntryId?

ProcessingRun                (histórico)
  Id, PeriodId, Kind (Import | Trash | Restore | Move | Reconciliation | Payroll | ReviewExport | Obligation),
  Origin (User | Agent), ExecutedAt, IsSuccess, DurationMilliseconds, Message

ObligationDelivery           (obrigação de uma competência)
  Id, PeriodId, Code, Name, Area, Status (Pending | Delivered | NotApplicable),
  DeliveredAt, ReceiptName, ReceiptPath, Note
  (PeriodId + Code é único; a lista de obrigações vem de tables/obligations.json)

Setting
  Key, Value
```

### Observações

- `Document.Sha256Hash` evita duplicidade: o mesmo arquivo não entra duas vezes na mesma competência (`Period`).
- `JournalEntry.IsSuggested` separa o que o sistema sugeriu do que o contador confirmou.
- `Issue.IsReviewed` e `Issue.Note` substituem as colunas amarelas da planilha atual.
- A serem acrescentados na Fase 4, para as integrações: `Certificate` (CompanyId, validade, referência ao armazenamento) e `FetchState` (CompanyId, tipo de nota, último NSU, última consulta, resultado).

---

A partir das Configurações (Etapa 1):

```
LedgerAccount   Id, Code (único), Name, IsActive
KeywordRule     Id, Keyword, Direction (Debit | Credit | Both), AccountCode, IsActive
```

As contas do banco, de clientes e de fornecedores ficam em `Setting`.

---

## 6. Telas

### 6.0 Menu lateral (estrutura e fluxo)

O menu segue o fluxo real do contador e as três áreas do escopo (Contábil, Fiscal e Folha). A tela inicial é sempre **Empresas**.

| Grupo | Item | Para que serve | Fase |
| --- | --- | --- | --- |
| Cadastros | Empresas | Cadastro, busca e filtro por regime | 1 |
| Cadastros | Certificados | Certificado A1 por CNPJ, com validade e aviso de vencimento | 4 |
| Fechamento do mês | Competência | Empresa e mês, upload, tabela de arquivos, ações e geração da planilha de revisão | 1 |
| Fechamento do mês | Busca de notas | Consulta automática de NF-e, NFS-e e NFC-e nos serviços do governo | 4 |
| Fechamento do mês | Notas fiscais | Notas lidas, entrada ou saída, impostos e validações (Fiscal) | 1 |
| Fechamento do mês | Extrato bancário | Movimentos do OFX ou PDF e sua classificação (Contábil) | 1 |
| Fechamento do mês | Lançamentos | Partidas dobradas sugeridas e confirmação (Contábil) | 1 |
| Fechamento do mês | Folha | Cálculo por funcionário e alertas | 1 |
| Fechamento do mês | Pendências | Lista única de pendências das três áreas, com "Revisado" e "Observação" | 1 |
| Fechamento do mês | Obrigações | Checklist de obrigações por regime e área, com recibos e guias entregues | 1 |
| Sistema | Histórico e lixeira | Processamentos executados e arquivos retirados do fluxo | 1 |
| Sistema | Configurações | Pastas, tabelas de parâmetros e ambiente das consultas | 1 |
| Sistema | Tema claro/escuro | Troca de tema | 1 |

Ordem do fluxo no mês: cadastrar a empresa (e o certificado) → abrir a competência e reunir os documentos (upload e busca de notas) → conferir notas, extrato, lançamentos e folha → resolver as pendências → registrar as obrigações entregues.

### 6.1 Tela inicial

- Lista de empresas, com busca e filtro por regime.
- Botão "Nova empresa" (cadastro com CNPJ, regime e anexo).
- Atalho para a competência atual.

### 6.2 Competência (tela principal)

- Seletor de empresa e de mês (AAAA-MM).
- Área de upload: arrastar e soltar ou botão "Adicionar arquivos".
- **Tabela de arquivos** com colunas: nome, tipo detectado, tamanho, data, status, validação.
- Cores de status: verde (ok), amarelo (conferir), vermelho (erro).
- Painel lateral com as ações (ver seção 7).
- Barra de progresso e log de cada ação.

### 6.3 Pendências

- Lista filtrável por gravidade e área.
- Campo "Revisado" (checkbox) e campo "Observação" por linha.

### 6.4 Lançamentos

- Tabela de partidas dobradas sugeridas.
- Edição e confirmação linha a linha.

### 6.5 Folha

- Lista de funcionários com os valores calculados.
- Alertas de competência fora da vigência e de horas extras acima de 30%.

### 6.6 Histórico e lixeira

- Histórico: envios, lixeira, restaurações, mudanças de competência, conciliações, cálculos de folha, planilhas de revisão e obrigações, com data, empresa, resultado e origem (Usuário ou Agente).
- Lixeira: arquivos de todas as empresas retirados do fluxo, com opção de restaurar. Nada é apagado.

### 6.0 Padrões de interface

- Todo elemento clicável (botões, itens do menu, checkbox, opções) mostra o cursor de mão; elementos desabilitados mostram o cursor padrão. Definido uma vez em `App.axaml`.
- Botões só de ícone têm dica de uso (tooltip) e nome de acessibilidade.
- Janela com tamanho mínimo (800 x 500).
- **Formulários**: botão "Voltar para <lista>" fixo no topo no lugar de "Cancelar"; embaixo só a ação principal. Com alterações não salvas, pergunta em um modal antes de descartar (também ao clicar no menu lateral). Confirmações e erros inesperados são modais reutilizáveis (`IDialogService`); informação do estado da tela fica em `Notice`; eventos e resultados vão para a **central de notificações** (sino, painel lateral, toast e histórico persistente de 200 itens, via `NotificationService`).
- **Páginas**: conteúdo centralizado com largura máxima (`PageContainer`: 1280 px em listagens, 520 px em formulários), responsivo.
- **Listagens**: coluna de ações sempre a primeira e congelada, com botões só de ícone (tooltip + fundinho no hover).
- **Máscara em todo campo com formato esperado** (CNPJ, CPF, CEP, telefone, data, competência, dinheiro, percentual). O banco guarda só o valor, sem máscara. Detalhes em `decisoes.md`.

### 6.0 Identidade visual

- **Ícone do app**: "C" com duas barras (débito e crédito equilibrados), em duas variantes: escura (branco sobre preto) e clara (preto sobre off-white), em `src/ContabilDesk.UI/Assets/` (`icon-dark` e `icon-light`, SVG e PNG). O ícone da janela troca com o tema; `icon.ico` (executável Windows) usa a variante escura.
- **Menu lateral**: sem logo nem nome; só o botão de recolher no topo. Estrutura e fluxo em "Menu lateral" (6.0).
- **Nome e versão do app**: texto discreto no canto inferior direito ("Contabil Desk v0.1.0"), vindo da versão do assembly (`<Version>` no csproj; o release por tag deve atualizá-la).
- **Fonte**: Inter, embutida no app (pacote `Avalonia.Fonts.Inter`), para o texto ficar igual no Windows e no Linux. Legível, com suporte completo a acentos.
- **Ícones**: somente o conjunto `FASymbol` do FluentAvalonia (ver `docs/padroes-de-interface.md`).

### 6.0 Tema visual

- Dois temas, minimalistas: **escuro** (cor de destaque branca) e **claro** (cor de destaque preta).
- Abre no tema do sistema; a troca é feita pelo último item do menu lateral ("Tema claro" com sol no tema escuro, "Tema escuro" com lua no claro, com dica de uso).
- Fundo do menu e do conteúdo na mesma cor, separados por uma linha vertical fina. Escuro em preto neutro (`#0E0E0E`); claro em off-white (`#F0F1F4`).
- Implementação: `ThemeService` na UI (via `IThemeService`, sem tipos do Avalonia para os ViewModels), que troca a variante do tema e a cor de destaque do FluentAvalonia.

### 6.7 Configurações

- Pasta de dados e pasta de saídas.
- Plano de contas, regras de classificação e contas dos lançamentos (edição, com importação de JSON). Tabelas de impostos e folha, quando vierem: leitura e importação.
- Certificado A1 (fase 4).
- **Consulta de CNPJ na internet**: liga/desliga (o CNPJ digitado é enviado a um serviço público; ver `decisoes.md`).
- **Aba "Agentes de IA"** (Fase 2, seção 16.3.1): liga/desliga e permissões do agente.

### 6.8 Certificados (fase 4)

- Um certificado A1 por CNPJ, com validade acompanhada e aviso antes de vencer.
- Acesso sempre por `ICertificateProvider`; senha e arquivo nunca vão para o repositório nem para o banco em texto.

### 6.9 Busca de notas (fase 4)

- NF-e: Distribuição DFe nacional, com o último NSU guardado por empresa.
- NFS-e: Portal Nacional, com upload de XML/PDF como plano B para município fora do portal.
- NFC-e: importação de XML; chave do cupom (QR Code) como complemento.
- Mostra, por empresa, o resultado de cada consulta, o último NSU, erros e novas tentativas. Ambiente e endereços (começando pelo RS/SVRS) vêm de configuração.
- As notas baixadas entram como `Document` na competência, passando pelas mesmas validações do upload.

### 6.10 Notas fiscais

- Lista de `Invoice` da competência: entrada ou saída, emitente, destinatário, valor, impostos e itens.
- Origem de cada nota (upload ou busca no governo) e resultado das validações da seção 7.

### 6.11 Extrato bancário

- Lista de `StatementEntry` do OFX ou PDF, com categoria, conta e marca de "sinal incerto".
- Destaque para o que ficou "SEM CLASSIFICACAO", que gera pendência.

### 6.12 Obrigações

- Checklist por regime e área (PGDAS-D, DCTFWeb, eSocial, FGTS Digital, EFDs, ECD/ECF, DEFIS).
- O contador marca como entregue (ou "não se aplica"), anota e anexa o recibo ou a guia (a pasta `3_ENTREGUE` do protótipo). O sistema nunca transmite.
- A lista vem de `tables/obligations.json` e pode ser trocada pelo botão "Importar lista". A que acompanha o aplicativo é um **exemplo**, sem prazos, a confirmar com o contador.

---

## 7. Ações sobre os arquivos

Ordem do fluxo mensal:

| # | Ação | Entrada | Saída | Fase |
| --- | --- | --- | --- | --- |
| 1 | Identificar tipo | arquivo | tipo detectado | 1 |
| 2 | Validar | arquivo | status + pendências | 1 |
| 3 | Ler notas | XML | registros em Nota e ItemNota | 1 |
| 4 | Classificar entrada/saída | notas + CNPJ da empresa | tipo_operacao | 1 |
| 5 | Ler extrato | OFX ou PDF | registros em Movimento | 1 |
| 6 | Conciliar | movimentos + notas | lançamentos sugeridos | 1 |
| 7 | Calcular folha | planilha de lançamentos | registros em Folha | 1 |
| 8 | Conferir holerite | PDF | alertas | 3 |
| 9 | Gerar planilha de revisão | banco do mês | Excel | 1 |
| 10 | Marcar revisado | interação | Issue.IsReviewed | 1 |
| 11 | Enviar para lixeira | arquivo | status LIXEIRA | 1 |
| 12 | Planejamento tributário | ficha + histórico | Excel | 3 |
| 13 | Buscar notas na SEFAZ | certificado A1 | arquivos novos | 4 |

### Regras de validação (ação 2)

- CNPJ do emitente ou destinatário deve bater com o da empresa.
- Data de emissão deve estar dentro da competência.
- XML deve ser válido e ter a chave de acesso.
- Hash igual a um arquivo já existente: recusar e avisar.
- Sequência de numeração com quebra: gerar pendência.
- ISS retido em serviço tomado: gerar pendência.
- Tipo não reconhecido: marcar como ERRO e não processar.

---

## 8. Regras de negócio (que não mudam)

1. Não transmitir, enviar ou protocolar nada em portal de governo.
2. Não apagar arquivos. Tudo vai para a lixeira interna.
3. Não alterar os arquivos originais; o trabalho gera saídas novas.
4. Na dúvida, não inventar: gerar pendência.
5. Alíquotas e tabelas vêm dos arquivos de parâmetros, nunca fixas no código.
6. Certificados e dados de cliente ficam só no computador do usuário.
7. Tudo que sai de PDF é marcado "PDF, conferir" e gera pendência.
8. Planejamento tributário é sempre estimativa. Nunca dizer que o cliente "deve" trocar de regime.

---

## 9. Fase 4: SEFAZ e certificado A1

### Certificado A1

- Arquivo `.pfx` ou `.p12` com senha. Validade de 1 ano.
- Opção recomendada (Windows): instalar no repositório de certificados do Windows (`X509Store`) e acessar por lá. O Windows protege a chave.
- Acesso sempre por `ICertificateProvider` (definida em `ContabilDesk.Core`). Implementação `X509Store` para o Windows e implementação por arquivo `.pfx` de teste para o desenvolvimento no Linux. `ProtectedData` (DPAPI) só existe no Windows, então fica na implementação Windows.
- Opção alternativa: ler o arquivo direto, com a senha guardada com DPAPI (`ProtectedData`).
- Certificado A3 (token ou cartão) **não** serve para automação.

### Integração fiscal por tipo de nota

| Tipo | Caminho principal | Como entra no sistema | Certificado | Observação |
| --- | --- | --- | --- | --- |
| NF-e | Distribuição DFe nacional (`NFeDistribuicaoDFe`) | Busca automática pelo CNPJ, com NSU | A1 do cliente | Traz as notas emitidas contra o CNPJ (emitente ou destinatário) |
| NFS-e | Portal Nacional da NFS-e (API própria) | Busca automática, com plano B de upload | A1 do cliente | Nem todo município aderiu; manter upload de XML/PDF como alternativa |
| NFC-e | Importação de XML do emissor ou do sistema de caixa | Upload do XML e/ou leitura da chave do cupom | Não exige para o upload | Consulta por chave é recurso extra; ver seção 9.1 |

#### Regras gerais

- Guardar o último NSU por empresa e buscar só o que é novo.
- Respeitar os limites de consulta da SEFAZ e tratar as respostas de erro com nova tentativa.
- Cada integração fica num módulo próprio (`ContabilDesk.Sefaz`), para trocar endpoint sem mexer no restante.
- Endpoints (URLs) sempre como configuração, nunca fixos no código.
- Começar pelo Rio Grande do Sul, cujo ambiente SVRS atende bem os clientes atuais do escritório.

#### 9.1 NFC-e: como o sistema obtém a chave ou o XML

- A NFC-e é nota de consumidor. Normalmente o CNPJ da empresa aparece só como emitente, e ela não chega pela distribuição nacional.
- Caminho prioritário: o cliente (ou o sistema de caixa dele) exporta os XMLs e o sistema importa.
- Caminho complementar: o cupom traz uma chave de acesso de 44 dígitos e um QR Code. O sistema pode ler o QR Code de uma foto ou PDF do cupom e extrair a chave.
- Com a chave, o sistema consulta o SVRS para verificar a nota e, quando possível, baixar o XML. **A confirmar:** se a consulta pública devolve o XML completo para o CNPJ da empresa ou se exige outro dado do emissor.
- Leitura do QR Code: biblioteca de código aberto, como ZXing.Net. A confirmar na implementação.
- Ponto de atenção: a consulta pública de NFC-e pode ter limitação por estado. Para o escopo atual (RS) a URL fica em configuração.

#### 9.2 Certificado nas consultas

- Quem consulta NF-e e NFS-e em nome do CNPJ usa o certificado A1 daquela empresa.
- Um mesmo escritório com vários clientes terá um certificado por CNPJ, com a validade acompanhada no sistema.

### Webservices (referência)

- **NFe Distribuição DFe**: busca as notas emitidas contra o CNPJ, usando o NSU.
- **NFS-e Nacional**: consulta e download pelo portal nacional. Documentação e endpoints a validar no momento da implementação.
- Respeitar limites de consulta e guardar o NSU.

### Decisão tomada (licença a confirmar)

- Usar Zeus DFe.NET para NF-e e NFC-e. A licença foi informada como LGPL-2.1, gratuita para uso em software próprio. **Confirmar no repositório oficial antes de adotar.** Se o código da própria biblioteca for modificado, essas mudanças seguem a mesma licença.
- NFS-e fica fora da Zeus, pelo Portal Nacional.

---

## 10. Atualização automática e instalador

### Como gerar e entregar o instalador (hoje)

```bash
scripts/build-installer.sh 0.1.0
```

Gera `Releases/ContabilDeskApp-win-Setup.exe` no próprio Linux (app e .NET inclusos). Envie **só esse arquivo** para o computador do amigo; nada de clonar o repositório nem instalar Git ou .NET lá. Atualizar é rodar o script com um número maior e enviar o novo `Setup.exe`. Desinstalar é pela lista de aplicativos do Windows.

- **Identificador `ContabilDeskApp`**: o Velopack instala em `%LocalAppData%\ContabilDeskApp` e apaga essa pasta inteira ao desinstalar. Os dados ficam em `%LocalAppData%\ContabilDesk`. **Os dois nomes nunca podem ser iguais.**
- Antes de entregar uma versão, testar em um Windows 11 real (computador do amigo ou VM).

### Depois: atualização automática

1. Criar um repositório **público** só com os instaladores (o código continua privado). Assim o app baixa sem token.
2. No app, usar `UpdateManager` apontando para esse repositório.
3. Publicar com `vpk upload github`, à mão ou pelo GitHub Actions (tag `v*` no repositório privado, com um token guardado em segredo que só escreva no repositório público).

### Assinatura de código

Sem assinatura, o Windows SmartScreen mostra aviso de "editor desconhecido" na instalação ("Mais informações" → "Executar assim mesmo"). Se o Controle Inteligente de Aplicativos estiver ligado, o app pode ser bloqueado sem opção de liberar só ele.

---

## 11. Custos previstos

Valores são estimativas de referência. **Conferir antes de contratar**, porque mudam com o tempo e com o câmbio.

| Item | Tipo | Custo estimado | Quem paga | Observação |
| --- | --- | --- | --- | --- |
| .NET 10, Avalonia UI, FluentAvalonia | Software | Gratuito | - | Licença MIT |
| VS Code + C# Dev Kit | Ferramenta | Gratuito | - | IDE do ambiente Linux. Rider é alternativa; conferir a licença |
| SQLite, EF Core, Serilog | Biblioteca | Gratuito | - | Código aberto |
| ClosedXML, PdfPig | Biblioteca | Gratuito | - | Código aberto |
| Velopack | Ferramenta | Gratuito | - | Código aberto |
| Inno Setup (se usar) | Ferramenta | Gratuito | - | Alternativa ao Velopack |
| GitHub (conta gratuita) | Serviço | Gratuito | - | Repositório privado incluído |
| GitHub Actions | Serviço | Gratuito até a cota mensal | - | Em 2026-12-15, US$ 12 por mês no plano gratuito para repositório privado; sem cartão, bloqueia em vez de cobrar |
| Zeus DFe.NET | Biblioteca fiscal | Gratuito (LGPL-2.1, a confirmar) | - | Confirmar a licença no repositório oficial antes de adotar |
| Certificado A1 do cliente | Certificado digital | Aprox. R$ 150 a R$ 500 por ano, por CNPJ | Cliente ou escritório | Renovação anual; varia por autoridade certificadora |
| Assinatura de código (Windows) | Certificado | Aprox. US$ 100 a US$ 400 por ano | Você | Opcional no início; reduz aviso do SmartScreen |
| Azure Artifact Signing | Serviço | US$ 9,99 por mês | Você | Não atende pessoas nem empresas do Brasil (conferido em 2026-12-15) |
| Domínio e site | Serviço | Não previsto | - | O sistema é só desktop |
| Servidor | Infraestrutura | Não previsto | - | Não há servidor no escopo atual |
| Ferramentas de IA (uso via Claude Code) | Serviço | Conforme plano escolhido | Você | Usado para desenvolvimento, não no sistema final |

### Resumo de custo mensal e anual

- **Custo fixo mínimo**: zero, se usar só ferramentas gratuitas e não assinar certificado de código.
- **Com assinatura de código**: uma despesa anual, a partir de algumas centenas de reais.
- **Com certificado A1 por cliente**: depende do número de CNPJs atendidos e é cobrado do cliente ou repassado.
- **Com biblioteca fiscal paga**: a verificar; pode ser o maior custo de software.

---

## 12. Testes

- **Unitários** (`ContabilDesk.Core.Tests`): cálculo de INSS, IRRF, FGTS, regras de classificação, validação de CNPJ e data, parse de XML e OFX.
- **Com arquivos de exemplo**: pasta `tests/dados/` com XMLs e OFX fictícios (nunca dados reais de cliente).
- **Integração** (`ContabilDesk.Data.Tests`): banco SQLite em memória ou arquivo temporário.
- **Interface (opcional)**: `Avalonia.Headless` com xUnit para testar telas sem abrir janela, rodando no Linux.
- **Manual**: checklist de fluxo mensal antes de cada release, **executado em um Windows 11 real**.

---

## 13. Roteiro de desenvolvimento

Cada etapa termina com algo testável. Vibe coding: uma etapa por vez, testar e ajustar antes de seguir.

### Etapa 0: Preparação (1 dia)

- [x] Instalar o .NET 10 SDK e o template do Avalonia (`dotnet new install Avalonia.Templates`).
- [x] Criar a solução `ContabilDesk` e os projetos (UI, Core, Data, Sefaz e testes), com referências e pacotes.
- [x] Criar o repositório privado no GitHub e o `.gitignore`.
- [x] Abrir a janela principal com Avalonia + FluentAvalonia e rodar no Linux.
- [x] Confirmar que `dotnet publish -r win-x64` gera o executável sem erro.

### Etapa 1: Base e cadastro (2 a 3 dias)

- [x] Modelos e migrations do EF Core (`Company`, `Setting`).
- [x] Tela de empresas: cadastrar, editar, listar, inativar e reativar.
- [x] Validação de CNPJ (numérico e alfanumérico).
- [x] Busca de dados pelo CNPJ (BrasilAPI com Minha Receita de reserva): preenche razão social e sugere o regime.
- [x] Chave liga/desliga da busca de CNPJ em Configurações.
- [x] Tela Configurações: pasta de dados (consulta), pasta de saídas, plano de contas, regras de classificação, contas dos lançamentos e importação de parâmetros. O ambiente das consultas fica para a Fase 4, junto com a SEFAZ.
- [x] Listagens com busca, período, filtros, ordenação por coluna e paginação (10, 25, 50, 100) em todas as tabelas.
- [x] Seletor de empresa e competência no topo das telas do fechamento (lembra a última escolha).
- [x] Persistência do tema (`Setting`).
- [x] Criar a competência (`Period`) ao abrir um mês pela primeira vez (feito na Etapa 2: `PeriodService.EnsureAsync`).

### Etapa 2: Upload e identificação (2 a 3 dias)

- [x] Tela de competência com área de upload (arrastar e soltar + seletor de arquivos).
- [x] Tabela de arquivos com hash e detecção de tipo.
- [x] Bloqueio de duplicidade (índice único competência + hash, inclusive contra a lixeira).
- [x] Mover arquivo para outra competência (corrige envio na competência errada; refaz leitura e pendências).
- [x] Ações em lote na tela Competência: marcar vários arquivos e mover de competência, enviar para a lixeira ou restaurar de uma vez.
- [x] Lixeira interna (sem apagar; restaura ao status anterior).

### Etapa 3: Leitura fiscal (3 a 5 dias)

- [x] Parse de NF-e e NFC-e (XML): `InvoiceReader`.
- [x] Parse de NFS-e (XML nacional e ABRASF).
- [x] Classificação entrada/saída pelo CNPJ.
- [x] Validações da seção 7 (CNPJ, chave, duplicidade, fora da competência, ISS retido, quebra de numeração).
- [x] Tela "Notas fiscais" (lista da competência, filtro entrada/saída, totais, pendências).
- [x] Tela Pendências (filtros por gravidade e área, "Revisado" e "Observação") e detalhe dos itens da nota.
- [ ] Pendente: validar com XML reais do escritório (IBS/CBS e NFS-e nacional estão baseados em amostras montadas por nós).

### Etapa 4: Contábil (3 a 5 dias)

- [x] Parse de OFX (`OfxReader`: SGML e XML, UTF-8 ou Latin1).
- [x] Parse de PDF com texto (PdfPig, `PdfStatementReader`, heurística; sempre "PDF, conferir").
- [x] Conciliação: recebimento, pagamento, regras por palavra-chave, pendência (`ReconciliationService`).
- [x] Partidas dobradas sugeridas (`JournalEntry`), com confirmação linha a linha na tela Lançamentos.
- [x] Telas Extrato bancário (botão Conciliar) e Lançamentos.
- [x] Classificar um movimento à mão, editar as contas de um lançamento e conta do banco por empresa.
- [x] Leitor de PDF validado com um extrato real do Banrisul (layout só com o dia, mês no cabeçalho, ver `decisoes.md`, 2026-12-29).
- [ ] Pendente: validar o leitor de PDF com extratos dos outros bancos do escritório; cadastrar (ou importar) o plano de contas e as regras reais do contador.

### Etapa 5: Folha (3 a 4 dias)

- [x] Leitura de LANCAMENTOS_FOLHA (Excel), com planilha modelo gerada pelo aplicativo (`PayrollReader`, `PayrollTemplate`).
- [x] Cálculo de INSS progressivo, IRRF com redução, FGTS e VT (`PayrollCalculator`), tela Folha com a memória de cálculo e botão Recalcular.
- [x] Alertas de vigência e horas extras (pendências da área Folha).
- [x] Tabelas em `tables/payroll.json`, com vigência e importação em Configurações.
- [ ] Pendente: conferir com o contador o cálculo e o formato da planilha contra uma folha real (ver `decisoes.md`, Etapa 5).

### Etapa 6: Revisão e exportação (2 a 3 dias)

- [x] Geração da planilha REVISAO com ClosedXML (resumo, pendências, notas, extrato, lançamentos, folha e obrigações; nunca sobrescreve). As abas de holerite em PDF e de apuração prévia entram na Fase 3.
- [x] Tela de pendências com "Revisado" e "Observação" (feita ao fechar as etapas 3 e 4).
- [x] Tela de lançamentos com confirmação (feita na Etapa 4).
- [x] Tela Obrigações, com recibos e guias anexados.
- [x] Tela Histórico e lixeira, com a origem de cada ação (Usuário ou Agente).
- [x] Conciliação também com notas das 3 competências anteriores ainda sem pagamento.
- [x] Cópia diária do banco na pasta de dados (`backups`, guarda as 30 mais recentes).
- [ ] Pendente: confirmar com o contador a lista de obrigações (`tables/obligations.json`) e as colunas da planilha de revisão.

### Etapa 7: Release e atualização (2 dias)

- [x] Workflow de CI (`.github/workflows/ci.yml`: build sem avisos e testes). Roda pela primeira vez no próximo envio ao GitHub.
- [x] Workflow do instalador com Velopack (`.github/workflows/release.yml`: em uma tag `v*`, testa, gera o instalador e guarda como artefato; não publica release).
- [ ] Instalar em um Windows 11 real (computador do amigo) e testar a atualização.

### Etapa 8: Ajustes com uso real

- [ ] Rodar um mês real (com dados anonimizados ou com a permissão do cliente).
- [ ] Corrigir o que aparecer.

A **Fase 1** é o MVP (etapas 0 a 8 acima). As fases seguintes foram reordenadas em 16/12/2026 (ver `decisoes.md`).

### Fase 2 (próxima)

- Integração com agentes de IA por MCP (seção 16).

### Fase 3

- Planejamento tributário (Simples, Presumido, Real).
- Conferência de holerite em PDF.
- Apuração prévia e reforma tributária (IBS e CBS).

### Fase 4

- Certificado A1 e consulta à SEFAZ (NFe Distribuição DFe).
- NFS-e pelo Portal Nacional.
- Assinatura de código.

---

## 14. Riscos e pontos de atenção

| Risco | Impacto | Como reduzir |
| --- | --- | --- |
| Layout de PDF muda | Leitura errada | Marcar como "conferir" e gerar pendência |
| Tabela de folha desatualizada | Cálculo errado | Aviso de vigência e revisão anual |
| Certificado vazar no GitHub | Grave | `.gitignore`, nunca commitar `.pfx`, revisar antes de subir |
| Perda do banco | Grave | Backup automático da pasta de dados a cada processamento |
| Atualização quebrar o app | Médio | Testes em CI e instalação de teste antes de liberar |
| Aviso do SmartScreen | Baixo | Assinatura de código, quando for viável |
| Visual ou comportamento diferente entre Linux e Windows | Médio | Testar em Windows 11 real antes de cada release; evitar APIs exclusivas de plataforma fora de interfaces |
| Biblioteca fiscal (Zeus DFe.NET) não funcionar no Linux | Médio | Testar cedo na Etapa 3; se não funcionar, rodar esses testes só no CI Windows ou usar implementação própria |
| Avalonia ter menos componentes prontos que WPF | Baixo | Usar DataGrid oficial e FluentAvalonia; validar a tabela de arquivos cedo (Etapa 2) |
| Mudança da SEFAZ ou de prefeitura | Médio | Isolar cada integração em um módulo próprio |
| Consulta de NFC-e não devolve o XML | Médio | Priorizar importação de XML do emissor; consulta por chave como complemento |
| Município fora do Portal Nacional da NFS-e | Médio | Manter upload de XML/PDF como plano B |
| API gratuita de consulta de CNPJ sair do ar, mudar ou limitar uso | Baixo | Busca opcional e sob demanda; segundo provedor de reserva; cadastro manual sempre possível; testes com respostas simuladas |
| Agente de IA em nuvem receber dados de clientes (LGPD) | Grave | Recurso opcional e desligado por padrão; enviar o mínimo; avaliar contrato e termos do provedor; avisar clientes quando necessário (seção 16.4) |
| Agente alterar dados por engano ou por texto malicioso em arquivo | Médio | Sem ferramentas destrutivas; mesmas validações da tela; escrita auditada e reversível (seção 16.4) |

---

## 15. Próximos passos imediatos

1. Instalar no Windows 11 do contador e rodar um mês real (Etapas 7 e 8).
2. Validar com arquivos reais: XML de nota, extrato em PDF e folha (itens pendentes das etapas 3 a 6).
3. Começar a Fase 2 (seção 16).

---

## 16. Integração com agentes de IA (MCP) — Fase 2

> É a **próxima fase**, logo depois da Fase 1: o agente passa a usar o que já existe, e as fases seguintes ganham ferramentas conforme forem entregues. Aqui está o desenho; nada dele foi programado ainda.

### 16.1 Ideia

O contador (ou o agente, a pedido dele) usaria o ContabilDesk por conversa, por exemplo: "abra novembro da empresa X, importe os arquivos desta pasta, me diga o que está pendente". O sistema faz o trabalho pesado e determinístico (ler XML, calcular hash, detectar duplicidade, conciliar, calcular folha). O agente só entra onde há julgamento (classificar um lançamento ambíguo, explicar uma pendência, sugerir o próximo passo). Isso **economiza tokens** (o agente nunca lê XML nem planilha inteira, só resumos), **reduz erro** (as contas são do código, não do modelo) e **acelera** o fechamento.

Para isso é preciso criar um **servidor MCP** (Model Context Protocol, protocolo aberto): um pequeno programa que lista "ferramentas" (funções com nome, parâmetros e descrição) que o agente pode chamar. Clientes que falam MCP: Claude Desktop, Claude Code e outros. Não é preciso reescrever o sistema: a arquitetura `UI → Core ← Data` já separa a regra de negócio da tela, então o MCP vira **mais uma porta de entrada**, ao lado da interface gráfica.

### 16.1.1 Princípios

- **O agente usa o sistema como ele é.** Não existe nada que o agente possa fazer e o usuário não possa pela tela. Ele não inventa operações fora do sistema: cada ferramenta chama um serviço do Core que já existe, o mesmo que a interface usa, e portanto passa pelas **mesmas validações e regras**. Nenhuma regra é duplicada nem afrouxada para o agente.
- **O usuário controla o que o agente pode fazer.** As permissões são configuradas na aba "Agentes de IA" de Configurações (seção 16.3.1) e valem na hora.
- **Suporte inicial: só o Claude** (Claude Desktop e Claude Code). O MCP é um padrão aberto, então outros clientes podem funcionar, mas não serão testados nem documentados, e não terá código específico de outro provedor. Ampliar fica para depois, se houver necessidade.

### 16.2 Arquitetura recomendada

```
ContabilDesk.UI  (Avalonia, uso manual) ─┐
                                         ├─→  ContabilDesk.Core  ←─  ContabilDesk.Data (SQLite)
ContabilDesk.Mcp (console, para agentes) ─┘
```

- Novo projeto `src/ContabilDesk.Mcp` (console), que referencia Core e Data e usa o **SDK oficial de C# do MCP** (pacote NuGet `ModelContextProtocol`; confirmar a versão estável atual na hora, porque o SDK mudou bastante).
- **Transporte stdio**: o cliente (Claude Desktop ou Claude Code) abre o programa como processo filho e conversa por entrada e saída padrão. **Não abre porta de rede**, o que elimina uma classe inteira de problemas de segurança.
- Instalação para o amigo: pacote **`.mcpb`** (MCP Bundle), que o Claude Desktop instala com duplo clique; ou, plano B, configurar manualmente o executável no arquivo de configuração do Claude Desktop. No Claude Code: `claude mcp add`. Confirmar na hora se o `.mcpb` aceita executável .NET (tipo "binary") ou se exige Node/Python.
- Se for preciso um MCP usado enquanto o aplicativo está aberto, com a tela atualizando ao vivo, a alternativa é um **servidor HTTP embutido no próprio aplicativo** (Streamable HTTP em `127.0.0.1`, validando `Origin` e exigindo token). Fica mais complexo (o app precisa estar aberto e o Claude Desktop local usa stdio), então só se a atualização em tempo real fizer muita falta.
- Alternativa mais simples, mas menos amigável: uma **CLI** com saída em JSON, que o Claude Code chama pelo terminal. Serve como plano B, não como caminho principal para o amigo (que provavelmente usará o Claude Desktop).

### 16.2.1 Como o agente enxerga o sistema

| Tipo MCP | Para quê | Exemplos |
| --- | --- | --- |
| **Tools** (ferramentas) | Ações e consultas | listar pendências, importar arquivos, classificar lançamentos |
| **Resources** | Material de leitura | resumo do mês, plano de contas, regras de classificação |
| **Prompts** | Roteiros prontos | "Fechar o mês" com o passo a passo do contador (vem do escopo) |

O roteiro "Fechar o mês" é onde o jeito de trabalhar do amigo (hoje descrito no `escopo.md`) vira instrução permanente para o agente.

### 16.3 Ferramentas previstas (granularidade de tarefa, não de tabela)

Princípios para economizar tokens: ferramentas grossas (uma chamada faz uma etapa inteira); respostas **resumidas** (contagens e totais) com detalhe paginado; arquivos passados **por caminho**, nunca por conteúdo; identificadores curtos; mensagens de erro que dizem o que fazer.

| Grupo | Ferramenta | Tipo |
| --- | --- | --- |
| Consulta | `list_companies`, `get_month_status(empresa, competência)`, `list_documents`, `list_issues(filtro, página)`, `list_unclassified_statement_entries(página)`, `get_obligations` | só leitura |
| Fechamento | `open_period`, `import_documents(caminhos)`, `run_processing(etapa)`, `export_review_sheet` | escrita reversível |
| Julgamento | `classify_statement_entries(itens)`, `create_journal_entry(rascunho)`, `resolve_issue(id, nota)` | escrita reversível, com validação no Core |
| Fiscal (fase 4) | `fetch_invoices(empresa, competência)` (consulta por NSU) | consulta externa; **sem acesso ao certificado** |

**Nunca existirão**: apagar dados, transmitir qualquer coisa ao governo, ler o certificado A1 ou a senha, executar comando livre ou SQL livre, ler arquivo fora das pastas configuradas.

Todas as ferramentas recebem **empresa e competência como parâmetro** (sem depender do que está selecionado na tela).

### 16.3.1 Permissões configuráveis (aba "Agentes de IA" em Configurações)

| Controle | O que faz |
| --- | --- |
| **Chave geral** | Liga ou desliga o acesso do agente. **Desligada por padrão.** Desligada, o servidor MCP não lista nenhuma ferramenta. |
| **Cliente suportado** | Claude (Claude Desktop e Claude Code). Mostra o passo a passo de instalação e o botão para copiar a configuração. |
| **Permissões por grupo** | Liga ou desliga cada grupo de ferramentas: Consulta, Fechamento, Julgamento e Fiscal. Ao ligar a chave geral, só **Consulta** vem ativa; os demais o usuário liga conscientemente. |
| **Empresas liberadas** | Escolhe quais empresas o agente pode ver. Uma empresa fora da lista não aparece nem pode ser acessada (reduz a exposição de dados de clientes). |
| **Privacidade dos dados** | Opção de devolver o mínimo na folha (matrícula no lugar de nome e CPF). |
| **Pastas permitidas** | Pastas de onde o agente pode importar arquivos. |
| **Atividade do agente** | Lista das chamadas feitas (ferramenta, quando, parâmetros, resultado), com atalho para o Histórico e lixeira. |

Regras de funcionamento:

- A permissão é **aplicada no servidor** (Core/MCP), não só na tela: ferramenta desligada **não aparece** na lista do agente e, se for chamada mesmo assim, devolve erro claro.
- As permissões são lidas do banco **a cada chamada**, então desligar vale imediatamente, sem reiniciar o Claude.
- **Só a interface do aplicativo altera as permissões.** Não existe ferramenta para o agente mudar configuração, para ele nunca conseguir se dar mais acesso.
- Guardar em `Setting` (chaves `agent.*`) ou em tabela própria quando a lista de empresas liberadas pedir.

### 16.4 Segurança e privacidade (o ponto mais importante)

- **Os dados saem do computador.** Um agente em nuvem (Claude ou outro) recebe o que as ferramentas devolverem: CNPJs, valores, extratos e, na folha, nomes e CPF de funcionários. Isso contradiz o princípio "dados locais" do projeto e envolve **LGPD**. Por isso: recurso **opcional, desligado por padrão**, ligado em Configurações; devolver o **mínimo** necessário (por exemplo, matrícula em vez de nome e CPF na folha); avaliar o contrato e os termos do plano do provedor (uso dos dados e retenção); avisar os clientes do escritório quando for o caso. Isso é uma decisão do contador, não só técnica.
- **Certificado A1 e senha nunca passam pelo MCP.** O agente só pede "buscar notas"; quem usa o certificado é o sistema.
- **Sem exclusão**: segue a regra do projeto (lixeira interna). Toda escrita do agente é gravada no histórico com **origem = Agente** e pode ser revertida na tela Histórico e lixeira.
- **Não confiar no agente**: as ferramentas de escrita passam pelas **mesmas validações** da tela (CNPJ, duplicidade, faixas de valor). O agente não consegue gravar o que o usuário não conseguiria.
- **Texto malicioso em arquivos** (XML, PDF, extrato podem conter instruções disfarçadas, a chamada injeção de prompt): o conteúdo devolvido pelas ferramentas é tratado como **dado**, e a trava real é não existir ferramenta perigosa.
- **Anotações das ferramentas** (`readOnlyHint`, `destructiveHint`) ajudam o cliente a pedir aprovação, mas são só dicas, não proteção. O Claude Desktop pede aprovação do usuário a cada ferramenta nova.
- **Pastas permitidas**: `import_documents` só lê de pastas definidas em Configurações.
- **Registro de chamadas** (qual ferramenta, quando, com que parâmetros) para auditoria.
- Se algum dia usar HTTP: só `127.0.0.1`, validar o cabeçalho `Origin` (proteção contra DNS rebinding) e exigir token.

### 16.5 Convivência com o aplicativo aberto

- O banco é o mesmo. Ligar o modo **WAL** do SQLite e um `busy_timeout`, para a tela e o agente escreverem sem travar um ao outro. Já abrimos o banco por operação (`IDbContextFactory`), o que ajuda.
- A tela não percebe sozinha que o agente mudou algo: atualizar ao reativar a janela e ter um botão "Atualizar" (ou observar `PRAGMA data_version`).
- **Só o aplicativo executa migrations**; o servidor MCP se recusa a iniciar se o banco estiver em versão antiga.

### 16.6 O que já fazer durante o desenvolvimento (custo quase zero)

1. Toda operação de negócio é um **serviço no Core** com entrada e saída explícitas (`record`), sem depender de tela. (A regra "ViewModel sem regra de negócio" já vale.)
2. Serviços **não dependem do estado da interface**: `WorkSelection` pertence só à tela; os serviços recebem `empresa` e `competência` como parâmetro.
3. Nenhum serviço abre diálogo ou usa o seletor de arquivos: o arquivo entra por **caminho**.
4. Toda escrita grava **origem** (Usuário ou Agente) no histórico. Já vale para envio, lixeira, restauração, mudança de competência, conciliação, folha, planilha de revisão e obrigações; **falta** na classificação manual, nos lançamentos, nas pendências, no cadastro de empresas e nas configurações.
5. Operações devolvem um **resumo** (contagens, totais) além do detalhe.
6. Erros de validação como **dados** (`ValidationError`), não exceções. Já é assim.
7. Ligar o WAL no `DatabaseInitializer` quando chegar a hora.

### 16.7 Roteiro da Fase 2 (estimativa: 3 a 5 dias)

- [ ] Combinar com o amigo quais tarefas delegar primeiro (sugestão: consultas e pendências, depois classificação do extrato).
- [ ] Decidir privacidade e LGPD; criar a aba "Agentes de IA" em Configurações (chave geral, permissões por grupo, empresas liberadas, pastas, atividade).
- [ ] Projeto `ContabilDesk.Mcp` com o SDK, transporte stdio e **só ferramentas de leitura** (testar com o MCP Inspector e o Claude Code), já respeitando as permissões da aba.
- [ ] Ferramentas de escrita reversíveis, com origem registrada no histórico (acrescentar o registro onde ainda falta, seção 16.6, item 4).
- [ ] Roteiro (prompt) "Fechar o mês" a partir do `escopo.md`.
- [ ] Empacotar (`.mcpb` ou configuração manual) e incluir no instalador.
- [ ] Testes: contrato das ferramentas com cliente MCP em memória; teste que garante que **não existem** ferramentas de exclusão, de acesso ao certificado nem de alteração de configuração; testes de que ferramenta desligada não aparece e não executa, e de que empresa não liberada fica invisível.
- [ ] Piloto com o amigo; medir tempo e consumo de tokens antes e depois.

### 16.8 Referências

- [SDK oficial de C# do MCP](https://csharp.sdk.modelcontextprotocol.io/v1/concepts/getting-started.html) e [guia da Microsoft](https://learn.microsoft.com/dotnet/ai/quickstarts/build-mcp-server)
- [Transportes do MCP (stdio e Streamable HTTP, segurança local)](https://modelcontextprotocol.io/specification/latest/basic/transports)
- [MCP Bundles (.mcpb)](https://github.com/modelcontextprotocol/mcpb) e [documentação da Anthropic](https://claude.com/docs/connectors/building/mcpb)
