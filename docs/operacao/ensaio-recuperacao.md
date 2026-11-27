# Ensaio local de recuperação

Executar `pwsh -NoProfile -File scripts/Test-Recovery.ps1` após compilar a solução em Release. Requer a instância exclusiva do OFIR e executáveis nativos PostgreSQL 18; não usa Docker. Credenciais vêm de `.local/secrets.json` por ambiente, nunca da linha de comando ou do relatório.

O programa exporta um snapshot consistente de `ofir_dev`, gera `pg_dump` custom e assina as linhas de todas as tabelas dos schemas do OFIR e `public`. Restaura com `pg_restore --single-transaction` em banco novo `ofir_restore_<UUID>`, compara contagens e SHA-256 por tabela e remove somente esse banco gerado. Não restaura sobre bancos existentes. Falha de restauração ou divergência interrompe o ensaio. A cópia e o relatório ficam em `.local/backups`, fora do Git, com ACL restrita no Windows. O dump contém os dados completos, inclusive credenciais derivadas; proteger também o volume e o acesso privilegiado. Não há exclusão automática enquanto a retenção não for definida.

## Evidência inicial — 17/11/2026

Resultado: 45 tabelas, 285 registros; contagens e assinaturas iguais ao snapshot. Restauração e verificação: **1,93 s**. Evidência privada: `.local/backups/ofir_dev_15970382b7694f0ab0e0e6ff2e43f66c.json`. O banco temporário foi removido. Não houve alteração do banco de origem.

Segundo ensaio após ajuste de leitura da cópia em fluxo: mesmas 45 tabelas/285 registros, **2,07 s**, assinaturas iguais e destino temporário removido. Relatório privado: `.local/backups/ofir_dev_af46f0ba1ff146acb7923e1c0b31425e.json`. As duas medidas são referências locais, não metas operacionais aprovadas.

Continuidade de 18/11/2026, após migration 019: **47 tabelas/286 registros**, **2,05 s** para restaurar/conferir. Assinaturas/contagens iguais, banco temporário removido. Relatório privado: `.local/backups/ofir_dev_482ac08d0a14447da1f9c761d3ce8afa.json`. A diferença é das duas tabelas novas de política e da migration no histórico; nenhuma política ou entrada de estoque foi confirmada pela conferência visual. O RPO permanece pendente por instrução do usuário.

A medida inclui restauração e leitura para conferência; não inclui provisionamento de máquina, instalação da aplicação, recuperação de chaves, transporte da cópia nem reaplicação de restrições de privacidade. Este volume pequeno não representa carga futura. Repetir com volume representativo e registrar a medida antes de definir RTO (tempo aceitável para voltar) e RPO (quanto de trabalho pode ser perdido), conforme escolha do usuário. A idade do snapshot não é uma meta de RPO.

## Antes do piloto

Sprint 06, 18/11/2026: executável de recuperação do candidato limpo `89ee12b` restaurou **51 tabelas/341 registros em 1,80 s**, com assinaturas iguais e reconciliação de físico, reservas/empenhos e qualidade sem divergências. Relatório privado `.local/backups/ofir_dev_a160140812044d4cbf8e14b7481ac0c0.json`. Cópia anterior à migration 022: 51/340 em 2,03 s; comparação entre snapshots identificou alteração somente no journal `public.schemaversions`, sem mudança das tabelas de negócio. Testes provocam diferenças em banco descartável para conferir a detecção, sem reparo automático. RPO/RTO seguem pendentes; foco atual é demonstração/avaliação da proposta. [Procedimento](demonstracao-e-qualificacao.md).

Ensaio da Sprint 05 em 18/11/2026, após migrations 020/021 e entrega ao simulador local: **51 tabelas/340 registros**, **2,36 s** para restauração e conferência. Assinaturas e contagens iguais; banco temporário removido. Relatório privado: `.local/backups/ofir_dev_9dbedb3204a342928ce9a6d074dd88e4.json`. A cópia inclui acompanhamento, histórico e recibos de deduplicação dos 13 eventos locais, sem novo apontamento/movimento de negócio. Antes das migrations, a cópia de 47 tabelas/286 registros também foi verificada (1,82 s). Medidas locais com pequeno volume; não definem RPO, RTO ou frequência.

Definir responsável, destino protegido fora da máquina, frequência, retenção, monitoramento de falhas e teste periódico. Se a perda aceitável for menor que o intervalo entre cópias, avaliar WAL/PITR. Uma cópia local não protege contra perda da máquina. A restauração operacional permanece isolada até conferir integridade, acesso e reaplicar as restrições/destinações posteriores ao backup. O ensaio atual comprova a cópia e sua restauração local; não libera o piloto nem implementa destinação de dados pessoais.

Ver [implantação](implantacao-e-recuperacao.md) e [decisões de privacidade](../validacao/decisoes-de-privacidade.md).

Sprint 07, 18/11/2026: cópia anterior à migration 023 com 51 tabelas/341 registros restaurada e conferida em 2,62 s; posterior com 56 tabelas/342 registros em 3,37 s, reconciliação consistente. Relatórios privados `.local/backups/ofir_dev_bf27204c820d485981b5a28324fa1fc3.json` e `.local/backups/ofir_dev_0a263585148942f9918e0fb6680c8f9d.json`. Cinco tabelas de PCP vazias e journal adicional, sem demanda/OP real criada pelo ensaio. RPO/RTO e aceite industrial continuam pendentes.
