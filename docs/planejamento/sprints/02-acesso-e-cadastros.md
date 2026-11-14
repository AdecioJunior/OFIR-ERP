# Sprint 02 — Acesso e Cadastros

**Estado:** Planejada · **Duração proposta:** 2 semanas · **Responsável/datas:** a definir antes do início.

**Objetivo:** preparar um ambiente utilizável com identidade e dados mínimos do piloto.

**Consultar:** [segurança](../../arquitetura/seguranca.md), [dados](../../arquitetura/dados-e-transacoes.md), [estoque](../../dominio/estoque.md).

| ID / estado | Entrega | Dependência | Critério de aceite |
| --- | --- | --- | --- |
| ERP-021 · Planejado | Login, usuários, vínculos com empresas e permissões | ERP-011 | Login/logout funcionam; política é executada na aplicação para UI e API; tentativa sem permissão ou em empresa alheia é negada e coberta por verificação automatizada. |
| ERP-022 · Planejado | Produtos, unidades, depósitos, endereços e lotes | ERP-013, ERP-021 | Cadastros mínimos disponíveis em tela; unicidade e FKs protegem empresa e dimensões; casos de lote não controlado e endereço padrão representados; consulta e escrita entre empresas são negadas. |
| ERP-023 · Planejado | Contexto transacional, auditoria e tratamento de erros | ERP-011, ERP-021 | Caso de uso demonstra commit e rollback com auditoria atômica; falha não deixa auditoria de sucesso; logs têm correlação e não expõem credenciais; conexões são descartadas ao encerrar a operação. |

**Saída:** usuário autorizado prepara os cadastros do cenário piloto; acesso indevido é demonstravelmente rejeitado.

## Refinamento de Filiais — 14/11/2026

O cliente possui quatro filiais. Antes de implementar ERP-021 e ERP-022, incorporar o [levantamento de empresas e filiais](../../dominio/empresas-e-filiais.md), incluindo vínculos de acesso por unidade e propriedade de depósitos e postos. A relação entre empresas, matriz e filiais ainda aguarda confirmação; não representar todas as unidades apenas por empresa ou por filtro visual.
