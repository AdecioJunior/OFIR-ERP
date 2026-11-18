ALTER TABLE est.transferencias ALTER COLUMN endereco_destino_id DROP NOT NULL;

ALTER TABLE est.transferencia_ocorrencias ADD COLUMN estabelecimento_id uuid;
ALTER TABLE est.transferencia_ocorrencias ADD COLUMN deposito_id uuid;
ALTER TABLE est.transferencia_ocorrencias ADD COLUMN endereco_id uuid;
UPDATE est.transferencia_ocorrencias o SET
 estabelecimento_id=CASE WHEN o.tipo='R' THEN t.origem_id ELSE t.destino_id END,
 deposito_id=CASE WHEN o.tipo='R' THEN t.deposito_origem_id ELSE t.deposito_destino_id END,
 endereco_id=CASE WHEN o.tipo='R' THEN t.endereco_origem_id ELSE t.endereco_destino_id END
FROM est.transferencias t WHERE t.empresa_id=o.empresa_id AND t.id=o.transferencia_id AND o.tipo IN ('B','R');
ALTER TABLE est.transferencia_ocorrencias ADD CONSTRAINT fk_ocorrencia_posicao_unidade
 FOREIGN KEY(empresa_id,estabelecimento_id,deposito_id) REFERENCES est.depositos(empresa_id,estabelecimento_id,id);
ALTER TABLE est.transferencia_ocorrencias ADD CONSTRAINT fk_ocorrencia_posicao_endereco
 FOREIGN KEY(empresa_id,deposito_id,endereco_id) REFERENCES est.enderecos(empresa_id,deposito_id,id);
ALTER TABLE est.transferencia_ocorrencias ADD CONSTRAINT ck_ocorrencia_posicao CHECK
 ((tipo IN ('B','R') AND estabelecimento_id IS NOT NULL AND deposito_id IS NOT NULL AND endereco_id IS NOT NULL) OR
  (tipo='X' AND estabelecimento_id IS NULL AND deposito_id IS NULL AND endereco_id IS NULL));

ALTER TABLE est.transferencia_eventos ADD COLUMN deposito_id uuid;
ALTER TABLE est.transferencia_eventos ADD COLUMN endereco_id uuid;
UPDATE est.transferencia_eventos e SET deposito_id=m.deposito_id,endereco_id=m.endereco_id
 FROM est.movimentos m WHERE m.empresa_id=e.empresa_id AND m.id=e.id AND m.transferencia_id=e.transferencia_id;
UPDATE est.transferencia_eventos e SET deposito_id=o.deposito_id,endereco_id=o.endereco_id
 FROM est.transferencia_ocorrencias o WHERE o.empresa_id=e.empresa_id AND o.transferencia_id=e.transferencia_id
 AND o.id=e.ocorrencia_id AND e.deposito_id IS NULL AND o.deposito_id IS NOT NULL;
ALTER TABLE est.transferencia_eventos ADD CONSTRAINT fk_evento_posicao_unidade
 FOREIGN KEY(empresa_id,estabelecimento_id,deposito_id) REFERENCES est.depositos(empresa_id,estabelecimento_id,id);
ALTER TABLE est.transferencia_eventos ADD CONSTRAINT fk_evento_posicao_endereco
 FOREIGN KEY(empresa_id,deposito_id,endereco_id) REFERENCES est.enderecos(empresa_id,deposito_id,id);
ALTER TABLE est.transferencia_eventos ADD CONSTRAINT ck_evento_posicao CHECK
 ((deposito_id IS NULL AND endereco_id IS NULL) OR (deposito_id IS NOT NULL AND endereco_id IS NOT NULL));
