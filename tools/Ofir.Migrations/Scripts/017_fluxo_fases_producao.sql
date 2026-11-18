-- Ordens e versões existentes conservam os modelos 1/2. A configuração é copiada.
ALTER TABLE prod.roteiros DROP CONSTRAINT roteiros_modelo_consumo_check;
ALTER TABLE prod.roteiros ADD CHECK(modelo_consumo IN (1,2,3));
ALTER TABLE prod.ordens DROP CONSTRAINT ordens_modelo_consumo_check;
ALTER TABLE prod.ordens ADD CHECK(modelo_consumo IN (1,2,3));
ALTER TABLE prod.ordens DROP CONSTRAINT ordens_estado_check;
ALTER TABLE prod.ordens ADD CHECK(estado IN ('L','E','C','X','F'));
CREATE TABLE prod.ordem_encerramentos (
 id uuid PRIMARY KEY,empresa_id uuid NOT NULL,estabelecimento_id uuid NOT NULL,ordem_id uuid NOT NULL,
 cancelar boolean NOT NULL,motivo varchar(300) NOT NULL CHECK(btrim(motivo)<>''),
 usuario_id uuid NOT NULL REFERENCES infra.usuarios(id),instante_utc timestamptz NOT NULL DEFAULT clock_timestamp(),
 UNIQUE(empresa_id,ordem_id),
 FOREIGN KEY(empresa_id,estabelecimento_id,ordem_id) REFERENCES prod.ordens(empresa_id,estabelecimento_id,id)
);
REVOKE UPDATE,DELETE,TRUNCATE ON prod.ordem_encerramentos FROM ofir_app;
ALTER TABLE prod.fases ADD COLUMN configurada boolean NOT NULL DEFAULT false,
 ADD COLUMN exige_consumo boolean NOT NULL DEFAULT false,
 ADD COLUMN controla_quantidades boolean NOT NULL DEFAULT false,
 ADD COLUMN gera_entrada boolean NOT NULL DEFAULT false,
 ADD COLUMN exige_qualidade boolean NOT NULL DEFAULT false,
 ADD CHECK(NOT exige_qualidade OR gera_entrada);
ALTER TABLE prod.roteiro_etapas ADD COLUMN exige_consumo boolean NOT NULL DEFAULT false,
 ADD COLUMN controla_quantidades boolean NOT NULL DEFAULT false,
 ADD COLUMN gera_entrada boolean NOT NULL DEFAULT false,
 ADD COLUMN exige_qualidade boolean NOT NULL DEFAULT false,
 ADD CHECK(NOT exige_qualidade OR gera_entrada);
ALTER TABLE prod.ordem_etapas ADD COLUMN exige_consumo boolean NOT NULL DEFAULT false,
 ADD COLUMN controla_quantidades boolean NOT NULL DEFAULT false,
 ADD COLUMN gera_entrada boolean NOT NULL DEFAULT false,
 ADD COLUMN exige_qualidade boolean NOT NULL DEFAULT false,
 ADD COLUMN aprovada numeric(20,6) NOT NULL DEFAULT 0 CHECK(aprovada>=0),
 ADD COLUMN perdas numeric(20,6) NOT NULL DEFAULT 0 CHECK(perdas>=0),
 ADD CHECK(NOT exige_qualidade OR gera_entrada);
UPDATE prod.ordem_etapas SET aprovada=apontada;
ALTER TABLE prod.ordem_etapas ADD CHECK(aprovada+perdas=apontada);
GRANT UPDATE(aprovada,perdas) ON prod.ordem_etapas TO ofir_app;
ALTER TABLE prod.apontamentos ADD COLUMN aprovada numeric(20,6),
 ADD COLUMN perdas numeric(20,6) NOT NULL DEFAULT 0 CHECK(perdas>=0),
 ADD COLUMN motivo_perda varchar(300) NOT NULL DEFAULT '',
 ADD CHECK(aprovada IS NULL OR (aprovada>=0 AND aprovada+perdas=quantidade)),
 ADD CHECK(aprovada IS NOT NULL OR perdas=0),
 ADD CHECK(perdas=0 OR btrim(motivo_perda)<>'');

-- Bloqueio quantitativo por entrada; não altera a qualidade global do lote.
CREATE TABLE est.producao_qualidade (
 empresa_id uuid NOT NULL,estabelecimento_id uuid NOT NULL,apontamento_id uuid NOT NULL,
 movimento_id uuid NOT NULL,quantidade numeric(20,6) NOT NULL CHECK(quantidade>0),
 pendente numeric(20,6) NOT NULL CHECK(pendente>=0),
 aprovada numeric(20,6) NOT NULL DEFAULT 0 CHECK(aprovada>=0),
 estornada boolean NOT NULL DEFAULT false,
 PRIMARY KEY(empresa_id,apontamento_id),
 CHECK(pendente+aprovada=quantidade),
 FOREIGN KEY(empresa_id,estabelecimento_id) REFERENCES infra.estabelecimentos(empresa_id,id),
 FOREIGN KEY(empresa_id,apontamento_id) REFERENCES prod.apontamentos(empresa_id,id),
 FOREIGN KEY(empresa_id,movimento_id) REFERENCES est.movimentos(empresa_id,id)
);
CREATE TABLE est.producao_qualidade_eventos (
 id uuid PRIMARY KEY,empresa_id uuid NOT NULL,apontamento_id uuid NOT NULL,
 tipo char(1) NOT NULL CHECK(tipo IN ('B','A','E')),quantidade numeric(20,6) NOT NULL CHECK(quantidade>0),
 usuario_id uuid NOT NULL REFERENCES infra.usuarios(id),motivo varchar(300) NOT NULL CHECK(btrim(motivo)<>''),
 instante_utc timestamptz NOT NULL DEFAULT clock_timestamp(),
 FOREIGN KEY(empresa_id,apontamento_id) REFERENCES est.producao_qualidade(empresa_id,apontamento_id)
);
REVOKE UPDATE,DELETE,TRUNCATE ON est.producao_qualidade,est.producao_qualidade_eventos FROM ofir_app;
GRANT UPDATE(pendente,aprovada,estornada) ON est.producao_qualidade TO ofir_app;
