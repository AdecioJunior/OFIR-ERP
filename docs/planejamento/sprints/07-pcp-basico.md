# Sprint 07 — Carteira de produção e base de capacidade

**Estado:** Adoção operacional adiada em 23/11/2026; base local preservada, sem aceite humano · **Organização autorizada:** usuário, 18/11/2026 · **Épico:** ERP-101 · **Responsável pelo planejamento/implementação prevista:** Codex · **Revisão de negócio:** usuário/empresa · **Início da implementação:** autorizado pelo usuário em 18/11/2026; sem prazo industrial comprometido.

## Decisão vigente — 23/11/2026

O usuário considerou o PCP complexo para o momento e decidiu manter a produção comandada manualmente por OP direta. A navegação principal deixa de oferecer Carteira e planejamento. Fluxo atual: Produção → Ordens e apontamentos → Nova ordem → selecionar roteiro liberado, informar referência/quantidade/destino, conferir materiais e liberar; depois iniciar/apontar as fases e tratar qualidade/perdas no fluxo existente. Carteira de demanda, calendário, estimativas de tempo e simulação de capacidade não são pré-requisitos da OP direta.

Necessidades de produção serão refinadas somente quando forem trabalhados os pedidos de venda; não haverá implementação de pedidos agora. Não antecipar agora geração automática, nova carteira ou nova dependência de calendário/carga. As regras de empenho na liberação, consumo, sequência, qualidade, idempotência, autorização e estorno permanecem vigentes.

Código, migration 023, dados, vínculos e evidências já existentes são preservados. Não apagar demandas, converter/cancelar OPs ou reverter migrations por essa decisão. Telas anteriores acessadas por endereço salvo indicam o adiamento e apontam ao fluxo de ordens; não fazem parte da navegação operacional atual. Os critérios e registros abaixo documentam a implementação anterior, sem aceite presumido. Retomar exige novo refinamento com os pedidos e a operação real.

**Verificação do adiamento — 23/11/2026:** navegação e textos ajustados, com aviso nas telas antigas. Build Release sem avisos/erros; Chrome isolado em 1440/390 px confirmou PCP ausente do menu, Nova OP direta disponível sem campos de carteira/calendário e ausência de erros JavaScript. Nenhuma operação de negócio confirmada, migration nova ou alteração de serviços transacionais. Evidências locais em output/production-direct/, fora do Git. Prontidão local HTTP 200. Verificação proporcional de interface/documentação; a suíte de 29 testes de 18/11 permanece como evidência histórica, não foi reexecutada por este ajuste de navegação.

**Objetivo:** permitir decidir o que produzir primeiro e conferir a carga diária prevista dos postos antes de liberar a OP, usando a produção/estoque existentes.

**Resultado esperado:** responder “Quais demandas tenho para o período, onde há falta de materiais ou capacidade e o que preciso ajustar?”. Entrega de PCP básico; a programação automática com capacidade finita e o MRP temporal permanecem nas próximas fatias do ERP-101.

**Consultar:** [regras de PCP planejadas](../../dominio/pcp.md), [produção vigente](../../dominio/producao.md), [estoque](../../dominio/estoque.md), [interface](../../arquitetura/interface.md), [transações](../../arquitetura/dados-e-transacoes.md), [segurança](../../arquitetura/seguranca.md) e [privacidade](../../arquitetura/privacidade.md).

## Histórias e sequência de execução

