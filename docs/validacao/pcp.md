# PCP — manual e revisão humana da Sprint 07

**Decisão vigente — 23/11/2026:** uso do PCP adiado. Este roteiro fica preservado para retomada futura. Operação atual por [OP direta](producao.md), sem exigência de calendário/tempo/carga. Necessidades de produção serão refinadas com os pedidos; [decisão na Sprint 07](../planejamento/sprints/07-pcp-basico.md#decisão-vigente--23112026).

**Estado:** validação humana pendente. Implementação autorizada em 18/11/2026. [Critérios e evidências técnicas](../planejamento/sprints/07-pcp-basico.md) e [regras vigentes](../dominio/pcp.md). Usar dados sintéticos; esta revisão não constitui aceite industrial das sprints anteriores nem autorização de produção.

## Preparar o ambiente

Executar o fluxo de [ambiente local](../operacao/ambiente-local.md), com host parado ao aplicar a migration 023. Ela acrescenta tabelas de PCP e preserva ordens/materiais existentes. Não cria jornada, tempos ou demandas de demonstração. Permissões por unidade continuam `producao.consultar` e `producao.gerir`; concessões são explícitas pelos acessos existentes.

Abrir Produção → Carteira e planejamento. A carteira abre em consulta. Nova demanda e Editar são formulários separados. Informar referência operacional, produto, quantidade na unidade base, data desejada e prioridade 1 a 5. Não informar CPF, cliente, telefone ou dados pessoais na referência. Prazo vencido é destacado, sem mudar a prioridade.

## Calendário e estimativas

1. Em Calendários e tempos, selecionar posto e Consultar calendário. Novo calendário/Nova revisão abre a manutenção separadamente. Conferir o fuso explícito.
2. Informar intervalos por dia. Exemplo sintético: `08:00-12:00;13:00-17:00` representa 480 minutos. Sobreposições não duplicam minutos. `22:00-26:00` distribui a jornada entre duas datas locais.
3. Adicionar exceção datada. Jornada vazia significa dia sem trabalho e substitui inclusive a extensão da véspera. Para parada parcial, repetir a jornada aplicável e informar, por exemplo, `09:00-10:00` em Paradas: 480 passa a 420 minutos. Exceções não são copiadas de um calendário empresarial presumido.
4. Selecionar versão liberada de roteiro e consultar tempos. Cada ocorrência, inclusive fases repetidas, tem seu próprio formulário de nova revisão. Preparação em minutos não negativos, execução positiva: fixa, por unidade ou lote. Lote exige quantidade-base positiva.
5. Salvar revisão não altera roteiro liberado, flags ou ordens existentes. Conferir histórico do calendário e IDs/memória do plano anterior.

## Preparar, simular e conferir materiais

1. Criar demanda sintética de 300 unidades, prioridade e prazo; abrir Planejar, selecionar explicitamente versão liberada do modelo 3 e informar dia de cada ocorrência na ordem sequencial. O posto é o definido naquela ocorrência do roteiro.
2. Informar tempo de 30 minutos de preparação + 1 minuto/unidade: 330 minutos. Simular sem gravar e abrir a memória, incluindo quantidade, modalidade, base, ciclos e teto para minutos. Verificar estoque e ordens sem alteração.
3. Salvar nova revisão do plano. Outra demanda de 150 unidades com o mesmo perfil ocupa 180 minutos. Simular a de 300 no mesmo posto/dia: capacidade 480, comprometido 180, selecionado 330, saldo -30. Ajustar manualmente o dia; o sistema não distribui excedente.
4. Consultar Carga diária para ver a última preparação de todas as origens ativas. Uma demanda convertida em OP entra uma vez. OPs abertas antigas sem programação aparecem como carga desconhecida; análise incompleta não indica ausência de sobrecarga validada.
5. Cadastrar parada de 60 minutos. O painel passa a considerar 420 minutos e avisa diferença em relação à revisão preservada do plano. Recalcular/salvar é explícito; a história anterior não é regravada.
6. Retirar calendário/inativá-lo ou deixar perfil ausente: confirmar pendência, capacidade/tempo desconhecido e ausência de indicação de análise completa. Não tratar ausência como zero ou capacidade infinita.
7. Testar quantidade 250, lote-base 100 e tempo por lote: três ciclos, sem modificar quantidade demandada para 300.
8. Na carteira, marcar duas demandas abertas com planos salvos e usar Simular selecionadas ou Conferir materiais selecionados. Necessidades do mesmo insumo são somadas; o saldo livre aparece uma vez, com necessário, disponível, falta e instante UTC. A consulta não reserva ou prevê recebimentos futuros.

## Liberar integralmente e acompanhar

1. Nos detalhes da demanda preparada, abrir Conferir e liberar OP. Conferir referência da OP, depósito e, quando controlados, lote/endereço de entrada do acabado. Conferir materiais agora e confirmar a liberação integral.
2. Com material suficiente, abrir a OP vinculada. Conferir empenhos do modelo 3 e quantidade original. Repetir a mesma chave retorna a mesma ordem. Duas chaves disputando a mesma demanda não criam duas OPs.
3. Com insuficiência, conferir que demanda permanece aberta e OP/empenhos/vínculo/auditoria/chave da tentativa não foram confirmados. Corrigir estoque e repetir com a chave original. Não prometer saldo com base na consulta anterior.
4. Simular falha de conexão durante a confirmação. Manter a chave e os campos. Conferir resultado consulta o comprovante autorizado; confirmação encontrada abre a OP sem reenviar. Não iniciar outra conversão equivalente enquanto o resultado estiver incerto.
5. Executar fases simples sem solicitar quantidades; estimativa de PCP não muda o fluxo do operador. Apontar perdas e conferir produzido, aprovado, pendente de qualidade e saldo não atendido. Existência/conclusão da OP não significa demanda atendida.
6. Cancelar/encerrar/estornar pelo fluxo proprietário da OP. O vínculo de origem permanece; não reabrir demanda para gerar OP duplicada. Reposição requer nova demanda explícita.

## Concorrência, acesso e retomada

Abrir a mesma demanda em duas abas: a segunda alteração de versão antiga deve conflitar. Repetir para calendários, perfis e plano salvo. Editar a demanda torna o plano anterior desatualizado. Conferir acesso direto com outra unidade, usuário só de consulta e permissão revogada, inclusive consulta da chave confirmada.

Com JavaScript/armazenamento disponíveis, preencher demanda/plano/liberação, navegar ao apoio e retornar ou autenticar novamente na mesma conta/aba. Conferir recuperação dos campos permitidos e chave. Rascunho não confirma operação automaticamente; erro de armazenamento impede envio que promete retomada. Conferir teclado, combo com pesquisa e páginas a 1440 e 390 pixels. Calendário/perfil têm rascunho da edição por recurso e ocorrência; revisar versão antes de salvar após retomada.

Registrar data, executor, revisão utilizada, resultado de cada cenário e dúvidas de negócio. Sem aceite presumido por compilação, testes ou demonstração local.


## Apoio em painel lateral direito — revisão de usabilidade

Durante Planejar, preencher os dias e abrir Configurar tempos/calendários em apoio. Conferir painel à direita no desktop e modal em celular, sem nova aba. O roteiro já vem selecionado. Consultar calendário/tempos, navegar para uma revisão e voltar/salvar: o conteúdo deve continuar no painel, sem cabeçalho/menu duplicados. Fechar e pressionar Escape devolvem foco ao acionador, preservando dias, chave e rolagem. Alterar configurações exige nova simulação explícita; fechar não salva plano nem libera OP. Conferir acesso direto/sem permissão ao conteúdo de apoio e rascunho da configuração após fechar/reabrir.

### Conferir as pendências por etapa

Selecionar um roteiro sem calendário/tempo deve mostrar uma linha por ocorrência com nome da fase e posto, situação do calendário e tempo. Salvar deve manter os dias/chave e apresentar aviso curto orientando a tabela. Configurar calendário abre o posto correto no painel direito; Configurar tempo abre a ocorrência correta do roteiro. Ao fechar, somente os estados da tabela são consultados novamente. Após corrigir, a linha passa a Configurado e permite Revisar; simular e salvar continuam ações explícitas. Fase/posto inativo permanece uma pendência visível. Conferir teclado, fechamento, retorno do foco e falha de conexão nessa atualização.
