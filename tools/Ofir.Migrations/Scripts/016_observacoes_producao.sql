-- Observações são opcionais no início e no apontamento normal da fase.
-- Textos anteriores permanecem preservados. Divergências são validadas no caso de uso.
ALTER TABLE prod.apontamentos DROP CONSTRAINT apontamentos_motivo_check;
ALTER TABLE prod.etapa_eventos DROP CONSTRAINT etapa_eventos_motivo_check;
ALTER TABLE prod.etapa_eventos ADD CONSTRAINT ck_etapa_evento_motivo CHECK(tipo='I' OR btrim(motivo)<>'');