| ID / estado | Entrega | Dependência | Critérios de aceite |
| --- | --- | --- | --- |
| ERP-071 · Adiado para uso; implementação local preservada | Carteira de demandas de produção | Produtos/unidades e permissões atuais | Consulta paginada por unidade, filtros por produto, prazo, prioridade e situação; Nova/Editar separados da lista. Demanda manual de um produto informa referência, quantidade na unidade base, data desejada e prioridade, sem depender de Vendas. Edição concorrente não sobrescreve outra versão. Criar/editar/cancelar demanda não reserva estoque nem gera OP. |
| ERP-072 · Adiado para uso; implementação local preservada | Calendários de trabalho dos postos | Postos existentes da unidade | Calendário com fuso explícito, dias/intervalos de trabalho e exceções datadas para feriados, paradas e mudanças de jornada. Intervalos sobrepostos não somam capacidade duas vezes; indisponibilidade reduz o disponível. Exibir capacidade diária nominal em minutos. Revisões preservam a referência dos planos anteriores; ausência de calendário é pendência, não capacidade ilimitada. |
| ERP-073 · Adiado para uso; implementação local preservada | Perfis versionados de tempos por etapa | Versão de roteiro e ocorrência da etapa | Informar preparação e execução fixa, por unidade ou por lote, com unidade explícita e validação. Lote exige quantidade-base positiva; memória de cálculo mostra arredondamentos. Perfil vincula versão do roteiro + ocorrência, distinguindo fases repetidas. Nova revisão não reescreve planos existentes ou roteiro liberado. Fases sem controle de quantidade continuam sem exigir quantidade na execução. |
| ERP-074 · Adiado para uso; implementação local preservada | Simulação e painel de carga diária | ERP-071, ERP-072, ERP-073 | Selecionar demandas, roteiro e dias previstos por etapa; agregar necessidade em minutos por posto/dia, mostrar disponível, comprometido e saldo/sobrecarga. Memória de cálculo acessível. Dados ausentes e OPs sem programação são explícitos; visão incompleta não recebe indicação de viabilidade. Simular é leitura, sem reservar materiais/postos ou gravar OP. Projeção respeita a sequência atual; não agenda horários automaticamente. |
| ERP-075 · Adiado para uso; implementação local preservada | Conferência e liberação rastreável da demanda | ERP-071, ERP-074; contratos de liberação/estoque | Conferir materiais das demandas selecionadas somando necessidades e usando cada saldo livre uma vez, sem tratar previsão como reserva. Exibir material, necessário, disponível, falta e instante da consulta. Liberar integralmente uma demanda gera uma OP pelo caso de uso existente e vincula a origem atomicamente. Falha de estoque desfaz OP, empenhos, vínculo, auditoria e chave; reenvio/conversões concorrentes não geram OP duplicada. Atalho aos detalhes da OP e acompanhamento de produzido/aprovado/perdas sem confundir OP liberada com demanda atendida. |

Executar uma história por vez nessa ordem. ERP-072 pode ser refinada enquanto a carteira é desenhada, mas o painel só deve apresentar capacidade calculada depois de calendário e tempos consistentes. Não há compromisso de duração em semanas sem medir o trabalho.

## Recorte da primeira entrega

Carteira manual por unidade, um produto por demanda; prioridade informada pelo gestor e prazo desejado. A primeira conversão é integral, com uma demanda vinculada a uma OP. Não consolidar várias demandas numa OP nem liberar a mesma demanda em parcelas nesta sprint. Demandas não precisam de roteiro para nascer; simular/liberar exige selecionar explicitamente uma versão elegível do fluxo vigente.

Calendário pertence ao recurso/posto, com um posto representando uma capacidade simultânea. Recursos paralelos/intercambiáveis, múltiplos operadores por recurso, turnos individuais de pessoas e capacidade infinita não são inferidos. Calendários são configuráveis; exemplos de demonstração serão sintéticos, sem assumir a jornada da futura empresa.

O gestor informa os dias previstos das etapas. O painel apura carga diária e aponta inviabilidade/sobrecarga; não encontra o melhor horário, não distribui excedente automaticamente para outro dia e não promete início/fim precisos. A conferência de materiais é disponibilidade atual consolidada, não MRP por data ou promessa futura de suprimento.

OPs anteriores permanecem executáveis. Quando não houver vínculo de planejamento/tempo, aparecem como não programadas ou carga desconhecida; não recebem valores retroativos inventados. Planejamento não cria nova exigência nos controles de apontamento já configurados.

## Critério de saída e exemplo de revisão

