# Estoque e Rastreabilidade

### Política de Baixa de Estoque e Controle de Concorrência
O modelo de saldo considera a chave composta completa da posição física (`empresa_id`, `deposito_id`, `produto_id`, `lote_id`, `endereco_id`), protegida por invariantes no banco (`NOT NULL` e `CHECK (saldo_atual >= 0)` quando o estoque negativo for proibido).

* **Prevenção de Deadlocks:** Quando uma operação consumir múltiplos insumos simultaneamente, os itens devem ser ordenados de forma determinística antes da execução dos bloqueios ou atualizações, reduzindo o risco de deadlocks. A ordem global é a chave completa (`empresa_id`, `deposito_id`, `produto_id`, `lote_id`, `endereco_id`) e deve ser seguida por todos os caminhos de escrita. Outras entidades bloqueadas seguem uma hierarquia comum documentada; deadlocks ainda exigem tratamento.
* **Escolha do Mecanismo de Bloqueio:**
  * **Atualização Condicional Atômica (Preferencial para baixas diretas):** Quando basta garantir que há saldo suficiente no momento do desconto, utiliza-se um único `UPDATE` atômico sem leitura prévia bloqueante.
  * **Leitura com `FOR UPDATE` (Para regras complexas):** Utilizada quando o sistema precisa ler o registro do lote, validar status de qualidade, data de validade ou calcular rateios antes de decidir quanto baixar dentro da transação.

#### Exemplo de Baixa Atômica Segura (SQL Puro + Dapper)
A instrução exige quantidade estritamente positiva (`@Qtd > 0`) e valida o saldo na própria cláusula `WHERE` utilizando a chave completa da posição de estoque:

```sql
UPDATE est.saldos_estoque
SET
    saldo_atual = saldo_atual - @Qtd,
    ultima_movimentacao_utc = NOW()
WHERE empresa_id = @EmpresaId
  AND deposito_id = @DepositoId
  AND produto_id = @ProdutoId
  AND lote_id = @LoteId
  AND endereco_id = @EnderecoId
  AND @Qtd > 0
  AND saldo_atual >= @Qtd;
```

* **Tratamento no C#:** Validar a quantidade antes da escrita. `ExecuteAsync` deve retornar exatamente uma linha afetada. Zero linhas provoca rollback e indica posição indisponível ou saldo insuficiente; uma consulta posterior auxilia o diagnóstico, mas não reconstitui com certeza o estado no instante da tentativa. Mais de uma linha é violação de integridade: provocar rollback e alerta operacional.

## Modelo de Estoque e Rastreabilidade

* **Posição Única:** `UNIQUE (empresa_id, deposito_id, produto_id, lote_id, endereco_id)`, com todas as dimensões `NOT NULL`. Produtos sem controle de lote usam registro explícito de lote não controlado, restrito à empresa e produto; depósitos sem endereçamento usam endereço padrão válido.
* **Integridade Relacional:** Chaves estrangeiras asseguram que depósito, endereço, produto e lote pertençam às dimensões e à empresa corretas. A validação na aplicação complementa essas constraints.
* **Movimentos e Saldos:** Cada entrada, saída, transferência ou estorno gera movimentos imutáveis; saldo e movimento mudam na mesma transação. Transferências registram origem e destino atomicamente. Reconciliação compara movimentos com saldos e alerta divergências, sem correções silenciosas.
* **Reservas:** `saldo_atual` é quantidade física; `saldo_reservado` representa compromissos ativos. Disponibilidade é `saldo_atual - saldo_reservado`. Adotar `CHECK (saldo_atual >= 0)` e `CHECK (saldo_reservado >= 0 AND saldo_reservado <= saldo_atual)`, com ambos os campos `NOT NULL`. Estoque negativo é proibido nesta versão.
* **Consumo Reservado:** O exemplo SQL deste documento aplica-se a posições sem reservas. Com reservas, uma baixa livre exige `saldo_atual - saldo_reservado >= @Qtd`; consumir reserva exige validar seu vínculo e reduzir saldo físico e reservado na mesma transação. A constraint impede invadir reservas, mas não substitui a regra explícita do caso de uso.
* **Precisão:** Quantidades usam `numeric(20,6)` no PostgreSQL e `decimal` em C#. Cada produto tem unidade base e regras de conversão e arredondamento. Fatores aplicados são preservados no movimento. Valores monetários também usam decimal, com escala e arredondamento definidos pelo processo financeiro.
* **Estornos:** Não editar ou apagar o movimento original. Registrar movimento compensatório vinculado à origem, com motivo, executor e chave idempotente. Validar saldo, reservas e limite já estornado na mesma transação.
* **Genealogia:** O apontamento vincula ordem, operação, lotes consumidos, lote produzido, quantidades, perdas, unidade, executor e instante. Qualidade e validade são verificadas sob o [contrato transacional](../arquitetura/dados-e-transacoes.md#contrato-transacional-e-retentativas).

Baixas e estornos também seguem [idempotência e transações](../arquitetura/dados-e-transacoes.md).
