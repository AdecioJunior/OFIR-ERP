CREATE TABLE compras.cotacoes (
 id uuid PRIMARY KEY,empresa_id uuid NOT NULL,estabelecimento_id uuid NOT NULL,
 numero bigint GENERATED ALWAYS AS IDENTITY UNIQUE,referencia varchar(80) NOT NULL CHECK(btrim(referencia)<>''),
 requisicao_id uuid NOT NULL,requisicao_versao bigint NOT NULL CHECK(requisicao_versao>0),
 cancelada boolean NOT NULL DEFAULT false,versao bigint NOT NULL DEFAULT 1 CHECK(versao>0),
 proposta_escolhida_id uuid,pedido_id uuid,criado_utc timestamptz NOT NULL DEFAULT clock_timestamp(),
 UNIQUE(empresa_id,estabelecimento_id,id),
 CHECK((proposta_escolhida_id IS NULL)=(pedido_id IS NULL)),CHECK(NOT cancelada OR pedido_id IS NULL),
 FOREIGN KEY(empresa_id,estabelecimento_id,requisicao_id) REFERENCES compras.requisicoes(empresa_id,estabelecimento_id,id),
 FOREIGN KEY(empresa_id,estabelecimento_id,pedido_id) REFERENCES compras.pedidos(empresa_id,estabelecimento_id,id)
);
CREATE UNIQUE INDEX ux_cotacao_ativa ON compras.cotacoes(empresa_id,requisicao_id) WHERE NOT cancelada AND pedido_id IS NULL;
CREATE UNIQUE INDEX ux_cotacao_pedido ON compras.cotacoes(empresa_id,pedido_id) WHERE pedido_id IS NOT NULL;
CREATE INDEX ix_cotacao_consulta ON compras.cotacoes(empresa_id,estabelecimento_id,numero DESC);
CREATE TABLE compras.cotacao_itens (
 id uuid PRIMARY KEY,empresa_id uuid NOT NULL,estabelecimento_id uuid NOT NULL,cotacao_id uuid NOT NULL,
 origem_item_id uuid NOT NULL,sequencia integer NOT NULL CHECK(sequencia BETWEEN 1 AND 100),
 produto_id uuid NOT NULL,unidade_id uuid NOT NULL,quantidade numeric(20,6) NOT NULL CHECK(quantidade>0),
 UNIQUE(empresa_id,estabelecimento_id,cotacao_id,id),UNIQUE(empresa_id,cotacao_id,sequencia),
 FOREIGN KEY(empresa_id,estabelecimento_id,cotacao_id) REFERENCES compras.cotacoes(empresa_id,estabelecimento_id,id),
 FOREIGN KEY(empresa_id,produto_id) REFERENCES est.produtos(empresa_id,id),
 FOREIGN KEY(empresa_id,unidade_id) REFERENCES est.unidades(empresa_id,id)
);
CREATE TABLE compras.cotacao_propostas (
 id uuid PRIMARY KEY,empresa_id uuid NOT NULL,estabelecimento_id uuid NOT NULL,cotacao_id uuid NOT NULL,
 fornecedor_id uuid NOT NULL,papel_fornecedor boolean NOT NULL DEFAULT true CHECK(papel_fornecedor),
 referencia varchar(80),prevista date NOT NULL,validade date,condicoes varchar(300),versao bigint NOT NULL DEFAULT 1 CHECK(versao>0),
 UNIQUE(empresa_id,estabelecimento_id,cotacao_id,id),UNIQUE(empresa_id,cotacao_id,fornecedor_id),
 FOREIGN KEY(empresa_id,estabelecimento_id,cotacao_id) REFERENCES compras.cotacoes(empresa_id,estabelecimento_id,id),
 FOREIGN KEY(empresa_id,fornecedor_id,papel_fornecedor) REFERENCES infra.parceiros(empresa_id,id,fornecedor)
);
ALTER TABLE compras.cotacoes ADD CONSTRAINT fk_cotacao_escolhida FOREIGN KEY(empresa_id,estabelecimento_id,id,proposta_escolhida_id)
 REFERENCES compras.cotacao_propostas(empresa_id,estabelecimento_id,cotacao_id,id);
CREATE TABLE compras.cotacao_precos (
 empresa_id uuid NOT NULL,estabelecimento_id uuid NOT NULL,cotacao_id uuid NOT NULL,proposta_id uuid NOT NULL,item_id uuid NOT NULL,
 preco_unitario numeric(20,6) NOT NULL CHECK(preco_unitario>=0),PRIMARY KEY(empresa_id,proposta_id,item_id),
 FOREIGN KEY(empresa_id,estabelecimento_id,cotacao_id,proposta_id) REFERENCES compras.cotacao_propostas(empresa_id,estabelecimento_id,cotacao_id,id),
 FOREIGN KEY(empresa_id,estabelecimento_id,cotacao_id,item_id) REFERENCES compras.cotacao_itens(empresa_id,estabelecimento_id,cotacao_id,id)
);
CREATE TABLE compras.cotacao_historico (
 empresa_id uuid NOT NULL,estabelecimento_id uuid NOT NULL,cotacao_id uuid NOT NULL,versao bigint NOT NULL,
 usuario_id uuid NOT NULL REFERENCES infra.usuarios(id),instante_utc timestamptz NOT NULL DEFAULT clock_timestamp(),
 evento varchar(40) NOT NULL,motivo varchar(300),dados jsonb NOT NULL,
 PRIMARY KEY(empresa_id,cotacao_id,versao),
 FOREIGN KEY(empresa_id,estabelecimento_id,cotacao_id) REFERENCES compras.cotacoes(empresa_id,estabelecimento_id,id)
);
CREATE TABLE compras.cotacao_resultados (
 empresa_id uuid NOT NULL,estabelecimento_id uuid NOT NULL,resultado_id uuid NOT NULL,cotacao_id uuid NOT NULL,pedido_id uuid,
 PRIMARY KEY(empresa_id,resultado_id),
 FOREIGN KEY(empresa_id,estabelecimento_id,cotacao_id) REFERENCES compras.cotacoes(empresa_id,estabelecimento_id,id),
 FOREIGN KEY(empresa_id,estabelecimento_id,pedido_id) REFERENCES compras.pedidos(empresa_id,estabelecimento_id,id)
);
REVOKE DELETE,TRUNCATE ON compras.cotacoes,compras.cotacao_propostas FROM ofir_app;
REVOKE UPDATE,DELETE,TRUNCATE ON compras.cotacao_itens,compras.cotacao_historico,compras.cotacao_resultados FROM ofir_app;
REVOKE TRUNCATE ON compras.cotacao_precos FROM ofir_app;
