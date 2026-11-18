ALTER TABLE est.produtos ADD COLUMN tipo_produto varchar(2);
ALTER TABLE est.produtos ADD CONSTRAINT ck_produto_tipo
 CHECK(tipo_produto IS NULL OR tipo_produto IN ('MP','PI','PA','MC','EM','RV','OT'));
