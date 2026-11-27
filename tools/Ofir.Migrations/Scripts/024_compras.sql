CREATE TABLE compras.pedidos (
 id uuid PRIMARY KEY,empresa_id uuid NOT NULL,estabelecimento_id uuid NOT NULL,
 numero bigint GENERATED ALWAYS AS IDENTITY UNIQUE,referencia varchar(80) NOT NULL CHECK(btrim(referencia)<>''),
 fornecedor_id uuid NOT NULL,papel_fornecedor boolean NOT NULL DEFAULT true CHECK(papel_fornecedor),prevista date NOT NULL,
 cancelado boolean NOT NULL DEFAULT false,versao bigint NOT NULL DEFAULT 1,criado_utc timestamptz NOT NULL DEFAULT clock_timestamp(),
 UNIQUE(empresa_id,estabelecimento_id,id),
 FOREIGN KEY(empresa_id,estabelecimento_id) REFERENCES infra.estabelecimentos(empresa_id,id),
 FOREIGN KEY(empresa_id,fornecedor_id,papel_fornecedor) REFERENCES infra.parceiros(empresa_id,id,fornecedor)
);
CREATE INDEX ix_pedido_consulta ON compras.pedidos(empresa_id,estabelecimento_id,numero DESC);
CREATE TABLE compras.pedido_itens (
 id uuid PRIMARY KEY,empresa_id uuid NOT NULL,estabelecimento_id uuid NOT NULL,pedido_id uuid NOT NULL,
 sequencia integer NOT NULL CHECK(sequencia BETWEEN 1 AND 100),produto_id uuid NOT NULL,unidade_id uuid NOT NULL,
 quantidade numeric(20,6) NOT NULL CHECK(quantidade>0),preco_unitario numeric(20,6) NOT NULL CHECK(preco_unitario>=0),
 UNIQUE(empresa_id,estabelecimento_id,pedido_id,id),UNIQUE(empresa_id,pedido_id,sequencia),
 FOREIGN KEY(empresa_id,estabelecimento_id,pedido_id) REFERENCES compras.pedidos(empresa_id,estabelecimento_id,id),
 FOREIGN KEY(empresa_id,produto_id) REFERENCES est.produtos(empresa_id,id),FOREIGN KEY(empresa_id,unidade_id) REFERENCES est.unidades(empresa_id,id)
);
CREATE TABLE compras.pedido_historico (
 empresa_id uuid NOT NULL,estabelecimento_id uuid NOT NULL,pedido_id uuid NOT NULL,versao bigint NOT NULL,
 usuario_id uuid NOT NULL REFERENCES infra.usuarios(id),instante_utc timestamptz NOT NULL DEFAULT clock_timestamp(),dados jsonb NOT NULL,
 PRIMARY KEY(empresa_id,pedido_id,versao),FOREIGN KEY(empresa_id,estabelecimento_id,pedido_id) REFERENCES compras.pedidos(empresa_id,estabelecimento_id,id)
);
CREATE TABLE compras.pedido_recebimentos (
 empresa_id uuid NOT NULL,estabelecimento_id uuid NOT NULL,pedido_id uuid NOT NULL,recebimento_id uuid NOT NULL,
 PRIMARY KEY(empresa_id,recebimento_id),UNIQUE(empresa_id,estabelecimento_id,pedido_id,recebimento_id),
 FOREIGN KEY(empresa_id,estabelecimento_id,pedido_id) REFERENCES compras.pedidos(empresa_id,estabelecimento_id,id),
 FOREIGN KEY(empresa_id,estabelecimento_id,recebimento_id) REFERENCES est.recebimentos(empresa_id,estabelecimento_id,id)
);
CREATE TABLE compras.recebimento_itens (
 empresa_id uuid NOT NULL,estabelecimento_id uuid NOT NULL,pedido_id uuid NOT NULL,recebimento_id uuid NOT NULL,
 sequencia integer NOT NULL,item_id uuid NOT NULL,preco_unitario numeric(20,6) NOT NULL CHECK(preco_unitario>=0),
 PRIMARY KEY(empresa_id,recebimento_id,sequencia),
 FOREIGN KEY(empresa_id,estabelecimento_id,pedido_id,recebimento_id) REFERENCES compras.pedido_recebimentos(empresa_id,estabelecimento_id,pedido_id,recebimento_id),
 FOREIGN KEY(empresa_id,recebimento_id,sequencia) REFERENCES est.recebimento_itens(empresa_id,recebimento_id,sequencia),
 FOREIGN KEY(empresa_id,estabelecimento_id,pedido_id,item_id) REFERENCES compras.pedido_itens(empresa_id,estabelecimento_id,pedido_id,id)
);
REVOKE UPDATE,DELETE,TRUNCATE ON compras.pedido_historico,compras.pedido_recebimentos,compras.recebimento_itens FROM ofir_app;
REVOKE DELETE,TRUNCATE ON compras.pedidos FROM ofir_app;
REVOKE TRUNCATE ON compras.pedido_itens FROM ofir_app;
CREATE TABLE compras.operacao_resultados (
 empresa_id uuid NOT NULL,estabelecimento_id uuid NOT NULL,resultado_id uuid NOT NULL,pedido_id uuid NOT NULL,
 PRIMARY KEY(empresa_id,resultado_id),
 FOREIGN KEY(empresa_id,estabelecimento_id,pedido_id) REFERENCES compras.pedidos(empresa_id,estabelecimento_id,id)
);
REVOKE UPDATE,DELETE,TRUNCATE ON compras.operacao_resultados FROM ofir_app;
