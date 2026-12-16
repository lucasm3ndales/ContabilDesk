# Scripts de desenvolvimento

Scripts de apoio ao desenvolvimento. Nada aqui entra no aplicativo instalado.

## seed-test-data.cs: dados de teste

Alimenta o banco com 4 empresas **fictícias** (marcadas com "(TESTE)") e 3 competências fechadas de documentos, usando o mesmo código do aplicativo (leitura de notas, extratos, folha, conciliação). Assim o banco de teste nunca fica diferente do modelo real.

| Empresa | O que tem |
|---|---|
| Padaria Pão Quente (Simples Nacional) | NF-e de saída e entrada, extrato OFX, planilha da folha (com horas extras, faltas e dependentes), arquivo inválido, nota de outra empresa, quebra de numeração, reenvio duplicado. A competência mais antiga fica sem conciliar e a seguinte tem 2 lançamentos confirmados. |
| Consultoria Horizonte (Lucro Presumido) | NFS-e ABRASF (com e sem ISS retido) e nacional, NF-e de entrada, nota fora da competência, extrato OFX e, na competência mais recente, extrato em PDF; planilha da folha. |
| Indústria Aurora (Lucro Real) | NF-e de valor alto, extrato OFX, planilha desconhecida. |
| Mercearia Encerrada | Empresa inativa, sem documentos. |

```bash
dotnet run scripts/seed-test-data.cs                  # banco do aplicativo
dotnet run scripts/seed-test-data.cs -- --months 6    # 6 competências
dotnet run scripts/seed-test-data.cs -- --help
```

- **Só acrescenta, nunca apaga.** Rodar de novo não duplica nada (empresas e arquivos repetidos são reconhecidos).
- **Recusa** gravar se o banco já tiver empresas que não são de teste, a menos que use `--force`.
- Os dados são gerados com semente fixa: sempre os mesmos valores.
- Para um ambiente **separado do banco real**, aponte a pasta de dados do sistema para uma pasta temporária, no script e no aplicativo:

```bash
mkdir -p /tmp/contabil-teste
XDG_DATA_HOME=/tmp/contabil-teste dotnet run scripts/seed-test-data.cs
XDG_DATA_HOME=/tmp/contabil-teste dotnet run --project src/ContabilDesk.UI
```

No Windows o banco fica em `%LOCALAPPDATA%\ContabilDesk`; use `--database <caminho>` para outro arquivo.

## Para recomeçar do zero
Feche o aplicativo e apague a pasta `ContabilDesk` dentro da pasta de dados do sistema (Linux: `~/.local/share/ContabilDesk`, Windows: `%LOCALAPPDATA%\ContabilDesk`). Isso apaga **tudo**, inclusive os arquivos enviados. Use só em ambiente de desenvolvimento.

## Regras do script
Código em inglês, sem comentários, sem abreviações e sem preposições nos nomes, como no restante do projeto. Nenhum dado real de cliente: CNPJs e valores são inventados. Não coloque aqui arquivos `*.db`, `*.pfx` ou segredos.

## build-installer.sh

Gera o instalador de Windows (`Releases/ContabilDeskApp-win-Setup.exe`) a partir do Linux:

```bash
scripts/build-installer.sh 0.1.0
```

O número da versão precisa ser maior a cada entrega. Não apague `Releases/`: as versões anteriores servem de base para os pacotes de atualização. Precisa de internet na primeira vez.
