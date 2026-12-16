# Documentação do ContabilDesk

Ponto de partida para pessoas e agentes de IA. O `CLAUDE.md` na raiz resume o essencial e aponta para cá.

| Documento | Para quê | Quando ler |
|---|---|---|
| [`arquitetura.md`](arquitetura.md) | Camadas, mapa de pastas, injeção de dependência, banco e migrações, serviços do núcleo | Antes de criar qualquer classe |
| [`padroes-de-interface.md`](padroes-de-interface.md) | Regras de tela, catálogo de componentes, canais de mensagem (modal, aviso, notificação, erro de campo) | Antes de mexer em qualquer tela |
| [`receita-crud.md`](receita-crud.md) | Passo a passo para um cadastro novo (arquivo por arquivo, com testes) | Ao criar um CRUD ou tela com lista e formulário |
| [`testes.md`](testes.md) | Estratégia, projetos, falsos (fakes), técnicas de teste de tela, capturas | Ao escrever ou rodar testes |
| [`armadilhas.md`](armadilhas.md) | Problemas já encontrados (Avalonia 12, EF, testes) e a solução | Quando algo estranho acontecer; antes de repetir um erro |
| [`planejamento.md`](planejamento.md) | Visão geral, modelo de dados, telas, regras fiscais, roteiro por etapas, riscos, agentes de IA por MCP (Fase 2) | Para saber o que vem a seguir e o que o sistema deve fazer |
| [`decisoes.md`](decisoes.md) | Registro cronológico de decisões e do porquê | Para entender uma escolha antes de mudá-la |
| [`../scripts/README.md`](../scripts/README.md) | Script que carrega dados de teste fictícios, como usar um banco separado e como recomeçar | Para testar as telas sem documentos reais |
| [`escopo.md`](escopo.md) | Escopo do escritório (base do protótipo em Python) | Para regras de negócio e formatos de arquivo |

## Como manter a documentação

- **Código novo que cria um padrão** (componente, regra de mensagem, convenção): atualizar `padroes-de-interface.md` ou `arquitetura.md` e registrar o motivo em `decisoes.md`.
- **Etapa concluída**: marcar o checklist em `planejamento.md` (seção 13).
- **Problema que custou tempo**: acrescentar em `armadilhas.md` (sintoma, causa, solução).
- Os documentos descrevem o que **existe**; o que ainda não foi feito fica em `planejamento.md`.