1. Cadastrar demanda sintética de 300 unidades, prazo e prioridade; criar outra para o mesmo material e conferir a consolidação da necessidade sem duplicar o disponível.
2. Configurar posto com 480 minutos de trabalho no dia e 180 minutos de carga de outro item planejado.
3. Informar 30 minutos de preparação e um minuto por unidade na etapa da demanda: necessidade de 330 minutos; saldo diário de -30 minutos. O painel identifica sobrecarga e permite ao gestor ajustar o dia/plano.
4. Informar uma parada de 60 minutos e conferir que a capacidade disponível cai para 420 minutos; revisar o calendário sem alterar o registro de uma revisão anterior.
5. Remover calendário ou tempo e conferir pendência explícita, sem resultado verde/viável. Demonstrar lote de 100 para demanda de 250: três ciclos de tempo, mantendo quantidade demandada em 250.
6. Simular sem efeitos em estoque. Liberar com material suficiente gera uma única OP; repetir a mesma chave e disputar a conversão não duplica. Com falta de material, nada da liberação é confirmado e a demanda continua disponível para corrigir/repetir a tentativa.
7. Executar fase sem controles sem pedir quantidade; conferir que os tempos de planejamento não mudaram os flags. Perda na execução aparece como diferença em relação à demanda e não cria reposição automática.
8. Conferir acesso direto e pela UI com permissão revogada/outra unidade, rascunhos/chave após falha de conexão e navegação de apoio sem perda de digitação.

Verificação proporcional: regras puras de duração/capacidade e arredondamento; PostgreSQL nativo descartável para versões, autorização, concorrência, liberação atômica e rollback; fluxo HTTP/UI, teclado e desktop/celular. Na revisão, evidenciar estoque sem alteração pela simulação e compatibilidade das ordens antigas. Sem Docker. Registrar evidências antes de declarar entrega; aceite industrial anterior e RPO/RTO continuam pendentes.

## Fora da Sprint 07

Agendamento automático/otimizador, horários com reserva finita de máquina, MRP temporal/multinível, sugestão automática de compras, ordens intermediárias automáticas, previsão de entradas de fornecedor, Vendas/Compras/Financeiro, retrabalho, terceirização, execução paralela de etapas, recursos alternativos automáticos, apontamento de tempos/paradas reais e OEE. Não criar sprints 08/09 com datas ou escopo fechado nesta organização.

## Acompanhamento

Implementação das cinco histórias autorizada pelo usuário em 18/11/2026, com validação humana ao final. Migration 023 aditiva, serviços de PCP no módulo Produção, telas em Produção → Carteira e planejamento. O núcleo transacional existente de liberação foi compartilhado com a conversão da demanda; não existem commits internos entre OP e vínculo. A base técnica da Sprint 06 permanece preservada; seu candidato anterior não inclui automaticamente esta evolução. Manual e revisão em [PCP](../../validacao/pcp.md). Aceite humano/industrial e integração continuam pendentes.

## Evidências técnicas — 18/11/2026

- `scripts/Test-Local.ps1`: build Release sem erros/avisos e **29/29 testes aprovados** (5,15 minutos). Logs locais em `output/sprint07/tests.log`, fora do Git. Inclui migrations 001–023 em PostgreSQL 18 nativo descartável, reaplicação, permissões runtime e regressão dos modelos/execução/estoque anteriores.
- `PcpRuleTests`: 480/420 minutos, união sem duplicidade, transbordo e exceção integral, 330 minutos para 300 unidades, três ciclos para quantidade 250/base 100, precisão e limites inválidos.
- `PcpChecks`: controle otimista; falta de calendário/tempo explícita; carga 330 + 180 contra 480 = -30; conferência consolidada sem efeitos; revisões antigas preservadas; falha induzida após OP com rollback; estoque insuficiente; reenvio; chaves distintas concorrentes com uma só conversão; consulta de resultado por demanda autorizada; perfis de ocorrências repetidas independentes e flags preservados; histórico sem exclusão pelo runtime.
- `PcpHttpChecks`: cadastro da demanda por formulário e replay, antiforgery, acesso por unidade/permissão, calendário, perfis por ocorrência, simulação sem programação gravada, salvar plano, conferir materiais, liberar uma OP, repetir chave e consultar resultado. Capturas HTML sintéticas em `output/sprint07/previews/`.
- Chrome isolado/invisível: carteira, carga e configuração em 1440/390 px sem transbordamento; Tab para combo, rascunho de demanda e chave recuperados após navegação, zero exceções JavaScript. Evidências e script em `output/sprint07/`; nenhum formulário de negócio foi confirmado nesse ensaio visual. Conferência visual dos estados com dados de fábrica e resultado incerto real permanece no roteiro humano.
- Cópia anterior: 51 tabelas/341 registros, restauração conferida em 2,62 s. Após migration 023: 56 tabelas/342 registros, 3,37 s, assinaturas/contagens e reconciliação consistentes. Relatórios privados em `.local/backups/`, fora do Git. Dados novos da diferença são cinco tabelas vazias e o journal da migration; nenhum cadastro/demanda/OP real criado pelo desenvolvimento. As medidas locais não definem RPO/RTO.
- Migration 023 aplicada no banco OFIR local; host com prontidão HTTP 200. O pacote/candidato histórico da Sprint 06 não foi republicado. Sem push, merge ou aceite industrial por esta entrega.

