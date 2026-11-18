# Validação do Primeiro Incremento

O primeiro incremento executável implementa um apontamento completo: validar permissão e empresa, consumir insumos, registrar produção e genealogia, dar entrada no produto, auditar e registrar outbox na mesma transação.

A aceitação exige demonstrar:

1. Sucesso completo e rollback integral após falha em uma baixa parcial.
2. Disputa concorrente pelo mesmo saldo sem quantidade negativa ou consumo de reservas alheias.
3. Reenvio sequencial e simultâneo da mesma chave com um único efeito; conteúdo divergente rejeitado.
4. Isolamento entre empresas, inclusive na recuperação do resultado idempotente.
5. Estorno rastreável sem ultrapassar a quantidade original nem apagar históricos.
6. Recuperação após perda de conexão durante o commit e reconexão dos terminais reais da fábrica.
7. Retomada da outbox após queda do host, deduplicação de entrega e reprocessamento de falhas.
8. Aplicação das migrations e restauração de backup em ambiente separado.

Testes de concorrência, transação, constraints e migrations usam PostgreSQL real em ambiente isolado. Metas de latência, usuários simultâneos, RPO e RTO serão registradas no plano de homologação conforme a carga e a operação da fábrica. A arquitetura fica definida nos documentos relacionados no [índice](../README.md); a liberação de produção depende das evidências desses critérios.

Para o piloto com dados pessoais reais, a decisão de liberação também exige os [critérios de privacidade](../arquitetura/privacidade.md#estado-e-critérios-de-evolução), inclusive para as contas dos usuários. Registrar essa evidência na ERP-063, além dos oito critérios funcionais acima.
