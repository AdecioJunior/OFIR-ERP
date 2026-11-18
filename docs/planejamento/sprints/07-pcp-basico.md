# Sprint 07 — Carteira de produção e base de capacidade

**Estado:** Planejada · **Organização autorizada:** usuário, 18/11/2026 · **Épico:** ERP-101 · **Responsável pelo planejamento/implementação prevista:** Codex · **Revisão de negócio:** usuário/empresa · **Início da implementação e prazo:** não registrados/não comprometidos.

**Objetivo:** permitir decidir o que produzir primeiro e conferir a carga diária prevista dos postos antes de liberar a OP, usando a produção/estoque existentes.

**Resultado esperado:** responder “Quais demandas tenho para o período, onde há falta de materiais ou capacidade e o que preciso ajustar?”. Entrega de PCP básico; a programação automática com capacidade finita e o MRP temporal permanecem nas próximas fatias do ERP-101.

**Consultar:** [regras de PCP planejadas](../../dominio/pcp.md), [produção vigente](../../dominio/producao.md), [estoque](../../dominio/estoque.md), [interface](../../arquitetura/interface.md), [transações](../../arquitetura/dados-e-transacoes.md), [segurança](../../arquitetura/seguranca.md) e [privacidade](../../arquitetura/privacidade.md).

## Histórias e sequência de execução

| ID / estado | Entrega | Dependência | Critérios de aceite |
| --- | --- | --- | --- |
| ERP-071 · Planejado | Carteira de demandas de produção | Produtos/unidades e permissões atuais | Consulta paginada por unidade, filtros por produto, prazo, prioridade e situação; Nova/Editar separados da lista. Demanda manual de um produto informa referência, quantidade na unidade base, data desejada e prioridade, sem depender de Vendas. Edição concorrente não sobrescreve outra versão. Criar/editar/cancelar demanda não reserva estoque nem gera OP. |
| ERP-072 · Planejado | Calendários de trabalho dos postos | Postos existentes da unidade | Calendário com fuso explícito, dias/intervalos de trabalho e exceções datadas para feriados, paradas e mudanças de jornada. Intervalos sobrepostos não somam capacidade duas vezes; indisponibilidade reduz o disponível. Exibir capacidade diária nominal em minutos. Revisões preservam a referência dos planos anteriores; ausência de calendário é pendência, não capacidade ilimitada. |
| ERP-073 · Planejado | Perfis versionados de tempos por etapa | Versão de roteiro e ocorrência da etapa | Informar preparação e execução fixa, por unidade ou por lote, com unidade explícita e validação. Lote exige quantidade-base positiva; memória de cálculo mostra arredondamentos. Perfil vincula versão do roteiro + ocorrência, distinguindo fases repetidas. Nova revisão não reescreve planos existentes ou roteiro liberado. Fases sem controle de quantidade continuam sem exigir quantidade na execução. |
| ERP-074 · Planejado | Simulação e painel de carga diária | ERP-071, ERP-072, ERP-073 | Selecionar demandas, roteiro e dias previstos por etapa; agregar necessidade em minutos por posto/dia, mostrar disponível, comprometido e saldo/sobrecarga. Memória de cálculo acessível. Dados ausentes e OPs sem programação são explícitos; visão incompleta não recebe indicação de viabilidade. Simular é leitura, sem reservar materiais/postos ou gravar OP. Projeção respeita a sequência atual; não agenda horários automaticamente. |
| ERP-075 · Planejado | Conferência e liberação rastreável da demanda | ERP-071, ERP-074; contratos de liberação/estoque | Conferir materiais das demandas selecionadas somando necessidades e usando cada saldo livre uma vez, sem tratar previsão como reserva. Exibir material, necessário, disponível, falta e instante da consulta. Liberar integralmente uma demanda gera uma OP pelo caso de uso existente e vincula a origem atomicamente. Falha de estoque desfaz OP, empenhos, vínculo, auditoria e chave; reenvio/conversões concorrentes não geram OP duplicada. Atalho aos detalhes da OP e acompanhamento de produzido/aprovado/perdas sem confundir OP liberada com demanda atendida. |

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

Organização do backlog autorizada em 18/11/2026 após a proposta de evolução do ERP-101. As histórias permanecem planejadas: este registro não aplica migration, não muda telas/estoque e não registra início de implementação ou aceite do negócio. A base técnica da Sprint 06 e suas evidências são preservadas; referência em [planejamento](../README.md).
