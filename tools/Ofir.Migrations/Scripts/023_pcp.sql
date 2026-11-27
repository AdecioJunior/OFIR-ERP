CREATE TABLE prod.demandas (
 id uuid PRIMARY KEY, empresa_id uuid NOT NULL, estabelecimento_id uuid NOT NULL,
 produto_id uuid NOT NULL, unidade_id uuid NOT NULL, referencia varchar(80) NOT NULL CHECK(btrim(referencia)<>''),
 quantidade numeric(20,6) NOT NULL CHECK(quantidade>0), desejada date NOT NULL,
 prioridade integer NOT NULL CHECK(prioridade BETWEEN 1 AND 5), situacao char(1) NOT NULL DEFAULT 'A' CHECK(situacao IN ('A','X','L')),
 versao bigint NOT NULL DEFAULT 1, criada_utc timestamptz NOT NULL DEFAULT clock_timestamp(), ordem_id uuid,
 UNIQUE(empresa_id,estabelecimento_id,id), UNIQUE(empresa_id,ordem_id),
 FOREIGN KEY(empresa_id,estabelecimento_id) REFERENCES infra.estabelecimentos(empresa_id,id),
 FOREIGN KEY(empresa_id,produto_id) REFERENCES est.produtos(empresa_id,id),
 FOREIGN KEY(empresa_id,unidade_id) REFERENCES est.unidades(empresa_id,id),
 FOREIGN KEY(empresa_id,estabelecimento_id,ordem_id) REFERENCES prod.ordens(empresa_id,estabelecimento_id,id),
 CHECK((situacao='L')=(ordem_id IS NOT NULL))
);
CREATE INDEX ix_demanda_carteira ON prod.demandas(empresa_id,estabelecimento_id,prioridade,desejada,criada_utc,id);
CREATE TABLE prod.demanda_historico (
 empresa_id uuid NOT NULL, estabelecimento_id uuid NOT NULL, demanda_id uuid NOT NULL, versao bigint NOT NULL,
 dados jsonb NOT NULL, instante_utc timestamptz NOT NULL DEFAULT clock_timestamp(), PRIMARY KEY(empresa_id,demanda_id,versao),
 FOREIGN KEY(empresa_id,estabelecimento_id,demanda_id) REFERENCES prod.demandas(empresa_id,estabelecimento_id,id)
);
CREATE TABLE prod.calendarios (
 id uuid PRIMARY KEY, empresa_id uuid NOT NULL, estabelecimento_id uuid NOT NULL, posto_id uuid NOT NULL,
 revisao bigint NOT NULL CHECK(revisao>0), fuso varchar(100) NOT NULL, ativo boolean NOT NULL, dados jsonb NOT NULL,
 criada_utc timestamptz NOT NULL DEFAULT clock_timestamp(), UNIQUE(empresa_id,id), UNIQUE(empresa_id,posto_id,revisao),
 FOREIGN KEY(empresa_id,estabelecimento_id,posto_id) REFERENCES prod.postos(empresa_id,estabelecimento_id,id)
);
CREATE TABLE prod.tempos (
 id uuid PRIMARY KEY, empresa_id uuid NOT NULL, estabelecimento_id uuid NOT NULL, roteiro_id uuid NOT NULL, sequencia integer NOT NULL,
 revisao bigint NOT NULL CHECK(revisao>0), preparacao numeric(20,6) NOT NULL CHECK(preparacao>=0),
 execucao numeric(20,6) NOT NULL CHECK(execucao>0), modalidade char(1) NOT NULL CHECK(modalidade IN ('F','U','L')),
 base_lote numeric(20,6) NOT NULL CHECK(base_lote>0), criada_utc timestamptz NOT NULL DEFAULT clock_timestamp(),
 UNIQUE(empresa_id,id), UNIQUE(empresa_id,roteiro_id,sequencia,revisao),
 FOREIGN KEY(empresa_id,estabelecimento_id,roteiro_id) REFERENCES prod.roteiros(empresa_id,estabelecimento_id,id),
 FOREIGN KEY(empresa_id,roteiro_id,sequencia) REFERENCES prod.roteiro_etapas(empresa_id,roteiro_id,sequencia)
);
CREATE TABLE prod.programacoes (
 id uuid PRIMARY KEY, empresa_id uuid NOT NULL, estabelecimento_id uuid NOT NULL, demanda_id uuid NOT NULL, revisao bigint NOT NULL,
 demanda_versao bigint NOT NULL, roteiro_id uuid NOT NULL, dados jsonb NOT NULL, criada_utc timestamptz NOT NULL DEFAULT clock_timestamp(),
 UNIQUE(empresa_id,id), UNIQUE(empresa_id,demanda_id,revisao),
 FOREIGN KEY(empresa_id,estabelecimento_id,demanda_id) REFERENCES prod.demandas(empresa_id,estabelecimento_id,id),
 FOREIGN KEY(empresa_id,estabelecimento_id,roteiro_id) REFERENCES prod.roteiros(empresa_id,estabelecimento_id,id)
);
REVOKE UPDATE,DELETE,TRUNCATE ON prod.demanda_historico,prod.calendarios,prod.tempos,prod.programacoes FROM ofir_app;
REVOKE DELETE,TRUNCATE ON prod.demandas FROM ofir_app;
GRANT SELECT,INSERT ON prod.demanda_historico,prod.calendarios,prod.tempos,prod.programacoes TO ofir_app;
GRANT SELECT,INSERT,UPDATE ON prod.demandas TO ofir_app;
