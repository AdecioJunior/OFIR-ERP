CREATE TABLE prod.fases (
 id uuid PRIMARY KEY,empresa_id uuid NOT NULL REFERENCES infra.empresas(id),codigo varchar(20) NOT NULL CHECK(btrim(codigo)<>''),
 nome varchar(120) NOT NULL CHECK(btrim(nome)<>''),ativo boolean NOT NULL DEFAULT true,versao bigint NOT NULL DEFAULT 1,
 UNIQUE(empresa_id,id),UNIQUE(empresa_id,codigo)
);
CREATE TABLE prod.postos (
 id uuid PRIMARY KEY,empresa_id uuid NOT NULL,estabelecimento_id uuid NOT NULL,codigo varchar(20) NOT NULL CHECK(btrim(codigo)<>''),
 nome varchar(120) NOT NULL CHECK(btrim(nome)<>''),ativo boolean NOT NULL DEFAULT true,versao bigint NOT NULL DEFAULT 1,
 UNIQUE(empresa_id,id),UNIQUE(empresa_id,estabelecimento_id,id),UNIQUE(empresa_id,estabelecimento_id,codigo),
 FOREIGN KEY(empresa_id,estabelecimento_id) REFERENCES infra.estabelecimentos(empresa_id,id)
);
CREATE TABLE prod.posto_fases (
 empresa_id uuid NOT NULL,posto_id uuid NOT NULL,fase_id uuid NOT NULL,PRIMARY KEY(empresa_id,posto_id,fase_id),
 FOREIGN KEY(empresa_id,posto_id) REFERENCES prod.postos(empresa_id,id),FOREIGN KEY(empresa_id,fase_id) REFERENCES prod.fases(empresa_id,id)
);
CREATE TABLE prod.roteiros (
 id uuid PRIMARY KEY,empresa_id uuid NOT NULL,estabelecimento_id uuid NOT NULL,produto_id uuid NOT NULL,unidade_produto_id uuid NOT NULL,numero integer NOT NULL CHECK(numero>0),
 descricao varchar(120) NOT NULL CHECK(btrim(descricao)<>''),situacao char(1) NOT NULL DEFAULT 'D' CHECK(situacao IN ('D','L','I')),versao bigint NOT NULL DEFAULT 1,
 UNIQUE(empresa_id,id),UNIQUE(empresa_id,estabelecimento_id,id),UNIQUE(empresa_id,estabelecimento_id,produto_id,numero),
 FOREIGN KEY(empresa_id,estabelecimento_id) REFERENCES infra.estabelecimentos(empresa_id,id),FOREIGN KEY(empresa_id,produto_id) REFERENCES est.produtos(empresa_id,id),FOREIGN KEY(empresa_id,unidade_produto_id) REFERENCES est.unidades(empresa_id,id)
);
CREATE TABLE prod.roteiro_insumos (
 empresa_id uuid NOT NULL,roteiro_id uuid NOT NULL,produto_id uuid NOT NULL,unidade_id uuid NOT NULL,por_unidade numeric(20,6) NOT NULL CHECK(por_unidade>0),
 PRIMARY KEY(empresa_id,roteiro_id,produto_id),FOREIGN KEY(empresa_id,roteiro_id) REFERENCES prod.roteiros(empresa_id,id),
 FOREIGN KEY(empresa_id,produto_id) REFERENCES est.produtos(empresa_id,id),FOREIGN KEY(empresa_id,unidade_id) REFERENCES est.unidades(empresa_id,id)
);
CREATE TABLE prod.roteiro_etapas (
 id uuid PRIMARY KEY,empresa_id uuid NOT NULL,estabelecimento_id uuid NOT NULL,roteiro_id uuid NOT NULL,sequencia integer NOT NULL CHECK(sequencia>0),
 fase_id uuid NOT NULL,posto_id uuid NOT NULL,responsavel_id uuid NOT NULL REFERENCES infra.usuarios(id),
 UNIQUE(empresa_id,roteiro_id,sequencia),FOREIGN KEY(empresa_id,estabelecimento_id,roteiro_id) REFERENCES prod.roteiros(empresa_id,estabelecimento_id,id),
 FOREIGN KEY(empresa_id,posto_id,fase_id) REFERENCES prod.posto_fases(empresa_id,posto_id,fase_id),
 FOREIGN KEY(empresa_id,estabelecimento_id,posto_id) REFERENCES prod.postos(empresa_id,estabelecimento_id,id),
 FOREIGN KEY(responsavel_id,empresa_id,estabelecimento_id) REFERENCES infra.acessos(usuario_id,empresa_id,estabelecimento_id)
);
CREATE TABLE prod.ordens (
 id uuid PRIMARY KEY,empresa_id uuid NOT NULL,estabelecimento_id uuid NOT NULL,roteiro_id uuid NOT NULL,referencia varchar(80) NOT NULL CHECK(btrim(referencia)<>''),
 produto_id uuid NOT NULL,lote_id uuid NOT NULL,unidade_id uuid NOT NULL,deposito_id uuid NOT NULL,endereco_id uuid NOT NULL,
 produto_descricao varchar(160) NOT NULL,roteiro_descricao varchar(160) NOT NULL,quantidade numeric(20,6) NOT NULL CHECK(quantidade>0),
 estado char(1) NOT NULL DEFAULT 'L' CHECK(estado IN ('L','E','C')),versao bigint NOT NULL DEFAULT 1,criada_utc timestamptz NOT NULL DEFAULT clock_timestamp(),
 UNIQUE(empresa_id,id),UNIQUE(empresa_id,estabelecimento_id,id),UNIQUE(empresa_id,estabelecimento_id,referencia),
 FOREIGN KEY(empresa_id,estabelecimento_id,roteiro_id) REFERENCES prod.roteiros(empresa_id,estabelecimento_id,id),
 FOREIGN KEY(empresa_id,produto_id,lote_id) REFERENCES est.lotes(empresa_id,produto_id,id),FOREIGN KEY(empresa_id,unidade_id) REFERENCES est.unidades(empresa_id,id),
 FOREIGN KEY(empresa_id,estabelecimento_id,deposito_id) REFERENCES est.depositos(empresa_id,estabelecimento_id,id),
 FOREIGN KEY(empresa_id,deposito_id,endereco_id) REFERENCES est.enderecos(empresa_id,deposito_id,id)
);
CREATE TABLE prod.ordem_insumos (
 empresa_id uuid NOT NULL,ordem_id uuid NOT NULL,produto_id uuid NOT NULL,unidade_id uuid NOT NULL,produto_descricao varchar(160) NOT NULL,
 por_unidade numeric(20,6) NOT NULL CHECK(por_unidade>0),PRIMARY KEY(empresa_id,ordem_id,produto_id),
 FOREIGN KEY(empresa_id,ordem_id) REFERENCES prod.ordens(empresa_id,id),FOREIGN KEY(empresa_id,produto_id) REFERENCES est.produtos(empresa_id,id),
 FOREIGN KEY(empresa_id,unidade_id) REFERENCES est.unidades(empresa_id,id)
);
CREATE TABLE prod.ordem_etapas (
 id uuid PRIMARY KEY,empresa_id uuid NOT NULL,estabelecimento_id uuid NOT NULL,ordem_id uuid NOT NULL,sequencia integer NOT NULL CHECK(sequencia>0),
 fase_id uuid NOT NULL,posto_id uuid NOT NULL,fase_descricao varchar(160) NOT NULL,posto_descricao varchar(160) NOT NULL,
 responsavel_id uuid NOT NULL REFERENCES infra.usuarios(id),estado char(1) NOT NULL DEFAULT 'P' CHECK(estado IN ('P','E','C')),
 apontada numeric(20,6) NOT NULL DEFAULT 0 CHECK(apontada>=0),versao bigint NOT NULL DEFAULT 1,iniciada_utc timestamptz,concluida_utc timestamptz,
 UNIQUE(empresa_id,id),UNIQUE(empresa_id,ordem_id,id),UNIQUE(empresa_id,ordem_id,sequencia),
 FOREIGN KEY(empresa_id,estabelecimento_id,ordem_id) REFERENCES prod.ordens(empresa_id,estabelecimento_id,id),
 FOREIGN KEY(empresa_id,fase_id) REFERENCES prod.fases(empresa_id,id),FOREIGN KEY(empresa_id,estabelecimento_id,posto_id) REFERENCES prod.postos(empresa_id,estabelecimento_id,id),
 FOREIGN KEY(responsavel_id,empresa_id,estabelecimento_id) REFERENCES infra.acessos(usuario_id,empresa_id,estabelecimento_id)
);
CREATE TABLE prod.apontamentos (
 id uuid PRIMARY KEY,empresa_id uuid NOT NULL,estabelecimento_id uuid NOT NULL,ordem_id uuid NOT NULL,etapa_id uuid NOT NULL,
 quantidade numeric(20,6) NOT NULL CHECK(quantidade>0),motivo varchar(300) NOT NULL CHECK(btrim(motivo)<>''),
 usuario_id uuid NOT NULL REFERENCES infra.usuarios(id),operacao_id uuid NOT NULL,instante_utc timestamptz NOT NULL DEFAULT clock_timestamp(),
 UNIQUE(empresa_id,id),UNIQUE(empresa_id,operacao_id),FOREIGN KEY(empresa_id,estabelecimento_id,ordem_id) REFERENCES prod.ordens(empresa_id,estabelecimento_id,id),
 FOREIGN KEY(empresa_id,ordem_id,etapa_id) REFERENCES prod.ordem_etapas(empresa_id,ordem_id,id)
);
CREATE TABLE prod.estornos (
 id uuid PRIMARY KEY,empresa_id uuid NOT NULL,apontamento_id uuid NOT NULL,motivo varchar(300) NOT NULL CHECK(btrim(motivo)<>''),
 usuario_id uuid NOT NULL REFERENCES infra.usuarios(id),operacao_id uuid NOT NULL,instante_utc timestamptz NOT NULL DEFAULT clock_timestamp(),
 UNIQUE(empresa_id,apontamento_id),UNIQUE(empresa_id,operacao_id),FOREIGN KEY(empresa_id,apontamento_id) REFERENCES prod.apontamentos(empresa_id,id)
);
ALTER TABLE est.movimentos ADD CONSTRAINT uq_movimento_empresa_id UNIQUE(empresa_id,id);
ALTER TABLE est.movimentos ADD COLUMN producao_id uuid;
ALTER TABLE est.movimentos ADD CONSTRAINT fk_movimento_producao FOREIGN KEY(empresa_id,producao_id) REFERENCES prod.apontamentos(empresa_id,id);
ALTER TABLE est.movimentos ADD CONSTRAINT ck_movimento_producao CHECK(producao_id IS NULL OR (reserva_id IS NULL AND transferencia_id IS NULL));
CREATE TABLE prod.genealogia (
 empresa_id uuid NOT NULL,apontamento_id uuid NOT NULL,movimento_id uuid NOT NULL,produto_insumo_id uuid NOT NULL,lote_insumo_id uuid NOT NULL,
 produto_gerado_id uuid NOT NULL,lote_gerado_id uuid NOT NULL,quantidade_consumida numeric(20,6) NOT NULL CHECK(quantidade_consumida>0),unidade_id uuid NOT NULL,
 PRIMARY KEY(empresa_id,apontamento_id,movimento_id),FOREIGN KEY(empresa_id,apontamento_id) REFERENCES prod.apontamentos(empresa_id,id),
 FOREIGN KEY(empresa_id,movimento_id) REFERENCES est.movimentos(empresa_id,id),
 FOREIGN KEY(empresa_id,produto_insumo_id,lote_insumo_id) REFERENCES est.lotes(empresa_id,produto_id,id),
 FOREIGN KEY(empresa_id,produto_gerado_id,lote_gerado_id) REFERENCES est.lotes(empresa_id,produto_id,id),FOREIGN KEY(empresa_id,unidade_id) REFERENCES est.unidades(empresa_id,id)
);
CREATE TABLE prod.outbox (
 id uuid PRIMARY KEY,empresa_id uuid NOT NULL,estabelecimento_id uuid NOT NULL,ordem_id uuid NOT NULL,tipo varchar(60) NOT NULL,dados jsonb NOT NULL,
 criada_utc timestamptz NOT NULL DEFAULT clock_timestamp(),FOREIGN KEY(empresa_id,estabelecimento_id,ordem_id) REFERENCES prod.ordens(empresa_id,estabelecimento_id,id)
);
REVOKE DELETE,TRUNCATE ON ALL TABLES IN SCHEMA prod FROM ofir_app;
REVOKE UPDATE ON prod.apontamentos,prod.estornos,prod.genealogia,prod.outbox,prod.ordem_insumos FROM ofir_app;
REVOKE UPDATE ON prod.ordens,prod.ordem_etapas FROM ofir_app;
GRANT UPDATE(estado,versao) ON prod.ordens TO ofir_app;
GRANT UPDATE(responsavel_id,estado,apontada,versao,iniciada_utc,concluida_utc) ON prod.ordem_etapas TO ofir_app;
-- Somente estruturas em rascunho são substituídas pelos casos de uso; ordens copiadas permanecem imutáveis.
GRANT DELETE ON prod.roteiro_insumos,prod.roteiro_etapas,prod.posto_fases TO ofir_app;
CREATE INDEX ix_ordens_unidade ON prod.ordens(empresa_id,estabelecimento_id,criada_utc DESC,id);
CREATE INDEX ix_apontamentos_ordem ON prod.apontamentos(empresa_id,ordem_id,instante_utc DESC,id);
CREATE INDEX ix_movimentos_producao ON est.movimentos(empresa_id,producao_id) WHERE producao_id IS NOT NULL;

CREATE TABLE prod.etapa_eventos (
 id uuid PRIMARY KEY,empresa_id uuid NOT NULL,estabelecimento_id uuid NOT NULL,ordem_id uuid NOT NULL,etapa_id uuid NOT NULL,
 tipo char(1) NOT NULL CHECK(tipo IN ('I','R')),usuario_id uuid NOT NULL REFERENCES infra.usuarios(id),responsavel_id uuid NOT NULL REFERENCES infra.usuarios(id),
 motivo varchar(300) NOT NULL CHECK(btrim(motivo)<>''),instante_utc timestamptz NOT NULL DEFAULT clock_timestamp(),
 FOREIGN KEY(empresa_id,estabelecimento_id,ordem_id) REFERENCES prod.ordens(empresa_id,estabelecimento_id,id),
 FOREIGN KEY(empresa_id,ordem_id,etapa_id) REFERENCES prod.ordem_etapas(empresa_id,ordem_id,id)
);
REVOKE UPDATE,DELETE,TRUNCATE ON prod.etapa_eventos FROM ofir_app;
