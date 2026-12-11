---
name: novo-crud
description: Cria um cadastro ou tela com lista e formulário no ContabilDesk (entidade, serviço, repositório, migração, ViewModels, View, registro, testes e documentação) seguindo a tela de Empresas como modelo. Use ao implementar qualquer CRUD novo ou tela de lista com formulário.
---

# Novo CRUD

1. Leia `docs/receita-crud.md` inteiro e `docs/padroes-de-interface.md` (seção 1, canais de mensagem, e seção 3, regras de tela). O modelo vivo é Empresas: `Core/Companies`, `Data/Repositories/CompanyRepository.cs`, `UI/ViewModels/Compan*`, `UI/Views/CompaniesView.axaml`.
2. Confirme a entidade e os campos em `docs/planejamento.md` (seção 5). Se faltar algo, defina e registre em `docs/decisoes.md` antes de codar.
3. Siga a ordem da receita: **Core** (entidade, repositório, filtro, serviço com `SaveResult`) → testes do Core → **Data** (configuração, `DbSet`, repositório, registro) → migração (skill `nova-migracao`) → testes do Data (SQLite real, valor sem máscara) → **UI** (linha, formulário, página, view, registro em `Composition`, `App.axaml`, `PageKeys`, `MainWindowViewModel`, menu) → testes de ViewModel e de tela (skill `testar-tela`).
4. Regras que não podem faltar: lista com coluna **Ações primeiro** (`IconOnlyButton` + `Label`); formulário com **Voltar** (`IsCancel`) e **Salvar** (`IsDefault`), sem Cancelar; `PageContainer` (520 no formulário); máscara em campo com formato; asterisco + `RequiredHint`; erros de campo embaixo do campo; exceções em modal; sucesso em notificação; inativar em vez de excluir; modal ao descartar alterações.
5. Código em inglês, sem comentários, sem abreviações, sem preposições nos nomes, identificadores sem acento, textos de tela em português.
6. Termine com a skill `fechar-etapa`.
