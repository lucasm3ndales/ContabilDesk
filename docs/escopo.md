# Escopo do projeto: Agente do Escritório Contábil (ESCRITORIO)

> Documento gerado a partir da leitura do código (`escritorio.py`, `planejamento.py`), do `CLAUDE.md`, do `LEIA-ME.md`, do `MENU.bat`, dos comandos do Claude Code e das planilhas de `_SISTEMA/CONFIG`. Situação na versão 3, de 10/12/2026.

## 1. Objetivo

Automatizar a **preparação** do trabalho mensal de um escritório de contabilidade nas três áreas (Contábil, Fiscal e Folha de Pagamento) e oferecer um **planejamento tributário** (Simples Nacional x Lucro Presumido x Lucro Real).

O sistema lê os documentos que o cliente manda, calcula o que dá para calcular, sugere lançamentos e gera planilhas Excel de revisão com uma lista de pendências. **O contador revisa e transmite.** O sistema nunca transmite, protocola ou opta por nada em portal do governo.

Ele funciona de dois jeitos que se completam:
- **Motor em Python**, que pode ser executado pelo `MENU.bat` ou pelo terminal.
- **Claude Code** como assistente, guiado pelo `CLAUDE.md` e pelos comandos `/processar-cliente`, `/fechamento-geral`, `/novo-cliente`, `/nova-regra` e `/planejamento-tributario`. Ele roda o motor, explica as pendências em português simples e lê os PDFs que o motor não reconhece.

## 2. Público e uso

- Usuário: o contador e a equipe do escritório, que usam Windows e Excel.
- Uso principal: o fechamento mensal de todos os clientes (competência `AAAA-MM`).
- Uso eventual: cadastro de cliente novo, planejamento tributário de cliente ou de empresa que ainda não é cliente (prospect).

## 3. Tecnologia

| Item | Detalhe |
|---|---|
| Linguagem | Python 3 |
| Bibliotecas | `openpyxl` (Excel) e `pdfplumber` (PDF; `pypdf` serve de reserva) |
| Interface | `MENU.bat` (menu de texto) e Claude Code |
| Dados | Pastas e planilhas Excel; não há banco de dados nem servidor |
| Parâmetros | Planilhas em `_SISTEMA/CONFIG/`, editáveis pelo contador, sem valores tirados "de memória" |

## 4. Estrutura de pastas

```
ESCRITORIO/
├── CLAUDE.md, .claude/          regras e comandos do Claude Code (ocultos)
├── MENU.bat                     atalho único
├── PAINEL/AAAA-MM/              PAINEL_GERAL consolidado do mês
├── PLANEJAMENTOS/<NOME>/        planejamento de prospects
├── _SISTEMA/
│   ├── CONFIG/                  tabelas e regras (Excel)
│   ├── SCRIPTS/                 escritorio.py (motor) e planejamento.py
│   ├── MANUAL/                  LEIA-ME, PASSO_A_PASSO.pdf e este escopo
│   ├── LIXEIRA/                 o que sai vem para cá (nada é apagado)
│   └── BACKUPS/, ATALHOS_ANTIGOS/
└── CLIENTES/<CLIENTE>/
    ├── FICHA_CLIENTE.xlsx       regime, CNPJ, presunção, anexo, RBT12...
    ├── PLANEJAMENTO/            entrada e resultados do planejamento
    └── CONTABIL | FISCAL | FOLHA DE PAGAMENTO / AAAA-MM / {1_ENTRADA, 2_REVISAO, 3_ENTREGUE}
```

O fluxo de cada mês é: **1_ENTRADA** (documentos originais do cliente, que não podem ser alterados), **2_REVISAO** (o que o motor gera) e **3_ENTREGUE** (recibos e guias, guardados pelo contador).

Clientes que já vêm no sistema: três modelos (`01_MODELO_SIMPLES_NACIONAL`, `02_MODELO_LUCRO_PRESUMIDO`, `03_MODELO_LUCRO_REAL`) e três clientes de exemplo fictícios (clínica, metalúrgica e padaria). Em `PLANEJAMENTOS` há dois exemplos de prospect, uma prestadora de serviços e uma distribuidora.

