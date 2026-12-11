---
name: nova-migracao
description: Altera o modelo de dados do ContabilDesk com uma migração do EF Core (entidade, configuração, DbSet, migração, teste contra SQLite real). Use sempre que uma entidade ou coluna for criada ou mudar.
---

# Nova migração

1. Ajuste a entidade em `src/ContabilDesk.Core/Entities/` e sua `IEntityTypeConfiguration` em `src/ContabilDesk.Data/Configurations/` (tamanhos iguais às constantes do serviço; enums com `HasConversion<string>()`; dinheiro com `HasPrecision(18, 2)`; índice único quando houver chave natural). Novo `DbSet` em `ContabilDeskContext`.
2. Gere a migração (ferramenta **local**):
   ```bash
   dotnet dotnet-ef migrations add NomeDaMigracao --project src/ContabilDesk.Data
   ```
   Nome em inglês, descreve a mudança (`AddDocument`, `AddCompanyEmail`).
3. **Leia o arquivo gerado** (`Migrations/<data>_<Nome>.cs`) e confirme que só contém a mudança pretendida (nada de `DropColumn`/`DropTable` inesperado; tipos e tamanhos certos). Confirme que o `ContabilDeskContextModelSnapshot.cs` mudou.
4. Dados já existentes não podem ser perdidos: se a mudança é destrutiva (remover/renomear coluna), pare e avise o usuário antes.
5. Teste: o `TestDatabase` aplica as migrações em um SQLite temporário; escreva o teste do repositório e, para campos mascarados, leia a coluna crua com `SqlQueryRaw`.
6. `dotnet build ContabilDesk.sln` (0 avisos) e `dotnet test tests/ContabilDesk.Data.Tests`.
7. Não commitar `design.db` nem bancos (`.gitignore` já cobre `*.db`). **Nunca** rodar `database update` no banco real do usuário: o aplicativo aplica as migrações ao abrir.
8. Registre a decisão (campo novo, regra) em `docs/decisoes.md` e atualize o modelo em `docs/planejamento.md` (seção 5) se mudou.
