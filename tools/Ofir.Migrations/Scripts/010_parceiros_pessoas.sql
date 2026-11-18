ALTER TABLE infra.parceiros ADD COLUMN tipo_pessoa char(1);
ALTER TABLE infra.parceiros ADD COLUMN documento varchar(14);
ALTER TABLE infra.parceiros ADD CONSTRAINT ck_parceiro_tipo CHECK(tipo_pessoa IS NULL OR tipo_pessoa IN ('F','J'));
ALTER TABLE infra.parceiros ADD CONSTRAINT ck_parceiro_documento CHECK(documento IS NULL OR
 (tipo_pessoa IS NOT NULL AND ((tipo_pessoa='F' AND documento ~ '^[0-9]{11}$') OR
 (tipo_pessoa='J' AND documento ~ '^[A-Z0-9]{12}[0-9]{2}$'))));
ALTER TABLE infra.parceiros ADD CONSTRAINT ck_parceiro_fantasia_pf CHECK(tipo_pessoa IS DISTINCT FROM 'F' OR nome_fantasia IS NULL);
CREATE UNIQUE INDEX uq_parceiro_documento ON infra.parceiros(empresa_id,documento) WHERE documento IS NOT NULL;