## 5. Módulos e funcionalidades

### 5.1 Comandos do motor

| Comando | O que faz |
|---|---|
| `preparar-competencia --competencia AAAA-MM` | Cria as pastas do mês em todos os clientes |
| `processar --cliente "<PASTA>" --competencia AAAA-MM` | Processa um cliente e gera a planilha de revisão |
| `tudo --competencia AAAA-MM [--sem-modelos]` | Processa todos os clientes e gera o PAINEL_GERAL |
| `novo-cliente --modelo simples\|presumido\|real --nome "RAZAO"` | Cria a pasta do cliente a partir do modelo |
| `planejamento --cliente "<PASTA>" \| --prospect "<NOME>" [--ano AAAA]` | Planejamento tributário |

### 5.2 MENU.bat

1. Fechamento geral do mês (sem os modelos)
2. Planejamento tributário (cliente ou prospect)
3. Testar com os clientes modelo
4. Instalar ou atualizar as bibliotecas
5. Tirar os clientes de EXEMPLO (eles são movidos para a lixeira)

### 5.3 Fiscal (leitura de documentos)

- **NF-e e NFC-e (XML)**: cabeçalho, itens, CFOP, NCM, ICMS, PIS, COFINS e os campos IBS/CBS da reforma (grupo `IBSCBSTot`).
- **NFS-e XML** nos padrões Nacional e ABRASF (municipal). Um arquivo pode conter várias notas.
- **NFS-e em PDF**: leitura por rótulos, sempre marcada como "PDF, conferir" e com pendência ALTA.
- Classifica cada nota como entrada ou saída comparando o CNPJ do emitente com o da ficha.
- Gera pendências para quebra de sequência de numeração, data fora da competência, ISS retido em serviço tomado, XML corrompido ou não reconhecido e CNPJ vazio na ficha.

### 5.4 Contábil (extrato e conciliação)

- Lê **extrato OFX** (de preferência) e **extrato PDF** com texto. No PDF, deduz o sinal pelo histórico quando não há C/D e marca "sinal incerto". PDF escaneado vira pendência.
- **Conciliação e lançamentos sugeridos**, nesta ordem:
  1. crédito no banco que bate com uma nota de saída (valor cheio ou líquido de ISS retido) é tratado como recebimento de cliente;
  2. débito que bate com uma nota de entrada é tratado como pagamento a fornecedor;
  3. o resto passa pelas regras por palavra-chave do histórico (`REGRAS_CLASSIFICACAO.xlsx`);
  4. o que sobrar fica "SEM CLASSIFICACAO" e gera pendência.
- O resultado são partidas dobradas (débito/crédito) com a conta do banco tirada da ficha.

### 5.5 Folha de pagamento

- Entrada: `LANCAMENTOS_FOLHA.xlsx` (salário, horas extras 50% e 100%, faltas, outros proventos e descontos, vale-transporte, dependentes).
- Calcula bruto, **INSS progressivo**, **IRRF** (o maior entre as deduções legais e o desconto simplificado, mais a **redução da Lei 15.270/2025**), vale-transporte, líquido e FGTS.
- Avisa quando a competência está **fora da vigência** das tabelas (aba PARAMETROS) e quando as horas extras passam de 30% do salário.
- **Conferência de holerites em PDF**: recalcula INSS e FGTS e confere se líquido = proventos − descontos (aba HOLERITES_PDF).

### 5.6 Apuração prévia por regime

- **Simples Nacional**: receita do mês, RBT12 e anexo informados para o PGDAS-D, mais um alerta de sublimite. O cálculo oficial do DAS continua sendo feito no PGDAS-D.
- **Lucro Presumido**: PIS/COFINS cumulativos, bases presumidas de IRPJ e CSLL do mês, IRPJ com referência ao adicional e alerta da LC 224/2025 (presunção +10% acima de R$ 5 mi por ano).
- **Lucro Real**: PIS/COFINS não cumulativos com crédito sobre todas as entradas (a ser revisado). IRPJ e CSLL ficam para depois do balancete.
- **Reforma tributária (IBS/CBS)**: as alíquotas por ano vêm da aba REFORMA_TRIBUTARIA. Em 2026 é ano-teste. A partir de 2027 PIS/COFINS dão lugar à CBS na prévia, com débitos sobre as saídas, créditos sobre as entradas e comparação com o que está destacado nos XML. Linhas com status PENDENTE geram aviso.

