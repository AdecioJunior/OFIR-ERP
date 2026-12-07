# Assistente de materiais com Ollama

Experiência autorizada em 07/12/2026; [contrato](../dominio/producao.md#assistente-de-materiais-com-ollama--07122026). Aceite funcional depende do usuário. Não gera OP, reserva, compra ou movimentação.

## Experimentar

1. Manter o Ollama aberto e `llama3.2` instalado. Abrir Estoque → Saldos e movimentações na unidade desejada com consulta de estoque/produção e gestão de produção.
2. Abrir **Assistente de materiais**. Informar código/nome de um produto real que já tenha ficha liberada e uma quantidade em algarismos, na unidade base, por exemplo “Preciso produzir 100 unidades do produto ABC”. Exemplos aceitos: 2000, 2 mil, 2.000 e 2,5 mil. Conferir a quantidade interpretada no resultado; expressões ambíguas devem pedir esclarecimento.
3. Se houver várias fichas, escolher explicitamente uma. Conferir produto, versão e quantidade no resultado.
4. Comparar a composição direta com necessário/disponível/falta. A disponibilidade abrange todos os depósitos da unidade, independentemente dos filtros da tela. Detalhes separam físico, reservado, bloqueado e livre sem condição de uso. O mesmo material em várias etapas é somado.
5. Experimentar produto sem quantidade e responder com a quantidade. Experimentar código inexistente e ausência de ficha liberada. Nenhum cenário deve inventar saldo ou criar registros de negócio.
6. Testar Fechar/Escape, nova conversa e interrupção da espera. Em tablet/celular, conferir painel modal, rolagem da tabela e botões. Em outra unidade, pesquisar novamente; contexto não é compartilhado.

## Verificações técnicas

Build Release sem avisos/erros. Doze testes específicos aprovados em 07/12/2026: regras de quantidade e escolha de ficha, contexto por unidade/conversa, revogação durante a geração, sobrevivência da conferência a falha do modelo, conclusão determinística após pesquisa, arquitetura e integração PostgreSQL/HTTP isolada. Fixture cria e remove somente banco `ofir_test_<GUID>` e desabilita Ollama para HTTP determinístico. Verifica 25 necessários, 20 disponíveis e falta de 5 para uma composição sintética de 10 unidades, preservando saldo e ausência de OP. Testa antiforgery, acesso de leitura, unidade indevida, mensagem inválida, ficha forjada e modelo desabilitado.

Teste adicional com o Ollama real e dados somente em memória confirmou a pesquisa e a conferência. O modelo pequeno pode parar após a pesquisa ou redigir números/unidades incorretos; por isso o resumo e a tabela vêm diretamente do domínio e a orquestração conclui uma seleção inequívoca com quantidade conhecida. Não confundir esse ensaio sintético com aceite industrial ou validação de dados reais.

## Correção de magnitude da quantidade — 07/12/2026

Regressão relatada pelo usuário: “verifique se tenho o necessário pra produtis 2 mil unidades do produto PRD-001” foi interpretada como 2 unidades. Corrigida a leitura da expressão inteira, com escalas explícitas, agrupamento brasileiro e decimais. Quantidades compostas/ambíguas ou não suportadas pedem esclarecimento, invalidando a quantidade anterior. A quantidade normalizada integra a única mensagem de sistema, antes do histórico/usuário, para compatibilidade com o modelo local; ferramenta com valor diferente é recusada.

Trinta e nove testes do assistente sem banco aprovados, incluindo reprodução literal do relato, recusa de argumento 2 quando o pedido é 2000, 2 mil/2mil/2,5 mil/2.000/2.000,5, escalas maiores, decimais e ausência de reutilização da quantidade anterior em entradas ambíguas. Teste com Ollama real e dados somente em memória confirmou 2000 necessários, 1557 disponíveis e falta de 443. Não representa conferência atual do banco do usuário.

## Painel e preparação de requisição — 07/12/2026

Painel atualizado conforme referência: cabeçalho compacto, balão de mensagem, quantidade/produto destacados, tabela com marcadores de falta e compositor fixo. Revisão visual usa dados sintéticos, separada do aceite funcional do usuário.

Verificação técnica: build Release sem avisos/erros e 41 testes focados aprovados (39 do assistente, arquitetura e integração PostgreSQL/HTTP). A integração isolada verifica permissões, antiforgery, ficha/unidade forjadas, dados de itens adulterados ignorados, falta recalculada, quantidade decimal invariante, ausência de faltas e nenhum registro de requisição/OP/movimento ao preparar.

Roteiro manual: consultar uma quantidade com faltas; conferir marcadores e unidades; abrir Preparar requisição de compra e revisar somente as faltas, referência e prazo. Cancelar não registra nada. Salvar usa o fluxo já existente de requisições. Sem permissões de requisição ou sem falta, a ação não aparece. Testar Nova conversa, Enter/Shift+Enter, Fechar/Escape e rolagem em celular. Aceite funcional permanece a cargo do usuário.