Próximo passo: executar o [roteiro humano de PCP](../../validacao/pcp.md), registrar observações e corrigir o que a revisão apontar. O aceite humano não foi presumido.
### Pesquisa de roteiros no combo — revisão de 18/11/2026

Ajuste solicitado pelo usuário: pesquisa dentro do próprio combo em Planejar demanda, Configuração de tempos e Nova OP; retirados os campos/botões de pesquisa separados. Busca paginada pelo endpoint proprietário, por empresa/unidade e versão liberada; PCP restringe produto e modelo 3 antes de paginar, inclusive ao resolver ID já selecionado. Regra permanente registrada em AGENTS.md e interface. O combo de posto do calendário pesquisa na unidade sem exigir fase; escolha de posto em ocorrência mantém dependência da fase.

Build sem avisos/erros e suíte PostgreSQL/HTTP **29/29 aprovada** (3,79 minutos), incluindo 60 roteiros sintéticos, paginação sem repetição, filtro de produto/modelo, resolução de ID, contexto negado e pesquisa literal parametrizada. Chrome isolado: pesquisa/seleção por teclado, desktop 1440 e celular 390 px sem transbordamento, zero erros JavaScript; nenhum formulário de negócio confirmado. Evidências locais em `output/sprint07/plan-combo-tests.log`, `plan-combo-ui-result.json` e capturas `plan-combo-*.png`. Host local reiniciado e pronto; aceite humano permanece pendente.

### Painel lateral de apoio — decisão de usabilidade de 18/11/2026

Configurar tempos/calendários em apoio abre à direita na própria tela do planejamento, com roteiro selecionado; modal adaptado no celular. Contexto `apoio` mantém a apresentação compacta nas consultas, links de edição e retorno após salvar, sem repetir menu/cabeçalho. Fechar/Voltar/Escape retornam foco e preservam campos, chave e documento principal; nova simulação após alterar configurações é explícita. Regra permanente em AGENTS.md, fonte em interface e roteiro em validação/pcp. Corrigida também a renderização do número da versão no título Dias previstos.

Verificação proporcional: build Release sem avisos/erros; Chrome isolado em 1440/390 px confirmou painel à direita, navegação interna no modo de apoio, fechamento pelo retorno e Escape, foco devolvido, dias/chave/URL originais preservados e zero erros JavaScript. Nenhum formulário de negócio confirmado. Evidências locais em `output/sprint07/support-panel-final-build.log`, `support-panel-ui-result.json` e capturas `support-panel-*.png`. Sem migration ou alteração de contratos de escrita/autorização. Aceite humano permanece pendente.

### Pendências orientadas por etapa — revisão de 18/11/2026

Planejar exibe tabela de fase/posto, calendário e tempo antes de salvar. Cada pendência possui atalho direto ao posto ou à ocorrência do roteiro em painel direito. O calendário distingue ausência/inativação, o tempo identifica ausência e fases/postos inativos são explícitos. Validação de gravação usa mensagem curta remetendo à tabela; não concatena uma mensagem para cada ocorrência. Após fechar o apoio, consulta autorizada sem cache atualiza somente a tabela, preservando os campos, a chave e o foco; carga, gravação e liberação continuam explícitas. No celular, as linhas se apresentam como cartões.

Verificação: build Release sem avisos/erros, **29/29 testes PostgreSQL/HTTP aprovados** (3,87 minutos). Inclui consulta de configuração ausente/pronta, IDs de fase/posto, restrições por unidade/permissão, bloqueio resumido com dias/chave preservados e fragmento sem cache/sem formulário de operação. Chrome isolado em 1440/390 px confirmou atalhos de calendário/tempo, edição direta no apoio, retorno do foco e atualização parcial sem alterar dias/chave, zero erros JavaScript, sem confirmar dados de negócio. Evidências locais em `output/sprint07/planning-setup-tests.log`, `planning-setup-ui-result.json`, `planning-setup-*.png`. Sem migration nova ou alteração das regras de liberação. Aceite humano continua pendente.