### 5.7 Saídas do processamento mensal

**`REVISAO_<CLIENTE>_<AAAA-MM>.xlsx`**: gerada em `CONTABIL/.../2_REVISAO` e copiada para as pastas de Fiscal e Folha. Abas:
RESUMO · PENDENCIAS (ALTA, MEDIA e BAIXA) · NOTAS_FISCAIS · LANCAMENTOS_SUGERIDOS · FOLHA · HOLERITES_PDF (quando houver) · APURACAO_PREVIA · CHECKLIST_OBRIGACOES (obrigações por regime e área, como PGDAS-D, DCTFWeb, eSocial, FGTS Digital, EFDs, ECD/ECF e DEFIS).
Cada aba tem colunas amarelas "Revisado (S/N)" e "Observacao" para o revisor marcar.

**`PAINEL/AAAA-MM/PAINEL_GERAL_AAAA-MM.xlsx`**: abas PAINEL_GERAL (status por cliente), TODAS_MOVIMENTACOES, PENDENCIAS_GERAIS e OBRIGACOES_DO_MES.

### 5.8 Planejamento tributário (`planejamento.py`)

- **Entrada** (`ENTRADA_PLANEJAMENTO.xlsx`): na primeira execução é criada já preenchida com a ficha e com o histórico das planilhas de REVISAO, anualizado (folha × 13,33 para incluir 13º e férias). Tem as abas DADOS (folha, pró-labore, compras, despesas com e sem crédito, LALUR, prejuízo, distribuição de lucros, B2B, CPRB etc.), ATIVIDADES (receita, anexo, presunções, ISS, ICMS efetivo e redução de IBS/CBS) e LEIA.
- **O que o cálculo considera**:
  - Simples: anexos I a V, **Fator R** (o anexo `III/V` é escolhido pelo agente), limite e sublimite, e CPP fora do DAS no Anexo IV.
  - Presumido: presunções com o acréscimo da LC 224/2025, IRPJ com adicional, CSLL e PIS/COFINS cumulativos.
  - Real: lucro estimado, ajustes do LALUR, compensação de prejuízo limitada a 30%, PIS/COFINS não cumulativos com créditos e receita financeira.
  - Encargos sobre a folha (CPP, RAT e terceiros) e sobre o pró-labore.
  - **CBS/IBS em 2027** no lugar de PIS/COFINS, com créditos e com redução para fornecedores do Simples.
  - Compara o ano atual com o ano do planejamento.
- **Saída**: um `PLANEJAMENTO_<cliente>_<ano>_<data-hora>.xlsx` novo a cada rodada (nada é sobrescrito), com as abas RESUMO (tributos e carga % por regime, regime mais econômico, conclusão do agente, **margem de empate Real x Presumido** e gráfico), PENDENCIAS, SIMPLES_DETALHE, PRESUMIDO_DETALHE e REAL_DETALHE (memória de cálculo) e PREMISSAS.
- O resultado é sempre apresentado como **sugestão**; a decisão é do contador.

## 6. Configuração (`_SISTEMA/CONFIG`)

| Planilha | Abas e conteúdo |
|---|---|
| `TABELAS_FOLHA.xlsx` | INSS, IRRF e PARAMETROS (vigência 2026-01 a 2026-12, salário mínimo, dedução por dependente, desconto simplificado, redução da Lei 15.270, FGTS, divisor, VT) e FONTES |
| `PARAMETROS_TRIBUTARIOS.xlsx` | SIMPLES NACIONAL, LUCRO PRESUMIDO, LUCRO REAL, REFORMA_TRIBUTARIA (2026 e 2027), SIMPLES_ANEXOS, PRESUNCOES, PLANEJAMENTO e FONTES |
| `REGRAS_CLASSIFICACAO.xlsx` | Palavra-chave, tipo C/D/AMBOS e conta contábil (ex.: TARIFA, ALUGUEL, DAS, DARF, FGTS) |
| `PLANO_DE_CONTAS.xlsx` | Plano de contas usado nos lançamentos sugeridos |

