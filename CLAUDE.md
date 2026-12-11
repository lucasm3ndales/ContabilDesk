# ContabilDesk

Aplicativo desktop para escritório de contabilidade (Windows 11, `win-x64`; desenvolvimento em Linux). C# 14 / .NET 10, Avalonia 12 + FluentAvalonia, MVVM com CommunityToolkit.Mvvm, EF Core 10 + SQLite. O escopo vem do protótipo em Python descrito em `docs/escopo.md`.

**Responda e escreva textos de tela e documentação em português. O código (nomes) é em inglês.**

## Antes de codar, leia (nesta ordem)

1. `docs/README.md`: índice e como usar a documentação.
2. `docs/arquitetura.md`: camadas, onde cada coisa fica, injeção de dependência, banco.
3. `docs/padroes-de-interface.md`: regras de tela, componentes reutilizáveis e **qual canal usar para cada mensagem** (modal, aviso, notificação, erro de campo).
4. `docs/receita-crud.md`: passo a passo para criar cadastros/telas (a tela de Empresas é o modelo).
5. `docs/testes.md` e `docs/armadilhas.md`: como testar e o que já deu errado.
6. `docs/planejamento.md`: roteiro por etapas, modelo de dados, regras fiscais. `docs/decisoes.md`: registro cronológico do porquê das decisões.

## Comandos

```bash
dotnet build ContabilDesk.sln
dotnet test tests/ContabilDesk.Core.Tests      # também: Data.Tests, Sefaz.Tests, UI.Tests
dotnet dotnet-ef migrations add <Nome> --project src/ContabilDesk.Data
dotnet run --project src/ContabilDesk.UI
dotnet run scripts/seed-test-data.cs           # dados de teste fictícios (veja scripts/README.md)
```

Meta: **0 avisos e 0 erros** no build e todos os testes passando antes de dizer que terminou.

## Regras que nunca mudam

- `Core` não referencia Avalonia, EF Core nem APIs do Windows. ViewModels não usam tipos do Avalonia (exceto o enum `NoticeKind`). Dependência: `UI → Core ← Data / Sefaz`.
- Código em inglês, **sem comentários**, **sem abreviações**, **sem preposições nos nomes** (`De`, `Para`, `Of`, `For`, `To`, `From`, `By`), identificadores sem acento, textos de tela em português.
- Data e hora sempre do relógio do sistema, via `TimeProvider` (nunca `DateTime.Now` direto nas regras).
- Valores com formato esperado têm **máscara** na tela e são **gravados sem máscara** no banco.
- Alíquotas e tabelas vêm de arquivos de parâmetros, nunca fixas no código. Na dúvida, gerar pendência (`docs/planejamento.md`, seção 8).
- Nada de dado de cliente, banco (`*.db`), certificado (`*.pfx`) ou segredo no repositório.
- Componentes (modais, avisos, botões, máscaras, contêiner de página) são **únicos e reutilizáveis**; estenda o que existe em vez de montar versão própria na tela.

## Mensagens ao usuário (resumo; detalhes em `docs/padroes-de-interface.md`)

| Situação | Canal |
|---|---|
| Decisão ou perda de dados (descartar, apagar, limpar) | Modal `IDialogService.ConfirmAsync` |
| Erro inesperado (exceção, banco, "backend") | Modal `IDialogService.ShowErrorAsync` (também vai ao histórico) |
| Erro de preenchimento | Embaixo do próprio campo (`FormField.Error`) |
| Estado da tela (lista vazia, sem resultado, falta seleção) | `Notice` na própria tela |
| Resultado de ação / evento sem exigir decisão | `NotificationService.PublishAsync` (toast + sino + histórico) |

## Ao terminar qualquer tarefa

Use a skill `fechar-etapa` (build limpo, testes, app abre, sem restos de teste temporário, documentação atualizada: checklist em `docs/planejamento.md` e decisão nova em `docs/decisoes.md`).

## Skills do projeto (`.claude/skills/`)

- `novo-crud`: criar um cadastro/tela completo seguindo a receita.
- `nova-migracao`: alterar o modelo de dados com migração do EF Core.
- `testar-tela`: testes de tela headless e capturas de imagem seguras.
- `revisar-padroes`: revisão do código contra as convenções e padrões de interface.
- `fechar-etapa`: checklist de encerramento de uma entrega.

## Segurança e privacidade durante o desenvolvimento

- Capturas de tela **somente** da janela do app ou da renderização headless (`CaptureRenderedFrame`), nunca da tela inteira. Apague as capturas e testes temporários depois de usar.
- Consultas externas enviam apenas o dado público necessário (ex.: CNPJ), com `User-Agent` genérico "ContabilDesk". Nunca enviar dados pessoais do usuário ou de clientes.
- Não executar ações destrutivas no ambiente de desenvolvimento sem confirmar com o usuário.
