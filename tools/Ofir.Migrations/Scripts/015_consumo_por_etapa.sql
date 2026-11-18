-- Preserva o modelo das ordens/versões existentes; novas fichas usam consumo por etapa.
ALTER TABLE prod.roteiros ADD COLUMN modelo_consumo integer NOT NULL DEFAULT 1 CHECK(modelo_consumo IN (1,2));
ALTER TABLE prod.ordens ADD COLUMN modelo_consumo integer NOT NULL DEFAULT 1 CHECK(modelo_consumo IN (1,2));
ALTER TABLE prod.roteiro_insumos ADD COLUMN sequencia integer;
UPDATE prod.roteiro_insumos i SET sequencia=(SELECT max(e.sequencia) FROM prod.roteiro_etapas e WHERE e.empresa_id=i.empresa_id AND e.roteiro_id=i.roteiro_id);
ALTER TABLE prod.roteiro_insumos ALTER COLUMN sequencia SET NOT NULL;
ALTER TABLE prod.roteiro_insumos DROP CONSTRAINT roteiro_insumos_pkey;
ALTER TABLE prod.roteiro_insumos ADD PRIMARY KEY(empresa_id,roteiro_id,sequencia,produto_id);
ALTER TABLE prod.roteiro_insumos ADD FOREIGN KEY(empresa_id,roteiro_id,sequencia) REFERENCES prod.roteiro_etapas(empresa_id,roteiro_id,sequencia);
ALTER TABLE prod.ordem_insumos ADD COLUMN sequencia integer;
UPDATE prod.ordem_insumos i SET sequencia=(SELECT max(e.sequencia) FROM prod.ordem_etapas e WHERE e.empresa_id=i.empresa_id AND e.ordem_id=i.ordem_id);
ALTER TABLE prod.ordem_insumos ALTER COLUMN sequencia SET NOT NULL;
ALTER TABLE prod.ordem_insumos DROP CONSTRAINT ordem_insumos_pkey;
ALTER TABLE prod.ordem_insumos ADD PRIMARY KEY(empresa_id,ordem_id,sequencia,produto_id);
ALTER TABLE prod.ordem_insumos ADD FOREIGN KEY(empresa_id,ordem_id,sequencia) REFERENCES prod.ordem_etapas(empresa_id,ordem_id,sequencia);

CREATE TABLE prod.apontamento_insumos (
 empresa_id uuid NOT NULL,apontamento_id uuid NOT NULL,produto_id uuid NOT NULL,previsto numeric(20,6) NOT NULL CHECK(previsto>0),
 realizado numeric(20,6) NOT NULL CHECK(realizado>=0),PRIMARY KEY(empresa_id,apontamento_id,produto_id),
 FOREIGN KEY(empresa_id,apontamento_id) REFERENCES prod.apontamentos(empresa_id,id),
 FOREIGN KEY(empresa_id,produto_id) REFERENCES est.produtos(empresa_id,id)
);
REVOKE UPDATE,DELETE,TRUNCATE ON prod.apontamento_insumos FROM ofir_app;
CREATE TABLE est.empenhos_producao (
 id uuid PRIMARY KEY,empresa_id uuid NOT NULL,estabelecimento_id uuid NOT NULL,ordem_id uuid NOT NULL,etapa_id uuid NOT NULL,
 deposito_id uuid NOT NULL,produto_id uuid NOT NULL,lote_id uuid NOT NULL,endereco_id uuid NOT NULL,unidade_id uuid NOT NULL,
 quantidade numeric(20,6) NOT NULL CHECK(quantidade>0),aberta numeric(20,6) NOT NULL CHECK(aberta>=0 AND aberta<=quantidade),
 UNIQUE(empresa_id,id),
 FOREIGN KEY(empresa_id,estabelecimento_id,ordem_id) REFERENCES prod.ordens(empresa_id,estabelecimento_id,id),
 FOREIGN KEY(empresa_id,ordem_id,etapa_id) REFERENCES prod.ordem_etapas(empresa_id,ordem_id,id),
 FOREIGN KEY(empresa_id,estabelecimento_id,deposito_id) REFERENCES est.depositos(empresa_id,estabelecimento_id,id),
 FOREIGN KEY(empresa_id,deposito_id,produto_id,lote_id,endereco_id) REFERENCES est.saldos_estoque(empresa_id,deposito_id,produto_id,lote_id,endereco_id),
 FOREIGN KEY(empresa_id,unidade_id) REFERENCES est.unidades(empresa_id,id)
);
CREATE INDEX ix_empenhos_producao_etapa ON est.empenhos_producao(empresa_id,ordem_id,etapa_id,id);
REVOKE UPDATE,DELETE,TRUNCATE ON est.empenhos_producao FROM ofir_app;
GRANT UPDATE(aberta) ON est.empenhos_producao TO ofir_app;
CREATE TABLE est.empenho_producao_eventos (
 id uuid PRIMARY KEY,empresa_id uuid NOT NULL,empenho_id uuid NOT NULL,apontamento_id uuid,tipo char(1) NOT NULL CHECK(tipo IN ('E','C','L','R')),
 quantidade numeric(20,6) NOT NULL CHECK(quantidade>0),usuario_id uuid NOT NULL REFERENCES infra.usuarios(id),
 motivo varchar(300) NOT NULL CHECK(btrim(motivo)<>''),instante_utc timestamptz NOT NULL DEFAULT clock_timestamp(),
 FOREIGN KEY(empresa_id,empenho_id) REFERENCES est.empenhos_producao(empresa_id,id),
 FOREIGN KEY(empresa_id,apontamento_id) REFERENCES prod.apontamentos(empresa_id,id)
);
CREATE INDEX ix_empenho_producao_eventos_apontamento ON est.empenho_producao_eventos(empresa_id,apontamento_id);
REVOKE UPDATE,DELETE,TRUNCATE ON est.empenho_producao_eventos FROM ofir_app;