## 7. Regras de negócio que não mudam

1. Nunca transmitir, enviar ou protocolar nada em portais (e-CAC, PGDAS-D, eSocial, DCTFWeb, FGTS Digital, SEFAZ, prefeituras).
2. Nunca apagar arquivos de clientes: o que sai vai para `_SISTEMA/LIXEIRA/`.
3. Não alterar `1_ENTRADA`; o trabalho é sempre gerado em `2_REVISAO`.
4. Na dúvida sobre classificação, alíquota ou regra, não inventar: registrar em PENDENCIAS.
5. Tabelas e alíquotas só vêm de `_SISTEMA/CONFIG`.
6. CPF, dados bancários e certificados ficam só nas pastas do cliente.
7. Tudo o que é lido de PDF sai marcado "PDF, conferir" e gera pendência. OFX e XML são preferidos.
8. O planejamento é estimativa: nunca dizer que o cliente "deve" trocar de regime.

## 8. Fora do escopo (o que o sistema não faz)

- Transmitir declarações, emitir guias oficiais ou fazer opções de regime.
- Calcular o DAS oficial (isso é feito no PGDAS-D).
- Apurar IRPJ e CSLL do Lucro Real mensal (depende do balancete revisado).
- Fazer OCR de PDF escaneado. O Claude Code lê esses arquivos e monta uma planilha auxiliar marcada "extraído por IA".
- Gerar arquivos SPED (ECD, ECF, EFD), balancete ou DRE.
- No planejamento, não entram FGTS (é igual em todos os regimes), IPI, ICMS-ST, monofásicos, CPRB (só vira pendência), benefícios fiscais e a tributação dos sócios (só há um alerta de dividendos acima de R$ 50 mil por mês).
- Folha: não trata férias, 13º, rescisão, adicionais (noturno, insalubridade), pensão nem eventos do eSocial; calcula só a folha mensal básica.

## 9. Limitações conhecidas e pendências

- **Tabelas da folha valem até 2026-12.** Em janeiro de 2027 é preciso atualizar as faixas do INSS e as datas de vigência.
- **CBS 2027 = 10,4% com status PENDENTE**: aguarda a promulgação da resolução do Senado. Conferir e atualizar a aba REFORMA_TRIBUTARIA.
- **Planejamento de empresas de comércio** (já apontado e ainda não corrigido no código):
  - o débito de CBS/IBS tira da base só o ICMS efetivo, não o ICMS destacado, e o crédito é calculado sobre a compra bruta com ICMS;
  - o PIS/COFINS de 2026 (Presumido e Real) não exclui o ICMS da base (Tema 69) nem do crédito (Lei 14.592/2023);
  - ICMS-ST, monofásicos e IPI não são tratados.
- A prévia do Lucro Real e a de IBS/CBS consideram crédito sobre **todas** as entradas, o que precisa de revisão.
- A leitura de PDF (extrato, NFS-e, holerite) é heurística e depende do layout.
- A conciliação casa por valor exato; recebimentos parciais ou agrupados ficam sem classificação.
- Não há testes automatizados nem controle de versão (git); os backups ficam em `_SISTEMA/BACKUPS`.

## 10. Próximos passos sugeridos

1. Atualizar `TABELAS_FOLHA.xlsx` com o INSS 2027 assim que a portaria sair.
2. Confirmar a alíquota da CBS 2027 no texto promulgado e tirar o status PENDENTE.
3. Corrigir o tratamento do ICMS na base de PIS/COFINS e de CBS/IBS no planejamento de comércio.
4. Estudar a inclusão de ICMS-ST, monofásicos e CPRB no planejamento.
5. Ampliar a folha (férias, 13º, rescisões) se isso for útil para o escritório.
6. Criar testes simples com os clientes de exemplo e colocar o projeto em controle de versão.
